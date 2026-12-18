# Changelog

All notable changes to **ItemWeightTweaker** will be documented in this file.

## [1.0.0] - 18-Dec-26

### Changed

- Item Weight Tweaker is out of beta.
- The weight editor on the inventory screen is now built ahead of time when a gameplay scene loads, instead of the first time you open the inventory. That removes the small hitch the first inventory open used to have.

## [0.9.1] - 13-Dec-26

### Fixed

- The mod no longer fails to load when the `Mods\ItemWeightTweaker` folder is missing. It now creates the folder before writing its settings file.

## [0.9.0] - 12-Dec-26

### Added

- Scales the weight of vanilla and modded items between 25% and 100% of their normal weight. The game's stored item weight is never changed, so saves, calories, cooking and harvesting still use the real mass, and turning the mod off restores normal weights straight away.
- Mod Settings page (Options > Mod Settings > Item Weight Tweaker) with a master on/off switch and a 25-100% slider for each category: Food, First Aid, Fire Starting, Tools, Materials and Other.
- SCALE FOOD WEIGHT setting (off by default) in its own FOOD section, with the Food slider under it. When it's off, food items keep their vanilla weight, the Food slider is hidden, and the Food category percentage and any per-item food overrides are ignored. Food items don't show the pencil or the weight editor either, just like liquids and clothing. Lighter food makes survival a lot easier; consider this a cheat.
- Weight editor on the inventory screen, based on Waltz's Clothing Tweaker 2 edit UI and using its sprites. A small pencil sits at the top right of the item area. Click it to open a vertical weight slider below it (25-100% in 5% steps), with a green marker for the category setting, the new weight and percentage, whether the item uses its own setting or its category's, and its normal weight. A red reset icon under the pencil puts the item back to 100%, and dragging the slider onto the category marker drops the item's own setting. Click the pencil again to close it. When an item is lighter than normal, its percentage shows under the pencil.
- A per-item setting always wins over its category setting.
- "Physics Is Optional" setting (off by default) that lowers the floor of every weight slider from 25% to 0%.
- Inventory total and encumbrance update while you drag the slider and when you confirm Mod Settings, without having to click another item.
- Per-item settings are global (shared by every save) and stored in `UserData\ItemWeightTweaker\overrides.json`.
- Clothing and accessories (left to Clothing Tweaker 2), liquid, fuel and powder containers, and placeable decorations are never changed.
- Harvested items (hides, guts and so on) are scaled like any other item, and a loaded rifle or revolver is scaled together with the rounds inside it.
- Only the game's inner weight getter is hooked. The game calls it hundreds of times a frame, so this keeps the per-frame cost low. Thanks to Digitalzombie for pointing out how often it gets called.
- Ships as a MelonLoader subfolder mod (`Mods\ItemWeightTweaker\ItemWeightTweaker.dll` plus `manifest.json`).
