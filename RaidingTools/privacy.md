# Privacy Policy for Raiding Tools

**Effective date: December 22, 2026**

Raiding Tools is a Dalamud plugin for FINAL FANTASY XIV made by aRZi (Party Cooldowns, Hit Labels, Ready and Mudra Helper in one plugin). This policy explains what it does with data.

## 1. Short version
Raiding Tools **uses no network at all**. It sends nothing anywhere and downloads nothing. No telemetry, no analytics, no accounts, no logins, no cookies, no update checks of its own. Icons come from the game's own files on your computer. (Dalamud itself downloads and updates plugins from the address you add in its settings. That is Dalamud, not this plugin.)

## 2. What stays on your computer
| What | Where | Why |
|---|---|---|
| Your settings (overlay positions per level, lock, transparency, sizes, groups, order, shortcuts, preview level and jobs, the order and on / off of the "Show these" groups, your skill choices per job; hit label texts, colors and on/off choices; Ready page choices, header message and sound; Mudra Helper's look, position, test, mudra layout and the keybind texts you type) | Dalamud's plugin config file for Raiding Tools | So your settings are kept between game sessions |

You can delete it at any time: remove the plugin in `/xlplugins`, or delete the Raiding Tools config file and folder.

## 3. What it reads while the game runs
- **Your party:** members' names, jobs and levels, and the order of the in-game party list, to draw one row per member.
- **The results of actions** used by your party members (which action was used, and by whom), to start that skill's cooldown, and for Astrologians which cards they drew and played (AST Draw).
- **Your own character's job, level and statuses** (Mudra with the mudras you pressed, Kassatsu, Ten Chi Jin, and their time left), for the Mudra Helper. The keybinds shown there are only the texts you type; your real keybinds are not read.
- **Zone changes, wipes and duty restarts**, to start all cooldowns fresh.
- **The game's own data and icon files** (action icons, action names, job icons).
- **Keyboard keys** only to notice the shortcuts you set for show / hide and lock / unlock.
- **Fly text** (the flying damage and healing numbers) as the game creates it, to add the hit labels.
- **Who hit whom** for each number (from the game's own screen log), only to know whether a number is yours, hits you or comes from your pet, for the hit labels' "For numbers from" boxes.
- **Party members' statuses** (tank stance, Kardia, Closed Position, Well Fed) and whether a **ready check** or **countdown** has started, for the Ready page. Its results are shown with the game's own `/echo` command, only in your own chat.
- **Your old Party Cooldowns and Damage Style settings files** (in Dalamud's plugin config folder), once, the first time Raiding Tools starts, to copy your settings.

All of this is read in your own game client and kept only in memory while the game runs. Names are shown only in the overlay's tooltips and in the Ready page's /echo lines, on your own screen. Nothing is saved (other than your settings above) and nothing is sent anywhere. Raiding Tools does not read chat, inventories, other players' profiles or anything else.

## 4. Children
Raiding Tools collects no personal data from anyone, including children.

## 5. Changes
If this policy changes, the new version is published in this repository with a new effective date.

## 6. Contact
aRZi, through this repository on GitHub: https://github.com/rkyle27/aRZiDalamudPlugins
