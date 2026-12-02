New: Sillet browser extension for Chrome, Edge, Brave and Firefox (connect to websites, sign and send like MetaMask)
New: the extension warns about unlimited token approvals and risky signatures before you confirm
New: in the extension, see, send and receive Bitcoin, Litecoin, Dogecoin and Bitcoin Cash from the Sillet window
New: in the extension, right click a QR code or address to pay with Sillet, press Alt+Shift+Q to scan the QR on a page, and Pay with Sillet appears on crypto payment pages
New: WalletConnect in the extension: connect apps by pasting a wc: link, then sign and send with the same approval windows
New: WalletConnect in the Windows and Android apps: Connect to apps, paste a wc: link or open it with sillet://, then sign and send with the same confirmation windows
New: WalletConnect also works with Solana (messages and transactions) and with Bitcoin, Litecoin and Dogecoin (addresses, payments and messages) in the Windows and Android apps
Security: apps cannot get Sillet to sign a Solana transaction by calling it a message, and unknown Solana programs, token approvals and hand-overs of accounts show a warning
New: Market tab in the extension with prices, charts, search and favorites
New: the Android APK is now built and signed by GitHub Actions with a stable key
Security: the APK certificate fingerprint is published with every release
Security: every release file has a build attestation you can verify
Security: updates and downloads now come from GitHub only
New: sillet://send links open the Send screen already filled in (you always confirm)
New: Connect to apps shows supported networks, session details, Disconnect all and help if a link does not work
New: Support has Copy details and Report a problem buttons
Improved: donations are always in US dollars, with small suggested amounts or your own amount, and a cleaner layout
Improved: Android runs smoother (full AOT, bigger GC nursery, high refresh rate, larger GPU cache, faster page changes, no scroll bars)
Improved: extension shows real coin and network pictures for many more coins, and the fallback picture matches the dark theme
New: sillet://send and https://raton.fun/wallet/send open the Send screen on Android and Windows
Fixed: Android now really uses the highest screen refresh rate (Lite mode keeps it at 60 Hz to save battery)
Fixed: turning Lite mode on or off on Android reopens Sillet instead of just closing it
Fixed: Ledger over Bluetooth on Android 7 to 11 asks for the location permission those versions need to find it
Fixed: the back button goes back a page in the built-in browser on Android 16
Fixed: the update check finds new versions again on Android, Windows and Linux
Improved: the Android app is built with .NET 10 and targets Android 16
