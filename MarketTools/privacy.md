# Privacy Policy for Market Tools

**Effective date: December 26, 2026**

Market Tools is a Dalamud plugin for FINAL FANTASY XIV made by aRZi. It shows market board prices from Universalis. This policy explains what it does with data.

## 1. Short version
Market Tools **asks one website for prices: `https://universalis.app`**. It sends item IDs and the name of a world, data center or region, never your character name. Like every website you visit, Universalis sees your IP address. No telemetry, no analytics, no accounts, no logins, no cookies, no update checks of its own. (Dalamud itself downloads and updates plugins from the address you add in its settings. That is Dalamud, not this plugin.)

## 2. What is sent to universalis.app
| What | When | Why |
|---|---|---|
| Item IDs (numbers), and how many listings or sales to return | While a page that needs prices is open, when you point at an item (Hover popup), and during checks when Market alert is on | To get the prices of those items |
| Nothing (it asks for the list of data centers and their worlds) | Once after each start, when the window is open, or when you are logged in with the Hover popup or Market alert on | To know which data center a world is on |
| The name of a world, data center or region (your home world, the world you are on, or the data centers you ticked) | With the same requests | To get the prices from there |
| The plugin's name and version (for example `MarketTools/1.0.2`) | With every request | So the website knows which program asks |

Your IP address is visible to Universalis because that is how the internet works. What Universalis does with it is up to Universalis; see its website. Market Tools does not send your character name, your items, your gil or anything you type, and it does not upload any market data.

To send nothing: turn off **Show the popup** and **Watch for market deals** and keep the window closed, or disable the plugin in `/xlplugins`.

## 3. What stays on your computer
| What | Where | Why |
|---|---|---|
| Your settings | Dalamud's plugin config file for Market Tools | So your settings are kept between game sessions |
| Prices, recently hovered items, the log box and the list of deals | Only in memory | They are gone when the game or the plugin closes |

You can delete the settings at any time: remove the plugin in `/xlplugins`, or delete the Market Tools config file.

## 4. What it reads while the game runs
- **Your home world and the world you are on**, to know which prices to ask for.
- **The item under your mouse**, for the hover popup and the "Recently hovered" row.
- **How many of that item you own** (bags, worn gear, armoury chest, crystals), only to show the number in the popup.
- **The position and size of the item description**, to place the popup next to it.
- **The game's own data** (item names, recipes, world names).

The copy icon next to an item name puts that name on your clipboard when you click it. The plugin never reads your clipboard.

A Market alert is printed in your own chat log, where only you can see it.

## 5. Children
Market Tools collects no personal data from anyone, including children.

## 6. Changes
If this policy changes, the new version is published in this repository with a new effective date.

## 7. Contact
aRZi, through this repository on GitHub: https://github.com/rkyle27/aRZiDalamudPlugins
