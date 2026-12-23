#nullable enable
using System;
using System.IO;
using System.Text;
using LimboTales.Core.Citadel;
using LimboTales.Core.Persistence;
using LimboTales.Core.Squad;
using UnityEngine;

namespace LimboTales.Data
{
    public static class LocalSaveService
    {
        public static string DefaultSavePath => Path.Combine(Application.persistentDataPath, "limbotales_save_v1.json");

        public static bool HasSaveFile(string? pathOverride = null)
        {
            string path = string.IsNullOrEmpty(pathOverride) ? DefaultSavePath : pathOverride!;
            return File.Exists(path);
        }

        public static bool Save(
            EconomySimulator econ,
            SquadManager squad,
            int selectedFloor,
            int highestClearedFloor,
            string? pathOverride = null,
            GraveyardManager? graveyard = null,
            int supplyPreset = 0,
            string languageCode = "KO")
        {
            if (econ == null || squad == null) return false;
            try
            {
                string path = string.IsNullOrEmpty(pathOverride) ? DefaultSavePath : pathOverride!;
                string? dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var data = SaveStateSerializer.Capture(econ, squad, selectedFloor, highestClearedFloor, now, graveyard, supplyPreset, languageCode);
                string json = SaveStateSerializer.ToJson(data);
                File.WriteAllText(path, json, Encoding.UTF8);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalSaveService] Save failed: {ex.Message}");
                return false;
            }
        }

        public static bool TryLoad(
            EconomySimulator econ,
            SquadManager squad,
            out int selectedFloor,
            out int highestClearedFloor,
            string? pathOverride = null,
            GraveyardManager? graveyard = null)
        {
            return TryLoadWithMeta(econ, squad, out selectedFloor, out highestClearedFloor, out _, out _, out _, pathOverride, graveyard);
        }

        public static bool TryLoadWithMeta(
            EconomySimulator econ,
            SquadManager squad,
            out int selectedFloor,
            out int highestClearedFloor,
            out long savedUnixSeconds,
            out int supplyPreset,
            out string languageCode,
            string? pathOverride = null,
            GraveyardManager? graveyard = null)
        {
            selectedFloor = 1;
            highestClearedFloor = 0;
            savedUnixSeconds = 0;
            supplyPreset = 0;
            languageCode = "KO";
            if (econ == null || squad == null) return false;

            string path = string.IsNullOrEmpty(pathOverride) ? DefaultSavePath : pathOverride!;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                var data = SaveStateSerializer.FromJson(json);
                SaveStateSerializer.Apply(data, econ, squad, graveyard);
                selectedFloor = Mathf.Max(1, data.SelectedExpeditionFloor);
                highestClearedFloor = Mathf.Max(0, data.HighestClearedFloor);
                savedUnixSeconds = Math.Max(0, data.SavedUnixSeconds);
                supplyPreset = Mathf.Clamp(data.SupplyPreset, 0, 2);
                languageCode = string.IsNullOrEmpty(data.LanguageCode) ? "KO" : data.LanguageCode;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalSaveService] Load failed: {ex.Message}");
                return false;
            }
        }

        public static void DeleteSave(string? pathOverride = null)
        {
            string path = string.IsNullOrEmpty(pathOverride) ? DefaultSavePath : pathOverride!;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
