# Headstart Overhaul

A MENACE mod that replaces the Black Market Headstart with an adjustable **Additional Starting Equipment** option in the New Game screen's Customize Difficulty settings.

**Status:** beta (0.8.1). Feedback is welcome.

## What problem does this mod solve?

The early game of MENACE has a steep difficulty curve, especially for higher difficulties. A major cause of this is the lackluster starting equipment, with infantry squads only being given carbines, extra ammo and medical kits. "Meta" solutions that players often take include only taking Bug operations, or even selling their starting APC and equipment are detrimental to player choice and variety.

The "Black Market Headstart" difficulty option somewhat helps with this issue. However, it only rewards a flat amount of spare parts for bartering regardless of difficulty. This combination of high value and total control of equipment selections smooths out the difficulty curve too much and lacks any player adjustability.

This mod seeks to make the early game more interesting by giving players a small amount of random infantry equipment or an adjustable amount of barter goods (Weapon Parts and Spare Parts). The new default amounts of equipment reward also enables players to have a slightly easier, but still challenging early game. 

## Features

The rows below appear in the Customize Difficulty section, above the Black Market settings:

| Option | What it does | Default |
|---|---|---|
| **Additional Starting Equipment** | Turns the mod on | Off |
| **Type** | **Random Equipment**: a random selection of infantry gear. **Barter Goods**: Weapon Parts, then Spare Parts for the remainder, to barter with at the Black Market. | Random Equipment |
| **Trade Value** | How much to grant, from 0 to 1000 in steps of 5, priced as the Black Market sells it. | 100 on every difficulty |
| **Reveal Early** | Shows your random equipment in the leader-pick screen, so you have the option to tailor your initial SL picks based on what you were rewarded. Random Equipment only. | Off |

- A pop-up shows what you received after you pick your starting leaders, or in the leader-pick screen when Reveal Early is ticked.
- The vanilla Black Market Headstart row is hidden and always off while the mod is installed.
- Each difficulty's in-built starting items are untouched. Since v0.8.1, every difficulty starts with Weapon Parts, and Normal difficulty also rewards players a PAL and machine gun. These seem to be added for giving new players an easy way to deal with heavy armor and inflict suppression, and so are untouched for those new to the game. 

### How Random Equipment is chosen

- **Prices:** items are priced at Black Market prices. Currently, that's 4 times an item's base trade value. The multiplier is read from the game, so upgrades that change it are taken into account.
- **The item pool:** infantry gear only, meaning squad weapons, special weapons, armor and accessories that the Black Market can stock. Items the difficulty already starts you with are left out.
- **The picks:** each pick chooses a random category that still has something affordable, then a random affordable item in that category. This continues until nothing else fits.
- **Leftovers:** any leftover value becomes barter goods: Weapon Parts first, then Spare Parts.
- **Seeds:** a seed you type in on the New Game screen always gives the same equipment. With Random Seed ticked, the equipment is random too.

## Requirements

- MENACE v0.8.1 or later (tested on v0.8.2)
- [MelonLoader](https://github.com/LavaGang/MelonLoader) 0.7.3 or later
- [Jiangyu](https://github.com/antistrategie/jiangyu) 1.4.11 or later

## Installation

1. Install MelonLoader and the Jiangyu loader.
2. Download the mod from Nexus Mods.
3. Extract the `HeadstartOverhaul` folder into `<MENACE install>/Mods/`.
4. Start a new game, tick **Customize Difficulty**, and set the options in the new block above the Black Market settings.

To uninstall, delete the folder. Campaigns you've already started keep the equipment they were given.

## Known limitations

- Like any Customize Difficulty change, using this option disables achievements for that campaign.
- Translations: the mod's text can be translated through Jiangyu's locale files, but it currently ships in English only.

## Building from source

Open the mod folder in Jiangyu Studio and compile, or run `jiangyu compile` in the mod folder. The compiled mod is written to `compiled/`.

| Path | Contents |
|---|---|
| `jiangyu.json` | Mod manifest |
| `code/StartingSupply/NewGameMenuSystem.cs` | The New Game screen rows, their tooltips, and the settings snapshot |
| `code/StartingSupply/SupplyGrantSystem.cs` | Adds the items when the campaign is created, and saves what was granted |
| `code/StartingSupply/RandomSupplyPicker.cs` | The Random Equipment picker |
| `code/StartingSupply/SupplyCatalog.cs` | Item lookups, the candidate pool and Black Market pricing |
| `code/StartingSupply/SupplyPopupSystem.cs` | The summary pop-up and the Reveal Early panel |
| `code/StartingSupply/SupplySettings.cs`, `SupplyRequest.cs` | Settings, defaults and shared data types |

## Feedback

Bug reports and suggestions are welcome, either through [GitHub issues](https://github.com/VertDelta/HeadstartOverhaul/issues). For a bug report, include your game log (`<MENACE install>/MelonLoader/Latest.log`) and the options you started with.

## Credits

- **Author:** Vertical Delta (aka coolGuy)
- Built with [Jiangyu](https://github.com/antistrategie/jiangyu) by antistrategie
