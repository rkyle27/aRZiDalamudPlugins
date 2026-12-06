# Privacy Policy for Party Cooldowns

**Effective date: December 6, 2026**

Party Cooldowns is a Dalamud plugin for FINAL FANTASY XIV made by aRZi. This policy explains what it does with data.

## 1. Short version
Party Cooldowns **uses no network at all**. It sends nothing anywhere and downloads nothing. No telemetry, no analytics, no accounts, no logins, no cookies, no update checks of its own. Icons come from the game's own files on your computer. (Dalamud itself downloads and updates plugins from the address you add in its settings. That is Dalamud, not this plugin.)

## 2. What stays on your computer
| What | Where | Why |
|---|---|---|
| Your settings (overlay position, lock, transparency, sizes, groups, order, shortcuts) | Dalamud's plugin config file for Party Cooldowns | So your settings are kept between game sessions |
| The skill list (`PartyCooldowns_Skills.txt`) | The plugin's config folder | The list of skills to show, which you can edit |

You can delete both at any time: remove the plugin in `/xlplugins`, or delete the Party Cooldowns config file and folder.

## 3. What it reads while the game runs
- **Your party:** members' names, jobs and levels, and the order of the in-game party list, to draw one row per member.
- **The results of actions** used by your party members (which action was used, and by whom), to start that skill's cooldown.
- **Zone changes, wipes and duty restarts**, to start all cooldowns fresh.
- **The game's own data and icon files** (action icons, action names, job icons).
- **Keyboard keys** only to notice the shortcuts you set for show / hide and lock / unlock.

All of this is read in your own game client and kept only in memory while the game runs. Names are shown only in the overlay's tooltips on your own screen. Nothing is saved (other than your settings and the skill list above) and nothing is sent anywhere. Party Cooldowns does not read chat, inventories, other players' profiles or anything else.

## 4. Children
Party Cooldowns collects no personal data from anyone, including children.

## 5. Changes
If this policy changes, the new version is published in this repository with a new effective date.

## 6. Contact
aRZi, through this repository on GitHub: https://github.com/rkyle27/aRZiDalamudPlugins
