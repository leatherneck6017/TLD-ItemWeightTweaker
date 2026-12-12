# Item Weight Tweaker

[![Total Downloads](https://img.shields.io/github/downloads/leatherneck6017/TLD-ItemWeightTweaker/total.svg?label=total%20downloads)](https://github.com/leatherneck6017/TLD-ItemWeightTweaker/releases)
[![Latest Downloads](https://img.shields.io/github/downloads/leatherneck6017/TLD-ItemWeightTweaker/latest/total.svg?label=latest%20downloads)](https://github.com/leatherneck6017/TLD-ItemWeightTweaker/releases/latest)

> **Warning:** This mod is highly experimental and may break your saves. Back them up first, and use it at your own risk.

Tired of hauling a pack that weighs more than you do? Item Weight Tweaker is here to help!

Item Weight Tweaker is a mod for The Long Dark that lets you lighten the items you carry, vanilla and modded alike. Set a weight for whole categories in Mod Settings, or fine-tune any single item right from the inventory screen. Weights can go as low as 25% of normal, so there is still a reason to think about what you carry. (Unless you turn on Physics Is Optional, which allows 0%.)

![Weight editor on the inventory screen](imgs/ItemWeightTweakerInGame.jpg)

## Features

- Scales item weight between 25% and 100% of normal, for vanilla and modded items.
- Category sliders in Mod Settings: Food, First Aid, Fire Starting, Tools, Materials and Other.
- A small pencil at the top right of the item area on the inventory screen. Click it to open the weight editor below it (click it again to close it). The editor has:
  - a vertical weight slider from 25% to 100% in 5% steps, with a green marker showing the item's category setting;
  - the new weight and percentage under the slider, plus whether the item uses its own setting or its category's, and its normal weight;
  - a red reset icon under the pencil that puts the item back to 100%.
- Drag the slider onto the green category marker to drop the item's own setting and go back to its category.
- A per-item setting always wins over its category setting. When an item is lighter than normal, its percentage shows under the pencil, for example `60%`.
- The inventory total and encumbrance update live while you drag the slider and when you confirm Mod Settings.
- Per-item settings are global, so they apply to every save.
- The game's stored item weight is never changed. Saves, calories, cooking and harvesting still use the real mass, and turning the mod off restores normal weights straight away.
- Harvested items (hides, guts and so on) are scaled like any other item. Meat and fish only scale when SCALE FOOD WEIGHT is on.
- A loaded rifle or revolver is scaled together with the rounds inside it.

![HATCHET inspect showing reduced weight](imgs/ItemWeightTweakerInGame1.jpg)

### What is never changed

- **Clothing and accessories** (tool belt, crampons and other worn items). Use [Clothing Tweaker 2](https://github.com/HAHAYOUDEAD/ClothingTweaker2) for those.
- **Liquid, fuel and powder containers** (water bottles, jerry cans, insulated flasks, kerosene lamps, whale oil heaters, spray paint, gunpowder and similar), since their weight includes what is inside.
- **Placeable decorations.**

### Which category an item uses

Some items belong to more than one category (sticks, for example, are both Fire Starting and Materials). Only one category applies, checked in this order: **Food, First Aid, Fire Starting, Tools, Materials, Other**. The first match wins. The weight editor shows which category an item is using.

## Settings

Open Options > Mod Settings > Item Weight Tweaker.

![Item Weight Tweaker in Mod Settings](imgs/ItemWeightTweakerSettings.jpg)

- **Enabled** (default on): when off, every item uses its normal weight and the pencil is hidden. Your per-item settings are kept.
- **Physics Is Optional** (default off): lets the weight sliders go all the way to 0%. You know what you did... Turning it on keeps your category values and lets them go down to 0%. Turning it off raises any category below 25% back to 25%. Per-item settings below 25% are kept when you turn it off, but apply as 25% until you turn it back on.
- **SCALE FOOD WEIGHT** (default off): in its own FOOD section, with the Food slider under it. When off, food items keep their vanilla weight, the Food slider is hidden, and any per-item food overrides are ignored until you turn this on. Food items don't show the pencil or the weight editor either. Lighter food makes survival a lot easier. Consider this a cheat.
- **Food** (default 100%): weight of food items as a percentage of normal, from 25% to 100% in 5% steps. Only shown when SCALE FOOD WEIGHT is on.
- **First Aid**, **Fire Starting**, **Tools**, **Materials**, **Other** (default 100%): weight of each category as a percentage of normal, from 25% to 100% in 5% steps.
- **Debug logging** (default off): writes override changes, saves of the overrides file, and inventory total corrections to the MelonLoader log.

### Where settings are stored

- Mod Settings values: `Mods\ItemWeightTweaker\ItemWeightTweaker.json`, created by ModSettings next to the DLL.
- Per-item weights from the weight editor: `UserData\ItemWeightTweaker\overrides.json` in your game folder. It is a plain list of item names and percentages, for example `"GEAR_Hatchet": 60`. Delete it to reset every item to its category setting.

## Requirements

- The Long Dark (tested on v2.61)
- MelonLoader v0.7.2
- ModSettings

## Installation

<details><summary>Instructions</summary>

1. Install MelonLoader v0.7.2 for The Long Dark if you haven't already.
2. Install ModSettings if you haven't already.
3. Copy the `ItemWeightTweaker` folder into your game's `Mods` folder (for example, `E:\SteamLibrary\steamapps\common\TheLongDark\Mods`), so it looks like this:

   ```
   TheLongDark
   └── Mods
       └── ItemWeightTweaker
           ├── ItemWeightTweaker.dll
           └── manifest.json
   ```

   MelonLoader only loads a mod in a subfolder when `manifest.json` is next to the DLL, so keep both files together.
4. Launch the game.

</details>

## Credits

- Hinterland Studio for creating this amazing game
- [Waltz](https://github.com/HAHAYOUDEAD) for [Clothing Tweaker 2](https://github.com/HAHAYOUDEAD/ClothingTweaker2). The weight editor is based on its edit UI (the pencil, the vertical sliders and the reset icon) and uses its sprites under the MIT License.
- The TLD Modding Discord for feedback and guidance

## Building from Source

<details><summary>Instructions</summary>

1. Clone or open the project in Visual Studio / .NET SDK targeting `net6.0`.
2. Update `TLDPath` in `src/ItemWeightTweaker/ItemWeightTweaker.csproj` to point to your The Long Dark installation directory (currently set to `E:\SteamLibrary\steamapps\common\TheLongDark`).
3. Build the project so references from `$(TLDPath)\MelonLoader\net6\*.dll` and `$(TLDPath)\MelonLoader\Il2CppAssemblies\*.dll` resolve, along with `$(TLDPath)\Mods\ModSettings.dll`.
4. On a successful build, `BuildActions.targets` copies `ItemWeightTweaker.dll` and `manifest.json` into `Mods\ItemWeightTweaker\` automatically.

</details>

## Issues

If you encounter any, please report them on the [GitHub Issues](https://github.com/leatherneck6017/TLD-ItemWeightTweaker/issues) page or contact me directly on the [TLD Modding Discord](https://discord.gg/tldmodding) (@leatherneck6017).

## AI Disclaimer

AI tools were used during development for research and troubleshooting. All code was reviewed and tested in-game.

## License

This project is open source and available under the [MIT License](LICENSE.txt).
