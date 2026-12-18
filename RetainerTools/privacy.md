# Privacy Policy for Retainer Tools

**Effective date: December 19, 2026**

Retainer Tools is a Dalamud plugin for FINAL FANTASY XIV made by aRZi (Undercut Price and Retainer History in one plugin). This policy explains what it does with data.

## 1. Short version
Retainer Tools **uses no network at all**. It sends nothing anywhere and downloads nothing. No telemetry, no analytics, no accounts, no logins, no cookies, no update checks of its own. (Dalamud itself downloads and updates plugins from the address you add in its settings. That is Dalamud, not this plugin.)

## 2. What stays on your computer
| What | Where | Why |
|---|---|---|
| Your settings (on/off choices, undercut amounts) | Dalamud's plugin config file for Retainer Tools | So your settings are kept between game sessions |
| Your retainers' saved sale history (retainer name, item, price, buyer name, date and time, and when it was saved), per character | The same plugin config file | So the Retainer History window can show it later |

You can delete it at any time: remove the plugin in `/xlplugins`, or delete the Retainer Tools config file.

## 3. What it reads while the game runs
- **The market board listings** the game shows you while you sell with a retainer (prices, HQ or not, which retainer listed them), to work out the undercut price.
- **Your retainers' ids and names**, to skip your own listings and to know which retainer a sale history belongs to.
- **The game's sale history window** when you open "View sale history.", to save what it shows.
- **The position and size of the Markets window**, to place the Retainer History window next to it.
- **The game's own item data** (item names).

The undercut price is copied to your clipboard and, if you chose so, printed in your own chat log (an /echo line only you can see). Nothing is sent anywhere. Retainer Tools does not read chat, other players' profiles or anything else.

## 4. Children
Retainer Tools collects no personal data from anyone, including children.

## 5. Changes
If this policy changes, the new version is published in this repository with a new effective date.

## 6. Contact
aRZi, through this repository on GitHub: https://github.com/rkyle27/aRZiDalamudPlugins
