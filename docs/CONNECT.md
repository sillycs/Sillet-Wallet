# Connecting to Sillet

Sillet never opens a local server. Apps reach it through links and standard protocols, and the user always confirms.

## WalletConnect
`sillet://wc?uri=<url-encoded wc: link>` pairs with a dapp. Networks: EVM (eip155), Solana, Bitcoin, Litecoin, Dogecoin.

## Send link (prefill only)
`sillet://send?chain=<id>&symbol=<SYM>&to=<address>&amount=<decimal>`
- chain: lowercase id, 2-30 chars (letters, digits, dash)
- amount: optional, up to 18 decimals
- Opens the Send screen filled in. The user reviews and signs. Nothing is sent automatically.

## Universal links
`https://raton.fun/wallet/wc` and `https://raton.fun/wallet/send` take the same parameters and open the app when installed.

## Browser extension
EIP-1193 provider announced via EIP-6963 with rdns `fun.raton.sillet`.
