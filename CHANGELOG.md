# Changelog

All notable changes to **ItemWeightTweaker** will be documented in this file.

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
