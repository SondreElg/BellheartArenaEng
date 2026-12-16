using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        // Replace only the visible wish list on the temp profile to cover both empty-board and 6-slot full-board edge cases.
        static bool FillBoard(QuestBoardInteractable __instance, ref IReadOnlyCollection<QuestGroupBase> __result)
        {
            if (__instance.gameObject.scene.name != Home) return true;
            __result = __instance.Quests.SelectMany(q => q.GetQuests()).Distinct()
                .Take(args.Contains("-empty-board") ? 0 : 6).ToList();
            return false;
        }

        IEnumerator CheckWish(PlayerData p)
        {
            var bench = Hero.transform.position;
            OpenMenu();
            Report($"locked prompt={prompt} menu={menu} hint={guidance != null}");
            var npc = FindObjectsByType<QuestBoardInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(b => b.gameObject.scene.name == Home);
            var board = (QuestItemBoard)AccessTools.Field(typeof(QuestBoardInteractable), "questBoard").GetValue(npc);
            Report($"board {npc.name} {npc.transform.position} enabled={npc.isActiveAndEnabled} wish={wish != null} items={board.Quests.Count}");
            var vanilla = board.Quests.Where(q => q != wish).ToArray();
            Report($"wish count={board.Quests.Count(q => q == wish)} title={wish.DisplayName} amount={wish.Targets.Single().Count} vanilla={string.Join(",", vanilla.Select(q => q.name))}");
            Hero.transform.position = new Vector3(npc.transform.position.x, bench.y + .2f, bench.z);
            p.geo = 0;
            yield return new WaitForSecondsRealtime(1);
            npc.StartDialogueImmediately();
            yield return new WaitForSecondsRealtime(1.5f);
            var row = board.GetComponentsInChildren<InventoryItemQuest>(true).Single(q => q.Quest == wish);
            if (args.Contains("-full-board"))
            {
                var first = board.GetComponentsInChildren<InventoryItemQuest>().Single(q => q.Quest == vanilla[0]);
                board.SetSelected(first, null);
                for (int i = 0; i < 3; i++) board.MoveSelection(InventoryItemManager.SelectionDirection.Down);
            }
            else board.SetSelected(row, null);
            yield return new WaitForSecondsRealtime(.65f);
            Report($"selected={board.CurrentSelected == row} active={row.isActiveAndEnabled} hero={Hero.transform.position}");
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-board.png");
            yield return new WaitForSecondsRealtime(.4f);
            board.SubmitButtonSelected();
            yield return new WaitForSecondsRealtime(.85f);
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-poor.png");
            Report($"poor enabled={wish.CanComplete} geo={p.geo} unlocked={Unlocked(GM.sceneData)}");
            yield return new WaitForSecondsRealtime(.4f);
            board.DeclineDonation();
            yield return new WaitForSecondsRealtime(.75f);
            p.geo = 1;
            row.Submit();
            yield return new WaitForSecondsRealtime(.85f);
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-confirm.png");
            yield return new WaitForSecondsRealtime(.35f);
            board.DeclineDonation();
            yield return new WaitForSecondsRealtime(.85f);
            Report($"declined geo={p.geo} unlocked={Unlocked(GM.sceneData)}");
            if (args.Contains("-full-board")) p.geo = 1773;
            row.Submit();
            yield return new WaitForSecondsRealtime(.8f);
            board.AcceptDonation();
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-paid.png");
            Report($"paid geo={p.geo} unlocked={Unlocked(GM.sceneData)} visible={board.Quests.Contains(wish)} retained={board.Quests.SequenceEqual(vanilla)} input={Hero.CanInput()}");
            GM.SaveLevelState();
            // Write temp save bytes only to the test directory, avoiding real save slots or cloud sync endpoints.
            string path = Application.consoleLogPath + ".slot5";
            File.WriteAllBytes(path, GM.GetBytesForSaveData(new SaveGameData(p, GM.sceneData)));
            var restored = GameManager.BytesToData<SaveGameData>(File.ReadAllBytes(path));
            var progress = restored.playerData.QuestCompletionData.GetData(WishKey);
            Report($"reloaded unlocked={Unlocked(restored.sceneData)} empty={Unlocked(new SceneData())} geo={restored.playerData.geo} journal={progress.IsAccepted || progress.IsCompleted}");
            FullQuestBase duplicate = wish;
            SettleWish(ref duplicate, board);
            Report($"duplicate geo={p.geo} cleared={duplicate == null}");
            yield return new WaitForSecondsRealtime(.45f);
            npc.StartDialogueImmediately();
            yield return new WaitForSecondsRealtime(1.3f);
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-reopen.png");
            Report($"reopened count={board.Quests.Count} items={board.GetComponentsInChildren<InventoryItemQuest>().Count(q => q.Quest == wish)}");
            yield return new WaitForSecondsRealtime(.45f);
            board.CancelButtonSelected();
            yield return new WaitForSecondsRealtime(1.7f);
            Hero.transform.position = bench;
            yield return new WaitForSecondsRealtime(.8f);
            bool ready = prompt;
            OpenMenu();
            Report($"opened prompt={ready} menu={menu} geo={p.geo}");
            yield return new WaitForSecondsRealtime(.3f);
            CloseMenu();
            deadline = Time.realtimeSinceStartup + 95;
            GM.ReturnToMainMenuNoSave();
            while (!GM || SceneManager.GetActiveScene().name != "Menu_Title") yield return null;
            yield return new WaitForSecondsRealtime(4);
            Report("wish title reached");
            var loaded = GameManager.BytesToData<SaveGameData>(File.ReadAllBytes(path));
            GM.LoadGameFromUI(5, loaded);
            yield return StandUp(loaded.playerData);
            ToolItemManager.GetCrestByName("Reaper").Unlock();
            ToolItemManager.SetEquippedCrest("Reaper");
            ToolItemManager.SendEquippedChangedEvent(true);
            yield return new WaitForSecondsRealtime(.5f);
            var newNpc = FindObjectsByType<QuestBoardInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(b => b.gameObject.scene.name == Home);
            var newBoard = (QuestItemBoard)AccessTools.Field(typeof(QuestBoardInteractable), "questBoard").GetValue(newNpc);
            bool offered = newBoard.Quests.Any(q => q is TrialWish);
            GM.SaveLevelState();
            before = JObject.Parse(SaveDataUtility.SerializeSaveData(GM.playerData));
            beforeScene = SaveDataUtility.SerializeSaveData(GM.sceneData);
            ready = prompt;
            OpenMenu();
            Report($"wish restart geo={GM.playerData.geo} offered={offered} prompt={ready} menu={menu} page={recordKey}");
            ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-restart.png");
            yield return new WaitForSecondsRealtime(.5f);
            deadline = Time.realtimeSinceStartup + 70;
            Challenge();
            while (phase != Phase.Fighting) yield return null;
            yield return Simulate(Duel.All[0], 0);
            while (phase != Phase.Outside) yield return null;
            Report($"wish return geo={GM.playerData.geo} unlocked={Unlocked(GM.sceneData)} menu={menu} page={recordKey} original={medals[0].Normal}");
            CloseMenu();
            Application.Quit();
        }
    }
}
