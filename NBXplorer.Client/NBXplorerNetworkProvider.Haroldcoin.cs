using NBitcoin;

namespace NBXplorer
{
	public partial class NBXplorerNetworkProvider
	{
		private void InitHaroldcoin(ChainName networkType)
		{
			Add(new NBXplorerNetwork(Altcoins.Haroldcoin.Instance, networkType)
			{
				// haroldcoin Core 3.2.3, the version this integration was verified against.
				MinRPCVersion = 3020300,
				// The node predates cookie authentication (Bitcoin Core 0.10 code base): rpcuser/rpcpassword are required.
				SupportCookieAuthentication = false,
				// The node handles `getheaders` like `getblocks` (PIVX 3.2 disabled headers-first sync): it never sends `headers`.
				SupportGetHeaders = false,
				// EXT_COIN_TYPE 0x80008900 in chainparams.cpp. Unused by the node itself (non-HD wallet) and marked "TBD" in the source.
				CoinType = networkType == ChainName.Mainnet ? new KeyPath("35072'") : new KeyPath("1'")
			});
		}

		public NBXplorerNetwork GetHRLD()
		{
			return GetFromCryptoCode(Altcoins.Haroldcoin.Instance.CryptoCode);
		}
	}
}
