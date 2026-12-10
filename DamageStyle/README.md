# Damage Style

A Dalamud plugin for FINAL FANTASY XIV that changes the game's own flying damage and healing numbers (fly text):

- **Hit labels:** a label under every **critical hit**, **direct hit** and **critical direct hit**: on your damage, damage you take, your pet's damage, DoTs and auto-attacks, critical heals, and crafting / gathering. The texts and colors can be changed.
- **Damage type colors:** numbers colored by **physical**, **magic** or **darkness** damage, separately for damage you deal, damage you take and your pet's damage. The damage type icon can be hidden.
- **Who and what:** show who hit you ("from Ifrit"), and hide action names on numbers you don't need them on.
- **Positionals:** see if your MNK, DRG, NIN, SAM, RPR and VPR positionals hit: a color, a text, a sound, and your hit rate in chat after each fight.
- **Cast bars:** the target and focus target cast bars colored by the damage type of the action being cast.

![Labels under the numbers (illustration)](docs/labels-example.png)

Damage Style only changes what **you** see on your own screen. It sends nothing about you anywhere and automates nothing. Its only download is DamageInfo's public positional table, once each time it loads.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this address, tick the box next to it and press **Save**:

   ```
   https://raw.githubusercontent.com/rkyle27/aRZiDalamudPlugins/main/repo.json
   ```

3. Open `/xlplugins`, search for **Damage Style** and install it.

## How to use in game

Open the settings with **`/dmgstyle`** (or the cog next to Damage Style in `/xlplugins`). Every change is saved and used right away.

> The pictures below are samples of the settings window. The real window uses your Dalamud theme, so colors and spacing can look a little different.

### 1. Hit labels

![Hit labels tab](docs/settings-labels.png)

- **Show a label under critical and direct hits** turns the labels on or off.
- Type your own text for **Critical hit**, **Direct hit** and **Critical direct hit** (any language). An empty text means no label for that kind.
- **Own color** gives the label its own color. Without it, the label has the same color as its number. Click the color square to pick one of the game's own text colors:

  ![Picking a label color](docs/settings-labelcolor.png)

- **Label position** lines the end of the label line up with the end of the number: **Game default** (where the game puts it), **A. Move the label line** (moved to the exact spot each frame) or **B. Push with spaces** (spaces put in front of it; can be a few pixels off, and can't move a label that is wider than its number).
- **Show labels on** chooses which numbers get labels: action damage, DoTs and auto-attacks, healing, crafting and gathering.
- **For numbers from** chooses whose numbers get labels: yours, others hitting you, your pet / summon.
- The **Preview** buttons show a sample number with its label on your own character, so you can check your texts and colors without fighting.

### 2. Colors

![Colors tab](docs/settings-colors.png)

- Tick whose damage gets colored: **Damage I deal**, **Damage I take**, **Damage my pet / summon deals**.
- Click a color square to change the **Physical**, **Magic** and **Darkness** colors.
- **Hide the damage type icon** removes the small sword / magic / darkness icon next to the numbers.

### 3. Text

![Text tab](docs/settings-text.png)

- **Show who it came from** adds "from <name>" under damage you take, your pet's damage, or healing you get from others. If a number also has a hit label, the label comes first.
- **Show the action name** keeps or hides the action name next to the numbers.

### 4. Positionals

![Positionals tab](docs/settings-positionals.png)

- Everything here is **off** until you tick it. It works on your own positional actions, at any level.
- **Number color:** color the number when the positional hit or missed.
- **Text under the number:** add your own text on a hit or a miss (with **Own color** like the hit labels). If the number also has a hit label, the positional text comes first.
- **Sound:** play one of the game's chat sounds (the same as `<se.1>` to `<se.16>`) on a hit or a miss. **Play** lets you hear it.
- **After each fight** prints your positional hits in chat when combat ends, for example `[Damage Style] Positionals 12 / 14 (85.7%) in 3:41`.
- The numbers that tell a hit from a miss come from **DamageInfo's public positional table**, downloaded each time Damage Style loads, so they stay as current as DamageInfo's. The tab shows which table is in use. If the download fails, the last saved copy is used; with no copy at all, a small built-in table (level 100 only) is used.

### 5. Cast bars

![Cast bars tab](docs/settings-castbars.png)

- Tick **Target cast bar** and/or **Focus target cast bar** to color them by the damage type of the action being cast.
- **Bar** is the cast bar color, **Background** the color behind it. White means the game's normal color.

## Good to know

- After a game patch, the hit labels keep working. If the game changed a lot, the options that need to know who hit whom (damage type colors, "from <name>", action names) may stop until the plugin is updated, and labels then only show when all three "For numbers from" boxes are ticked. If the plugin notices this, the settings window shows a note.
- Damage Style is not affiliated with or endorsed by Square Enix. FINAL FANTASY XIV is a registered trademark of Square Enix.
- Third-party tools, including Dalamud plugins, are against the FINAL FANTASY XIV terms of service. Damage Style only changes what you see, which keeps the risk low, but it is never zero. Use it at your own risk.

## Privacy and terms

- [Privacy Policy](privacy.md): nothing about you is sent anywhere; the only download is DamageInfo's positional table; your settings stay on your computer.
- [Terms of Use](terms.md)
- [Security Policy](../SECURITY.md)

## Building

The plugin is built by GitHub Actions ([build](../.github/workflows/build.yml)): .NET 10, the Dalamud dev files from goatcorp's official distribution, and `Dalamud.NET.Sdk` 15.0.0 (the only package). Releases are made by the [release](../.github/workflows/release.yml) workflow (tag `DamageStyle-v*`, file `DamageStyle.zip`).

## Thanks

- The damage type colors, source text and cast bar ideas come from **DamageInfo** by perchbird; Damage Style's code is written new.

## License

[AGPL-3.0](../LICENSE)
