using NBitcoin;
using NBitcoin.Altcoins.ArgoneumInternals;
using NBitcoin.DataEncoders;
using System;
using System.Linq.Expressions;
using System.Reflection;

namespace NBXplorer.Altcoins
{
	/// <summary>
	/// Phi1612, the Haroldcoin block hash (LUX lineage): skein512 → jh512 → cubehash512 → fugue512 → gost512 → echo512,
	/// with the result truncated to 256 bits. See <c>Phi1612</c> in haroldcoin-main <c>src/hash.h</c>.
	/// </summary>
	/// <remarks>
	/// The six primitives already ship in NBitcoin.Altcoins (they back Argoneum's Phi2), but all of them except
	/// <see cref="Gost"/> are internal. They are bound once, by name, into compiled delegates. If an NBitcoin.Altcoins
	/// upgrade renames or changes them, the type initializer fails loudly (missing type, or the genesis self-check below)
	/// instead of silently producing wrong block hashes.
	/// </remarks>
	public static class Phi1612
	{
		const string HashLibNamespace = "NBitcoin.Altcoins.HashX11.Crypto.SHA3.";

		// Mainnet genesis header and its hash, as asserted in haroldcoin-main src/chainparams.cpp.
		const string GenesisHeaderHex = "01000000000000000000000000000000000000000000000000000000000000000000000049" +
										"05d5b7fde551d0abdce080da605134e2999d3861d3992158dd77c879037232965b4d60ffff0f1e4b722500";
		static readonly uint256 GenesisHash = uint256.Parse("00000f2fddbb7212e6f36f398461e8ad49dba752608c9c7322cb97e9a893b485");

		static readonly Func<byte[], byte[]>[] Rounds;

		static Phi1612()
		{
			Rounds = new[]
			{
				// Two Skein512 implementations ship in NBitcoin.Altcoins: the "Custom" one is the sphlib one used by the node.
				HashLibRound("Custom.Skein512"),
				HashLibRound("JH512"),
				HashLibRound("CubeHash512"),
				HashLibRound("Fugue512"),
				data => new Gost().ComputeHash512(data),
				HashLibRound("Echo512"),
			};

			var genesisHeader = Encoders.Hex.DecodeData(GenesisHeaderHex);
			var genesisHash = new uint256(ComputeHash(genesisHeader, 0, genesisHeader.Length));
			if (genesisHash != GenesisHash)
				throw new NotSupportedException(
					$"Phi1612 self-check failed: the Haroldcoin genesis header hashes to {genesisHash} instead of {GenesisHash}. " +
					"The hash primitives of the referenced NBitcoin.Altcoins version are not compatible.");
		}

		/// <summary>
		/// Computes the 32-byte Phi1612 hash of <paramref name="count"/> bytes of <paramref name="data"/> starting at <paramref name="offset"/>.
		/// </summary>
		public static byte[] ComputeHash(byte[] data, int offset, int count)
		{
			if (data is null)
				throw new ArgumentNullException(nameof(data));
			var hash = new byte[count];
			Buffer.BlockCopy(data, offset, hash, 0, count);
			foreach (var round in Rounds)
				hash = round(hash);
			var result = new byte[32];
			Buffer.BlockCopy(hash, 0, result, 0, result.Length);
			return result;
		}

		// Compiles `data => new T().ComputeBytes(data).GetBytes()` for an internal HashLib hash type of NBitcoin.Altcoins.
		// A new instance per call: the HashLib hashes keep state and are not thread safe.
		static Func<byte[], byte[]> HashLibRound(string typeName)
		{
			const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			var type = typeof(Gost).Assembly.GetType(HashLibNamespace + typeName, throwOnError: true);
			var constructor = type.GetConstructor(Instance, null, Type.EmptyTypes, null)
							  ?? throw new MissingMethodException(type.FullName, ".ctor");
			var computeBytes = type.GetMethod("ComputeBytes", Instance, null, new[] { typeof(byte[]) }, null)
							   ?? throw new MissingMethodException(type.FullName, "ComputeBytes");
			var getBytes = computeBytes.ReturnType.GetMethod("GetBytes", Instance, null, Type.EmptyTypes, null)
						   ?? throw new MissingMethodException(computeBytes.ReturnType.FullName, "GetBytes");
			if (getBytes.ReturnType != typeof(byte[]))
				throw new MissingMethodException(computeBytes.ReturnType.FullName, "GetBytes");

			var data = Expression.Parameter(typeof(byte[]), "data");
			var body = Expression.Call(Expression.Call(Expression.New(constructor), computeBytes, data), getBytes);
			return Expression.Lambda<Func<byte[], byte[]>>(body, data).Compile();
		}
	}
}
