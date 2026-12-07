# Party Cooldowns

A Dalamud plugin for FINAL FANTASY XIV: an overlay with one row per party member, showing the job icon and then that member's important cooldowns. These are the skills a party leader calls:

- **Tank mitigation:** Rampart, Sentinel / Guardian, Holmgang, Living Dead, Superbolide and more.
- **Party mitigation:** Reprisal, Feint, Addle, Mantra, Divine Veil, Shake It Off, Troubadour, Tactician, Shield Samba, Magick Barrier and more.
- **Healer cooldowns:** Temperance, Expedient, Neutral Sect, Kerachole, Pneuma and more.
- **Party buffs:** Brotherhood, Battle Litany, Divination, Searing Light, Technical Step, Starry Muse and more.
- **Personal shields / mits:** Riddle of Earth, Shade Shift, Arcane Crest, Manaward, Radiant Aegis, Tempera Coat.
- **Utility:** Arm's Length, Surecast, Swiftcast.

A used skill turns grey, with a clockwise sweep and the seconds left, like in game. Skills with charges show how many charges are ready in the corner.

Party Cooldowns works in every duty. It reads the party, the party list order, jobs and levels from the game. Icons come from the game's own files. It uses no internet at all.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this address, tick the box next to it and press **Save**:

   ```
   https://raw.githubusercontent.com/rkyle27/aRZiDalamudPlugins/main/repo.json
   ```

3. Open `/xlplugins`, search for **Party Cooldowns** and install it.

## How to use in game

Open the settings with **`/partycd`** (or the cog next to Party Cooldowns in `/xlplugins`). Every change is saved and used right away.

The overlay appears on screen. While it is unlocked it has a yellow border. If you are not in a party, it shows "Party Cooldowns (drag me)" so you can move it.

- **Hover a cooldown icon** to see the skill name, who has it and the time left (for example `Reprisal - Tank` / `Ready in 42 s`).
- **Hover a job icon** to see the member's name, job and level.
- **Unlocked:** drag the overlay with the left mouse button.

### Settings

- **Show overlay** turns the overlay on or off.
- **Lock overlay:** the overlay can't be moved and its border is hidden, but hovering still shows the tooltips. Locked with no party, nothing is shown.
- **Show a test party** shows 8 fake members with cooldowns running, so you can set up the look. Untick it when done.
- **Only show inside duties** / **Only show during combat:** hide the overlay outside duties, or out of combat. Both ticked = only in combat inside a duty. Cooldowns keep counting while it is hidden; the test party always shows.
- **Reset overlay position** moves the overlay to the top-left of the screen.
- **Open skill list** opens `PartyCooldowns_Skills.txt` in Notepad (see below).
- **Background transparency** and **Icon transparency:** left = see-through, right = solid.
- **Icon size**, **Icon spacing** and **Row spacing** in pixels.
- **Show these:** turn each group on or off: tank mitigation, party mitigation, healer cooldowns, party buffs, personal shields / mits, utility.
- **Order of party members:**
  - **Same as the party list:** the same order as your in-game party list.
  - **By role, then job:** pick a role in **Role order** and move it with **Up / Down**. Pick a job in **Job order inside the selected role** and move it the same way.
  - **Always put me at the top** keeps you on the first row, with either order.
- **Keyboard shortcuts** for show / hide and lock / unlock: click the box, then press the keys (for example `Ctrl + Shift + F9`). **Delete** clears a shortcut. Shortcuts work while the game window is the active window.

## Level sync

Each member's level comes from the game. In duties this is the synced level, so a level 70 duty only shows skills learned by level 70, with the right charges and recast times (for example Sentinel instead of Guardian).

## Skill list

The skills are in `PartyCooldowns_Skills.txt`, one skill per line. The top of the file explains every column. Put `#` at the start of a line to hide that skill.

- The file is in the plugin's config folder (the settings window shows the full path). The plugin puts its built-in list there the first time it starts, and **every plugin update replaces it with the new list**, so new skills arrive by themselves. Your own edits last until the next update.
- Saving the file reloads it by itself. The settings window shows how many skills were loaded, and any line it could not read.

## Cooldown resets

Cooldowns start fresh on a zone change and on a wipe or duty restart, like in game.

## Good to know

- Cooldowns start when the game reports that a party member used the skill. If a member used a skill before you entered the zone (or before the plugin loaded), the plugin can't know about it.
- Party Cooldowns only shows things on **your** screen. It does not automate anything.

## Legal

- [Terms of Use](terms.md)
- [Privacy Policy](privacy.md)

Party Cooldowns is not affiliated with or endorsed by Square Enix. FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. FINAL FANTASY XIV © SQUARE ENIX.
