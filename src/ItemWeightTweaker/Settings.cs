using System.IO;
using System.Reflection;
using ModSettings;

namespace ItemWeightTweaker
{
    internal sealed class ItemWeightTweakerSettings : JsonModSettings
    {
        public ItemWeightTweakerSettings()
            : base(Path.Combine("ItemWeightTweaker", "ItemWeightTweaker.json"))
        {
        }

        [Section("General")]

        [Name("Enabled")]
        [Description("When off, every item uses its normal weight and the weight editor pencil icon is hidden. Your per-item settings are kept and come back when you turn this on again.")]
        public bool enabled = true;

        [Name("Physics Is Optional")]
        [Description("Lets the weight sliders go all the way to 0%. You know what you did...")]
        public bool physicsIsOptional = false;

        [Section("Food")]

        [Name("Scale Food Weight")]
        [Description("Lighter food makes survival a lot easier. Consider this a cheat.")]
        public bool scaleFoodWeight = false;

        [Name("Food")]
        [Description("Weight of food items, as a percentage of their normal weight. Includes meat and fish. Drinks and other liquids are never changed.")]
        [Slider(25f, 100f, 16, NumberFormat = "{0,3:D}%")]
        public int foodPercent = 100;

        [Name("Food")]
        [Description("Weight of food items, as a percentage of their normal weight. Includes meat and fish. Drinks and other liquids are never changed.")]
        [Slider(0f, 100f, 21, NumberFormat = "{0,3:D}%")]
        public int foodPercentCheat = 100;

        [Section("Category Weight")]

        [Name("First Aid")]
        [Description("Weight of first aid items, as a percentage of their normal weight.")]
        [Slider(25f, 100f, 16, NumberFormat = "{0,3:D}%")]
        public int firstAidPercent = 100;

        [Name("Fire Starting")]
        [Description("Weight of fire starting items (matches, tinder, sticks, fuel wood and so on), as a percentage of their normal weight. Items that are both Fire Starting and Tools or Materials use this setting.")]
        [Slider(25f, 100f, 16, NumberFormat = "{0,3:D}%")]
        public int firestartingPercent = 100;

        [Name("Tools")]
        [Description("Weight of tools and weapons, as a percentage of their normal weight. A loaded rifle or revolver includes its loaded rounds.")]
        [Slider(25f, 100f, 16, NumberFormat = "{0,3:D}%")]
        public int toolPercent = 100;

        [Name("Materials")]
        [Description("Weight of crafting materials (hides, guts, cloth, scrap metal and so on), as a percentage of their normal weight.")]
        [Slider(25f, 100f, 16, NumberFormat = "{0,3:D}%")]
        public int materialPercent = 100;

        [Name("Other")]
        [Description("Weight of everything else that is not clothing or a liquid container, as a percentage of its normal weight.")]
        [Slider(25f, 100f, 16, NumberFormat = "{0,3:D}%")]
        public int otherPercent = 100;

        // Twin sliders with a 0% floor. Only one set is shown at a time, and the values are
        // copied across whenever Physics Is Optional is switched.

        [Name("First Aid")]
        [Description("Weight of first aid items, as a percentage of their normal weight.")]
        [Slider(0f, 100f, 21, NumberFormat = "{0,3:D}%")]
        public int firstAidPercentCheat = 100;

        [Name("Fire Starting")]
        [Description("Weight of fire starting items (matches, tinder, sticks, fuel wood and so on), as a percentage of their normal weight. Items that are both Fire Starting and Tools or Materials use this setting.")]
        [Slider(0f, 100f, 21, NumberFormat = "{0,3:D}%")]
        public int firestartingPercentCheat = 100;

        [Name("Tools")]
        [Description("Weight of tools and weapons, as a percentage of their normal weight. A loaded rifle or revolver includes its loaded rounds.")]
        [Slider(0f, 100f, 21, NumberFormat = "{0,3:D}%")]
        public int toolPercentCheat = 100;

        [Name("Materials")]
        [Description("Weight of crafting materials (hides, guts, cloth, scrap metal and so on), as a percentage of their normal weight.")]
        [Slider(0f, 100f, 21, NumberFormat = "{0,3:D}%")]
        public int materialPercentCheat = 100;

