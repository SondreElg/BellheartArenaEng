using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;
using Binding = BossSequenceController.ChallengeBindings;

namespace BellheartArena
{
    // Store all 16 binding combinations per opponent so earning four bindings separately is never mistaken for an all-at-once clear.
    internal readonly struct Medal
    {
        internal readonly int Clears;
        internal readonly Binding Earned;
        internal bool Normal => Has(Binding.None);
        internal bool Gilded => Has(Arena.AllLocks);
        internal bool Has(Binding mode) => (Clears & (1 << (int)mode)) != 0;

        internal Medal(int clears)
        {
            Clears = clears;
            Earned = Binding.None;
            for (int i = 1; i <= (int)Arena.AllLocks; i++)
                if ((clears & (1 << i)) != 0) Earned |= (Binding)i;
        }
    }

    internal sealed partial class Arena
    {
        Dictionary<string, Dictionary<string, int>> book;
        readonly Medal[] medals = new Medal[Duel.All.Length];
        string recordKey, crestTitle;
        int slotNumber;
        string saveWarning;
        bool unreadable;
        string RecordPath
        {
            get
            {
#if ARENA_PROBE
                if (testing) return Application.consoleLogPath + ".progress.json";
#endif
                return Path.Combine(Paths.ConfigPath, "BellheartArena.progress.json");
            }
        }

        static string CrestKey(int slot, string crest)
        {
            // Upgraded Hunter and Seafarer crests have separate internal IDs; share the base crest's progress page.
            if (crest is "Hunter_v2" or "Hunter_v3") crest = "Hunter";
            if (crest == "Seafarer_v2") crest = "Seafarer";
            return slot + "/" + crest;
        }

        void ReadBook()
        {
            book = new Dictionary<string, Dictionary<string, int>>();
            if (!File.Exists(RecordPath)) return;
            try
            {
                book = JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, int>>>(
                    File.ReadAllText(RecordPath)) ?? throw new JsonException("Empty progress");
            }
            catch (Exception ex)
            {
                // Do not overwrite an existing file with empty progress.
                unreadable = true;
                saveWarning = "Failed to read arena progress; new records will only persist this session";
                Logger.LogError(ex);
            }
        }

        void SelectCrest()
        {
            if (book == null) ReadBook();
            slotNumber = GM.profileID;
            string id = GM.playerData.CurrentCrestID;
            var crest = ToolItemManager.GetCrestByName(id);
            string crestName = crest ? (string)crest.DisplayName : null;
            crestTitle = id switch
            {
                "Cursed" => "Cursed State",
                "Cloakless" => "Cloakless State",
                _ => !string.IsNullOrEmpty(crestName)
                    ? (crestName.EndsWith("Crest", StringComparison.OrdinalIgnoreCase)
                        ? crestName : crestName + " Crest")
                    : id
            };
            SelectPage(CrestKey(slotNumber, id));
        }

        void SelectPage(string key)
        {
            if (key == recordKey) return;
            recordKey = key;
            book.TryGetValue(key, out var page);
            for (int i = 0; i < medals.Length; i++)
            {
                int cleared = 0;
                page?.TryGetValue(Duel.All[i].Key, out cleared);
                medals[i] = new Medal(cleared);
            }
        }

        void RecordVictory()
        {
            if (medals[index].Has(bindings) && saveWarning == null) return;
            int clears = medals[index].Clears | (1 << (int)bindings);
            medals[index] = new Medal(clears);
            if (!book.TryGetValue(recordKey, out var page) || page == null)
                book[recordKey] = page = new Dictionary<string, int>();
            page[duel.Key] = clears;
            if (unreadable) return;
            try
            {
                string path = RecordPath;
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonConvert.SerializeObject(book, Formatting.Indented));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                saveWarning = null;
            }
            catch (Exception ex)
            {
                saveWarning = "Failed to save arena progress; records kept in memory only";
                Logger.LogError(ex);
            }
        }
    }
}
