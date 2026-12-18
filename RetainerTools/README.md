# Retainer Tools

A Dalamud plugin for FINAL FANTASY XIV with two tools, each on its own page of the settings window:

- **Undercut Price:** when you compare prices while putting an item up for sale with a retainer, the lowest price minus your amount is copied to the clipboard.
- **Retainer History:** a window next to the Markets window with your retainers' sale history.

Retainer Tools uses no internet at all.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this address, tick the box next to it and press **Save**:

   ```
   https://raw.githubusercontent.com/rkyle27/aRZiDalamudPlugins/main/repo.json
   ```

3. Open `/xlplugins`, search for **Retainer Tools** and install it.

## How to use in game

Open the settings with **`/retainertools`** (or the cog next to Retainer Tools in `/xlplugins`). The window has two pages: **Undercut Price** and **Retainer History**. Every change is saved and used right away.

### Undercut Price page

When you put an item up for sale with a retainer and open the current market listings ("Compare prices"), the cheapest listing minus your amount is copied to the clipboard. Paste it into the price box with **Ctrl+V**.

- Only works with a retainer (not at the public market board).
- Your own retainers' listings are skipped.
- HQ items are compared with HQ listings only. NQ items are compared with all listings.
- The price never goes below 1 gil.
- If there is no other listing, nothing is copied.

Settings on this page:

- **Enable** turns Undercut Price on or off.
- **Amount to undercut by:** how many gil to take off (at least 1).
- **Random amount:** instead of one amount, take off a new random amount between **Minimum** and **Maximum** (both included) every time. For example 1 to 5.
- **Print /echo [ItemName] : [Undercut Price]:** also shows the item and the copied price in your chat log, for example `Silencing Potion : 2,999 gil`.

### Retainer History page

- **Enable** turns Retainer History on or off.

When you open **"View sale history."** on a retainer, Retainer Tools saves that retainer's sales (item, price, buyer, date and time). A new look replaces the saved sales of that retainer. The saved sales are kept after you close the game.

While the **Markets** window (your retainer's items for sale) is open, the Retainer History window is shown next to it. Under **Window position** you choose where: on its right side, on its left side, or a saved position (drag the window where you want it and it opens there every time).

- It starts on the retainer you are using.
- Use the **arrows** to see your other retainers that have saved sales.
- **Data from:** in the lower right corner tells when the shown sales were saved.
- **No Data** means nothing is saved for that retainer yet: open "View sale history." on it.

## Privacy and terms

- [Privacy Policy](privacy.md)
- [Terms of Use](terms.md)

Not affiliated with or endorsed by Square Enix.
