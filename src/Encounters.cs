using System.Collections;
using System.Linq;
using UnityEngine;

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        // Greymoor hosts two encounters in the same scene; vanilla also checks entry direction and caravan state.
        static bool ChooseGreymoor(string ___sceneNameToLoad, ref bool ___loadAlt, ref bool __result)
        {
            if (!self || self.phase != Phase.Entering || self.duel.Room != "Greymoor_08") return true;
            switch (___sceneNameToLoad)
            {
                case "Greymoor_08_boss": __result = self.duel.Act == 1; break;
                case "Greymoor_08_mapper": __result = self.duel.Act == 2; break;
                case "Greymoor_08_caravan": __result = false; break;
                default: return true;
            }
            ___loadAlt = false;
            return false;
        }
        // Modify only the loaded trial instance. Locate the wave containing the boss to keep its doors, camera,
        // and intro intact while skipping earlier waves without faking kills or advancing quests.
        static void BossWave(BattleScene __instance)
        {
            if (!self || self.phase != Phase.Entering || __instance.waves.Count < 2) return;
            var d = self.duel;
            if (d.Room is not ("Dust_Chef" or "Slab_16b" or "Shadow_18" or "Room_CrowCourt_02"
                or "Bay_01" or "Bay_Cave_11" or "Bay_Fort_08")) return;
            var waves = __instance.waves;
            int n = waves.FindIndex(w => w.transform.Find(d.Target));
            if (n <= 0) return;
            for (int i = 0; i < n; i++) waves[i].gameObject.SetActive(false);
            waves.RemoveRange(0, n);
            self.Logger.LogInfo($"Skipped {n} waves / {d.Room} / {waves[0].name}");
        }
        static bool QueenIntro(BattleScene __instance)
        {
            if (!self || self.phase is not (Phase.Entering or Phase.Fighting)
                || self.duel.Room != "Memory_Ant_Queen" || __instance.gameObject.scene.name != self.duel.Room) return true;
            __instance.LockInBattle();
            return false;
        }
        static void HideVineMask(string name)
        {
            // Trials spawn inside the vines; hide the foreground mask that normally fades when breaking them while keeping bounds.
            var vines = GameObject.Find(name);
            if (vines) vines.transform.Find("Mask")?.gameObject.SetActive(false);
        }
        PlayMakerFSM intro;
        void SkipIntro()
        {
            if (!intro) return;
            if (duel.Room == "Bone_East_08" && intro.ActiveStateName is "Remeet Ready" or "Rematch Ready")
            {
                // Both fights share the lava arena; dropping onto the safe platform skips the mid-air trigger zone.
                intro.SendEvent(duel.Act == 1 ? "ENTER" : "BATTLE START");
                intro = null;
            }
            else if (duel.Room == "Coral_39" && intro.ActiveStateName == "Refight Ready")
            {
                intro.SendEvent("WAKE");
                intro = null;
            }
            else if (duel.Room == "Shellwood_22" && intro.ActiveStateName == "Rest Idle")
            {
                intro.SetState("Accept");
                intro = null;
            }
            else if (duel.Room == "Library_09" && intro.ActiveStateName == "Dormant")
            {
                // Entering via a temporary gate can trigger the remeet event before Garmond's controller is ready.
                intro.SendEvent("CITADEL REMEET");
            }
            else if (duel.Room == "Library_09" && intro.ActiveStateName == "Cit NPC")
            {
                intro.SendEvent("BATTLE START");
                intro = null;
            }
            else if (duel.Room == "Greymoor_08" && intro.ActiveStateName == "Idle" && finale && finale.ActiveStateName == "Idle")
            {
                intro.SetState("Start Battle");
                intro = null;
            }
            else if (duel.Room == "Peak_07" && finale && finale.ActiveStateName == "Dormant"
                && intro.ActiveStateName is "Snow Sleep" or "Meet Ready" or "Sitting Asleep" or "Sitting Awake")
            {
                intro.SetState("Battle Start");
                intro = null;
            }
            else if (duel.Room == "Ward_02" && intro.ActiveStateName is "Arena Start" or "Encountered Start" or "Boss Title")
            {
                intro.SetState("P3 Pause");
                intro = null;
            }
            else if (duel.Room == "Memory_Ant_Queen" && intro.ActiveStateName is "Challenge Pause" or "Battle Roar Antic" or "Battle Dance")
            {
                // Once the challenge animation finishes, jump straight to the boss leaping into the foreground, skipping background-dance adds.
                var battle = intro.transform.parent.GetComponentInChildren<BattleScene>();
                if (battle) battle.LockInBattle();
                intro.SetState("Launch In Antic");
                intro = null;
            }
        }
        static bool Finished(string room, string state) => room switch
        {
            "Cradle_03" => state is "Death Hit" or "Death Type" or "Start Death Sequence" or "Start Death Sequence Curse",
            "Abyss_Cocoon" => state == "Allow Death",
            "Bay_Island_Basement" => state is "Death Hit" or "Death Steam" or "Dead",
            "Bellway_Centipede_Arena" => state is "Wait For Both Left" or "Death Head Antic",
            "Belltown_Shrine" or "Slab_10b" => state is "Can Bind" or "Final Bind Burst",
            "Belltown_08" => state is "Final Hit" or "Body Burn" or "Core Explode",
            "Cog_Dancers" or "Clover_10" => state is "Final Kill" or "Final Kill Pause" or "End",
            "Greymoor_08" => state is "Defeat Start" or "Defeat Fall" or "Defeat Land" or "Defeat End",
            "Bay_01" or "Bay_Treasure_Island" => state == "Die",
            "Peak_07" => state is "Set Defeated" or "Recover" or "Recover End 2",
            "Library_09" => state is "Death Hit" or "Death Air" or "Death NPC",
            "Ward_02" => state is "Death Steam" or "Death Explode",
            _ => false
        };
        void ConfigureEncounter()
        {
            finale = null;
            intro = null;
            void SetController(string owner, string state)
            {
                var obj = GameObject.Find(owner);
                if (obj) obj.LocateMyFSM("Control")?.SetState(state);
            }
            switch (duel.Room)
            {
                case "Bone_East_08":
                    intro = GameObject.Find(duel.Act == 1 ? "Boss Scene" : duel.Target)?.LocateMyFSM("Control");
                    break;
                case "Coral_39":
                case "Shellwood_22":
                    intro = GameObject.Find(duel.Target)?.LocateMyFSM("Control");
                    break;
                case "Ward_02":
                    intro = finale = GameObject.Find("Boss Scene")?.LocateMyFSM("Control");
                    break;
                case "Memory_Ant_Queen":
                    intro = GameObject.Find("Hunter Queen Boss")?.LocateMyFSM("Control");
                    break;
                case "Bay_Treasure_Island":
                    finale = GameObject.Find("Bay Pirate Boss")?.LocateMyFSM("Death Check");
                    break;
                case "Library_09":
                    intro = finale = GameObject.Find("Garmond Fighter")?.LocateMyFSM("Control");
                    break;
                case "Cradle_03":
                    finale = GameObject.Find("Silk Boss")?.LocateMyFSM("Phase Control");
                    break;
                case "Abyss_Cocoon":
                    finale = GameObject.Find("Lost Lace Boss")?.LocateMyFSM("Death Control");
                    break;
                case "Bay_Island_Basement":
                    finale = GameObject.Find("Head")?.LocateMyFSM("Control");
                    break;
                case "Bellway_Centipede_Arena":
                    finale = GameObject.Find("Centipede Control")?.LocateMyFSM("Control");
                    break;
                case "Belltown_Shrine":
                case "Slab_10b":
                    finale = GameObject.Find(duel.Target)?.LocateMyFSM("Control");
                    break;
                case "Cog_Dancers":
                case "Clover_10":
                    finale = GameObject.Find("Dancer Control")?.LocateMyFSM("Control");
                    break;
                case "Belltown_08":
                    finale = GameObject.Find("Wisp Pyre Effigy")?.LocateMyFSM("Summon Control");
                    break;
                case "Shellwood_18":
                    var controller = GameObject.Find("Boss Scene")?.LocateMyFSM("Battle Control");
                    if (controller && controller.ActiveStateName is "Idle" or "Start Tension")
                        controller.SendEvent("ENTER");
                    break;
                case "Peak_07":
                    SetController("Pinstress Control", "Pinstress");
                    finale = GameObject.Find("Pinstress Boss")?.LocateMyFSM("Control");
                    intro = GameObject.Find("NPC")?.LocateMyFSM("NPC Control");
                    break;
                case "Library_13" when duel.Act == 3:
                    SetController("Grand Stage Scene", "Trobbio Ready 2");
                    break;
                case "Greymoor_08" when duel.Act == 2:
                    var mapper = GameObject.Find("Mapper Spar NPC");
                    // Sparring should not remove Shakra from earlier locations; in 1.1.33339 this action also lacks the seenBool parameter.
                    if (mapper)
                    {
                        foreach (var action in mapper.GetComponents<PlayMakerFSM>()
                            .SelectMany(f => f.FsmStates).SelectMany(s => s.Actions)
                            .OfType<HutongGames.PlayMaker.Actions.CallMethodProper>())
                            if (action.methodName.Value == "MapperLeavePreviousLocations") action.Enabled = false;
                    }
                    intro = mapper?.LocateMyFSM("Dialogue");
                    intro?.SendEvent("MAPPER CALL");
                    finale = mapper?.LocateMyFSM("Attack Enemies");
                    break;
                case "Weave_03":
                    HideVineMask("Moss Vine Cluster (2)");
                    var twins = GameObject.Find("Boss Scene")?.GetComponent<BattleScene>();
                    if (twins && twins.currentEnemies == 0) twins.StartBattle();
                    break;
                case "Coral_11":
                    var drillers = GameObject.Find("Boss Scene")?.LocateMyFSM("Control");
                    if (drillers && drillers.ActiveStateName == "Restart Ready") drillers.SendEvent("ENTER");
                    break;
                case "Tut_03":
                case "Coral_27":
                case "Slab_16b":
                case "Shadow_18":
                case "Bay_01":
                case "Bay_Cave_11":
                case "Bay_Fort_08":
                    if (duel.Room == "Tut_03")
                    {
                        HideVineMask("Moss Vine Cluster");
                        HideVineMask("Moss Vine Cluster (1)");
                    }
                    var arena = FindObjectsByType<BattleScene>(FindObjectsSortMode.None)
                        .FirstOrDefault(f => f.waves.Any(w => w.transform.Find(duel.Target)));
                    // The fort trigger starts disabled and normally only notifies the arena after picking up the crest.
                    if (arena && arena.currentEnemies == 0 && (duel.Room is "Bay_Fort_08" or "Tut_03" || arena.GetComponent<Collider2D>()?.enabled != false))
                        arena.StartBattle();
                    if (duel.Room == "Bay_01") finale = GameObject.Find("Bay Pirate Boss")?.LocateMyFSM("Death Check");
                    break;
                case "Bone_Steel_Servant":
                    var fight = FindObjectsByType<BattleScene>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .FirstOrDefault(f => f.gameObject.scene.name == duel.Room && f.name == "Battle Scene");
                    if (!fight) break;
                    // The story controller disables the whole group when checking Steel Soul quest state.
                    // Keep only this battle and its waves, reusing vanilla StartBattle.
                    fight.transform.SetParent(null, true);
                    fight.gameObject.SetActive(true);
                    StartCoroutine(StartSummon(fight));
                    break;
            }
        }
        IEnumerator StartSummon(BattleScene fight)
        {
            // BattleScene resets its waves during the first two frames after activation.
            for (int i = 0; i < 3; i++) yield return null;
            if (!Fighting || !fight) yield break;
            fight.StartBattle();
            for (int i = 0; i < 120 && Fighting && fight; i++)
            {
                yield return null;
                var boss = GameObject.Find("Abyss Mass")?.LocateMyFSM("Control");
                if (boss && boss.ActiveStateName == "Dormant")
                {
                    boss.SendEvent("WAKE");
                    yield break;
                }
            }
        }

        // Bosses that mods copy from another room can keep that room's ConstrainPosition, which would pull them out of this one.
        // Limits that exclude where the boss stands before their first clamp can't belong to this room.
        static bool ForeignLimits(ConstrainPosition __instance)
        {
            if (!self || self.phase is not (Phase.Entering or Phase.Fighting) || self.duel?.Tag != "Mod" ||
                !__instance.name.StartsWith(self.duel.Target)) return true;
            var p = __instance.localSpace ? __instance.transform.localPosition : __instance.transform.position;
            if ((!__instance.constrainX || (p.x >= __instance.xMin && p.x <= __instance.xMax)) &&
                (!__instance.constrainY || (p.y >= __instance.yMin && p.y <= __instance.yMax))) return true;
            __instance.enabled = false;
            self.Logger.LogInfo($"Lifted another room's position limits from {__instance.name}");
            return false;
        }

        static void Died(HealthManager __instance, bool __runOriginal)
        {
            // Hosted variants are won when their mod starts its victory sequence (see HostVictory).
            if (!Fighting || self.duel.Host != null) return;
            var d = self.duel;
            if (!__runOriginal)
            {
                // Another mod cancelled the boss's death, likely to start an added phase.
                if (__instance.name.StartsWith(d.Target) && self.result == null) self.DeferVictory();
                return;
            }
            if (d.Room == "Clover_10")
            {
                // Clover Dancers only kill one partner at the end while the other receives FADE AWAY; the slain partner's local FSM disables.
                // Phase 1 only staggers (isDead stays false). Cogwork Dancers still follow the full dual-kill sequence.
                if (__instance.name is not ("Dancer A" or "Dancer B") || !__instance.isDead ||
                    !self.finale || self.finale.ActiveStateName != "Dancer Death") return;
            }
            else if (d.Room == "Weave_03")
            {
                if (!__instance.isDead || !__instance.name.StartsWith(d.Target) ||
                    FindObjectsByType<HealthManager>(FindObjectsSortMode.None)
                    .Any(m => m != __instance && !m.isDead && m.name.StartsWith(d.Target))) return;
            }
            else if (d.Standalone)
            {
                // Custom bosses have no known finale controller; mods often spawn them as "(Clone)" copies.
                if (!__instance.name.StartsWith(d.Target) || (!__instance.isDead && __instance.hp > 0)) return;
            }
            else
            {
                // Match the main boss object exactly so spikes, bubbles, clones, or wave adds do not count as the boss.
                if (__instance.name != d.Target) return;
                bool specialDeath = d.Target is "Bone Flyer Giant" or "Phantom" or "Lace Boss2 New"
                    or "Trobbio" or "Tormented Trobbio" or "Flower Queen Boss" or "Blue Angel";
                // After an added phase, special-death bosses may never set isDead, so a later zero-HP death counts too.
                if (!__instance.isDead && !((specialDeath || self.deathDeferred) && __instance.hp <= 0)) return;
            }
            self.End("Victory");
        }
    }
}
