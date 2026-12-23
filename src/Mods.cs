using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;

namespace BellheartArena
{
    internal sealed class BossMod
    {
        internal readonly string Guid, Name;
        internal readonly Assembly Code;
        // Only Harmony patches can be removed for a trial; mods that work purely through other hooks always stay on.
        internal bool Switchable;

        internal BossMod(PluginInfo info)
        {
            Guid = info.Metadata.GUID;
            Name = info.Metadata.Name;
            Code = info.Instance.GetType().Assembly;
        }
    }

    internal sealed partial class Arena
    {
        static readonly BossMod[] NoMods = new BossMod[0];
        Duel[] roster = Duel.All;
        BossMod[][] bossMods;
        ConfigEntry<string> modsOff;
        readonly HashSet<string> off = new HashSet<string>();
        readonly List<(MethodBase target, HarmonyPatchType kind, Patch patch)> suspended = new List<(MethodBase, HarmonyPatchType, Patch)>();
        int modCursor;

        void BindMods()
        {
            modsOff = Config.Bind("Boss Mods", "Disabled", "",
                "Boss mods switched off for individual arena encounters, as 'encounter key>plugin GUID' separated by '|'. Toggled from the arena menu.");
            foreach (string pair in modsOff.Value.Split('|'))
                if (pair.Length > 0) off.Add(pair);
        }

        BossMod[] ModsAt(int i) => bossMods != null && i >= 0 && i < bossMods.Length ? bossMods[i] : NoMods;
        static bool Locked(Duel d, BossMod m) => !m.Switchable || d.Requires == m.Guid;
        bool ModOn(Duel d, BossMod m) => Locked(d, m) || !off.Contains(d.Key + ">" + m.Guid);

        void ToggleMod(int duel, int k)
        {
            var mods = ModsAt(duel);
            if (k < 0 || k >= mods.Length || Locked(roster[duel], mods[k])) return;
            string pair = roster[duel].Key + ">" + mods[k].Guid;
            if (!off.Remove(pair)) off.Add(pair);
            // BepInEx saves the config file as soon as the value changes.
            modsOff.Value = string.Join("|", off.OrderBy(s => s).ToArray());
        }

        // Find other plugins that refer to an encounter's boss object by name, and list them on that encounter.
        void DiscoverMods()
        {
            if (bossMods != null) return;
            var plugins = Chainloader.PluginInfos.Values
                .Where(p => p.Instance && p.Instance != this)
                .GroupBy(p => p.Instance.GetType().Assembly)
                .Select(g => g.First()).ToArray();
            roster = Duel.All.Concat(LoadCustom(plugins.Select(p => p.Metadata.GUID).ToList())).Concat(LoadVariants(plugins)).ToArray();
            bossMods = new BossMod[roster.Length][];
            var found = roster.Select(_ => new List<BossMod>()).ToArray();
            var patched = PatchOwners();
            foreach (var info in plugins)
            {
                BossMod mod;
                HashSet<string> words;
                try
                {
                    mod = new BossMod(info);
                    mod.Switchable = patched.Contains(mod.Code);
                    words = Literals(mod.Code);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"Skipped scanning {info.Metadata.Name}: {ex.Message}");
                    continue;
                }
                // Many mods mention common scene names for unrelated reasons, so the boss object name decides.
                // When the same boss appears in several rooms, a room named alongside it narrows the match.
                foreach (var group in Enumerable.Range(0, roster.Length).Where(i => words.Contains(roster[i].Target))
                    .GroupBy(i => roster[i].Target))
                {
                    var inRoom = group.Where(i => words.Contains(roster[i].FightRoom) || words.Contains(roster[i].Room)).ToArray();
                    foreach (int i in inRoom.Length > 0 ? inRoom : group.ToArray()) found[i].Add(mod);
                }
                for (int i = 0; i < roster.Length; i++)
                    if (roster[i].Requires == mod.Guid && !found[i].Contains(mod)) found[i].Insert(0, mod);
            }
            for (int i = 0; i < roster.Length; i++) bossMods[i] = found[i].ToArray();
            foreach (var group in found.SelectMany((mods, i) => mods.Select(m => (m, i))).GroupBy(x => x.m))
                Logger.LogInfo($"Boss mod {group.Key.Name}{(group.Key.Switchable ? "" : " (cannot be switched off)")}: " +
                    string.Join(", ", group.Select(x => roster[x.i].Name).ToArray()));
            if (medals.Length != roster.Length)
            {
                medals = new Medal[roster.Length];
                recordKey = null;
            }
        }

