# Security Policy

The code of every plugin here (Raiding Tools, Retainer Tools, Market Tools) is public so anyone can check that it is safe. Thank you for helping keep their users protected.

## Reporting a problem
**Please do not open a public GitHub issue for security problems.**

Report it privately with GitHub's **"Report a vulnerability"** button on the Security tab of this repository (if enabled). If that button is not there, open an issue that only says you have a security report, without the details, and you will be contacted.

Please include what you found, where (file / setting), and how to reproduce it.

## Rules
- Only test on your **own** game client and your own copy of the plugins.
- No spamming or social engineering.

## What this repository does not contain
No keys, tokens, passwords or user data. The plugins have no server.
- **Raiding Tools:** no network code at all. It makes no network requests.
- **Retainer Tools:** no network code at all. It makes no network requests.
- **Market Tools:** makes network requests to one address only, `https://universalis.app` (GET requests, no account, no key, no cookies). It sends item IDs, the name of a world, data center or region, and the plugin's name and version. It never sends your character name. The website sees your IP address, like every website you visit. All network code is in [UniversalisClient.cs](MarketTools/UniversalisClient.cs), and every request is built in [Requests.cs](MarketTools/Logic/Requests.cs).
