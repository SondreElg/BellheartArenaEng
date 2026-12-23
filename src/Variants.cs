using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using HarmonyLib;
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
        // Ends the mod's session at once. The mod restores its own copy of the trial data, so this must run before Restore.
        internal Action<string> Close;
    }

    internal sealed partial class Arena
    {
        float hostSince;
        bool hostStarted, hostSeen;

        // Variants are added only for mods with a known way to start them; others can be declared in BellheartArena.custom.json.
        List<Duel> LoadVariants(PluginInfo[] plugins)
        {
            var list = new List<Duel>();
            foreach (var info in plugins)
            {
                try
                {
                    var duel = AnySilkBossDream(info);
                    if (duel == null) continue;
                    list.Add(duel);
                    Logger.LogInfo($"Boss variant from {info.Metadata.Name}: {duel.Name}");
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"Boss variant from {info.Metadata.Name} unavailable: {ex.Message}");
                }
            }
            return list;
        }

        // AnySilkBoss starts its dream version when Elegy of the Deep is played in Cradle_03_Destroyed. It then moves to
        // Cradle_03 in memory mode with its own snapshot of the player data, and walks back to the entrance after the win.
        Duel AnySilkBossDream(PluginInfo info)
        {
            var type = info.Instance.GetType().Assembly.GetType("AnySilkBoss.Source.Managers.MemoryManager", false);
            if (type == null) return null;
            const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MemberInfo Need(MemberInfo m, string name) => m ?? throw new MissingMemberException(type.Name, name);
            var instance = (PropertyInfo)Need(type.GetProperty("Instance", any), "Instance");
            var active = (PropertyInfo)Need(type.GetProperty("Protected", any), "Protected");
            var entrance = (FieldInfo)Need(type.GetField("_atEntrance", any), "_atEntrance");
            var enter = (MethodInfo)Need(type.GetMethod("Enter", any, null, Type.EmptyTypes, null), "Enter");
            var close = (MethodInfo)Need(type.GetMethod("Close", any, null, new[] { typeof(string) }, null), "Close");
            var victory = (MethodInfo)Need(type.GetMethod("BeginVictory", any), "BeginVictory");
            var menuSave = (MethodInfo)Need(type.GetMethod("SaveForMenu", any), "SaveForMenu");
            var h = new Harmony(Id);
            h.Patch(victory, postfix: new HarmonyMethod(typeof(Arena), nameof(HostVictory)));
            // The mod writes its pre-dream copy to the save slot on quitting to the menu, asynchronously. During a trial that
            // copy is trial data and could land after the arena has handed back the real save, so the trial save guard applies.
            h.Patch(menuSave, prefix: new HarmonyMethod(typeof(Arena), nameof(SaveGate)));
            const string room = "Cradle_03_Destroyed";
            Component Manager() => instance.GetValue(null) as Component;
            var basis = Array.Find(Duel.All, d => d.Room == "Cradle_03");
            return new Duel(3, "Grand Mother Silk (Dream)", room, 49.7f, 133.6f, "Silk Boss", p => basis?.Setup(p))
            {
                Tag = "Mod",
                Requires = info.Metadata.GUID,
                Variant = "AnySilkBoss Dream",
                Host = new Host
                {
                    Arena = "Cradle_03",
                    Ready = () => Manager() is { } m && m && (bool)entrance.GetValue(m) && SceneManager.GetActiveScene().name == room,
                    Active = () => (bool)active.GetValue(null),
                    Start = () => enter.Invoke(Manager(), null),
                    Close = reason => close.Invoke(Manager(), new object[] { reason })
                }
            };
        }

        static void HostVictory()
        {
            if (Fighting && self.duel.Host != null) self.End("Victory");
        }

        // The mod's own scene changes between its entrance and arena belong to the trial.
        bool HostTravel(string scene) =>
            phase == Phase.Fighting && duel?.Host is { } host && (scene == host.Arena || scene == duel.Room) && host.Active();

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
