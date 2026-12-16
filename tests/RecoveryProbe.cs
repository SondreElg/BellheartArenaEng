using System.Collections;
using System.Linq;
using UnityEngine;
using GlobalEnums;
using Newtonsoft.Json.Linq;
using HarmonyLib;
using InControl;
using Binding = BossSequenceController.ChallengeBindings;

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        // Let vanilla handle input, silk cost, and healing rather than directly writing HP or firing heal events.
        static bool bindHeld;
        static bool PressBind(PlayerAction __instance, ulong __0, float __1)
        {
            if (!bindHeld || __instance != GM.inputHandler.inputActions.Cast) return true;
            __instance.CommitWithState(true, __0, __1);
            return false;
        }

        void CheckMasks(string label, int hp, int max, int silk)
        {
            var p = GM.playerData;
            var masks = GameCameras.instance.hudCanvasSlideOut.GetComponentsInChildren<PlayMakerFSM>()
                .Where(f => f.FsmName == "health_display" && f.transform.parent?.name == "Health")
                .OrderBy(f => f.FsmVariables.GetFsmInt("Health Number").Value)
                .Select(State).ToArray();
            string row = new string(masks.Select(s => s switch
                { "Idle" => '+', "Empty" => '-', "Inactive" => '.', _ => '?' }).ToArray()).TrimEnd('.');
            bool ok = p.health == hp && p.CurrentMaxHealth == max && p.silk == silk &&
                row == new string('+', hp) + new string('-', max - hp);
            Report($"recovery {label} hp={p.health}/{p.CurrentMaxHealth} silk={p.silk} masks={row}" +
                (ok ? "" : $" failed expected={hp}/{max} silk={silk} states={string.Join(",", masks)}"));
            if (args.Contains("-capture")) ScreenCapture.CaptureScreenshot(Application.consoleLogPath + "-" + label + ".png");
        }

        IEnumerator CheckRecovery(PlayerData p)
        {
            new Harmony(Id).Patch(AccessTools.Method(typeof(PlayerAction), "Update"),
                prefix: new HarmonyMethod(typeof(Arena), nameof(PressBind)));
            deadline = Time.realtimeSinceStartup + 160;
            index = 2; // Deep Docks entry does not immediately pull Lace, making damage testing predictable.
            int homeHp = p.health, homeSilk = p.silk;
            var modes = new[] { Binding.None, Binding.None, Binding.Shell, AllLocks, Binding.None };
            for (int i = 0; i < modes.Length; i++)
            {
                GM.SaveLevelState();
                before = JObject.Parse(SaveDataUtility.SerializeSaveData(p));
                beforeScene = SaveDataUtility.SerializeSaveData(GM.sceneData);
                if (!menu) OpenMenu();
                bindings = modes[i];
                int max = Bound(Binding.Shell) ? 5 : 9;
                int silk = Bound(Binding.Soul) ? 9 : 18;
                Challenge();
                while (phase != Phase.Fighting) yield return null;
                yield return new WaitForSecondsRealtime(1.2f);
                CheckMasks("start" + i, max, max, silk);
                yield return new WaitForSecondsRealtime(.25f);
                int damage = i switch { 0 => 6, 1 => 1, _ => 4 };
                Hero.TakeDamage(Hero.gameObject, CollisionSide.left, damage, HazardType.ENEMY, DamagePropertyFlags.None, false);
                yield return new WaitForSecondsRealtime(1.6f);
                CheckMasks("hurt" + i, max - damage, max, silk);
                yield return new WaitForSecondsRealtime(.25f);
                if (i != 0)
                {
                    float until = Time.time + 2f;
                    bindHeld = true;
                    while (Time.time < until && p.silk == silk) yield return null;
                    bindHeld = false;
                    yield return new WaitForSecondsRealtime(1.7f);
                    CheckMasks("bind" + i, Mathf.Min(max, max - damage + 3), max, silk - 9);
                    yield return new WaitForSecondsRealtime(.25f);
                }
                if (i == 3) Hero.TakeHealth(10);
                else End("Aborted");
                while (phase != Phase.Outside) yield return null;
                yield return new WaitForSecondsRealtime(.7f);
                if (!menu || result != (i == 3 ? "Defeat" : "Aborted")) Report($"recovery failed return {i} {result}");
                CheckMasks("menu" + i, homeHp, 9, homeSilk);
                if (i is 1 or 3) continue; // Retry directly from the paused post-trial menu.
                CloseMenu();
                yield return new WaitForSecondsRealtime(1f);
                CheckMasks("home" + i, homeHp, 9, homeSilk);
                yield return new WaitForSecondsRealtime(.25f);
            }
            Report("DONE");
            Application.Quit();
        }
    }
}
