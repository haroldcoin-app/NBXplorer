# HRLD-025 - Built-in Haroldcoin support

Haroldcoin (HRLD) is a PIVX 3.2 fork on the Bitcoin Core 0.10 code base (node `haroldcoin Core 3.2.3`, protocol `70910`).
It is not part of NBitcoin.Altcoins, so this fork defines it and adapts NBXplorer to the legacy node.

## Branching

`master` mirrors upstream (btcpayserver/NBXplorer). Haroldcoin support lives on the long-lived `release/haroldcoin`
branch: feature branches are cut from it and merged back into it, upstream updates are merged from `master`.

## Network definition

`NBXplorer.Client/Altcoins/Haroldcoin.cs` takes every value from haroldcoin-main (`chainparams.cpp`, `chainparamsbase.cpp`, `version.h`).

- No segwit, no bech32: derivation schemes must use `-[legacy]` (P2PKH), which NBXplorer already enforces.
- Coin type `35072'` comes from `EXT_COIN_TYPE` (`0x80008900`). The node never uses it (non-HD wallet) and the source marks it
  "TBD": confirm it with the mobile wallet before NBXplorer generates real wallets.
- Testnet is not functional in haroldcoin-main (its genesis hash is compared with `==` instead of assigned, there are no seeds).
  The values present in the source are kept; the genesis blocks of testnet and regtest are derived like `CChainParams` does
  (mainnet genesis with another `nTime` / `nBits` / `nNonce`). Regtest inherits the testnet RPC port (`42132`).

## Block hash: Phi1612

The block hash is Phi1612 (skein512 → jh512 → cubehash512 → fugue512 → gost512 → echo512, truncated to 256 bits), not SHA256d.

- The six primitives already ship in NBitcoin.Altcoins (they back Argoneum's Phi2), so no crypto is ported. All of them but
  `Gost` are internal: `Phi1612` binds them by type name into compiled delegates, a fresh hasher per call (they are stateful).
- NBitcoin.Altcoins has two Skein512 implementations; `Custom.Skein512` is the sphlib one the node uses.
- The type initializer hashes the mainnet genesis header and throws if it does not give the known hash. An NBitcoin.Altcoins
  upgrade that renames or changes the primitives makes NBXplorer fail at startup instead of computing wrong block hashes.
- About 39k hashes/s on one core (25 µs per header).

Proof-of-stake blocks carry `vchBlockSig` after the transactions when `vtx[1]` is a coinstake. Proof-of-stake is not active on
mainnet yet (`nLastPOWBlock` is 26,280,000), so it is covered by a synthetic round-trip test only.

## Legacy node compatibility

| Node behaviour | Effect on upstream NBXplorer | Change |
|---|---|---|
| `getheaders` is handled like `getblocks`: the node answers with `inv` (500 at most), never with `headers`. | The indexer waits for `headers` forever. | `NBXplorerNetwork.SupportGetHeaders = false`: the next blocks of the main chain are listed through RPC (fork point of the locator, then batched `getblockhash`, 2000 at most). Blocks are still downloaded with P2P `getdata`. |
| New blocks are announced with `inv` only (no `sendheaders`). | New blocks are only picked up by the watchdog reconnection (about 7 minutes). | With `SupportGetHeaders = false`, a block `inv` triggers the next RPC pull. |
| `getblockheader` (verbose) only returns the raw header fields: no `height`, no `confirmations`. | Header info (heights, orphan detection) cannot be read. | `getblock` is used for Haroldcoin: same field names and semantics (`confirmations` is `-1` off the main chain). |
| `getpeerinfo` lacks fields that NBitcoin's parser requires. | The indexer crashes on connection. | Lenient lookup of the four fields the whitelist check needs. |
| `createwallet` with named parameters is rejected (`-32600`). | Warning with a stack trace on every connection. | Treated as "not supported", like a missing method. |
| No `sendheaders`, witness, compact blocks or `addrv2`, despite protocol `70910` being above Bitcoin's. | NBitcoin would assume these features from the version number. | The consensus factory reports Core 0.10 era capabilities. |

Block `inv` messages can't be used as the list of blocks to download: when the node hits its 500 limit it later pushes a
single `inv` of its tip (`hashContinue`), and tip announcements look the same. NBXplorer's handling of unordered blocks would
index such a tip and skip every block in between, so `inv` is only a signal, and the list always comes from RPC.

## Known limitations (follow-ups)

- No `scantxoutset`: NBXplorer cannot scan the UTXO set for a newly tracked wallet that already has history. A wallet must be
  tracked before it receives funds, or its history needs a rescan from a start height (`--hrldstartheight` with
  `--hrldrescan`). This matters for seed restore in the mobile wallet.
- No `testmempoolaccept`: broadcasts skip the pre-check (NBXplorer handles the missing capability).
- No `estimatesmartfee`: NBitcoin falls back to `estimatefee`, which works (about 10 sat/B at the time of writing).
- SwiftX transactions (`ix`, inventory type 4) are not fetched from the mempool; they are seen once mined.
- NBXplorer fetches mempool inventory with `HasFlag(MSG_TX)`, which also matches some odd-numbered masternode, budget and
  spork inventory types. The node answers with messages NBitcoin ignores: harmless, extra traffic only.

## Local development

1. Start PostgreSQL: `docker compose -f docker-compose.haroldcoin.yml up -d --wait` (PostgreSQL 18.1 on `127.0.0.1:39384`,
   trust authentication, data in the `postgres_datadir` volume).
2. Run a Haroldcoin node with `server=1`, `rpcuser` and `rpcpassword` (RPC `25674`, P2P `25676`). Optionally add
   `whitelist=127.0.0.1` to its configuration, as NBXplorer recommends at startup.
3. Give NBXplorer the RPC credentials outside the repository: in `~/.nbxplorer/Main/settings.config`

   ```
   hrld.rpc.user=<rpcuser>
   hrld.rpc.password=<rpcpassword>
   ```

   or with the `NBXPLORER_HRLDRPCUSER` / `NBXPLORER_HRLDRPCPASSWORD` environment variables.
4. Start the `NBXplorer - Haroldcoin` launch profile (`dotnet run --project NBXplorer --launch-profile "NBXplorer - Haroldcoin"`).
   Indexing starts at the node's tip; set `NBXPLORER_HRLDSTARTHEIGHT` to start lower.

## Verification

- `HaroldcoinTests`: genesis and real mainnet blocks (254412, 254425) hash and round-trip, proof-of-stake signature,
  address / extended key prefixes, legacy-only derivation schemes, network registration, P2P capabilities, thread safety.
- Against the local node: blocks 254000 to the tip were indexed; every `blks` row matched the node's `getblockhash`, with
  contiguous `prev_id` links. A new block was indexed in the same second the node received it.
- Full history: a separate instance indexed the whole chain from genesis (254,430 blocks, about 300 blocks/s, 15 minutes):
  no hash mismatch with the node, no broken `prev_id` link, no gap.
