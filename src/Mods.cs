using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BellheartArena
{
    internal sealed class BossMod
    {
        internal readonly string Guid, Name, File;
        internal Assembly Code;
        // Whether switching it off has an effect: it has Harmony patches, components with an Update, or scene event handlers.
        internal bool Switchable;
        internal Usage Usage;
        internal Behaviour Plugin;
        // Another build with the same plugin GUID, which BepInEx skipped. It is loaded by the arena and only runs in trials where it's chosen.
        internal readonly string CopyPath;
        internal GameObject Holder;
        internal readonly List<(MethodBase target, HarmonyPatchType kind, Patch patch)> Dormant = new List<(MethodBase, HarmonyPatchType, Patch)>();
        // Installed in more than one build; at most one of them is on per encounter.
        internal bool Alternative;
        internal string Id => CopyPath == null ? Guid : Guid + "@" + File;
        internal string Label => Alternative ? File : Name;

        internal BossMod(PluginInfo info)
        {
            Guid = info.Metadata.GUID;
            Name = info.Metadata.Name;
            File = Path.GetFileNameWithoutExtension(info.Location ?? "") is { Length: > 0 } f ? f : Name;
            Code = info.Instance.GetType().Assembly;
            Plugin = info.Instance;
        }

        internal BossMod(string guid, string name, string path)
        {
            Guid = guid;
            Name = name;
            File = Path.GetFileNameWithoutExtension(path);
            CopyPath = path;
            Switchable = true;
        }
    }

    internal sealed partial class Arena
    {
        static readonly BossMod[] NoMods = new BossMod[0];
        Duel[] roster = Duel.All;
        BossMod[][] bossMods;
        BossMod[] allMods = NoMods;
        ConfigEntry<string> modsOff, modsPicked;
        readonly HashSet<string> off = new HashSet<string>(), picked = new HashSet<string>();
        readonly List<(MethodBase target, HarmonyPatchType kind, Patch patch)> suspended = new List<(MethodBase, HarmonyPatchType, Patch)>();
        readonly List<Behaviour> paused = new List<Behaviour>();
        readonly List<(FieldInfo field, Delegate handler)> unhooked = new List<(FieldInfo, Delegate)>();
        readonly List<BossMod> awake = new List<BossMod>();
        int modCursor;

        void BindMods()
        {
            modsOff = Config.Bind("Boss Mods", "Disabled", "",
                "Boss mods switched off for individual arena encounters, as 'encounter key>plugin GUID' separated by '|'. Toggled from the arena menu.");
            modsPicked = Config.Bind("Boss Mods", "Chosen", "",
                "For boss mods installed in several builds that share a plugin GUID, the build chosen for individual arena encounters, as 'encounter key>plugin GUID@file name' separated by '|'. The build BepInEx loads is the default. Toggled from the arena menu.");
            foreach (string pair in modsOff.Value.Split('|'))
                if (pair.Length > 0) off.Add(pair);
            foreach (string pair in modsPicked.Value.Split('|'))
                if (pair.Length > 0) picked.Add(pair);
        }

        BossMod[] ModsAt(int i) => bossMods != null && i >= 0 && i < bossMods.Length ? bossMods[i] : NoMods;
        static bool Locked(Duel d, BossMod m) => !m.Switchable || (d.Requires == m.Guid && !m.Alternative);
        IEnumerable<BossMod> Builds(BossMod m) => allMods.Where(x => x.Guid == m.Guid);

        BossMod Chosen(Duel d, BossMod m) =>
            Builds(m).FirstOrDefault(x => picked.Contains(d.Key + ">" + x.Id)) ?? Builds(m).FirstOrDefault(x => x.CopyPath == null) ?? m;

        bool ModOn(Duel d, BossMod m)
        {
            if (!m.Switchable) return true;
            if (m.Alternative && Chosen(d, m) != m) return false;
            return d.Requires == m.Guid || !off.Contains(d.Key + ">" + m.Guid);
        }

        void ToggleMod(int duel, int k)
        {
            var mods = ModsAt(duel);
            if (k < 0 || k >= mods.Length || Locked(roster[duel], mods[k])) return;
            var d = roster[duel];
            var m = mods[k];
            string pair = d.Key + ">" + m.Guid;
            if (m.Alternative && !ModOn(d, m))
            {
                // Choosing one build switches the others off for this encounter.
                foreach (var x in Builds(m)) picked.Remove(d.Key + ">" + x.Id);
                if (m.CopyPath != null) picked.Add(d.Key + ">" + m.Id);
                off.Remove(pair);
            }
            else if (d.Requires == m.Guid) return;
            else if (!off.Remove(pair)) off.Add(pair);
            // BepInEx saves the config file as soon as the value changes.
            modsOff.Value = string.Join("|", off.OrderBy(s => s).ToArray());
            modsPicked.Value = string.Join("|", picked.OrderBy(s => s).ToArray());
        }

        // Find other plugins that refer to an encounter's boss object by name, and list them on that encounter.
        void DiscoverMods()
        {
            if (bossMods != null) return;
            var plugins = Chainloader.PluginInfos.Values
                .Where(p => p.Instance && p.Instance != this)
                .GroupBy(p => p.Instance.GetType().Assembly)
                .Select(g => g.First()).ToArray();
            var custom = LoadCustom(plugins);
            roster = Duel.All.Concat(custom).Concat(LoadVariants(plugins, custom)).ToArray();
            bossMods = new BossMod[roster.Length][];
            var found = roster.Select(_ => new List<BossMod>()).ToArray();
            var patched = PatchOwners();
            var mods = new List<BossMod>();
            foreach (var info in plugins)
            {
                try
                {
                    var mod = new BossMod(info);
                    mod.Switchable = patched.Contains(mod.Code) || Types(mod.Code).Any(HasUpdate) || SceneHandlers(new HashSet<Assembly> { mod.Code }).Any();
                    mod.Usage = ReadUsage(info, mod.Code);
                    mods.Add(mod);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"Skipped scanning {info.Metadata.Name}: {ex.Message}");
                }
            }
            mods.AddRange(FindBuilds());
            foreach (var group in mods.GroupBy(m => m.Guid).Where(g => g.Count() > 1))
                foreach (var m in group) m.Alternative = true;
            allMods = mods.ToArray();
            foreach (var mod in mods)
            {
                var usage = mod.Usage;
                // A mod belongs to a boss only if its code picks the boss object out by name: many mods name other bosses for
                // unrelated reasons, such as config choices, sounds, or assets borrowed from another fight.
                var hits = Enumerable.Range(0, roster.Length).Where(i => usage.Names(roster[i].Target)).ToArray();
                // When it checks for the room of some of them, those are the fights it changes.
                var inRoom = hits.Where(i => usage.Names(roster[i].FightRoom) || usage.Names(roster[i].Room)).ToArray();
                if (inRoom.Length > 0) hits = inRoom;
                // Otherwise, when the same boss appears in several rooms, a room mentioned anywhere narrows the match.
                foreach (var group in hits.GroupBy(i => roster[i].Target))
                {
                    var named = group.Where(i => usage.Literals.Contains(roster[i].FightRoom) || usage.Literals.Contains(roster[i].Room)).ToArray();
                    foreach (int i in named.Length > 0 ? named : group.ToArray()) found[i].Add(mod);
                }
                for (int i = 0; i < roster.Length; i++)
                    if (roster[i].Requires == mod.Guid && !found[i].Contains(mod)) found[i].Insert(0, mod);
            }
            for (int i = 0; i < roster.Length; i++) bossMods[i] = found[i].ToArray();
            foreach (var group in found.SelectMany((list, i) => list.Select(m => (m, i))).GroupBy(x => x.m))
                Logger.LogInfo($"Boss mod {group.Key.Label}{(group.Key.Switchable ? "" : " (cannot be switched off)")}: " +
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

        Usage ReadUsage(PluginInfo info, Assembly code)
        {
            if (!string.IsNullOrEmpty(info.Location))
            {
                try
                {
                    using var def = Mono.Cecil.AssemblyDefinition.ReadAssembly(info.Location, new Mono.Cecil.ReaderParameters { InMemory = true });
                    return Usage.Read(def);
                }
                catch (Exception ex) { Logger.LogDebug($"Reading {info.Metadata.Name} by its literals only: {ex.Message}"); }
            }
            return Usage.FromLiterals(Literals(code));
        }

        static Type[] Types(Assembly code)
        {
            try { return code.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null).ToArray(); }
        }

        // Every string literal in the plugin's code (ldstr operands), including inlined constants.
        static HashSet<string> Literals(Assembly code)
        {
            var words = new HashSet<string>();
            var types = Types(code);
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

        // Remove the Harmony patches and pause the plugin of mods switched off for this encounter, and start chosen extra builds, until the trial ends.
        void SuspendMods(Duel target)
        {
            int i = Array.IndexOf(roster, target);
            var stopped = ModsAt(i).Where(m => m.CopyPath == null && !ModOn(target, m)).ToArray();
            var code = new HashSet<Assembly>(stopped.Select(m => m.Code));
            if (code.Count > 0)
            {
                suspended.AddRange(TakePatches(code));
                // The plugin and any components it keeps running, such as managers that watch for their boss room.
                foreach (var b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                {
                    if (!b.enabled || !code.Contains(b.GetType().Assembly)) continue;
                    b.enabled = false;
                    paused.Add(b);
                }
                foreach (var (field, handler) in SceneHandlers(code).ToArray())
                {
                    field.SetValue(null, Delegate.Remove((Delegate)field.GetValue(null), handler));
                    unhooked.Add((field, handler));
                }
                Logger.LogInfo($"Switched off for this trial: {string.Join(", ", stopped.Select(m => m.Label).ToArray())} " +
                    $"({suspended.Count} patches, {paused.Count} components, {unhooked.Count} scene handlers)");
            }
            foreach (var m in ModsAt(i).Where(m => m.CopyPath != null && ModOn(target, m)))
            {
                try
                {
                    WakeBuild(m);
                    awake.Add(m);
                    Logger.LogInfo($"Started {m.Label} for this trial");
                }
                catch (Exception ex) { Logger.LogError($"Failed to start {m.Label}: {ex}"); }
            }
        }

        // Unpatch every Harmony patch whose method is defined in the given assemblies, and return them so they can be restored.
        List<(MethodBase, HarmonyPatchType, Patch)> TakePatches(HashSet<Assembly> code)
        {
            var taken = new List<(MethodBase, HarmonyPatchType, Patch)>();
            foreach (var method in Harmony.GetAllPatchedMethods().ToArray())
                foreach (var (kind, patch) in Patches(Harmony.GetPatchInfo(method)))
                    if (patch.PatchMethod?.DeclaringType != null && code.Contains(patch.PatchMethod.DeclaringType.Assembly))
                        taken.Add((method, kind, patch));
            var h = new Harmony(Id);
            foreach (var (method, _, patch) in taken)
            {
                try { h.Unpatch(method, patch.PatchMethod); }
                catch (Exception ex) { Logger.LogError($"Failed to remove patch {patch.PatchMethod.Name} on {method.Name}: {ex.Message}"); }
            }
            return taken;
        }

        // Paused plugins resume only once the arena scene is gone, so their Update doesn't act on its objects.
        void ResumeMods(bool plugins = true)
        {
            foreach (var m in awake)
            {
                try { SleepBuild(m); }
                catch (Exception ex) { Logger.LogError($"Failed to stop {m.Label}: {ex}"); }
            }
            awake.Clear();
            if (plugins)
            {
                foreach (var b in paused)
                    if (b) b.enabled = true;
                paused.Clear();
                foreach (var (field, handler) in unhooked)
                    field.SetValue(null, Delegate.Combine((Delegate)field.GetValue(null), handler));
                unhooked.Clear();
            }
            if (suspended.Count == 0) return;
            Restore(suspended);
            Logger.LogInfo($"Restored {suspended.Count} patches from switched-off mods");
            suspended.Clear();
        }

        void Restore(List<(MethodBase target, HarmonyPatchType kind, Patch patch)> patches)
        {
            foreach (var (method, kind, patch) in patches)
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
        }

        // SceneManager's events, whose handlers let a mod act on every scene change without a patch or a component.
        static readonly FieldInfo[] SceneEvents = new[] { "sceneLoaded", "sceneUnloaded", "activeSceneChanged" }
            .Select(n => typeof(SceneManager).GetField(n, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            .Where(f => f != null && typeof(Delegate).IsAssignableFrom(f.FieldType)).ToArray();

        static IEnumerable<(FieldInfo, Delegate)> SceneHandlers(HashSet<Assembly> code)
        {
            foreach (var field in SceneEvents)
                if (field.GetValue(null) is Delegate all)
                    foreach (var d in all.GetInvocationList())
                        if (d.Method.DeclaringType != null && code.Contains(d.Method.DeclaringType.Assembly))
                            yield return (field, d);
        }

        static bool HasUpdate(Type type)
        {
            if (!typeof(MonoBehaviour).IsAssignableFrom(type)) return false;
            const BindingFlags own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (; type != null && type != typeof(BaseUnityPlugin); type = type.BaseType)
                if (type.GetMethod("Update", own) != null || type.GetMethod("LateUpdate", own) != null || type.GetMethod("FixedUpdate", own) != null)
                    return true;
            return false;
        }
    }
}
