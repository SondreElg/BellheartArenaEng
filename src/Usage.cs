using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace BellheartArena
{
    // How a plugin's code uses text: every string literal, and the ones it uses to recognise objects and scenes by name.
    // Mods name many things that aren't what they modify, such as config choices, sounds or assets borrowed from other fights,
    // so only a literal that is compared with a name, or used to look an object up, counts as the mod picking out that object.
    internal sealed class Usage
    {
        enum Way { Exact, Prefix, Part }

        internal readonly HashSet<string> Literals = new HashSet<string>();
        readonly List<(string text, Way way)> names = new List<(string, Way)>();

        internal static Usage Read(AssemblyDefinition def)
        {
            var usage = new Usage();
            foreach (var type in def.MainModule.GetTypes())
                foreach (var method in type.Methods)
                {
                    if (!method.HasBody) continue;
                    try { usage.Scan(method); }
                    catch (Exception) { }
                }
            return usage;
        }

        // For code that can't be read with Cecil: every literal counts as a name.
        internal static Usage FromLiterals(IEnumerable<string> literals)
        {
            var usage = new Usage();
            foreach (var text in literals)
            {
                usage.Literals.Add(text);
                usage.names.Add((text, Way.Exact));
            }
            return usage;
        }

        void Scan(MethodDefinition method)
        {
            var body = method.Body;
            // Locals that hold a name, e.g. for a switch on an object's name.
            var named = new HashSet<VariableDefinition>();
            foreach (var op in body.Instructions)
            {
                if (Stored(op, body) is VariableDefinition local && op.Previous != null && IsName(op.Previous, method, named))
                    named.Add(local);
                if (op.OpCode.Code != Code.Ldstr || !(op.Operand is string text) || text.Length == 0) continue;
                Literals.Add(text);
                var next = op.Next;
                // Skip a StringComparison or bool argument after the text.
                while (next != null && next.OpCode.Code >= Code.Ldc_I4_M1 && next.OpCode.Code <= Code.Ldc_I4) next = next.Next;
                if (next == null || (next.OpCode.Code != Code.Call && next.OpCode.Code != Code.Callvirt) || !(next.Operand is MethodReference call))
                    continue;
                if (call.Name.StartsWith("Find", StringComparison.Ordinal) && call.Parameters.Count > 0 &&
                    call.Parameters[call.Parameters.Count - 1].ParameterType.FullName == "System.String")
                {
                    // A lookup by name or by path, such as GameObject.Find("Boss Scene/Silk Boss") or transform.Find("Phantom").
                    foreach (var part in text.Split('/'))
                        if (part.Length > 0) names.Add((part, Way.Exact));
                    continue;
                }
                if (call.DeclaringType.FullName != "System.String" || op.Previous == null || !IsName(op.Previous, method, named)) continue;
                switch (call.Name)
                {
                    case "op_Equality": case "op_Inequality": case "Equals": names.Add((text, Way.Exact)); break;
                    case "StartsWith": names.Add((text, Way.Prefix)); break;
                    case "Contains": case "EndsWith": names.Add((text, Way.Part)); break;
                }
            }
        }

        // Whether the code recognises an object named like this; the arena's boss names are prefixes of the objects' names.
        internal bool Names(string boss) => names.Any(n => Matches(n.text, n.way, boss));

        static bool Matches(string text, Way way, string boss)
        {
            const StringComparison any = StringComparison.OrdinalIgnoreCase;
            // Partial names count only when they are long enough not to be a generic word such as "Boss".
            switch (way)
            {
                case Way.Prefix: return boss.StartsWith(text, any) && (text.Length >= 5 || text.Length == boss.Length);
                case Way.Part: return text.Length >= 5 && boss.IndexOf(text, any) >= 0;
            }
            if (text.Equals(boss, any)) return true;
            // "Dancer A" is one of the objects behind the boss name "Dancer"; "phantom_dragoon_antic" is a part of the Phantom, not her.
            return text.StartsWith(boss, any) && (text[boss.Length] == ' ' || text[boss.Length] == '(');
        }

        static VariableDefinition Stored(Instruction op, MethodBody body)
        {
            switch (op.OpCode.Code)
            {
                case Code.Stloc_0: return body.Variables.Count > 0 ? body.Variables[0] : null;
                case Code.Stloc_1: return body.Variables.Count > 1 ? body.Variables[1] : null;
                case Code.Stloc_2: return body.Variables.Count > 2 ? body.Variables[2] : null;
                case Code.Stloc_3: return body.Variables.Count > 3 ? body.Variables[3] : null;
                case Code.Stloc_S: case Code.Stloc: return op.Operand as VariableDefinition;
            }
            return null;
        }

        // A value that is a name: an object's or scene's name, a local holding one, or a text parameter of a helper.
        static bool IsName(Instruction op, MethodDefinition method, HashSet<VariableDefinition> named)
        {
            switch (op.OpCode.Code)
            {
                case Code.Call: case Code.Callvirt:
                    return op.Operand is MethodReference m && (m.Name == "get_name" || m.Name == "get_Name" && IsUnity(m.DeclaringType));
                case Code.Ldloc_0: case Code.Ldloc_1: case Code.Ldloc_2: case Code.Ldloc_3:
                    int i = op.OpCode.Code - Code.Ldloc_0;
                    return i < method.Body.Variables.Count && named.Contains(method.Body.Variables[i]);
                case Code.Ldloc_S: case Code.Ldloc:
                    return op.Operand is VariableDefinition v && named.Contains(v);
                case Code.Ldarg_0: case Code.Ldarg_1: case Code.Ldarg_2: case Code.Ldarg_3:
                    int n = op.OpCode.Code - Code.Ldarg_0 - (method.HasThis ? 1 : 0);
                    return n >= 0 && n < method.Parameters.Count && Text(method.Parameters[n]);
                case Code.Ldarg_S: case Code.Ldarg:
                    return op.Operand is ParameterDefinition p && Text(p);
            }
            return false;
        }

        static bool Text(ParameterDefinition p) => p.ParameterType.FullName == "System.String";
        static bool IsUnity(TypeReference t) => t.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal);
    }
}
