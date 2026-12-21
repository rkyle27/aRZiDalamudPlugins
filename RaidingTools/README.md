# Raiding Tools

A Dalamud plugin for FINAL FANTASY XIV with three tools, each on its own page of the settings window:

- **Party Cooldowns:** an overlay with your party's job icons and their important cooldowns.
- **Hit Labels:** a label under critical hits, direct hits and critical direct hits on the game's flying damage numbers.
- **Ready:** checks your party for tank stance, Kardia, Dance Partner and food, and tells you in chat (`/echo`) who is missing something.

Raiding Tools replaces the earlier **Party Cooldowns** and **Damage Style** plugins. The first time it starts, it copies your Party Cooldowns settings and your Damage Style hit label settings, so you can remove the two old plugins.

Raiding Tools uses no internet at all.

## Party Cooldowns

An overlay with one row per party member, showing the job icon and then that member's important cooldowns. These are the skills a party leader calls:

- **Tank mitigation:** Rampart, Sentinel / Guardian, Holmgang, Living Dead, Superbolide and more.
- **Party mitigation:** Reprisal, Feint, Addle, Mantra, Divine Veil, Shake It Off, Troubadour, Tactician, Shield Samba, Magick Barrier and more.
- **Healer cooldowns:** Temperance, Expedient, Neutral Sect, Kerachole, Pneuma and more.
- **Party buffs:** Brotherhood, Battle Litany, Divination, Searing Light, Technical Step, Starry Muse and more.
- **Personal shields / mits:** Riddle of Earth, Shade Shift, Arcane Crest, Manaward, Radiant Aegis, Tempera Coat.
- **Utility:** Arm's Length, Surecast, Swiftcast, Second Wind, Bloodbath, True North and more.

A used skill turns grey, with a clockwise sweep and the seconds left, like in game. Skills with charges show how many charges are ready in the corner.

Some icons change for a short time after they are used, like the game's own buttons. The first skill's cooldown keeps running in the background and shows again afterwards:

- **Summon Seraph** shows **Consolation** for 22 seconds (while Seraph is out), with its charges counting down 2, 1, 0 as Consolation is used. At 0 the icon is grey.
- **Temperance** shows **Divine Caress** for 30 seconds, or until Divine Caress is used (level 100).
- **Neutral Sect** shows **Sun Sign** for 30 seconds, or until Sun Sign is used (level 100).

Party Cooldowns works in every duty. It reads the party, the party list order, jobs and levels from the game. Icons come from the game's own files.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this address, tick the box next to it and press **Save**:

   ```
   https://raw.githubusercontent.com/rkyle27/aRZiDalamudPlugins/main/repo.json
   ```

3. Open `/xlplugins`, search for **Raiding Tools** and install it.

## How to use in game

Open the settings with **`/raidingtools`** (or the cog next to Raiding Tools in `/xlplugins`). The window has three pages: **Party Cooldowns**, **Hit Labels** and **Ready**. Every change is saved and used right away.

### Party Cooldowns page

The overlay appears on screen. While it is unlocked it has a yellow border. If you are not in a party, it shows "Party Cooldowns (drag me)" so you can move it.

- **Hover a cooldown icon** to see the skill name, who has it and the time left (for example `Reprisal - Tank` / `Ready in 42 s`).
- **Hover a job icon** to see the member's name, job and level.
- **Unlocked:** drag the overlay with the left mouse button.

Settings on this page:

- **Show overlay** turns the overlay on or off.
- **Lock overlay:** the overlay can't be moved and its border is hidden, but hovering still shows the tooltips. Locked with no party, nothing is shown.
- **Show a test party** shows 8 fake members with cooldowns running, so you can set up the look. Untick it when done.
  - **Preview level** (50, 60, 70, 80, 90, 100, 110) and **Preview jobs** (one per member) choose what the test party shows, so you can check each job's skills at that level. The test party uses (and is dragged into) that level's window position.
