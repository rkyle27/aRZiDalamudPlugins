# Damage Style

A Dalamud plugin for FINAL FANTASY XIV that changes the game's own flying damage and healing numbers (fly text):

- **Hit labels:** a label under every **critical hit**, **direct hit** and **critical direct hit**: on your damage, damage you take, your pet's damage, DoTs and auto-attacks, critical heals, and crafting / gathering. The texts and colors can be changed.
- **Damage type colors:** numbers colored by **physical**, **magic** or **darkness** damage, separately for damage you deal, damage you take and your pet's damage. The damage type icon can be hidden.
- **Who and what:** show who hit you ("from Ifrit"), and hide action names on numbers you don't need them on.
- **Cast bars:** the target and focus target cast bars colored by the damage type of the action being cast.
- **Damage fonts:** import a Penumbra font mod (`.pmp`), for example **"Damage Fonts" by NatNat** on XIV Mod Archive, pick one of its fonts, and Damage Style applies it through Penumbra and reloads the game's fonts for you.

![Labels under the numbers (illustration)](docs/labels-example.png)

Damage Style only changes what **you** see on your own screen. It has no network code, sends nothing anywhere, and automates nothing.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this address, tick the box next to it and press **Save**:

   ```
   https://raw.githubusercontent.com/rkyle27/damage-style-plugin/main/repo.json
   ```

3. Open `/xlplugins`, search for **Damage Style** and install it.

For damage fonts you also need **Penumbra**.

## How to use in game

Open the settings with **`/dmgstyle`** (or the cog next to Damage Style in `/xlplugins`). Every change is saved and used right away.

> The pictures below are samples of the settings window. The real window uses your Dalamud theme, so colors and spacing can look a little different.

### 1. Hit labels

![Hit labels tab](docs/settings-labels.png)

- **Show a label under critical and direct hits** turns the labels on or off.
- Type your own text for **Critical hit**, **Direct hit** and **Critical direct hit** (any language). An empty text means no label for that kind.
- **Own color** gives the label its own color. Without it, the label has the same color as its number. Click the color square to pick one of the game's own text colors:

  ![Picking a label color](docs/settings-labelcolor.png)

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

### 4. Cast bars

![Cast bars tab](docs/settings-castbars.png)

- Tick **Target cast bar** and/or **Focus target cast bar** to color them by the damage type of the action being cast.
- **Bar** is the cast bar color, **Background** the color behind it. White means the game's normal color.

### 5. Damage font

![Damage font tab](docs/settings-font.png)

1. Download a Penumbra font mod (a `.pmp` file), for example **"Damage Fonts" by NatNat** on XIV Mod Archive. You do **not** need to install it in Penumbra.
2. Press **Import font mod (.pmp)...** and pick the file.
3. Tick **Use the damage font** and pick a font in the list.

Damage Style gives the font to Penumbra as a temporary mod and reloads the game's fonts, so the new font shows right away. If it doesn't, press **Reload fonts** (or Penumbra > Settings > Advanced > **Reload Fonts**).
Untick **Use the damage font**, or disable the plugin, to go back to the game's normal font. Importing another mod replaces the previous one.

The font mod's own notes still apply: the font replaces the game's "Jupiter" number font everywhere it is used, not only on damage numbers.

## Good to know

- After a game patch, the hit labels keep working. If the game changed a lot, the options that need to know who hit whom (damage type colors, "from <name>", action names, and the "For numbers from" label choices) may stop until the plugin is updated; the settings window then shows a note.
- Damage Style is not affiliated with or endorsed by Square Enix. FINAL FANTASY XIV is a registered trademark of Square Enix.
- Third-party tools, including Dalamud plugins, are against the FINAL FANTASY XIV terms of service. Damage Style only changes what you see, which keeps the risk low, but it is never zero. Use it at your own risk.
- Fonts are **not** included. Font mods belong to their own authors.

## Privacy and terms

- [Privacy Policy](privacy.md): nothing is sent anywhere; your settings and imported font mod stay on your computer.
- [Terms of Use](terms.md)
- [Security Policy](SECURITY.md)

## Building

The plugin is built by GitHub Actions (`.github/workflows/build.yml`): .NET 10, the Dalamud dev files from goatcorp's official distribution, and `Dalamud.NET.Sdk` 15.0.0 (the only package). Tagging `v*` publishes a release with `latest.zip` (`.github/workflows/release.yml`).

## Thanks

- The damage type colors, source text and cast bar ideas come from **DamageInfo** by perchbird; Damage Style's code is written new.
- Damage fonts work with font mods such as **"Damage Fonts" by NatNat**, made with Soreepeong's **FFXIV-FontChanger**.

## License

[AGPL-3.0](LICENSE)
