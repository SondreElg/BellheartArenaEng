using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using Newtonsoft.Json;

namespace BellheartArena
{
    // One entry of BellheartArena.custom.json: a modded boss variant or an entirely custom boss (see README).
#pragma warning disable CS0649 // Assigned by JSON deserialization.
    internal sealed class CustomEntry
    {
        public string Name, Room, Target, Requires, Won, Key;
        public int Act;
        public float? X, Y;
        public Dictionary<string, object> Flags;
    }
#pragma warning restore CS0649

    internal sealed partial class Arena
    {
        static string CustomPath => Path.Combine(Paths.ConfigPath, "BellheartArena.custom.json");

        List<Duel> LoadCustom(ICollection<string> plugins)
        {
            var list = new List<Duel>();
            if (!File.Exists(CustomPath)) return list;
            CustomEntry[] entries;
            try { entries = JsonConvert.DeserializeObject<CustomEntry[]>(File.ReadAllText(CustomPath)) ?? new CustomEntry[0]; }
            catch (Exception ex)
            {
                Logger.LogError($"Failed to read {CustomPath}: {ex.Message}");
                return list;
            }
            var keys = new HashSet<string>(Duel.All.Select(d => d.Key));
            foreach (var entry in entries)
            {
                if (entry == null) continue;
                try
                {
                    if (entry.Requires != null && !plugins.Contains(entry.Requires))
                    {
                        Logger.LogInfo($"Custom encounter \"{entry.Name}\" hidden: plugin {entry.Requires} is not loaded");
                        continue;
                    }
                    var duel = Build(entry);
                    if (!keys.Add(duel.Key)) throw new FormatException("another encounter already uses key " + duel.Key);
                    list.Add(duel);
                }
                catch (Exception ex)
                {
                    Logger.LogError($"Custom encounter \"{entry.Name}\" skipped: {ex.Message}");
                }
            }
            return list;
        }

        static Duel Build(CustomEntry e)
        {
            if (string.IsNullOrEmpty(e.Name) || string.IsNullOrEmpty(e.Room) || string.IsNullOrEmpty(e.Target))
                throw new FormatException("Name, Room and Target are required");
            // Reusing a built-in encounter's room and boss also reuses its setup, spawn point and victory handling.
            var vanilla = Duel.All.FirstOrDefault(d => d.Room == e.Room && d.Target == e.Target);
            if (vanilla == null && (e.X == null || e.Y == null))
                throw new FormatException("X and Y are required when Room and Target don't match a built-in encounter");
            int act = e.Act != 0 ? e.Act : vanilla?.Act ?? 1;
            if (act < 1 || act > 4) throw new FormatException("Act must be 1-4");
            var flags = (e.Flags ?? new Dictionary<string, object>())
                .Select(pair =>
                {
                    var field = Field(pair.Key);
                    // Convert once up front so a bad value is reported on load instead of when starting the fight.
                    return (field, value: Convert.ChangeType(pair.Value, field.FieldType));
                }).ToArray();
            var won = e.Won == null ? null : Field(e.Won);
            if (won != null && won.FieldType != typeof(bool)) throw new FormatException(e.Won + " is not a true/false flag");
            return new Duel(act, e.Name, e.Room, e.X ?? vanilla.Point.x, e.Y ?? vanilla.Point.y, e.Target,
                p =>
                {
                    vanilla?.Setup(p);
                    foreach (var (field, value) in flags) field.SetValue(p, value);
                },
                won != null ? p => (bool)won.GetValue(p) : vanilla?.Won)
            {
                Tag = "Mod",
                Requires = e.Requires,
                Variant = string.IsNullOrEmpty(e.Key) ? e.Name : e.Key,
                Standalone = vanilla == null
            };
        }

        static FieldInfo Field(string name) =>
            typeof(PlayerData).GetField(name, BindingFlags.Instance | BindingFlags.Public)
            ?? throw new FormatException("unknown PlayerData field " + name);
    }
}