        static HashSet<Assembly> PatchOwners()
        {
            var owners = new HashSet<Assembly>();
            foreach (var target in Harmony.GetAllPatchedMethods().ToArray())
                foreach (var (_, patch) in Patches(Harmony.GetPatchInfo(target)))
                    if (patch.PatchMethod?.DeclaringType != null) owners.Add(patch.PatchMethod.DeclaringType.Assembly);
            return owners;
        }

        static IEnumerable<(HarmonyPatchType, Patch)> Patches(HarmonyLib.Patches info)
        {
            if (info == null) yield break;
            foreach (var p in info.Prefixes) yield return (HarmonyPatchType.Prefix, p);
            foreach (var p in info.Postfixes) yield return (HarmonyPatchType.Postfix, p);
            foreach (var p in info.Transpilers) yield return (HarmonyPatchType.Transpiler, p);
            foreach (var p in info.Finalizers) yield return (HarmonyPatchType.Finalizer, p);
            foreach (var p in info.ILManipulators) yield return (HarmonyPatchType.ILManipulator, p);
        }

        // Every string literal in the plugin's code (ldstr operands), including inlined constants.
        static HashSet<string> Literals(Assembly code)
        {
            var words = new HashSet<string>();
            Type[] types;
            try { types = code.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var type in types)
            {
                MethodBase[] methods;
                try { methods = type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)).ToArray(); }
                catch { continue; }
                foreach (var method in methods)
                {
                    byte[] il;
                    try { il = method.GetMethodBody()?.GetILAsByteArray(); }
                    catch { continue; }
                    if (il == null) continue;
                    // ldstr is opcode 0x72 followed by a user-string token (table 0x70); a false hit just fails to resolve.
                    for (int i = 0; i + 4 < il.Length; i++)
                    {
                        if (il[i] != 0x72 || il[i + 4] != 0x70) continue;
                        try
                        {
                            words.Add(method.Module.ResolveString(BitConverter.ToInt32(il, i + 1)));
                            i += 4;
                        }
                        catch { }
                    }
                }
            }
            return words;
        }

        // Remove the Harmony patches of mods switched off for this encounter until the trial ends.
        void SuspendMods(Duel target)
        {
            int i = Array.IndexOf(roster, target);
            var code = new HashSet<Assembly>(ModsAt(i).Where(m => !ModOn(target, m)).Select(m => m.Code));
            if (code.Count == 0) return;
            foreach (var method in Harmony.GetAllPatchedMethods().ToArray())
                foreach (var (kind, patch) in Patches(Harmony.GetPatchInfo(method)))
                    if (patch.PatchMethod?.DeclaringType != null && code.Contains(patch.PatchMethod.DeclaringType.Assembly))
                        suspended.Add((method, kind, patch));
            var h = new Harmony(Id);
            foreach (var (method, _, patch) in suspended)
            {
                try { h.Unpatch(method, patch.PatchMethod); }
                catch (Exception ex) { Logger.LogError($"Failed to remove patch {patch.PatchMethod.Name} on {method.Name}: {ex.Message}"); }
            }
            Logger.LogInfo($"Switched off for this trial: {string.Join(", ", ModsAt(i).Where(m => !ModOn(target, m)).Select(m => m.Name).ToArray())} ({suspended.Count} patches)");
        }

        void ResumeMods()
        {
            if (suspended.Count == 0) return;
            foreach (var (method, kind, patch) in suspended)
            {
                try
                {
                    var hook = new HarmonyMethod(patch.PatchMethod, patch.priority, patch.before, patch.after, patch.debug)
                    {
                        wrapTryCatch = patch.wrapTryCatch
                    };
                    var h = new Harmony(patch.owner);
                    switch (kind)
                    {
                        case HarmonyPatchType.Prefix: h.Patch(method, prefix: hook); break;
                        case HarmonyPatchType.Postfix: h.Patch(method, postfix: hook); break;
                        case HarmonyPatchType.Transpiler: h.Patch(method, transpiler: hook); break;
                        case HarmonyPatchType.Finalizer: h.Patch(method, finalizer: hook); break;
                        case HarmonyPatchType.ILManipulator: h.Patch(method, ilmanipulator: hook); break;
                    }
                }
                catch (Exception ex) { Logger.LogError($"Failed to restore patch {patch.PatchMethod.Name} on {method.Name}: {ex.Message}"); }
            }
            Logger.LogInfo($"Restored {suspended.Count} patches from switched-off mods");
            suspended.Clear();
        }
    }
}
