using NBitcoin;
using NBitcoin.Crypto;
using NBitcoin.Protocol;
using System;

namespace NBXplorer.Altcoins
{
	/// <summary>
	/// Haroldcoin (HRLD) - a PIVX 3.2 fork on the Bitcoin Core 0.10 code base.
	/// All values come from haroldcoin-main: src/chainparams.cpp, src/chainparamsbase.cpp and src/version.h.
	/// </summary>
	public class Haroldcoin : NetworkSetBase
	{
		public static Haroldcoin Instance { get; } = new Haroldcoin();

		public override string CryptoCode => "HRLD";

		// PROTOCOL_VERSION in src/version.h.
		public const uint ProtocolVersion = 70910;

		private Haroldcoin()
		{
		}

		public class HaroldcoinConsensusFactory : ConsensusFactory
		{
			private HaroldcoinConsensusFactory()
			{
			}

			public static HaroldcoinConsensusFactory Instance { get; } = new HaroldcoinConsensusFactory();

			public override BlockHeader CreateBlockHeader()
			{
				return new HaroldcoinBlockHeader();
			}

			public override Block CreateBlock()
			{
#pragma warning disable CS0618 // Type or member is obsolete
				return new HaroldcoinBlock(new HaroldcoinBlockHeader());
#pragma warning restore CS0618 // Type or member is obsolete
			}

			public override ProtocolCapabilities GetProtocolCapabilities(uint protocolVersion)
			{
				// The protocol version (70910) is numerically above Bitcoin's, but the node is a Bitcoin Core 0.10 peer:
				// it implements none of the P2P features Bitcoin introduced after it.
				var capabilities = base.GetProtocolCapabilities(protocolVersion);
				capabilities.SupportSendHeaders = false;
				capabilities.SupportWitness = false;
				capabilities.SupportCompactBlocks = false;
				capabilities.SupportAddrv2 = false;
				return capabilities;
			}
		}

#pragma warning disable CS0618 // Type or member is obsolete
		public class HaroldcoinBlockHeader : BlockHeader
		{
			// The header layout is Bitcoin's, only the hash differs: CBlockHeader::GetHash() is Phi1612 of the 80 bytes.
			protected override HashStreamBase CreateHashStream()
			{
				return BufferedHashStream.CreateFrom(Phi1612.ComputeHash, 80);
			}
		}

		public class HaroldcoinBlock : Block
		{
			byte[] _BlockSignature = Array.Empty<byte>();

			public HaroldcoinBlock(HaroldcoinBlockHeader header) : base(header)
			{
			}

			/// <summary>
			/// The staker's signature of a proof-of-stake block (<c>vchBlockSig</c>). Empty for proof-of-work blocks.
			/// </summary>
			public byte[] BlockSignature
			{
				get => _BlockSignature;
				set => _BlockSignature = value ?? Array.Empty<byte>();
			}

			public override ConsensusFactory GetConsensusFactory()
			{
				return HaroldcoinConsensusFactory.Instance;
			}

			public override void ReadWrite(BitcoinStream stream)
			{
				base.ReadWrite(stream);
				// CBlock::SerializationOp: the signature follows the transactions of proof-of-stake blocks only.
				if (Transactions.Count > 1 && IsCoinStake(Transactions[1]))
					stream.ReadWriteAsVarString(ref _BlockSignature);
			}
		}
#pragma warning restore CS0618 // Type or member is obsolete

		/// <summary>
		/// CTransaction::IsCoinStake: the coinstake spends a real output and marks itself with an empty first output.
		/// </summary>
		public static bool IsCoinStake(Transaction transaction)
		{
			if (transaction is null)
				throw new ArgumentNullException(nameof(transaction));
			return transaction.Inputs.Count > 0 &&
				   !transaction.Inputs[0].PrevOut.IsNull &&
				   transaction.Outputs.Count >= 2 &&
				   transaction.Outputs[0].Value == Money.Zero &&
				   transaction.Outputs[0].ScriptPubKey.Length == 0;
		}

		// Testnet and regtest reuse the mainnet genesis block with another nTime, nBits and nNonce, as CChainParams does.
		const string GenesisHeaderPrefixHex =
			"01000000" + // nVersion
			"0000000000000000000000000000000000000000000000000000000000000000" + // hashPrevBlock
			"4905d5b7fde551d0abdce080da605134e2999d3861d3992158dd77c879037232"; // hashMerkleRoot
		const string GenesisTransactionsHex =
			"01" +
			"01000000010000000000000000000000000000000000000000000000000000000000000000ffffffff2d04ffff001d0104" +
			"254861726f6c6420636f696e207761732063726561746564206f6e20617072696c2032303231ffffffff0100000000000000" +
			"00434104dceb694838cc44a752a15056ace368cb15e49a2e9e808b8b387c657277ebfa2c6dadc9cb934200dd8ea4c0494692" +
			"8b1e705710b259ff3ac6b3cc26b741bbbdd7ac00000000";

