# Market Tools

A Dalamud plugin for FINAL FANTASY XIV that helps you buy, sell and craft with the market board. The prices come from [Universalis](https://universalis.app), a free website where players share market board prices.

| Page | What it answers |
|---|---|
| **Best sellers** | What sells most, or earns most gil per day? |
| **Buy & sell** | What can I buy cheaper on another world and sell at home for a profit? |
| **Price history** | What did this item sell for in the last 14 days? |
| **Best time to sell** | On which weekday and at which hours does this item sell most? |
| **Crafting profit** | Do I earn or lose gil if I buy the ingredients and sell the result? |
| **Hover popup** | What does the item I point at cost right now? |
| **Market alert** | Tell me when something is listed far below its usual price |
| **Settings** | Defaults for the pages above |

Market Tools only shows information. It does not buy or sell anything.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this address, tick the box next to it and press **Save**:

   ```
   https://raw.githubusercontent.com/rkyle27/aRZiDalamudPlugins/main/repo.json
   ```

3. Open `/xlplugins`, search for **Market Tools** and install it.

## How to use in game

Open the window with **`/markettools`** (or the cog next to Market Tools in `/xlplugins`). The top line shows your home world, its data center and its region, and the world you are visiting. The box at the bottom shows what was loaded and what failed. Every setting is saved and used right away. The small icon with two squares next to an item name copies that name, so you can paste it into the market board search.

### Best sellers

Ranks the 200 items that were updated most recently on your world or data center (not every item in the game) by **Sold per day** or **Gil per day**, and shows the top 50. Click an item to open it in Price history.

### Buy & sell

Looks at the 200 most recently updated items of your home world and shows the ones that are cheaper on another world of your data center or region.

- **Buy price:** the cheapest listing, not counting your home world.
- **Home price:** the average sale price on your home world, or the cheapest listing there when that is lower.
- **Rank by:** every ticked box gives a row 0 to 1 point compared with the other rows, and the points are added together. The top 50 are shown.

### Price history, Best time to sell, Crafting profit

Choose an item with the search box (name or item ID), or click one under **Recently hovered** (the last 15 items you pointed at for 1 second). The three pages use the same item.

- **Price history:** a chart with the average sale price of each day, and the last sales. NQ and HQ are mixed in the daily average.
- **Best time to sell:** the weekday and the 3 hours in a row with the most sales, in your computer's local time. It counts sales, not units.
- **Crafting profit:** every ingredient at its cheapest price, the total, the expected sale price on your home world, and the profit or loss. Shards, crystals and clusters are not counted. An ingredient without a market price is shown in red, and the real cost is then higher.

### Hover popup

Point at an item to see the 5 cheapest NQ and HQ listings, the average sale price, the sales per day, the NPC sell price, how old the prices are and how many you own (bags, worn gear, armoury chest and crystals; not the saddlebag or retainers).

- **Position:** above the item description (beside it when there is no room above), or at the top-center of the screen. **Height adjust** moves it up or down.
- **Prices from:** the world you are on, your home world, your home data center or your home region.

### Market alert

Off until you tick **Watch for market deals**. It checks the ticked data centers again and again while you are logged in. The first check only remembers what is there. After that, a new listing is a deal when it is at least **Discount** % below the usual price (the median of the last 7 days) and also at least that much below the 3 cheapest other listings.

A deal is shown as a chat line that only you can see (with a sound), a popup that closes after 20 seconds, and a row in the **Market Deals** window (the last 30 deals, empty again after a restart). The chat line, the sound and the popups can be turned off. When the chat line is off, there is no sound either.

## Good to know

- Prices are only as new as the last player who opened that item on that world. They can be minutes or days old.
- Market tax is not included in any profit.
- On Buy & sell and in the hover popup, sales per day are worked out from the last 20 sales only (per world), so items that sell very fast show fewer sales per day than they really have.

## What it asks Universalis

Only `https://universalis.app`, only `GET` requests, one at a time, and only for the page you have open, the item you point at (after 0.3 seconds) or the Market alert when it is on. Each request holds item IDs and the name of a world, data center or region. Answers are kept for a few minutes so the same thing is not asked again.

Once after each start it also asks which worlds belong to which data center.

Buy & sell and Market alert ask for NQ and HQ listings separately. When the 10 cheapest listings of an item on Buy & sell are all on your home world, that item is asked for once more with all its listings, so a cheaper world is not missed.

## Privacy and terms

- [Privacy Policy](privacy.md)
- [Terms of Use](terms.md)

Not affiliated with or endorsed by Square Enix or Universalis.
