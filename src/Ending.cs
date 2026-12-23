using GlobalEnums;
using HutongGames.PlayMaker;
using UnityEngine;
#if ARENA_PROBE
using System.Linq;
#endif

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        // Bosses often destroy their combat object on defeat while a separate corpse/FX object plays steam, bursts, landing, and exit.
        GameObject endingActor;
        tk2dSpriteAnimator endingAnimation;
        PlayMakerFSM endingControl;
        MeshRenderer hiddenHero;
        float elapsed, sinceResult, defeatEndsAt, lastMotion, veil, revealAt;
        const float DefeatFade = .65f;
        bool fading, watchingCorpse;
        // Mods that add phases (e.g., Blueblood Phase 2) can skip the boss's death action and later restore its HP.
        // Their transitions can also set vanilla win flags or finale states at varying times (e.g., only when dialogue plays),
        // so after a cancelled death, no signal counts until the boss has come back and is down again.
        HealthManager bossHealth;
        bool deathDeferred, bossRevived;

        static void DeathAction(FsmStateAction __instance, bool __runOriginal)
        {
            if (!__runOriginal && Fighting && self.result == null && self.finale && __instance.Fsm == self.finale.Fsm)
                self.DeferVictory();
        }

        void DeferVictory()
        {
            if (!deathDeferred) Logger.LogInfo("Boss death was cancelled by another mod; waiting for its next phase");
            deathDeferred = true;
            bossRevived = false;
        }

        bool BossDown()
        {
            if (!bossHealth) bossHealth = GameObject.Find(duel.Target)?.GetComponent<HealthManager>();
            return !bossHealth || bossHealth.hp <= 0 || bossHealth.isDead;
        }

        // Polled every frame so a revival is seen even when no victory signal fires during the transition.
        void WatchRevival()
        {
            if (!deathDeferred || bossRevived || BossDown()) return;
            bossRevived = true;
            Logger.LogInfo("Boss returned for another phase");
        }

        bool VictoryHeld()
        {
            if (!deathDeferred) return false;
            WatchRevival();
            return !bossRevived || !BossDown();
        }

        static void DeathActor(EnemyDeathEffects __instance, GameObject __result)
        {
            if (!Fighting || !__result || !__instance || (self.result != null && self.result != "Victory") ||
                (self.deathDeferred && !self.bossRevived)) return;
            string name = __instance.name;
            var d = self.duel;
            if (name == d.Target || ((d.Standalone || d.Room is "Weave_03" or "Clover_10" or "Cog_Dancers") && name.StartsWith(d.Target)))
                self.WatchActor(__result, true);
        }

        void WatchActor(GameObject actor, bool corpse = false)
        {
            watchingCorpse = corpse;
            endingActor = actor;
            if (!actor) return;
            endingControl = actor.LocateMyFSM("Control") ?? actor.GetComponent<PlayMakerFSM>();
            endingAnimation = actor.GetComponent<tk2dSpriteAnimator>();
        }

        void ClearEnding()
        {
            if (hiddenHero) hiddenHero.forceRenderingOff = false;
            hiddenHero = null;
            endingAnimation = null;
            endingActor = null;
            endingControl = null;
            bossHealth = null;
            deathDeferred = bossRevived = false;
            ClearHost();
            elapsed = sinceResult = defeatEndsAt = lastMotion = veil = revealAt = 0;
            fading = watchingCorpse = false;
        }

        void End(string message)
        {
            if (!Fighting || result != null || (message == "Victory" && VictoryHeld())) return;
            result = message;
            if (message == "Victory" && deathDeferred) Logger.LogInfo("Boss defeated after its added phase");
            if (message == "Victory")
            {
                RecordVictory();
                if (!endingActor) WatchActor(GameObject.Find(duel.Target));
            }
            GM.playerData.disableInventory = true;
            Hero.SetDamageMode(DamageMode.NO_DAMAGE);
#if ARENA_PROBE
            if (testing && args.Contains("-trace-ending")) StartCoroutine(TraceEnding());
#endif
        }

        bool MotionPending(string state)
        {
            if (endingAnimation && endingAnimation.Playing && endingAnimation.CurrentClip is { } clip &&
                (clip.wrapMode == tk2dSpriteAnimationClip.WrapMode.Once ||
                 clip.wrapMode == tk2dSpriteAnimationClip.WrapMode.LoopSection && endingAnimation.CurrentFrame < clip.loopStart))
                return true;
            // Looping animations can still belong to an exit sequence (e.g., waiting after landing to jump away).
            // Only track the spawned death actor so idle or combat loops on the boss body are not treated as an outro.
            if (!watchingCorpse || !endingControl || !endingControl.isActiveAndEnabled ||
                state is "End Pause" or "Jump Away" or "Idle" or "End") return false;
            var current = endingControl.Fsm.ActiveState;
            if (current != null)
                foreach (var transition in current.Transitions)
                    if (transition.EventName is "FINISHED" or "LAND" or "ANIM END" or "LANDED") return true;
            return false;
        }

        bool VictoryFinished()
        {
            // A hosted variant's mod plays its own ending (e.g., a bind and the walk back to its entrance); wait unless it stalls.
            if (duel.Host != null && duel.Host.Active()) return sinceResult > 30 || (elapsed > .4f && TogglePressed);
            // Use scaled game time so hitstop/slowmo do not eat animation time; story branches can also wait forever for input.
            if (sinceResult > 18 || elapsed >= 12 || (elapsed > .4f && TogglePressed)) return true;
            var state = endingControl ? endingControl.ActiveStateName : "";
            var scene = finale ? finale.ActiveStateName : "";
            bool present = endingActor && endingActor.activeInHierarchy;
            if (present && MotionPending(state)) lastMotion = elapsed;
            if (elapsed < lastMotion + .65f) return false;
            switch (duel.Room)
            {
                // These two encounters have a full burrow or leap-away animation after bursting.
                case "Bone_05":
                    return watchingCorpse ? !present || state is "End Pause" or "End" : elapsed >= 8;
                case "Bone_East_12":
                    return watchingCorpse ? !present || state is "Jump Away" or "End" : elapsed >= 8;
                case "Cog_Dancers":
                    return (scene == "End" && elapsed > 1.35f) || elapsed > 5;
                case "Cradle_03":
                    // After landing, vanilla waits for player input to trigger the main story ending.
                    return (scene == "Disappear" && elapsed > 4.3f) || elapsed > 7;
            }
            if ((present && state is "Steam" or "Stagger" or "Submerge" or "Air" or "Air 2" or "Death Steam") ||
                scene is "Death Steam" or "Defeat Fall" or "Death Air" or "Final Kill Pause" or "Death Head Antic")
                return false;
            if (scene is "Can Bind" or "Recover End 2" or "Defeat End" or "Death NPC" or "End")
                return elapsed >= 1.6f;
            if (watchingCorpse && (!present || state is "Blow" or "End" or "Idle"))
                return elapsed >= 1.6f && elapsed >= lastMotion + 1.45f;
            // Some scenes use pure particles or independent story controllers without readable animator exit events.
            return elapsed >= 5.4f;
        }

        // Play only the game's memory defeat sequence; the real Die coroutine spawns a cocoon, clears rosaries, and triggers story death.
        void PlayDefeat()
        {
            Hero.CancelDamageRecoil();
            Hero.SetDamageMode(DamageMode.NO_DAMAGE);
            GM.playerData.disablePause = true;
            GameCameras.instance.HUDOut();
            Hero.RelinquishControl();
            Hero.AffectedByGravity(false);
            var prefab = Hero.heroDeathMemoryPrefab ? Hero.heroDeathMemoryPrefab : Hero.heroDeathNonLethalPrefab;
            var fx = Instantiate(prefab, Hero.transform.position, Quaternion.identity);
            fx.transform.localScale = Vector3.Scale(Hero.transform.localScale, prefab.transform.localScale);
            var animation = fx.GetComponent<tk2dSpriteAnimator>();
            if (animation) animation.Library = Hero.GetComponent<tk2dSpriteAnimator>().Library;
            hiddenHero = Hero.GetComponent<MeshRenderer>();
            hiddenHero.forceRenderingOff = true;
            fx.SetActive(true);
            WatchActor(fx);
            var sequence = fx.GetComponent<HeroDeathSequence>();
            defeatEndsAt = elapsed + (sequence ? sequence.DeathWait : 3f);
        }

        void AdvanceEnding()
        {
            sinceResult += Time.unscaledDeltaTime;
            elapsed += Time.deltaTime;
            if (!fading)
            {
                if (Hero.DoingHazardRespawn || Hero.cState.hazardDeath || Hero.cState.hazardRespawning)
                {
                    if (sinceResult < 5) return;
                    Hero.HazardRespawnReset();
                    Hero.cState.hazardRespawning = false;
                }
                if (result == "Victory" && !VictoryFinished()) return;
                if (result == "Defeat")
                {
                    if (elapsed < .12f && sinceResult < 1f) return;
                    if (defeatEndsAt == 0) PlayDefeat();
                    // Align the black veil with the end of the memory-dissipation sequence to avoid a double fade.
                    if (elapsed < defeatEndsAt - DefeatFade && sinceResult < 9f) return;
                }
                fading = true;
                GM.playerData.disablePause = true;
                Hero.RelinquishControl();
            }
            float duration = result == "Defeat" ? DefeatFade : result == "Victory" ? .55f : .25f;
            veil = Mathf.MoveTowards(veil, 1, Time.unscaledDeltaTime / duration);
            if (veil < 1 || (elapsed < defeatEndsAt && sinceResult < 9f)) return;
            // A hosted variant's mod restores its own copy of the trial data when its session ends; that must happen before Restore.
            CloseHost("Bellheart Arena");
            if (hiddenHero) hiddenHero.forceRenderingOff = false;
            hiddenHero = null;
            Hero.CancelDamageRecoil();
            Hero.StopRoarLock();
            Hero.ResetState();
            Hero.EnterWithoutInput(false);
            Travel(Phase.Returning, Home);
        }
    }
}