- **Only show inside duties** / **Only show during combat:** hide the overlay outside duties, or out of combat. Both ticked = only in combat inside a duty. Cooldowns keep counting while it is hidden; the test party always shows.
- **Reset overlay position** moves the overlay to the top-left of the screen (only the window position of the level in use).
- **Open skill list** opens `RaidingTools_Skills.txt` in Notepad (see below).
- **Window position per level:** a saved overlay position (X and Y) for each level 50, 60, 70, 80, 90, 100 and 110. The level in use is your own (synced) level rounded up to the next 10: level 71-80 uses 80, 51-60 uses 60, 50 and below uses 50. The overlay moves there when your level changes (for example in a level 70 duty). Dragging the overlay saves to the level in use, marked **(in use)**. You can also type X and Y.
- **Background transparency** and **Icon transparency:** left = see-through, right = solid.
- **Icon size**, **Icon spacing** and **Row spacing** in pixels.
- **Show these:** turn each group on or off: tank mitigation, party mitigation, healer cooldowns, party buffs, personal shields / mits, utility.
- **Order of party members:**
  - **Same as the party list:** the same order as your in-game party list.
  - **By role, then job:** pick a role in **Role order** and move it with **Up / Down**. Pick a job in **Job order inside the selected role** and move it the same way.
  - **Always put me at the top** keeps you on the first row, with either order.
- **Keyboard shortcuts** for show / hide and lock / unlock: click the box, then press the keys (for example `Ctrl + Shift + F9`). **Delete** clears a shortcut. Shortcuts work while the game window is the active window.

### Hit Labels page

![Labels under the numbers (illustration)](docs/labels-example.png)

- **Show a label under critical and direct hits** turns the labels on or off.
- Type your own text for **Critical hit**, **Direct hit** and **Critical direct hit** (any language). An empty text means no label for that kind.
- **Own color** gives the label its own color. Without it, the label has the same color as its number. Click the color square to pick one of the game's own text colors.
- The label line is pushed right so it ends near the end of the number (spaces in front of it; can be a few pixels off).
- **Show labels on** chooses which numbers get labels: action damage, DoTs and auto-attacks, healing, crafting and gathering.
- **For numbers from** chooses whose numbers get labels: yours, others hitting you, your pet / summon.
- The **Preview** buttons show a sample number with its label on your own character, so you can check your texts and colors without fighting.

### Ready page

- **When to check:** when a ready check starts, when a countdown starts, and / or when you are loaded into an instance (duty). For a duty, the check runs once every party member who is in the same zone is loaded near you.
- **What to check:**
  - **Tank stance:** tanks without Iron Will, Defiance, Grit or Royal Guard.
  - **Kardia:** Sages without Kardia.
  - **Dance Partner:** Dancers without Closed Position.
  - **Food:** anyone without Well Fed.
- Only party members loaded near you are checked. A check is skipped for a member below the level it is learned (synced level).
- **Header message** and **Sound** (`<se.1>` to `<se.16>`, or none): the first line. It is sent only if the text or the sound is set.
- Then one line per member who is missing something, with everything they are missing, for example `Name: no Dance Partner, no food`. Nothing at all is sent when everyone passes.
- Every line is a real `/echo` command run through the game's chat box, so the sound plays. Echo lines are only shown in your own chat.

## Level sync

Each member's level comes from the game. In duties this is the synced level, so a level 70 duty only shows skills learned by level 70, with the right charges and recast times (for example Sentinel instead of Guardian).

## Skill list

The skills are in `RaidingTools_Skills.txt`, one skill per line. The top of the file explains every column. Put `#` at the start of a line to hide that skill.

- The file is in the plugin's config folder (the settings window shows the full path). The plugin puts its built-in list there the first time it starts, and **every plugin update replaces it with the new list**, so new skills arrive by themselves. Your own edits last until the next update.
- Saving the file reloads it by itself. The settings window shows how many skills were loaded, and any line it could not read.

## Cooldown resets

Cooldowns (and the changed icons above) start fresh on a zone change and on a wipe or duty restart, like in game.

## Good to know

- Cooldowns start when the game reports that a party member used the skill. If a member used a skill before you entered the zone (or before the plugin loaded), the plugin can't know about it.
- After a game patch, the hit labels keep working. If the game changed a lot, the "For numbers from" boxes may not be able to tell who hit whom until the plugin is updated; labels then only show when all three boxes are ticked. The Hit Labels page shows a note when this happens.
- Raiding Tools only changes what **you** see on your own screen. It does not automate anything. The Ready page's `/echo` lines are only shown in your own chat.

## Legal

- [Terms of Use](terms.md)
- [Privacy Policy](privacy.md)

Raiding Tools is not affiliated with or endorsed by Square Enix. FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. FINAL FANTASY XIV © SQUARE ENIX.

## Building

The plugin is built by GitHub Actions ([build](../.github/workflows/build.yml)): .NET 10, the Dalamud dev files from goatcorp's official distribution, and `Dalamud.NET.Sdk` 15.0.0 (the only package). Releases are made by the [release](../.github/workflows/release.yml) workflow (tag `RaidingTools-v*`, file `RaidingTools.zip`).

## License

[AGPL-3.0](../LICENSE)
