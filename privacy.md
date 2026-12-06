# Privacy Policy for Damage Style

**Effective date: December 6, 2026**

Damage Style is a Dalamud plugin for FINAL FANTASY XIV made by aRZi. This policy explains what it does with data.

## 1. Short version
Damage Style **sends nothing about you anywhere**. No telemetry, no analytics, no accounts, no logins, no cookies, no update checks of its own. Its only network request: each time it loads, it **downloads DamageInfo's public positional table** (a Google Sheet, the same one the DamageInfo plugin uses) to tell positional hits from misses. That request asks for the table and nothing else; like any web request, Google sees your IP address. (Dalamud itself downloads and updates plugins from the address you add in its settings; that is Dalamud, not this plugin.)

## 2. What stays on your computer
| What | Where | Why |
|---|---|---|
| Your settings (label texts and colors, damage colors, which options are on) | Dalamud's plugin config file for Damage Style | So your settings are kept between game sessions |
| A copy of DamageInfo's downloaded positional table (`positionals.csv`) | The plugin's config folder | Used when the download fails |

You can delete both at any time: remove the plugin in `/xlplugins`, or delete the Damage Style config file and folder.

## 3. What it reads while the game runs
- **Fly text** (the flying damage and healing numbers) as the game creates it, to add labels and colors.
- **Who hit whom** for each number (from the game's own screen log), to tell your damage, damage you take and your pet's damage apart, and to show "from <name>".
- **The results of your own actions** (the damage bonus the game sends with each hit), to tell whether a positional hit, and **whether you are in combat**, to show the positional summary after a fight. The summary is printed only in your own chat window.
- **The action your target or focus target is casting**, to color the cast bar.
- **The game's own data sheets** (action attack types, text colors).

All of this is read in your own game client, used for that one number or cast bar, and kept only for a few seconds in memory. It is never saved and never sent anywhere. Damage Style does not read chat, inventories, other players' profiles or anything else.

## 4. Children
Damage Style collects no personal data from anyone, including children.

## 5. Changes
If this policy changes, the new version is published in this repository with a new effective date.

## 6. Contact
aRZi, through this repository on GitHub: https://github.com/rkyle27/damage-style-plugin
