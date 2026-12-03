using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using MelonLoader.Utils;
using UnityEngine;

namespace ItemWeightTweaker
{
    // Per-item weight overrides, keyed by sanitized prefab name (e.g. GEAR_Hatchet).
    // Stored as whole percentages in UserData\ItemWeightTweaker\overrides.json and applied across every save.
    internal static class OverrideStore
    {
        private const float SaveDelaySeconds = 1.5f;

        private static readonly Dictionary<string, int> s_overrides = new Dictionary<string, int>(StringComparer.Ordinal);
        private static bool s_dirty;
        private static float s_saveAt;

        internal static string FilePath => Path.Combine(MelonEnvironment.UserDataDirectory, "ItemWeightTweaker", "overrides.json");

        internal static int Count => s_overrides.Count;

        internal static bool TryGet(string key, out int percent)
        {
            if (string.IsNullOrEmpty(key))
            {
                percent = WeightScaler.MaxPercent;
                return false;
            }
            return s_overrides.TryGetValue(key, out percent);
        }

        internal static void Set(string key, int percent)
        {
            if (string.IsNullOrEmpty(key))
                return;
            percent = WeightScaler.ClampStoredPercent(percent);
            int existing;
            if (s_overrides.TryGetValue(key, out existing) && existing == percent)
                return;
            s_overrides[key] = percent;
            MarkDirty();
            WeightScaler.InvalidateFactors();
        }

        internal static void Remove(string key)
        {
            if (string.IsNullOrEmpty(key))
                return;
            if (s_overrides.Remove(key))
            {
                MarkDirty();
                WeightScaler.InvalidateFactors();
            }
        }

        private static void MarkDirty()
        {
            s_dirty = true;
            s_saveAt = Time.realtimeSinceStartup + SaveDelaySeconds;
        }

        internal static void Tick()
        {
            if (s_dirty && Time.realtimeSinceStartup >= s_saveAt)
                Save();
        }

        internal static void SaveIfDirty()
        {
            if (s_dirty)
                Save();
        }

        internal static void Load()
        {
            s_overrides.Clear();
            string path = FilePath;
            try
            {
                if (!File.Exists(path))
                {
                    ItemWeightTweakerMod.DebugLog("No overrides file yet (" + path + ").");
                    return;
                }
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                    return;
                Dictionary<string, int> loaded = JsonSerializer.Deserialize<Dictionary<string, int>>(json);
                if (loaded != null)
                {
                    foreach (KeyValuePair<string, int> pair in loaded)
                    {
                        if (!string.IsNullOrEmpty(pair.Key))
                            s_overrides[pair.Key] = WeightScaler.ClampStoredPercent(pair.Value);
                    }
                }
                ItemWeightTweakerMod.Msg("Loaded " + s_overrides.Count + " item weight override(s) from " + path);
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.Warn("Could not read " + path + ": " + ex.Message + ". Starting with no per-item overrides; the file will be replaced on the next change.");
            }
            finally
            {
                WeightScaler.InvalidateFactors();
            }
        }

        internal static void Save()
        {
            s_dirty = false;
            string path = FilePath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                SortedDictionary<string, int> sorted = new SortedDictionary<string, int>(s_overrides, StringComparer.Ordinal);
                string json = JsonSerializer.Serialize(sorted, new JsonSerializerOptions { WriteIndented = true });
                string temp = path + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(temp, path);
                ItemWeightTweakerMod.DebugLog("Saved " + s_overrides.Count + " item weight override(s) to " + path);
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.Warn("Could not save " + path + ": " + ex.Message);
            }
        }
    }
}
