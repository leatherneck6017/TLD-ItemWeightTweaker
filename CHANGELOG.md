# Changelog

All notable changes to **ItemWeightTweaker** will be documented in this file.

## [Unreleased]

- SCALE FOOD WEIGHT setting (off by default) in its own FOOD section in OPTIONS > MOD SETTINGS > ITEM WEIGHT TWEAKER, with the Food slider under it. When it's off, food items keep their vanilla weight, the Food slider is hidden, and the Food category percentage and any per-item food overrides are ignored. While it's off, food items don't show the pencil or the weight editor at all, just like liquids and clothing. Lighter food makes survival a lot easier; consider this a cheat.
- New weight editor based on Waltz's Clothing Tweaker 2 edit UI, using its sprites. A small pencil sits at the top right of the item area. Click it to open a vertical weight slider below it, with a green marker for the category setting, the new weight and percentage, and a red reset icon that puts the item back to 100%. Click the pencil again to close it. Dragging the slider onto the category marker drops the item's own setting. This replaces the old popup and its CATEGORY, SET TO 100% and CLOSE buttons.
- The weight postfix now caches each item's multiplier and skips all work when nothing is scaled, so it costs far less when the game totals inventory weight every frame.

## [1.0.0] - 26-Nov-26

### Added

- Scales the weight of vanilla and modded items between 25% and 100% of their normal weight. The game's stored item weight is never changed, so saves, calories, cooking and harvesting still use the real mass, and turning the mod off restores normal weights straight away.
- Mod Settings page (Options > Mod Settings > Item Weight Tweaker) with a master on/off switch and a 25-100% slider for each category: Food, First Aid, Fire Starting, Tools, Materials and Other.
- Edit Weight button on the inventory screen, above the item description. It opens a popup with a 25-100% slider (5% steps), the item's normal and new weight, "Category" (for example "Category (75%)") and "Set to 100%" buttons and Close. A per-item setting always wins over the category setting.
- "Physics Is Optional" setting (off by default) that lowers the floor of every weight slider from 25% to 0%.
- Inventory total and encumbrance update while you drag the slider and when you confirm Mod Settings, without having to click another item.
- Per-item settings are global (shared by every save) and stored in `UserData\ItemWeightTweaker\overrides.json`.
- Clothing and accessories (left to Clothing Tweaker 2), liquid, fuel and powder containers, and placeable decorations are never changed.
- Ships as a MelonLoader subfolder mod (`Mods\ItemWeightTweaker\ItemWeightTweaker.dll` plus `manifest.json`).
