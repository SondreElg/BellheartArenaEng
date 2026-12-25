using System;
using System.Linq;
using HarmonyLib;
using Binding = BossSequenceController.ChallengeBindings;

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        internal const Binding AllLocks = Binding.Shell | Binding.Charms | Binding.Soul | Binding.Nail;
        static readonly Binding[] Locks = { Binding.Shell, Binding.Charms, Binding.Soul, Binding.Nail };
        Binding bindings;
        bool trialActive;
        bool Bound(Binding kind) => (bindings & kind) != 0;

        void PrepareBindings(PlayerData p)
        {
            if (Bound(Binding.Shell))
            {
                p.maxHealthBase = Math.Min(p.maxHealthBase, 5);
                p.maxHealth = Math.Min(p.maxHealth, 5);
            }
            if (Bound(Binding.Soul)) p.silkMax = Math.Min(p.silkMax, 9);
            // Both base needle damage and some bosses' damage multipliers read nailUpgrades. Reset only on the trial copy.
            if (Bound(Binding.Nail)) p.nailUpgrades = 0;
            if (!Bound(Binding.Charms)) return;

            // Modify only the trial copy, including extra slots. Keep red tools, Silk Skills, and their slot positions intact.
            var slots = p.ToolEquips.GetData(p.CurrentCrestID).Slots;
            if (slots != null)
                for (int i = 0; i < slots.Count; i++) slots[i] = WithoutPassive(slots[i]);
            foreach (var pair in p.ExtraToolEquips.Enumerate().ToArray())
                p.ExtraToolEquips.SetData(pair.Key, WithoutPassive(pair.Value));
        }

        static ToolCrestsData.SlotData WithoutPassive(ToolCrestsData.SlotData slot)
        {
            if (string.IsNullOrEmpty(slot.EquippedTool)) return slot;
            var tool = ToolItemManager.GetToolByName(slot.EquippedTool);
            if (tool && tool.Type is ToolItemType.Blue or ToolItemType.Yellow)
                slot.EquippedTool = null;
            return slot;
        }

        // Spool Extender adds silk on top of the base value, so clamp the final capacity too.
        static void SilkCapacity(PlayerData __instance, ref int __result)
        {
            if (self && self.trialActive && self.Bound(Binding.Soul) && __instance == GM.playerData)
                __result = Math.Min(__result, 9);
        }

        // Mods like AlwaysCompass can force IsEquipped true without an equipped slot.
        // Override both getters while the Tools binding is active in a trial without changing other mods' configs.
        static void CheckPassive(ToolItem __instance, ref bool __result)
        {
            if (__result && self && self.trialActive && self.Bound(Binding.Charms) && __instance &&
                __instance.Type is ToolItemType.Blue or ToolItemType.Yellow) __result = false;
        }

        static void CheckStatus(ToolItem ___tool, ref bool __result) => CheckPassive(___tool, ref __result);

        static void InstallBindings(Harmony h)
        {
            Patch(h, AccessTools.PropertyGetter(typeof(PlayerData), nameof(PlayerData.CurrentSilkMax)),
                postfix: new HarmonyMethod(typeof(Arena), nameof(SilkCapacity)));
            Patch(h, AccessTools.PropertyGetter(typeof(ToolItem), "IsEquipped"),
                postfix: new HarmonyMethod(typeof(Arena), nameof(CheckPassive)));
            Patch(h, AccessTools.PropertyGetter(typeof(ToolItemManager.ToolStatus), "IsEquipped"),
                postfix: new HarmonyMethod(typeof(Arena), nameof(CheckStatus)));
        }
    }
}