		static string GenesisHex(uint time, uint bits, uint nonce)
		{
			return GenesisHeaderPrefixHex +
				   NBitcoin.DataEncoders.Encoders.Hex.EncodeData(NBitcoin.Utils.ToBytes(time, true)) +
				   NBitcoin.DataEncoders.Encoders.Hex.EncodeData(NBitcoin.Utils.ToBytes(bits, true)) +
				   NBitcoin.DataEncoders.Encoders.Hex.EncodeData(NBitcoin.Utils.ToBytes(nonce, true)) +
				   GenesisTransactionsHex;
		}

		protected override NetworkBuilder CreateMainnet()
		{
			return new NetworkBuilder()
				.SetConsensus(new Consensus()
				{
					PowLimit = new Target(uint256.Parse("00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff")),
					PowTargetTimespan = TimeSpan.FromMinutes(2),
					PowTargetSpacing = TimeSpan.FromMinutes(10),
					PowAllowMinDifficultyBlocks = false,
					PowNoRetargeting = false,
					CoinbaseMaturity = 10,
					SupportSegwit = false,
					SupportTaproot = false,
					ConsensusFactory = HaroldcoinConsensusFactory.Instance
				})
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 40 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 41 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 126 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x02, 0x02, 0x21, 0x33 })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x2D, 0x21, 0x4C, 0x2B })
				.SetMagic(0xAD652BE8) // pchMessageStart e8 2b 65 ad
				.SetPort(25676)
				.SetRPCPort(25674)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("haroldcoin-main")
				.AddAlias("haroldcoin-mainnet")
				.SetUriScheme("haroldcoin")
				.AddDNSSeeds(new[] { new DNSSeedData("64.227.126.212", "64.227.126.212") })
				.AddSeeds(ToSeed(new[]
				{
					Tuple.Create(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff, 0xff, 0xcf, 0x94, 0x17, 0xb7 }, 25676)
				}))
				.SetGenesis(GenesisHex(1615682454, 0x1e0fffff, 2454091));
		}

		// Testnet is not functional in haroldcoin-main (its genesis hash is never assigned nor asserted, there are no seeds).
		// Values from the source are kept, the rest is placeholder.
		protected override NetworkBuilder CreateTestnet()
		{
			return new NetworkBuilder()
				.SetConsensus(new Consensus()
				{
					PowLimit = new Target(uint256.Parse("00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff")),
					PowTargetTimespan = TimeSpan.FromSeconds(30),
					PowTargetSpacing = TimeSpan.FromMinutes(5),
					PowAllowMinDifficultyBlocks = true,
					PowNoRetargeting = false,
					CoinbaseMaturity = 15,
					SupportSegwit = false,
					SupportTaproot = false,
					ConsensusFactory = HaroldcoinConsensusFactory.Instance
				})
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 65 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 12 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 239 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x3a, 0x80, 0x61, 0xa0 })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x3a, 0x80, 0x58, 0x37 })
				.SetMagic(0xA0ABB351) // pchMessageStart 51 b3 ab a0
				.SetPort(43246)
				.SetRPCPort(42132)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("haroldcoin-test")
				.AddAlias("haroldcoin-testnet")
				.SetUriScheme("haroldcoin")
				.AddDNSSeeds(Array.Empty<DNSSeedData>())
				.AddSeeds(Array.Empty<NetworkAddress>())
				.SetGenesis(GenesisHex(1518900000, 0x1e0fffff, 746269));
		}

		protected override NetworkBuilder CreateRegtest()
		{
			return new NetworkBuilder()
				.SetConsensus(new Consensus()
				{
					PowLimit = new Target(uint256.Parse("7fffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff")),
					PowTargetTimespan = TimeSpan.FromDays(1),
					PowTargetSpacing = TimeSpan.FromMinutes(1),
					PowAllowMinDifficultyBlocks = true,
					PowNoRetargeting = true,
					CoinbaseMaturity = 15,
					SupportSegwit = false,
					SupportTaproot = false,
					ConsensusFactory = HaroldcoinConsensusFactory.Instance
				})
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 65 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 12 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 239 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x3a, 0x80, 0x61, 0xa0 })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x3a, 0x80, 0x58, 0x37 })
				.SetMagic(0xAC7ECFA1) // pchMessageStart a1 cf 7e ac
				.SetPort(52589)
				.SetRPCPort(42132) // CBaseRegTestParams inherits the testnet RPC port
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("haroldcoin-reg")
				.AddAlias("haroldcoin-regtest")
				.SetUriScheme("haroldcoin")
				.AddDNSSeeds(Array.Empty<DNSSeedData>())
				.AddSeeds(Array.Empty<NetworkAddress>())
				.SetGenesis(GenesisHex(1454124731, 0x207fffff, 12345));
		}
	}
}
