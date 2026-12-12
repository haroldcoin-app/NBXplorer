using NBitcoin;
using NBitcoin.DataEncoders;
using NBXplorer.Altcoins;
using NBXplorer.DerivationStrategy;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NBXplorer.Tests
{
	public class HaroldcoinTests
	{
		static Network Mainnet => Haroldcoin.Instance.Mainnet;

		static readonly uint256 GenesisHash = uint256.Parse("00000f2fddbb7212e6f36f398461e8ad49dba752608c9c7322cb97e9a893b485");
		static readonly uint256 GenesisMerkleRoot = uint256.Parse("32720379c877dd582199d361389d99e2345160da80e0dcabd051e5fdb7d50549");

		// Mainnet block 254425 as served by haroldcoin Core 3.2.3 (`getblock <hash> false`): proof-of-work, coinbase only.
		const string Block254425Hex =
			"030000006a38267f5bd99ae719b9b6cfb2735bd9c536814363aeb3a6bcd329381a000000d2a3e3a470974d064ff5885f9ebdb303acce37097a1f1bfdf472d72a" +
			"7659024773a81c6b1a0e571d810c7a000101000000010000000000000000000000000000000000000000000000000000000000000000ffffffff0603d9e10301" +
			"01ffffffff0200d6117e03000000232103e66f0342f377d26dd8d5d0aca3376a9c37149404e8525806d59ef09e5d61e24dac00f2052a010000001976a9149ff5" +
			"aeb2533b1038d195ba30f6a8621abda8291f88ac00000000";

		[Fact]
		public void GenesisMatchesTheNode()
		{
			var genesis = Mainnet.GetGenesis();
			Assert.IsType<Haroldcoin.HaroldcoinBlock>(genesis);
			Assert.Equal(GenesisHash, Mainnet.GenesisHash);
			Assert.Equal(GenesisHash, genesis.GetHash());
			Assert.Equal(GenesisMerkleRoot, genesis.Header.HashMerkleRoot);
			Assert.True(genesis.CheckMerkleRoot());
		}

		[Fact]
		public void TestnetAndRegtestGenesisFollowTheChainParams()
		{
			// CTestNetParams / CRegTestParams only change nTime, nBits and nNonce of the mainnet genesis block.
			AssertGenesis(Haroldcoin.Instance.Testnet, 1518900000, 0x1e0fffff, 746269);
			AssertGenesis(Haroldcoin.Instance.Regtest, 1454124731, 0x207fffff, 12345);

			static void AssertGenesis(Network network, uint time, uint bits, uint nonce)
			{
				var header = network.GetGenesis().Header;
				Assert.Equal(1, header.Version);
				Assert.Equal(uint256.Zero, header.HashPrevBlock);
				Assert.Equal(GenesisMerkleRoot, header.HashMerkleRoot);
				Assert.Equal(NBitcoin.Utils.UnixTimeToDateTime(time), header.BlockTime);
				Assert.Equal(new Target(bits), header.Bits);
				Assert.Equal(nonce, header.Nonce);
				Assert.NotEqual(GenesisHash, network.GenesisHash);
			}
		}

		[Fact]
		public void BlockHashesMatchTheNode()
		{
			var block = Block.Parse(Block254425Hex, Mainnet);
			Assert.IsType<Haroldcoin.HaroldcoinBlock>(block);
			Assert.Equal(uint256.Parse("00000004a78b4f509cf598f4e94e170ab611d6fcdc747a42d7f4b3e2154b1e46"), block.GetHash());
			Assert.Equal(uint256.Parse("0000001a3829d3bca6b3ae63438136c5d95b73b2cfb6b919e79ad95b7f26386a"), block.Header.HashPrevBlock);
			Assert.Single(block.Transactions);
			Assert.True(block.CheckMerkleRoot());
			Assert.Equal(Block254425Hex, Encoders.Hex.EncodeData(block.ToBytes()));

			// Mainnet block 254412: proof-of-work with a regular transaction.
			var hex = File.ReadAllText(Path.Combine("Data", "Haroldcoin", "block-254412.hex")).Trim();
			block = Block.Parse(hex, Mainnet);
			Assert.Equal(uint256.Parse("0000002edebfd66813e1bd11add15e35be2030c5c04083887f7e2f7de5759a71"), block.GetHash());
			Assert.Equal(uint256.Parse("00000027690e07462a3086384bc811fdcbd1a0ac5379bc099c714d9f4d194cba"), block.Header.HashPrevBlock);
			Assert.Equal(
				new[]
				{
					uint256.Parse("d752eed1a53ce86fa925987b8403ba266c67099c9bba697a8e1b30764211a01e"),
					uint256.Parse("4e7cd3d8f12f6955d81b91cf17a5df881b7988f0d27f471fbb4a0c5c3c568a1e")
				},
				block.Transactions.Select(t => t.GetHash()));
			Assert.True(block.CheckMerkleRoot());
			Assert.Equal(hex, Encoders.Hex.EncodeData(block.ToBytes()));
		}

		[Fact]
		public void ProofOfStakeBlockCarriesTheBlockSignature()
		{
			var block = Assert.IsType<Haroldcoin.HaroldcoinBlock>(Mainnet.Consensus.ConsensusFactory.CreateBlock());
			var coinbase = Mainnet.CreateTransaction();
			coinbase.Inputs.Add(new TxIn(new OutPoint(), new Script(Op.GetPushOp(254426))));
			coinbase.Outputs.Add(new TxOut(Money.Zero, Script.Empty));
			var coinstake = Mainnet.CreateTransaction();
			coinstake.Inputs.Add(new TxIn(new OutPoint(uint256.One, 1)));
			coinstake.Outputs.Add(new TxOut(Money.Zero, Script.Empty));
			coinstake.Outputs.Add(new TxOut(Money.Coins(10m), new Key().PubKey.GetScriptPubKey(ScriptPubKeyType.Legacy)));
			Assert.False(Haroldcoin.IsCoinStake(coinbase));
			Assert.True(Haroldcoin.IsCoinStake(coinstake));

			block.Transactions.Add(coinbase);
			block.Transactions.Add(coinstake);
			block.UpdateMerkleRoot();
			var signature = RandomUtils.GetBytes(71);
			block.BlockSignature = signature;

			var bytes = block.ToBytes();
			Assert.Equal(signature, bytes.Skip(bytes.Length - signature.Length).ToArray());
			Assert.Equal((byte)signature.Length, bytes[bytes.Length - signature.Length - 1]);

			var parsed = Assert.IsType<Haroldcoin.HaroldcoinBlock>(Block.Load(bytes, Mainnet));
			Assert.Equal(block.GetHash(), parsed.GetHash());
			Assert.Equal(signature, parsed.BlockSignature);
			Assert.Equal(bytes, parsed.ToBytes());

			// Without a coinstake (proof-of-work) nothing follows the transactions, even if a signature is set.
			block.Transactions.RemoveAt(1);
			Assert.Equal(Block.Load(block.ToBytes(), Mainnet).ToBytes(), block.ToBytes());
			Assert.Equal(bytes.Length - coinstake.GetSerializedSize() - 1 - signature.Length, block.ToBytes().Length);
		}

		[Fact]
		public void AddressesAndExtendedKeysUseHaroldcoinPrefixes()
		{
			var key = new Key(Enumerable.Repeat((byte)1, 32).ToArray());
			var address = key.PubKey.GetAddress(ScriptPubKeyType.Legacy, Mainnet);
			Assert.Equal(40, Encoders.Base58Check.DecodeData(address.ToString())[0]);
			Assert.StartsWith("H", address.ToString());
			Assert.Equal(address, BitcoinAddress.Create(address.ToString(), Mainnet));

			var scriptAddress = key.PubKey.ScriptPubKey.Hash.GetAddress(Mainnet);
			Assert.Equal(41, Encoders.Base58Check.DecodeData(scriptAddress.ToString())[0]);
			Assert.Equal(126, Encoders.Base58Check.DecodeData(key.GetWif(Mainnet).ToString())[0]);

			var extKey = ExtKey.CreateFromSeed(Enumerable.Repeat((byte)2, 32).ToArray());
			var xpub = extKey.Neuter().GetWif(Mainnet).ToString();
			var xprv = extKey.GetWif(Mainnet).ToString();
			Assert.Equal(new byte[] { 0x02, 0x02, 0x21, 0x33 }, Encoders.Base58Check.DecodeData(xpub).Take(4).ToArray());
			Assert.Equal(new byte[] { 0x2D, 0x21, 0x4C, 0x2B }, Encoders.Base58Check.DecodeData(xprv).Take(4).ToArray());
			Assert.Equal(extKey.Neuter(), ExtPubKey.Parse(xpub, Mainnet));
		}

		[Fact]
		public void DerivationSchemesAreLegacyOnly()
		{
			var network = new NBXplorerNetworkProvider(ChainName.Mainnet).GetHRLD();
			var xpub = ExtKey.CreateFromSeed(Enumerable.Repeat((byte)2, 32).ToArray()).Neuter().GetWif(Mainnet).ToString();

			var scheme = Assert.IsType<DirectDerivationStrategy>(network.DerivationStrategyFactory.Parse($"{xpub}-[legacy]"));
			Assert.False(scheme.Segwit);
			var line = scheme.GetLineFor(DerivationFeature.Deposit).Derive(0);
			Assert.True(line.ScriptPubKey.IsScriptType(ScriptType.P2PKH));
			Assert.StartsWith("H", line.ScriptPubKey.GetDestinationAddress(Mainnet).ToString());

			// No segwit on Haroldcoin: a plain xpub (P2WPKH by default) is refused.
			Assert.Throws<FormatException>(() => network.DerivationStrategyFactory.Parse(xpub));
		}

		[Fact]
		public void NetworkProviderRegistersHaroldcoinOnAllChains()
		{
			foreach (var chain in new[] { ChainName.Mainnet, ChainName.Testnet, ChainName.Regtest })
			{
				var network = new NBXplorerNetworkProvider(chain).GetFromCryptoCode("hrld");
				Assert.NotNull(network);
				Assert.Equal("HRLD", network.CryptoCode);
				Assert.Same(Haroldcoin.Instance, network.NBitcoinNetwork.NetworkSet);
				Assert.Equal(chain, network.NBitcoinNetwork.ChainName);
				Assert.Equal(3020300, network.MinRPCVersion);
				Assert.False(network.NBitcoinNetwork.Consensus.SupportSegwit);
				Assert.Equal(Haroldcoin.ProtocolVersion, network.NBitcoinNetwork.MaxP2PVersion);
			}

			var mainnet = new NBXplorerNetworkProvider(ChainName.Mainnet).GetHRLD();
			Assert.Equal(0xAD652BE8, mainnet.NBitcoinNetwork.Magic);
			Assert.Equal(25676, mainnet.NBitcoinNetwork.DefaultPort);
			Assert.Equal(25674, mainnet.NBitcoinNetwork.RPCPort);
			Assert.Equal(10, mainnet.NBitcoinNetwork.Consensus.CoinbaseMaturity);
			Assert.Equal(new KeyPath("35072'"), mainnet.CoinType);
			Assert.Equal(Mainnet, Network.GetNetwork("haroldcoin-mainnet"));
		}

		[Fact]
		public void ProtocolCapabilitiesMatchALegacyNode()
		{
			var capabilities = Mainnet.Consensus.ConsensusFactory.GetProtocolCapabilities(Haroldcoin.ProtocolVersion);
			Assert.False(capabilities.SupportSendHeaders);
			Assert.False(capabilities.SupportWitness);
			Assert.False(capabilities.SupportCompactBlocks);
			Assert.False(capabilities.SupportAddrv2);
			Assert.True(capabilities.SupportPingPong);
			Assert.False(capabilities.PeerTooOld);
		}

		[Fact]
		public void Phi1612IsThreadSafe()
		{
			var header = Mainnet.GetGenesis().Header.ToBytes();
			Assert.Equal(80, header.Length);
			var hashes = new uint256[512];
			Parallel.For(0, hashes.Length, i => hashes[i] = new uint256(Phi1612.ComputeHash(header, 0, header.Length)));
			Assert.All(hashes, h => Assert.Equal(GenesisHash, h));
		}
	}
}