        [Name("Other")]
        [Description("Weight of everything else that is not clothing or a liquid container, as a percentage of its normal weight.")]
        [Slider(0f, 100f, 21, NumberFormat = "{0,3:D}%")]
        public int otherPercentCheat = 100;

        [Section("Other Settings")]

        [Name("Debug logging")]
        [Description("When on, writes override changes, saves and loads, and inventory total corrections to the MelonLoader log.")]
        public bool debugLogging = false;

        protected override void OnChange(FieldInfo field, object oldValue, object newValue)
        {
            if (field.Name == nameof(scaleFoodWeight))
            {
                RefreshFields();
                RefreshGUI();
                return;
            }

            if (field.Name != nameof(physicsIsOptional))
                return;

            bool cheat = (bool)newValue;
            if (cheat)
                CopyToCheatSliders();
            else
                CopyToNormalSliders();

            RefreshFields(cheat);
            RefreshGUI();
        }

        private void CopyToCheatSliders()
        {
            foodPercentCheat = foodPercent;
            firstAidPercentCheat = firstAidPercent;
            firestartingPercentCheat = firestartingPercent;
            toolPercentCheat = toolPercent;
            materialPercentCheat = materialPercent;
            otherPercentCheat = otherPercent;
        }

        private void CopyToNormalSliders()
        {
            foodPercent = ToNormalRange(foodPercentCheat);
            firstAidPercent = ToNormalRange(firstAidPercentCheat);
            firestartingPercent = ToNormalRange(firestartingPercentCheat);
            toolPercent = ToNormalRange(toolPercentCheat);
            materialPercent = ToNormalRange(materialPercentCheat);
            otherPercent = ToNormalRange(otherPercentCheat);
        }

        private static int ToNormalRange(int percent)
        {
            if (percent < WeightScaler.NormalMinPercent) return WeightScaler.NormalMinPercent;
            if (percent > 100) return 100;
            return percent;
        }

        internal void RefreshFields() => RefreshFields(physicsIsOptional);

        private void RefreshFields(bool cheat)
        {
            SetFieldVisible(nameof(foodPercent), scaleFoodWeight && !cheat);
            SetFieldVisible(nameof(firstAidPercent), !cheat);
            SetFieldVisible(nameof(firestartingPercent), !cheat);
            SetFieldVisible(nameof(toolPercent), !cheat);
            SetFieldVisible(nameof(materialPercent), !cheat);
            SetFieldVisible(nameof(otherPercent), !cheat);
            SetFieldVisible(nameof(foodPercentCheat), scaleFoodWeight && cheat);
            SetFieldVisible(nameof(firstAidPercentCheat), cheat);
            SetFieldVisible(nameof(firestartingPercentCheat), cheat);
            SetFieldVisible(nameof(toolPercentCheat), cheat);
            SetFieldVisible(nameof(materialPercentCheat), cheat);
            SetFieldVisible(nameof(otherPercentCheat), cheat);
        }

        protected override void OnConfirm()
        {
            base.OnConfirm();
            WeightRefresh.ApplyChange(WeightScaler.ApplySettingsSnapshot, "Mod Settings confirmed");
        }
    }

    internal static class Settings
    {
        internal static ItemWeightTweakerSettings settings;

        public static void OnLoad()
        {
            string dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "ItemWeightTweaker");
            // ModSettings can't write the default file if the folder isn't there (e.g. the dll was dropped loose in Mods)
            Directory.CreateDirectory(dir);
            settings = new ItemWeightTweakerSettings();
            settings.AddToModSettings("Item Weight Tweaker");
            settings.RefreshFields();
        }

        // ModSettings reverts unconfirmed fields when the menu closes, but doesn't call OnChange,
        // so the wrong slider range could stay visible. SetMenuVisible is internal, hence the name patch.
        [HarmonyLib.HarmonyPatch(typeof(ModSettingsBase), "SetMenuVisible")]
        private static class SettingsMenuVisiblePatch
        {
            private static void Postfix(ModSettingsBase __instance)
            {
                if (settings != null && ReferenceEquals(__instance, settings))
                    settings.RefreshFields();
            }
        }
    }
}
