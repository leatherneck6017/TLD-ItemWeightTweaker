using System;
using System.Collections.Generic;
using MelonLoader;

namespace ItemWeightTweaker
{
    public class ItemWeightTweakerMod : MelonMod
    {
        private static ItemWeightTweakerMod s_instance;
        private static readonly HashSet<string> s_warnedOnce = new HashSet<string>();

        internal static void Msg(string message)
        {
            if (s_instance != null)
                s_instance.LoggerInstance.Msg(message);
            else
                MelonLogger.Msg("[ItemWeightTweaker] " + message);
        }

        internal static void Warn(string message)
        {
            if (s_instance != null)
                s_instance.LoggerInstance.Warning(message);
            else
                MelonLogger.Warning("[ItemWeightTweaker] " + message);
        }

        // First time only, so a per-frame failure can't flood the log.
        internal static void WarnOnce(string id, string message)
        {
            if (s_warnedOnce.Add(id))
                Warn(message);
        }

        internal static void DebugWarnOnce(string id, string message)
        {
            if (Settings.settings != null && Settings.settings.debugLogging)
                WarnOnce(id, message);
        }

        internal static void DebugLog(string message)
        {
            if (Settings.settings != null && Settings.settings.debugLogging)
                Msg(message);
        }

        public override void OnInitializeMelon()
        {
            s_instance = this;
            Settings.OnLoad();
            WeightScaler.ApplySettingsSnapshot();
            OverrideStore.Load();
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            // Instance IDs aren't reused; this just keeps the lookup cache from growing forever.
            WeightScaler.ClearCache();
            InventoryUI.OnSceneChange();
        }

        public override void OnUpdate()
        {
            WeightScaler.ResetGuards();
            OverrideStore.Tick();
            try
            {
                InventoryUI.Tick();
            }
            catch (Exception ex)
            {
                WarnOnce("ui-tick", "Inventory button update failed: " + ex.Message);
            }
        }

        public override void OnGUI()
        {
            try
            {
                InventoryUI.OnGUI();
            }
            catch (Exception ex)
            {
                WarnOnce("ui-draw", "Drawing the Edit Weight button failed: " + ex.Message);
            }
        }

        public override void OnApplicationQuit()
        {
            OverrideStore.SaveIfDirty();
        }

        public override void OnDeinitializeMelon()
        {
            OverrideStore.SaveIfDirty();
        }
    }
}
