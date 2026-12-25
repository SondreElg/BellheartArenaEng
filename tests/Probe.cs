using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlobalEnums;
using System.IO;
using Newtonsoft.Json.Linq;
using Binding = BossSequenceController.ChallengeBindings;

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        static readonly string[] args = Environment.GetCommandLineArgs();
        float deadline;
        void StartProbe()
        {
            if (!args.Contains("-bellheart-probe")) return;
            testing = true;
            Application.runInBackground = true;
            if (args.Contains("-full-board") || args.Contains("-empty-board"))
                new HarmonyLib.Harmony(Id).Patch(HarmonyLib.AccessTools.Method(typeof(QuestBoardInteractable), "GetDisplayedQuests"),
                    prefix: new HarmonyLib.HarmonyMethod(typeof(Arena), nameof(FillBoard)));
            var die = HarmonyLib.AccessTools.GetDeclaredMethods(typeof(HealthManager)).Where(m => m.Name == "Die")
                .OrderByDescending(m => m.GetParameters().Length).First();
            new HarmonyLib.Harmony(Id).Patch(die, postfix: new HarmonyLib.HarmonyMethod(typeof(Arena), nameof(TraceDancer)));
            if (args.Contains("-trace-silk"))
                foreach (var method in new[] { "TakeSilk", "AddSilk" })
                    new HarmonyLib.Harmony(Id).Patch(HarmonyLib.AccessTools.Method(typeof(PlayerData), method),
                        prefix: new HarmonyLib.HarmonyMethod(typeof(Arena), nameof(TraceSilk)));
            StartCoroutine(Watch());
            StartCoroutine(Test());
        }

        static void TraceSilk(PlayerData __instance, int amount, System.Reflection.MethodBase __originalMethod)
        {
            if (self.phase == Phase.Fighting || !Hero || amount == 0) return;
            self.Report($"trace #{self.index} frame={Time.frameCount} phase={self.phase} {__originalMethod.Name}({amount}) silk={__instance.silk} {Environment.StackTrace}");
        }

        static void TraceDancer(HealthManager __instance)
        {
            if (!Fighting || self.duel.Room is not ("Clover_10" or "Cog_Dancers") ||
                __instance.name is not ("Dancer A" or "Dancer B")) return;
            self.Report($"dancer #{self.index} {__instance.name} dead={__instance.isDead} local={State(__instance.gameObject.LocateMyFSM("Control"))} shared={State(self.finale)} phase={self.finale?.FsmVariables.GetFsmInt("Phase")?.Value}");
        }

        IEnumerator Watch()
        {
            deadline = Time.realtimeSinceStartup + 95;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            Logger.LogError("TIMEOUT " + SceneManager.GetActiveScene().name + " " + phase + " " + GM?.GameState + " " + Hero?.transform.position);
            Application.Quit();
        }
        void Report(string msg)
        {
            Logger.LogInfo("PROBE " + msg);
            File.AppendAllText(Application.consoleLogPath + ".checks", msg + Environment.NewLine);
        }
        static string State(PlayMakerFSM f) => f && f.Fsm != null ? f.ActiveStateName : "";
        JObject before;
        string beforeScene;
        void SnapshotAfterStanding(PlayerData p)
        {
            GM.SaveLevelState();
            before = JObject.Parse(SaveDataUtility.SerializeSaveData(p));
            beforeScene = SaveDataUtility.SerializeSaveData(GM.sceneData);
            Report($"standing atBench={p.atBench} busy={Busy} input={Hero.CanInput()} nail={p.nailDamage}");
        }
        void CheckRestored()
        {
            if (Corroding) Report($"trial #{index} lingering silk drain");
            var after = JObject.Parse(SaveDataUtility.SerializeSaveData(GM.playerData));
            Report($"snapshot #{index} player={JToken.DeepEquals(before, after)} scene={beforeScene == SaveDataUtility.SerializeSaveData(GM.sceneData)}");
        }
        // This branch only observes one manual run, driven entirely by real game inputs.
        IEnumerator CheckControls()
        {
            deadline = Time.realtimeSinceStartup + 360;
            Report("controls ready");
            while (!menu) yield return null;
            GM.SaveLevelState();
            before = JObject.Parse(SaveDataUtility.SerializeSaveData(GM.playerData));
            beforeScene = SaveDataUtility.SerializeSaveData(GM.sceneData);
            Report($"controls open time={Time.timeScale}");
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-hall.png");
            while (phase == Phase.Outside) yield return null;
            Report($"controls #{index} locks={bindings}");
            while (phase != Phase.Fighting) yield return null;
            Report($"controls fight {GM.GetSceneNameString()}");
            while (phase != Phase.Outside) yield return null;
            Report($"controls return menu={menu} {result}");
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-again.png");
            while (menu) yield return null;
            yield return new WaitForSecondsRealtime(.6f);
            Report($"controls done input={Hero.CanInput()} prompt={prompt} scene={GM.GetSceneNameString()}");
            Application.Quit();
        }
        ToolItem red, blue, yellow, skill;
        void EquipSamples(PlayerData p)
        {
            p.nailUpgrades = 4;
            var all = ToolItemManager.GetAllTools().Where(t => t).ToList();
            red = all.First(t => t.Type == ToolItemType.Red);
            blue = all.First(t => t.Type == ToolItemType.Blue);
            yellow = all.First(t => t.Type == ToolItemType.Yellow);
            skill = all.First(t => t.Type == ToolItemType.Skill);
            var crest = ToolItemManager.GetCrestByName(p.CurrentCrestID);
            var equipped = p.ToolEquips.GetData(p.CurrentCrestID);
            equipped.IsUnlocked = true;
            equipped.Slots = crest.Slots.Select(s => new ToolCrestsData.SlotData
            {
                IsUnlocked = true,
                EquippedTool = new[] { red, blue, yellow, skill }.First(t => t.Type == s.Type).name
            }).ToList();
            p.ToolEquips.SetData(p.CurrentCrestID, equipped);
            var extra = GlobalSettings.Gameplay.SpoolExtenderTool;
            p.ExtraToolEquips.SetData("Probe", new ToolCrestsData.SlotData { IsUnlocked = true, EquippedTool = extra.name });
            ToolItemManager.RefreshEquippedState();
            Report($"loadout {red.name} {blue.name} {yellow.name} {skill.name} extra={extra.name}");
            ReportLoadout("source-kit", p);
        }
        void ReportLoadout(string name, PlayerData p)
        {
            Report($"{name} {(int)bindings} hp={p.CurrentMaxHealth} silk={p.CurrentSilkMax} nail={p.nailDamage} red={red.IsEquipped} blue={blue.IsEquipped} yellow={yellow.IsEquipped} skill={skill.IsEquipped} extra={GlobalSettings.Gameplay.SpoolExtenderTool.IsEquipped} status={yellow.Status.IsEquipped}");
        }

        void CheckLimits(PlayerData p)
        {
            var samples = SampleDamage(p);
            p.TakeHealth(2, false, false);
            int cost = (int)SilkSpool.BindCost;
            bool canBind = Hero.CanBind() && p.silk >= cost;
            p.TakeSilk(cost);
            int after = p.silk;
            p.AddHealth(50);
            p.AddSilk(50);
            Report($"limits {(int)bindings} hp={p.health} silk={p.silk} after{cost}={after} bind={canBind} damage={string.Join(",", samples)}");
        }

        int[] SampleDamage(PlayerData p)
        {
            var sample = SaveDataUtility.DeserializeSaveData<PlayerData>(SaveDataUtility.SerializeSaveData(p));
            var damage = new int[5];
            for (int n = 0; n < damage.Length; n++)
            {
                sample.nailUpgrades = n;
                PrepareBindings(sample);
                damage[n] = sample.nailDamage;
            }
            return damage;
        }

        // 16 combinations yield 65,536 clear histories; verify each lock bit independently against its earned flags.
        void CheckAllMedals()
        {
            for (int history = 0; history <= ushort.MaxValue; history++)
            {
                var mark = new Medal(history);
                Binding expected = Binding.None;
                if ((history & 0xAAAA) != 0) expected |= Binding.Nail;
                if ((history & 0xCCCC) != 0) expected |= Binding.Shell;
                if ((history & 0xF0F0) != 0) expected |= Binding.Charms;
                if ((history & 0xFF00) != 0) expected |= Binding.Soul;
                if (mark.Normal != (history % 2 == 1) || mark.Gilded != (history >= 32768) || mark.Earned != expected)
                    throw new InvalidDataException($"Invalid medal {history}");
                for (int mode = 0; mode < 16; mode++)
                    if (mark.Has((Binding)mode) != (((history >> mode) & 1) == 1))
                        throw new InvalidDataException($"Invalid clear bit {history} / {mode}");
            }
            Report("medal histories=65536");
        }

        void CheckRecords(PlayerData p, int i)
        {
            // Re-read the test file from disk and open the menu under every installed crest.
            ReadBook();
            recordKey = null;
            SelectCrest();
            int clears = medals[i].Clears;
            Report($"medal {(int)bindings} key={recordKey} crest={crestTitle} mask={clears} normal={medals[i].Normal} earned={(int)medals[i].Earned} gilded={medals[i].Gilded}");
            string current = p.CurrentCrestID;
            var crests = ToolItemManager.GetAllCrests();
            bool otherCrest = false, upgraded = CrestKey(slotNumber, "Seafarer_v2") == CrestKey(slotNumber, "Seafarer");
            try
            {
                foreach (var crest in crests)
                {
                    p.CurrentCrestID = crest.name;
                    SelectCrest();
                    if (bindings == Binding.None) Report($"crest {crest.name} key={recordKey} name={crestTitle}");
                    if (crest.name is "Hunter" or "Hunter_v2" or "Hunter_v3")
                    {
                        upgraded &= medals[i].Clears == clears;
                        continue;
                    }
                    if (medals.Any(m => m.Clears != 0)) { otherCrest = false; break; }
                    otherCrest = true;
                }
                SelectPage(CrestKey(slotNumber + 1, current));
                bool otherSlot = medals.All(m => m.Clears == 0);
                p.CurrentCrestID = current;
                SelectCrest();
                bool otherBoss = medals.Where((m, n) => n != i).All(m => m.Clears == 0);
                Report($"records {(int)bindings} otherCrest={otherCrest} otherSlot={otherSlot} upgraded={upgraded} otherBoss={otherBoss}");
            }
            finally { p.CurrentCrestID = current; SelectCrest(); }
        }

        string CrestCounters() => $"{Hero.HunterUpgState.CurrentMeterHits}/{Hero.WarriorState.IsInRageMode}/" +
            $"{Hero.ReaperState.IsInReaperMode}/{Hero.WandererState.QueuedNextHitCritical}/" +
            $"{Hero.SeafarerV2State.PipsLeft}/{Hero.DeepPearlRechargeHitsLeft}";

        void SeedCounters(string crest)
        {
            Hero.ResetDeepPearlCooldown();
            if (crest is "Warrior" or "Reaper" or "Seafarer_v2") Hero.BindCompleted();
            if (crest == "Wanderer") Hero.WandererState = new HeroController.WandererCrestStateInfo { QueuedNextHitCritical = true };
            if (crest.StartsWith("Hunter"))
                HarmonyLib.AccessTools.Field(typeof(HeroController), "hunterUpgState")
                    .SetValue(Hero, new HeroController.HunterUpgCrestStateInfo { CurrentMeterHits = 3 });
        }

        IEnumerator StandUp(PlayerData p)
        {
            while (!Hero || GM.GameState != GameState.PLAYING || GM.IsInSceneTransition || GM.GetSceneNameString() != Home) yield return null;
            yield return new WaitForSecondsRealtime(1.2f);
            deadline = Time.realtimeSinceStartup + 55;
            var bench = GameObject.Find("RestBench").LocateMyFSM("Bench Control");
            float waitForBench = Time.realtimeSinceStartup + 12;
            while ((p.atBench || (!prompt && guidance == null)) && Time.realtimeSinceStartup < waitForBench)
            {
                if (bench.ActiveStateName == "Resting") bench.SendEvent("GET UP");
                yield return new WaitForSecondsRealtime(.2f);
            }
            Report($"home {Hero.transform.position} {Hero.CanInput()} {p.health} {p.geo} busy={Busy} prompt={prompt} bench={p.atBench} state={bench.ActiveStateName} interact={Hero.CanInteract()}");
        }

        IEnumerator Test()
        {
            Report("Started");
            while (!GM || SceneManager.GetActiveScene().name != "Menu_Title") yield return null;
            yield return new WaitForSecondsRealtime(4);
            if (args.Contains("-profiles"))
            {
                // Only enter the vanilla profile select screen without submitting any slot.
                UIManager.instance.UIGoToProfileMenu();
                yield return new WaitForSecondsRealtime(4);
                var slots = FindObjectsByType<UnityEngine.UI.SaveSlotButton>(FindObjectsSortMode.None);
                foreach (var group in slots.SelectMany(slot => slot.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    .Where(image => image.sprite && image.sprite.texture).GroupBy(image => image.sprite.texture))
                    Report($"profiles {group.Key.name} {group.Key.format} " + string.Join(",", group.Select(image => image.sprite.name).Distinct()));
                ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-slots.png");
                yield return new WaitForSecondsRealtime(1);
                Report("profiles count=" + slots.Length);
                Application.Quit();
                yield break;
            }
            // Boot from in-memory temp data without calling any player save-slot read APIs.
            var map = SceneTeleportMap.GetTeleportMap();
            if (Duel.All.Select(d => d.Key).Distinct().Count() != Duel.All.Length) Report("rating failed duplicate key");
            foreach (var d in Duel.All) if (!map.ContainsKey(d.Room)) Report("missing " + d.Room);
            Report("Belltown " + string.Join(",", map[Home].RespawnPoints));
            var p = PlayerData.CreateNewSingleton(false);
            p.version = "1.1.33339"; p.RevisionBreak = 32850;
            p.profileID = 5;
            p.CurrentCrestID = "Hunter";
            // First Bind is completed by the time Bellhart is reachable; native masks and spool read these prologue flags.
            p.bindCutscenePlayed = p.enteredTutorialFirstTime = true;
            p.completedTutorial = p.showHealthUI = p.showGeoUI = p.spinnerDefeated = p.SpinnerDefeatedTimePassed = p.visitedBellhart = p.visitedBellhartSaved = true;
            p.hasDash = p.hasWalljump = p.hasDoubleJump = p.hasHarpoonDash = p.hasBrolly = p.hasNeedolin = p.hasSilkSpecial = true;
            p.health = p.maxHealth = p.maxHealthBase = 9; p.silkMax = 18; p.IsSilkSpoolBroken = false;
            p.respawnScene = Home; p.respawnMarkerName = map[Home].RespawnPoints.First(); p.respawnType = 1;
            p.geo = 1773;
            var scene = new SceneData();
            if (!args.Contains("-board")) Unlock(scene);
            if (args.Contains("-empty-board"))
            {
                p.blackThreadWorld = p.act3_wokeUp = p.act3_enclaveWakeSceneCompleted = true;
                p.defeatedLaceTower = p.bellShrineBellhart = true;
            }
            GM.LoadGameFromUI(5, new SaveGameData(p, scene));
            if (args.Contains("-bench"))
            {
                yield return CheckSeat(p);
                yield break;
            }
            yield return StandUp(p);
            if (args.Contains("-effects"))
            {
                // Loading a save runs an appear animation on the final mask that clears lifeblood; wait for vanilla init before seeding effects.
                var blueControl = GameCameras.instance.hudCanvasSlideOut.GetComponentsInChildren<PlayMakerFSM>()
                    .First(f => f.FsmName == "Blue Health Control");
                while (State(blueControl) != "Idle") yield return null;
            }
            if (args.Contains("-capture"))
            {
                Report("System fonts " + string.Join(", ", Font.GetOSInstalledFontNames().Where(n => n.Contains("Palatino") || n.Contains("Georgia") || n.Contains("Segoe") || n.Contains("Noto"))));
                ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-town.png");
                yield return new WaitForSecondsRealtime(.5f);
            }
            if (args.Contains("-board"))
            {
                yield return CheckWish(p);
                yield break;
            }
            if (args.Contains("-late"))
            {
                p.health = 5;
                p.silk = 4;
                p.permadeathMode = PermadeathModes.On;
                p.blackThreadWorld = p.act3_wokeUp = p.act3_enclaveWakeSceneCompleted = true;
                p.defeatedMossMother = p.defeatedLace1 = p.defeatedSongGolem = p.defeatedBellBeast = true;
                p.visitedCitadel = p.encounteredLace1Grotto = true;
                p.UnlockedMelodyLift = p.MelodyLiftCanReturn = p.laceTowerDoorOpened = true;
                p.defeatedTrobbio = p.defeatedTormentedTrobbio = p.defeatedVampireGnatBoss = p.defeatedBoneFlyerGiantGolemScene = true;
                p.defeatedLastJudge = p.defeatedLaceTower = p.defeatedAntQueen = p.defeatedCoralKing = p.defeatedFlowerQueen = true;
                p.hasSilkBomb = p.laceLeftDocks = p.bellShrineBellhart = p.defeatedFirstWeaver = p.garmondInEnclave = true;
                p.defeatedSeth = p.sethRevived = p.sethLeftShellwood = p.defeatedGreyWarrior = p.defeatedCrowCourt = true;
                p.skullKingKilled = p.skullKingInvaded = p.bayFort08_battleCompleted = p.defeatedBayTownAssault = true;
                p.bayPirateBossDefeated_posX = 300;
                p.defeatedBroodMother = p.DefeatedSwampShaman = p.defeatedKelpPirateCrew = p.defeatedRoachkeeperChef = true;
                p.broodMotherEyeCollected = p.tinyBroodMotherAppeared = p.gotPickledRoachEgg = p.roachkeeperChefCorpsePrepared = true;
                p.defeatedBoneFlyerGiant = p.defeatedDockForemen = p.defeatedCoralDrillers = p.defeatedCoralDrillerSolo = true;
                p.hasParry = p.defeatedPhantom = p.wardBossDefeated = p.defeatedSongChevalierBoss = p.garmondWillAidInForumBattle = true;
                p.defeatedZapCoreEnemy = p.defeatedCogworkDancers = p.defeatedCloverDancers = p.defeatedSplinterQueen = true;
                p.defeatedWispPyreEffigy = p.UnlockedFastTravelTeleport = p.defeatedAntTrapper = p.garmondBlackThreadDefeated = true;
                p.defeatedWhiteCloverstag = p.defeatedBayGull = p.defeatedBlueAngel = true;
            }
            if (args.Contains("-recovery"))
            {
                yield return CheckRecovery(p);
                yield break;
            }
            if (args.Contains("-check-controls"))
            {
                yield return CheckControls();
                yield break;
            }
            var list = args.FirstOrDefault(x => x.StartsWith("-duels="));
            var numbers = list == null ? Enumerable.Range(0, Duel.All.Length) : list.Substring(7).Split(',').Select(int.Parse);
            DiscoverMods();
            bool matrix = args.Contains("-matrix"), marks = args.Contains("-medals"), crestTest = args.Contains("-crests");
            if (marks) CheckAllMedals();
            string[] crestIDs = { "Hunter", "Reaper", "Wanderer", "Warrior", "Witch", "Toolmaster", "Spell", "Seafarer", "Hunter_v2", "Hunter_v3", "Seafarer_v2" };
            int[] modes = marks ? new[] { 0, 2, 4, 8, 1, 15 } : Enumerable.Range(0, 16).ToArray();
            if (matrix || marks)
            {
                numbers = Enumerable.Repeat(marks ? 0 : 2, modes.Length);
                EquipSamples(p);
            }
            if (crestTest) numbers = Enumerable.Repeat(0, crestIDs.Length);
            int step = 0;
            foreach (int i in numbers)
            {
                bindings = matrix || marks ? (Binding)modes[step++] : args.Contains("-all-locks") ? AllLocks : Binding.None;
                string oldCounters = null;
                if (crestTest)
                {
                    var id = crestIDs[step];
                    ToolItemManager.GetCrestByName(id).Unlock();
                    ToolItemManager.SetEquippedCrest(id);
                    ToolItemManager.SendEquippedChangedEvent(true);
                    bindings = id == "Wanderer" ? AllLocks : (Binding)step;
                    step++;
                    yield return new WaitForSecondsRealtime(.35f);
                    SeedCounters(id);
                    oldCounters = CrestCounters();
                }
                deadline = Time.realtimeSinceStartup + 92;
                var d = roster[i];
                if (args.Contains("-effects"))
                {
                    p.healthBlue = 9;
                    Hero.HitMaxBlueHealth();
                    Hero.SetIsMaggoted(true);
                    Hero.ActivateQuickening();
                    Hero.NailImbuement.SetElement(NailElements.Fire);
                }
                GM.SaveLevelState();
                var old = p.QuestCompletionData;
                var sd = GM.sceneData;
                StaticVariableList.SetValue("BellheartProbe", i, 1);
                var previous = GM.lastSceneName;
                before = JObject.Parse(SaveDataUtility.SerializeSaveData(p));
                beforeScene = SaveDataUtility.SerializeSaveData(sd);
                var hp = p.health;
                var silk = p.silk;
                var mode = p.permadeathMode;
                int geo = p.geo;
                index = i;
                if (!prompt) Report($"entry failed #{i}");
                OpenMenu();
                yield return new WaitForSecondsRealtime(.25f);
                if (!Cursor.visible || Cursor.lockState != CursorLockMode.None || Hero.CanOpenInventory() || GM.inputHandler.PauseAllowed)
                    Report($"menu input failed #{i}: {Cursor.visible} {Cursor.lockState} {Hero.CanOpenInventory()} {GM.inputHandler.PauseAllowed}");
                if (args.Contains("-capture") && !File.Exists(Application.consoleLogPath + ".png"))
                {
                    ScreenCapture.CaptureScreenshot(Application.consoleLogPath + ".png");
                    yield return new WaitForSecondsRealtime(.5f);
                }
                if (i == 38 && args.Contains("-capture"))
                {
                    // Page 5 Seth: simulate missing preferred font, missing glyphs, or invalid TextCore face fallback.
                    var normal = type.font;
                    var fallback = FindFont(18, "Bellheart Missing Font", "Wingdings", "Segoe UI",
                        "Arial", normal ? normal.name : "Palatino Linotype");
                    Report($"fonts body={normal?.name} title={heading.font?.name} fallback={fallback?.name}");
                    if (!normal || !heading.font || !fallback || fallback.name is "Wingdings" or "Bellheart Missing Font")
                        Report("menu fonts failed");
                    type.font = fallback;
                    yield return new WaitForSecondsRealtime(.3f);
                    ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-fallback.png");
                    yield return new WaitForSecondsRealtime(.5f);
                    type.font = normal;
                    Destroy(fallback);
                }
                string restoreBuild = null;
                if (args.Contains("-builds"))
                {
                    // Choose the extra build of a mod installed twice under one GUID; the user's choice is restored after the trial.
                    var mods = ModsAt(i);
                    int k = Array.FindIndex(mods, m => m.CopyPath != null);
                    Report($"builds #{i} " + string.Join(",", mods.Select(m => $"{m.Label}={ModOn(d, m)}").ToArray()));
                    if (k >= 0 && !ModOn(d, mods[k]))
                    {
                        restoreBuild = mods.FirstOrDefault(m => m.Alternative && m.Guid == mods[k].Guid && ModOn(d, m))?.Label;
                        ToggleMod(i, k);
                    }
                    Report($"chosen #{i} " + string.Join(",", mods.Select(m => $"{m.Label}={ModOn(d, m)}").ToArray()));
                }
                Challenge();
                while (phase != Phase.Fighting) yield return null;
                if (matrix || marks) ReportLoadout("trial-kit", p);
                if (crestTest)
                {
                    Report($"trial-crest {p.CurrentCrestID} {(int)bindings}");
                    if (CrestCounters() != "0/False/False/False/0/0") Report($"trial #{i} retained counters {CrestCounters()}");
                }
                Report($"arrival #{i} {Hero.transform.position} hp={p.health} silk={p.silk} input={Hero.CanInput()} grounded={Hero.cState.onGround}");
                if (args.Contains("-effects"))
                    Report($"clean #{i} blue={p.healthBlue} life={Hero.IsInLifebloodState} maggot={Hero.cState.isMaggoted} quick={Hero.IsUsingQuickening} nail={Element.GetValue(Hero.NailImbuement)}");
                if (p.permadeathMode != default || p.health != p.CurrentMaxHealth || p.silk != p.CurrentSilkMax) Report($"trial #{i} {p.permadeathMode} hp={p.health}/{p.CurrentMaxHealth} silk={p.silk}/{p.CurrentSilkMax}");
                if (args.Contains("-combat")) yield return Simulate(d, i);
                if (d.Host != null)
                {
                    // Wait for the other mod to move the fight into its own arena before checking the trial.
                    var start = Time.realtimeSinceStartup;
                    while (phase == Phase.Fighting && Time.realtimeSinceStartup - start < 20 &&
                        (SceneManager.GetActiveScene().name != d.Host.Arena || GM.IsInSceneTransition)) yield return null;
                    yield return new WaitForSecondsRealtime(3);
                    Report($"host #{i} scene={SceneManager.GetActiveScene().name} active={d.Host.Active()} phase={phase} hero={Hero.transform.position}");
                }
                var now = Time.realtimeSinceStartup;
                while (phase == Phase.Fighting && Time.realtimeSinceStartup - now < 2f) yield return null;
                if (args.Contains("-capture") && phase == Phase.Fighting)
                {
                    var camera = GameCameras.instance;
                    Report($"view #{i} hp={p.health} hits={hits} hud={camera.IsHudVisible} HUD={State(camera.hudCanvasSlideOut)} hidden={HudGlobalHide.IsHidden} reduced={HudGlobalHide.IsReduced} healthUI={p.showHealthUI} hero={Hero.transform.position} cam={Camera.main?.transform.position} screen={Camera.main?.WorldToViewportPoint(Hero.transform.position)}");
                    ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-" + i + ".png");
                    yield return new WaitForSecondsRealtime(2.2f);
                    ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-" + i + "b.png");
                    yield return new WaitForSecondsRealtime(.5f);
                    if (args.Contains("-observe"))
                    {
                        foreach (var number in new[] { "c", "d", "e", "f" })
                        {
                            if (phase != Phase.Fighting) break;
                            if (p.health < 6) p.health = p.CurrentMaxHealth;
                            yield return new WaitForSecondsRealtime(1.5f);
                            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-" + i + number + ".png");
                            Report($"observe #{i} {number} {Hero.transform.position} hp={p.health} hits={hits} input={Hero.CanInput()}");
                        }
                        yield return new WaitForSecondsRealtime(.3f);
                    }
                }
                if (args.Contains("-builds") && phase == Phase.Fighting)
                {
                    yield return new WaitForSecondsRealtime(3);
                    var boss = GameObject.Find(d.Target);
                    var added = boss ? boss.GetComponents<MonoBehaviour>().Where(c => c && c.GetType().Assembly != typeof(GameManager).Assembly)
                        .Select(c => c.GetType().Name + "@" + c.GetType().Assembly.GetName().Name).ToArray() : new string[0];
                    Report($"build-run #{i} boss={(bool)boss} " + string.Join(",", ModsAt(i).Select(m => $"{m.Label}:plugin={(m.Plugin ? m.Plugin.isActiveAndEnabled : false)}").ToArray()) + " added=" + string.Join(",", added));
                }
                if (phase == Phase.Fighting)
                {
                    Report($"active #{i} {d.Room} hero={Hero.transform.position} hp={p.health} input={Hero.CanInput()}");
                    p.geo = 950;
                    bool complete = false;
                    GM.SaveGame(ok => complete = ok);
                    if (!complete) Report("Save guard callback failed");
                    if (matrix) CheckLimits(p);
                    if (args.Contains("-effects"))
                    {
                        Hero.ActivateVoidAcid();
                        Report($"void #{i} active={Corroding}");
                    }
                    if (i == 0 && !args.Contains("-combat"))
                    {
                        var initial = p.health;
                        p.TakeHealth(1, false, false);
                        Report($"normal {initial}->{p.health}");
                        p.healthBlue = 1;
                        p.TakeHealth(2, true, false);
                        Report($"blue health={p.health} blue={p.healthBlue} hits={hits}");
                    }
                    else if (i == 3 && !args.Contains("-combat"))
                    {
                        p.TakeHealth(20, false, true);
                        Report($"knockout hp={p.health} result={result}");
                    }
                    End("Aborted");
                }
                while (phase != Phase.Outside) yield return null;
                yield return new WaitForSecondsRealtime(args.Contains("-capture") ? .85f : .1f);
                if (args.Contains("-combat") && !medals[i].Has(bindings)) Report($"rating failed #{i}");
                if (!args.Contains("-combat") && medals[i].Clears != 0) Report($"rating failed #{i} after non-victory");
                if (matrix || marks) ReportLoadout("home-kit", p);
                if (marks) CheckRecords(p, i);
                if (crestTest)
                {
                    Report($"counters {p.CurrentCrestID} before={oldCounters} after={CrestCounters()}");
                    if (CrestCounters() != oldCounters) Report($"trial #{i} counters not restored");
                    ReadBook();
                    recordKey = null;
                    PrepareMenu();
                    Report($"crest-win {p.CurrentCrestID} {recordKey} mask={medals[i].Clears} normal={medals[i].Normal} gold={medals[i].Gilded}");
                }
                if (!menu || Time.timeScale != 0) Report($"menu failed #{i} menu={menu} time={Time.timeScale}");
                if (args.Contains("-effects"))
                    Report($"effects #{i} blue={p.healthBlue} life={Hero.IsInLifebloodState} maggot={Hero.cState.isMaggoted} quick={Hero.IsUsingQuickening} nail={Element.GetValue(Hero.NailImbuement)}");
                if (args.Contains("-capture") && i is 0 or 38)
                {
                    string suffix = i == 38 ? "-38-return" : marks ? $"-mark-{(int)bindings}" : crestTest ? "-" + p.CurrentCrestID : "-return";
                    ScreenCapture.CaptureScreenshot(Application.consoleLogPath + suffix + ".png");
                    yield return new WaitForSecondsRealtime(.35f);
                }
                if (args.Contains("-builds"))
                {
                    Report($"build-home #{i} " + string.Join(",", ModsAt(i).Select(m => $"{m.Label}:plugin={(m.Plugin ? m.Plugin.isActiveAndEnabled : false)}:dormant={m.Dormant.Count}").ToArray()));
                    var mods = ModsAt(i);
                    int back = Array.FindIndex(mods, m => m.Label == restoreBuild);
                    if (back >= 0) ToggleMod(i, back);
                }
                CloseMenu();
                yield return new WaitForSecondsRealtime(.4f);
                if (args.Contains("-trace-silk")) Report($"balance #{i} before={silk} after={p.silk}");
                var after = JObject.Parse(SaveDataUtility.SerializeSaveData(p));
                Report($"diff #{i} scene={beforeScene == SaveDataUtility.SerializeSaveData(sd)} " + string.Join(",", before.Properties().Where(x => !JToken.DeepEquals(x.Value, after[x.Name])).Select(x => x.Name)));
                Report($"return #{i} {Hero.transform.position} input={Hero.CanInput()} restored={p == GM.playerData && p.health == hp && p.silk == silk && p.permadeathMode == mode && p.geo == geo && p.QuestCompletionData == old && sd == GM.sceneData && sd == SceneData.instance && previous == GM.lastSceneName && StaticVariableList.GetValue<int>("BellheartProbe") == i} {result} prompt={prompt} bench={p.atBench} interact={Hero.CanInteract()}");
            }
            Report("DONE");
            yield return new WaitForSecondsRealtime(1);
            Application.Quit();
        }
        // Simulate movement, scene interactions, and hits; victory is judged by the release callbacks and battle controllers.
        int cloverRuns;
        IEnumerator Simulate(Duel d, int i)
        {
            var until = Time.realtimeSinceStartup + (i switch { 46 or 31 => 70f, 19 or 42 or 32 or 23 or 27 or 43 or 13 or 14 => 48f, _ => 28f });
            int count = 0;
            if (args.Contains("-fast")) GM.SetTimeScale(2);
            yield return new WaitForSecondsRealtime(2);
            Report($"control #{i} {Hero.transform.position} input={Hero.CanInput()} swim={Hero.cState.swimming} state={Hero.transitionState}");
            foreach (var fight in FindObjectsByType<BattleScene>(FindObjectsSortMode.None))
                if (fight.name is "Battle Scene" or "Battle Scene Broodmother")
                    Report($"waves #{i} {fight.name} at={fight.currentWave} enemies={fight.currentEnemies} ordered=" + string.Join(",", fight.waves.Select(w => w.name)));
            if (i == 45) GameObject.Find("Boss Scene")?.LocateMyFSM("Control")?.SendEvent("NEEDOLIN");
            if (args.Contains("-approach"))
            {
                (float x, float y) = i switch
                {
                    1 => (94, 4),
                    6 => (250, 8),
                    8 => (48, 9),
                    11 => (36, 25),
                    12 => (82, 105),
                    14 => (22, 8),
                    16 => (21, 34),
                    18 => (42, 36),
                    19 => (40, 6),
                    20 => (74, 16),
                    23 => (51, 7),
                    24 => (55, 6),
                    25 => (38, 10),
                    26 => (61, 12),
                    27 => (56, 13),
                    28 => (44, 6),
                    32 => (145, 9),
                    34 => (173, 10),
                    35 => (31, 63),
                    39 => (74, 16),
                    41 => (31, 14),
                    43 => (147, 20),
                    48 => (162, 53),
                    49 => (110, 176),
                    52 => (292, 58),
                    _ => (0, 0)
                };
                if (x > 0 && Hero.CanInput()) Hero.transform.position = new Vector3(x, y, 0);
                if (i == 2 && Hero.CanInput()) yield return Hero.MoveToPositionX(93f, null);
                yield return new WaitForSecondsRealtime(.65f);
                if (i == 2)
                {
                    var lace = GameObject.Find(d.Target);
                    Report($"docks hero={Hero.transform.position} active={(bool)lace} state={State(lace?.LocateMyFSM("Control"))} citadel={GM.playerData.visitedCitadel} grotto={GM.playerData.encounteredLace1Grotto}");
                    if (!lace) Report($"entry failed #{i} {d.Target} inactive");
                }
                if (i == 30)
                {
                    // Idle Lace can still be killed by simulated hits; let her hit the probe hero at the entrance first.
                    var lift = GameObject.Find("door_cutsceneEndLaceTower")?.LocateMyFSM("Travel Control");
                    var lace = GameObject.Find(d.Target)?.LocateMyFSM("Control");
                    while (lace && hits == 0 && phase == Phase.Fighting && Time.realtimeSinceStartup < until) yield return null;
                    Report($"cradle lift={State(lift)} return={GM.playerData.MelodyLiftCanReturn} lace={State(lace)} hits={hits}");
                    if (!lace || hits == 0 || State(lift) == "Lift Active") Report($"entry failed #{i} lift={State(lift)} lace={State(lace)}");
                }
                var region = GameObject.Find("Challenge Region")?.LocateMyFSM("Challenge");
                if (region && region.ActiveStateName == "In Region") region.SendEvent("INTERACT");
                if (i == 18) FSMUtility.SendEventToGameObject(GameObject.Find("Kitchen Pipe Gong"), "GONG HIT");
                if (i == 25) GameObject.Find("Shrine First Weaver")?.LocateMyFSM("Inspection")?.SendEvent("INTERACT");
            }
            if (d.Host?.Enter != null)
            {
                // Vespa waits for Hornet's challenge before her fight starts, and ignores it until her room is staged.
                var challenge = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Vespa.World.Challenge", false)).FirstOrDefault(t => t != null);
                var going = challenge?.GetField("going", BindingFlags.Static | BindingFlags.NonPublic);
                var stop = Time.realtimeSinceStartup + 10;
                while (going?.GetValue(null) is false && Time.realtimeSinceStartup < stop)
                {
                    challenge.GetMethod("Go", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, new object[] { "Bellheart probe" });
                    yield return new WaitForSecondsRealtime(.5f);
                }
                until += 40;
            }
            if (i == 31 || i == 46)
                Hero.transform.position = i == 31 ? new Vector3(42, 135, 0) : new Vector3(39, 7, 0);
            if (i == 31)
            {
                yield return new WaitForSecondsRealtime(.45f);
                var region = GameObject.Find("Challenge Region")?.LocateMyFSM("Challenge");
                Report("challenge " + region?.ActiveStateName);
                region?.SendEvent("INTERACT");
            }
            string last = "";
            bool pair = i is 19 or 42;
            string first = i == 42 && cloverRuns++ % 2 == 0 ? "Dancer B" : "Dancer A";
            while (phase == Phase.Fighting && result == null && Time.realtimeSinceStartup < until)
            {
                if (args.Contains("-states") || pair || i == 46)
                {
                    var actor = GameObject.Find(d.Target) ?? GameObject.Find("Dancer Control") ?? GameObject.Find("Centipede Control");
                    var current = $"{actor?.GetComponent<HealthManager>()?.hp} " + (actor ? string.Join(",", actor.GetComponents<PlayMakerFSM>().Select(State)) : "") + " scene=" + State(GameObject.Find("Boss Scene")?.GetComponent<PlayMakerFSM>()) + " intro=" + State(intro) + " end=" + State(finale);
                    if (i == 32 && finale)
                        current += " vars=" + string.Join(",", finale.FsmVariables.IntVariables.Select(v => v.Name + "=" + v.Value));
                    if (i == 33)
                        current += " battle=" + State(GameObject.Find("Battle Start")?.GetComponent<PlayMakerFSM>()) + " enemies=" + GameObject.Find("Battle Scene")?.GetComponent<BattleScene>()?.currentEnemies;
                    if (pair && finale)
                    {
                        current += " phase=" + finale.FsmVariables.GetFsmInt("Phase")?.Value + " kills=" + finale.FsmVariables.GetFsmInt("Dancers Killed")?.Value;
                        foreach (var name in new[] { "Dancer A", "Dancer B" })
                        {
                            var partner = GameObject.Find(name);
                            if (!partner) continue;
                            var body = partner.GetComponent<HealthManager>();
                            var action = partner.LocateMyFSM("Control");
                            current += $" {name}={body?.hp}/{body?.isDead}/{State(action)}";
                        }
                    }
                    if (current != last) Report($"phase #{i} " + (last = current));
                }
                if (GM.playerData.health < 6) GM.playerData.health = GM.playerData.CurrentMaxHealth;
                if (i == 25)
                {
                    var shrine = GameObject.Find("Shrine First Weaver")?.LocateMyFSM("Inspection");
                    if (shrine && shrine.ActiveStateName is "Bind Ready" or "Bind Prompt") shrine.SendEvent("BIND");
                }
                if (i == 27)
                {
                    foreach (var part in FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None))
                        if (part.name.StartsWith("Brazier Arm ") || (part.name == d.Target && part.FsmName == "Take Damage"))
                        {
                            var damage = part.FsmVariables.IntVariables.FirstOrDefault(v => v.Name == "Damage Dealt");
                            if (damage != null) damage.Value = 40;
                            if (State(part) == "Wobble Dir") part.SendEvent("L");
                            else part.SendEvent("DAMAGED");
                        }
                }
                var opponents = FindObjectsByType<HealthManager>(FindObjectsSortMode.None);
                // Dancers share one controller; wait out the intro and stagger hits across frames to avoid two stun/death events in one frame.
                if (pair) opponents = opponents.Where(h => h.name == "Dancer A" || h.name == "Dancer B")
                    .OrderByDescending(h => h.hp).ThenByDescending(h => h.name == first).ToArray();
                foreach (var hm in opponents)
                {
                    bool husk = i == 23 && (hm.name.StartsWith("Slasher") || hm.name.StartsWith("Slammer"));
                    if (hm.isDead || hm.hp > 10000 || (!husk && hm.name.IndexOf(d.Target, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    if (i == 23 && !husk && !State(finale).StartsWith("Boss Phase")) continue;
                    if (hm.name.Contains("Spike") || hm.name.Contains("Tiny")) continue;
                    if (i == 0 && hm.transform.position.y > 25f) continue;
                    if (!husk && i is not (10 or 13 or 14 or 19 or 32 or 42) && hm.name != d.Target) continue;
                    var control = hm.gameObject.LocateMyFSM("Control");
                    if (control && control.ActiveStateName is "Dormant" or "Stop" or "BG Dance" or "Battle Dance" or "BG Roar" or "Jump In Setup" or "Leap In Ready" or "Final Idle" or "Refight Ready" or "Rematch Ready") continue;
                    if (!Hero.CanInput() && !Hero.cState.swimming && i is not (50 or 51)) continue;
                    if (i == 33 && (State(control).StartsWith("BG") || State(control).StartsWith("Emerge") || State(control) == "Flap Down")) continue;
                    if (i == 26 && State(control).StartsWith("Entry")) continue;
                    if (i == 14 && (hm.hp <= 0 || State(control).StartsWith("Death") || State(control).StartsWith("Roar"))) continue;
                    if (control && control.ActiveStateName is "Fake Battle End" or "Enc Dormant" or "Pointing" or "Rest Idle" or "Death Stagger" or "Heart Death Start") continue;
                    if (i == 39 && State(control) == "Wait") continue;
                    if (i == 43 && control && control.ActiveStateName is "Battle Roar" or "Battle Roar Antic" or "Challenge Pause" or "Battle Roar End" or "Launch In" or "Launch In Antic" or "Entry Fall" or "Entry Land" or "Roar" or "Roar Antic") continue;
                    if (i == 21 && control && control.ActiveStateName is "Cit NPC" or "Citadel Remeet" or "Citadel Charge") continue;
                    if (i == 13 && (State(control).StartsWith("Return") || State(control) == "Buddy" || hm.hp <= 0)) continue;
                    if (i == 22 && (!finale || State(finale) == "Idle")) continue;
                    if (i == 32 && (!(hm.name.Contains("Head") || hm.name.Contains("Butt")) ||
                        (State(finale) switch { "P1" or "P2" => hm.hp <= 20, "Set P3" or "Can Die" => false, _ => true }))) continue;
                    if (pair && (hm.hp <= 0 || State(control).StartsWith("Death") ||
                        State(finale) is "Dormant" or "Gate Close" or "Music" or "Windup 1" or "Dancers Stunned" or "Return Dancers" or "Death Pause" or "Dancer Death")) continue;
                    if (i == 46 && finale && finale.ActiveStateName != "P1" && finale.ActiveStateName != "P3") continue;
                    if (i == 31 && finale && (!State(finale).StartsWith("P") || State(control) == "Ready")) continue;
                    if (count == 0)
                    {
                        Report($"strike #{i} {hm.name} {hm.transform.position} control={State(control)} boss={State(finale)}");
                        if (i == 43) Report($"queen waves={GameObject.Find("Battle Scene")?.GetComponent<BattleScene>()?.currentEnemies}");
                    }
                    count++;
                    hm.Hit(new HitInstance { Source = Hero.gameObject, AttackType = AttackTypes.Nail, DamageDealt = i == 32 ? 20 : i == 23 ? 100 : pair || i is 13 or 14 ? 70 : 180, Multiplier = 1f, IgnoreBlock = true });
                    if (pair) break;
                }
                yield return new WaitForSecondsRealtime(.35f);
            }
            Report($"combat #{i} count={count} result={result}");
            if (args.Contains("-fast")) GM.SetTimeScale(1);
            while (phase == Phase.Fighting && result != null) yield return null;
        }
    }
}
