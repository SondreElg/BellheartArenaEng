using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using Mono.Cecil;
using Mono.Cecil.Cil;
using UnityEngine;

namespace BellheartArena
{
    // BepInEx loads only one plugin per GUID, so alternative builds of one mod (e.g., two difficulty versions) can't both be installed
    // normally. The arena lists the skipped builds as alternatives and loads one itself, only for the trials where it's chosen.
    internal sealed partial class Arena
    {
        List<BossMod> FindBuilds()
        {
            var list = new List<BossMod>();
            var loaded = Chainloader.PluginInfos.Values.Where(p => p.Instance).ToArray();
            var files = new HashSet<string>(loaded.Select(p => p.Location).Where(l => !string.IsNullOrEmpty(l)).Select(Path.GetFullPath),
                StringComparer.OrdinalIgnoreCase);
            var builds = new HashSet<Guid>(loaded.Select(p => p.Instance.GetType().Assembly.ManifestModule.ModuleVersionId));
            string[] paths;
            try { paths = Directory.GetFiles(Paths.PluginPath, "*.dll", SearchOption.AllDirectories); }
            catch (Exception ex)
            {
                Logger.LogWarning($"Could not list plugin files: {ex.Message}");
                return list;
            }
            foreach (var path in paths)
            {
                if (files.Contains(Path.GetFullPath(path))) continue;
                try
                {
                    using var def = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
                    // The same build copied into two folders adds nothing.
                    if (builds.Contains(def.MainModule.Mvid)) continue;
                    foreach (var type in def.MainModule.Types)
                    {
                        var tag = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == "BepInEx.BepInPlugin");
                        if (tag == null || tag.ConstructorArguments.Count < 2) continue;
                        var guid = tag.ConstructorArguments[0].Value as string;
                        var original = loaded.FirstOrDefault(p => p.Metadata.GUID == guid);
                        if (original == null || original.Instance == this) continue;
                        list.Add(new BossMod(guid, tag.ConstructorArguments[1].Value as string ?? guid, path) { Words = Literals(def) });
                        Logger.LogInfo($"Found another build of {original.Metadata.Name}: {Path.GetFileName(path)}");
                        break;
                    }
                }
                catch (BadImageFormatException) { }
                catch (Exception ex) { Logger.LogDebug($"Skipped {Path.GetFileName(path)}: {ex.Message}"); }
            }
            return list;
        }

        static HashSet<string> Literals(AssemblyDefinition def)
        {
            var words = new HashSet<string>();
            foreach (var type in def.MainModule.GetTypes())
                foreach (var method in type.Methods)
                {
                    if (!method.HasBody) continue;
                    foreach (var op in method.Body.Instructions)
                        if (op.OpCode.Code == Code.Ldstr && op.Operand is string s) words.Add(s);
                }
            return words;
        }

        void WakeBuild(BossMod m)
        {
            if (!m.Holder)
            {
                m.Code ??= LoadBuild(m.CopyPath);
                var type = m.Code.GetTypes().First(t => typeof(BaseUnityPlugin).IsAssignableFrom(t) &&
                    t.GetCustomAttributes(typeof(BepInPlugin), false).OfType<BepInPlugin>().Any(a => a.GUID == m.Guid));
                m.Holder = new GameObject("Bellheart Arena - " + m.File);
                DontDestroyOnLoad(m.Holder);
                // Inactive until the trial starts, so the plugin's Awake (where most mods apply their patches) runs only then.
                m.Holder.SetActive(false);
                m.Plugin = (Behaviour)m.Holder.AddComponent(type);
            }
            else
            {
                Restore(m.Dormant);
                m.Dormant.Clear();
            }
            m.Holder.SetActive(true);
        }

        void SleepBuild(BossMod m)
        {
            if (m.Holder) m.Holder.SetActive(false);
            m.Dormant.AddRange(TakePatches(new HashSet<Assembly> { m.Code }));
            Logger.LogInfo($"Stopped {m.Label} ({m.Dormant.Count} patches)");
        }

        // Unity and Mono tell loaded assemblies apart by name, so the second build gets a unique one.
        static Assembly LoadBuild(string path)
        {
            using var resolver = new DefaultAssemblyResolver();
            foreach (var dir in new[] { Path.GetDirectoryName(path), Paths.PluginPath, Paths.BepInExAssemblyDirectory, Paths.ManagedPath })
                resolver.AddSearchDirectory(dir);
            using var def = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = resolver, InMemory = true, ReadingMode = ReadingMode.Immediate });
            def.Name.Name += "-Bellheart-" + Path.GetFileNameWithoutExtension(path);
            def.Name.PublicKey = new byte[0];
            def.Name.HasPublicKey = false;
            def.MainModule.Name = def.Name.Name + ".dll";
            using var stream = new MemoryStream();
            def.Write(stream);
            return Assembly.Load(stream.ToArray());
        }
    }
}
