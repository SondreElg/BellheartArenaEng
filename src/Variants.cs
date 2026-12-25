using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BellheartArena
{
    // A boss variant that its mod starts and runs itself, possibly moving the fight to another scene.
    internal sealed class Host
    {
        internal string Arena;
        internal Func<bool> Ready, Active;
        internal Action Start;
        // For mods whose own transition takes the hero into their arena (e.g., by an inventory item): used instead of travelling
        // to Room and calling Start. Returns false if the mod refused.
        internal Func<bool> Enter;
        // Set once the arena has ended the mod's session, while the mod's own flags may still say it is on.
        internal bool Finished;
        // Ends the mod's session at once. The mod restores its own copy of the trial data, so this must run before Restore.
        internal Action<string> Close;
    }

    // The "Host" part of a custom.json entry: how a mod runs its own fight, as "Namespace.Type.Member" names (see README).
#pragma warning disable CS0649 // Assigned by JSON deserialization.
    internal sealed class HostSpec
    {
        // Dream style: the arena travels to Room, waits for Ready, then calls Start. Item style: Enter moves the hero itself.
        public string Arena, Instance, Ready, Active, Start, Enter, Close, Victory;
        // Skip: the mod's own way out after its fight, replaced by the arena's return. Saves: the mod's own save writes.
        public string[] Skip, Saves;
    }
#pragma warning restore CS0649

    // A field, property or method of a loaded plugin, found by its full name.
    internal sealed class Hook
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        internal readonly PluginInfo Owner;
        readonly MemberInfo member;
        readonly MethodInfo[] methods;
        readonly Func<object> target;

        internal Hook(string path, PluginInfo[] plugins, string instance = null)
        {
            int dot = path.LastIndexOf('.');
            if (dot <= 0) throw new FormatException(path + " is not Namespace.Type.Member");
            var type = FindType(plugins, path.Substring(0, dot), out Owner)
                ?? throw new TypeLoadException("no loaded plugin has the type " + path.Substring(0, dot));
            string name = path.Substring(dot + 1);
            methods = type.GetMethods(Any).Where(m => m.Name == name).OrderBy(m => m.GetParameters().Length).ToArray();
            member = (MemberInfo)type.GetProperty(name, Any) ?? (MemberInfo)type.GetField(name, Any) ?? methods.FirstOrDefault()
                ?? throw new MissingMemberException(type.FullName, name);
            if (!IsStatic(member)) target = Locate(type, instance, plugins);
        }

        internal static Type FindType(PluginInfo[] plugins, string name, out PluginInfo owner)
        {
            foreach (var p in plugins)
                if (p.Instance.GetType().Assembly.GetType(name, false) is { } type)
                {
                    owner = p;
                    return type;
                }
            owner = null;
            return null;
        }

        static bool IsStatic(MemberInfo m) => m switch
        {
            FieldInfo f => f.IsStatic,
            PropertyInfo p => (p.GetGetMethod(true) ?? p.GetSetMethod(true)).IsStatic,
            MethodInfo mi => mi.IsStatic,
            _ => true
        };

        // Instance members are read from the Instance path if given, else from a static Instance member or the scene's object.
        static Func<object> Locate(Type type, string instance, PluginInfo[] plugins)
        {
            if (instance != null)
            {
                var hook = new Hook(instance, plugins);
                return () => hook.Get();
            }
            foreach (var name in new[] { "Instance", "instance", "_instance" })
            {
                if (type.GetProperty(name, Any) is { } p && (p.GetGetMethod(true)?.IsStatic ?? false)) return () => p.GetValue(null);
                if (type.GetField(name, Any) is { IsStatic: true } f) return () => f.GetValue(null);
            }
            if (typeof(UnityEngine.Object).IsAssignableFrom(type)) return () => UnityEngine.Object.FindAnyObjectByType(type);
            throw new MissingMemberException(type.FullName, "Instance (give one with \"Instance\")");
        }

        // Methods are called with the reason for string parameters and defaults elsewhere; returns null when the object is gone.
        internal object Get(string reason = "Bellheart Arena")
        {
            object owner = null;
            if (target != null)
            {
                owner = target();
                if (owner == null || owner is UnityEngine.Object o && !o) return null;
            }
            switch (member)
            {
                case FieldInfo f: return f.GetValue(owner);
                case PropertyInfo p: return p.GetValue(owner);
            }
            var method = (MethodInfo)member;
            var args = method.GetParameters().Select(p =>
                p.ParameterType == typeof(string) ? reason :
                p.HasDefaultValue ? p.DefaultValue :
                p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            return method.Invoke(owner, args);
        }

        internal bool Is() => Get() is true;

        internal void Patch(Harmony h, HarmonyMethod prefix = null, HarmonyMethod postfix = null)
        {
            var patched = methods.Length > 0 ? methods :
                member is PropertyInfo p && p.GetGetMethod(true) is { } getter ? new[] { getter } :
                throw new FormatException(member.Name + " is not a method");
            foreach (var m in patched) Arena.Patch(h, m, prefix, postfix);
        }
    }

    internal sealed partial class Arena
    {
        float hostSince;
        bool hostStarted, hostSeen;

        // Built-in descriptions of fights that mods add or start themselves (assets/bosses.json), for the mods that are loaded.
        // custom.json entries with the same name take precedence.
        List<Duel> LoadVariants(PluginInfo[] plugins, ICollection<Duel> custom)
        {
            var list = new List<Duel>();
            CustomEntry[] entries;
            try
            {
                using var stream = typeof(Arena).Assembly.GetManifestResourceStream("bosses.json");
                using var reader = new System.IO.StreamReader(stream);
                entries = JsonConvert.DeserializeObject<CustomEntry[]>(reader.ReadToEnd());
            }
            catch (Exception ex)
            {
                Logger.LogError($"Failed to read the built-in boss descriptions: {ex.Message}");
                return list;
            }
            var guids = new HashSet<string>(plugins.Select(p => p.Metadata.GUID));
            foreach (var entry in entries)
            {
                PluginInfo owner = null;
                if (entry.Host?.Active is string active)
                {
                    int dot = active.LastIndexOf('.');
                    if (dot < 0 || Hook.FindType(plugins, active.Substring(0, dot), out owner) == null) continue;
                }
                if (entry.Requires != null)
                {
                    if (!guids.Contains(entry.Requires)) continue;
                    owner = plugins.First(p => p.Metadata.GUID == entry.Requires);
                }
                if (owner == null || custom.Any(d => d.Name == entry.Name)) continue;
                try
                {
                    list.Add(Build(entry, plugins, string.IsNullOrEmpty(entry.Key) ? entry.Name : entry.Key));
                    Logger.LogInfo($"Boss fight from {owner.Metadata.Name}: {entry.Name}");
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"Boss fight from {owner.Metadata.Name} unavailable: {ex.Message}");
                }
            }
            return list;
        }
        // Builds the Host for a description. Dream style needs Start (and optionally Ready); item style needs Enter.
        static Host Hosting(HostSpec s, string room, string arena, PluginInfo[] plugins, out PluginInfo owner)
        {
            if (s.Active == null || (s.Start == null) == (s.Enter == null))
                throw new FormatException("Host needs Active and exactly one of Start or Enter");
            Hook Find(string path) => path == null ? null : new Hook(path, plugins, s.Instance);
            var active = Find(s.Active);
            owner = active.Owner;
            var ready = Find(s.Ready);
            var start = Find(s.Start);
            var enter = Find(s.Enter);
            var close = Find(s.Close);
            var victory = Find(s.Victory);
            var skip = (s.Skip ?? new string[0]).Select(Find).ToArray();
            var saves = (s.Saves ?? new string[0]).Select(Find).ToArray();
            var h = new Harmony(Id);
            victory?.Patch(h, postfix: new HarmonyMethod(typeof(Arena), nameof(HostVictory)));
            foreach (var hook in skip) hook.Patch(h, prefix: new HarmonyMethod(typeof(Arena), nameof(HostLeave)));
            foreach (var hook in saves) hook.Patch(h, prefix: new HarmonyMethod(typeof(Arena), nameof(SaveGate)));
            var host = new Host { Arena = arena };
            host.Active = () => !host.Finished && active.Is();
            if (enter != null)
                host.Enter = () =>
                {
                    host.Finished = false;
                    // A method without a result is taken to have started.
                    return enter.Get() is not false;
                };
            else
            {
                host.Ready = () => SceneManager.GetActiveScene().name == room && (ready == null || ready.Is());
                host.Start = () =>
                {
                    host.Finished = false;
                    start.Get();
                };
            }
            host.Close = reason =>
            {
                host.Finished = true;
                close?.Get(reason);
            };
            return host;
        }
        // Starts a hosted duel whose mod moves the hero itself; mirrors Travel.
        void EnterHost()
        {
            phase = Phase.Entering;
            arrived = false;
            gate = null;
            hostStarted = true;
            GM.OnFinishedEnteringScene += Arrived;
            GM.NextSceneWillActivate += SwitchData;
            Logger.LogInfo($"Entering {duel.FightRoom} / {duel.Name} through its mod");
            bool going = false;
            try { going = duel.Host.Enter(); }
            catch (Exception ex) { Logger.LogError($"{duel.Name}: the mod failed to start its fight: {ex}"); }
            if (going) return;
            Logger.LogWarning($"{duel.Name}: the mod did not start its fight; see its log lines above");
            GM.OnFinishedEnteringScene -= Arrived;
            GM.NextSceneWillActivate -= SwitchData;
            trial = null;
            heroCounters = null;
            Restore();
            phase = Phase.Outside;
            ResumeMods();
            Hero.RegainControl();
        }

        // The arena takes the hero home itself, so the mod's own way out (and its save there) is skipped during a trial.
        static bool HostLeave()
        {
            if (!self || self.phase == Phase.Outside || self.duel?.Host == null) return true;
            self.CloseHost("Bellheart Arena");
            return false;
        }

        static void HostVictory()
        {
            if (Fighting && self.duel.Host != null) self.End("Victory");
        }

        // The mod's own scene changes between its entrance and arena belong to the trial.
        bool HostTravel(string scene) =>
            (phase == Phase.Fighting || phase == Phase.Entering) && duel?.Host is { } host && (scene == host.Arena || scene == duel.Room) && host.Active();

        void TendHost()
        {
            var host = duel.Host;
            float now = Time.realtimeSinceStartup;
            if (hostSince == 0) hostSince = now;
            if (host.Active())
            {
                hostSeen = true;
                return;
            }
            if (hostSeen)
            {
                Logger.LogWarning($"{duel.Name}: the mod ended its fight without a win");
                End("Aborted");
            }
            // Let the hero land after arrival before the mod's kneel animation starts.
            else if (!hostStarted && host.Ready() && (Hero.cState.onGround || now - hostSince > 1.5f))
            {
                hostStarted = true;
                hostSince = now;
                Logger.LogInfo($"Starting {duel.Name}");
                host.Start();
            }
            else if (now - hostSince > 6)
            {
                Logger.LogWarning($"{duel.Name}: the mod did not start its fight; see its log lines above");
                End("Aborted");
            }
        }

        void CloseHost(string reason)
        {
            if (duel?.Host is not { } host) return;
            try
            {
                if (!host.Active()) return;
                host.Close(reason);
                Logger.LogInfo($"Ended {duel.Name} session ({reason})");
            }
            catch (Exception ex)
            {
                Logger.LogError($"Failed to end {duel.Name} session: {ex}");
            }
        }

        void ClearHost()
        {
            hostSince = 0;
            hostStarted = hostSeen = false;
        }
    }
}
