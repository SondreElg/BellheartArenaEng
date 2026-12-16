using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        IEnumerator TraceEnding()
        {
            float start = Time.time;
            var last = "";
            int photo = 0;
            float[] times = result == "Defeat" ? new[] { .24f, .65f, 1.25f, 1.85f, 2.45f, 3.2f, 4f } :
                new[] { 1f, 3.8f, 4.7f, 5.25f, 6.6f, 7.18f };
            while (phase == Phase.Fighting)
            {
                if (args.Contains("-capture") && photo < times.Length && elapsed >= times[photo])
                    ScreenCapture.CaptureScreenshot(Application.consoleLogPath + $"-{index}-end{photo++}.png");
                var actors = FindObjectsByType<tk2dSpriteAnimator>(FindObjectsSortMode.None)
                    .Where(a=>a.name.Contains(duel.Target) || a.name.Contains("Corpse") || a.name.Contains("Death") || a.name.Contains("Dancer") || (a.CurrentClip?.name??"").Contains("Death"))
                    .Select(a=>a.name+"["+a.CurrentClip?.name+"/"+a.CurrentClip?.wrapMode+"/"+a.Playing+" "+string.Join(",",a.GetComponents<PlayMakerFSM>().Select(State))+"]");
                var state = $"won={duel.Won?.Invoke(GM.playerData)} hero={Hero.CanInput()} finale={State(finale)} track={endingActor?.name}/{State(endingControl)} " +
                    string.Join(";", actors) + " " + string.Join(",", FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)
                    .Where(f=> f.name == "Boss Scene" || f.name=="Battle Scene" || f.name.Contains("End Scene") || f.name.Contains("Death Scene")).Select(f=> f.name+"="+State(f)));
                if(last != state)
                {
                    Report($"outro #{index} {Time.time-start:F2} " + state);
                    if (endingControl && endingControl.Fsm.ActiveState != null)
                    {
                        var current = endingControl.Fsm.ActiveState;
                        Report("track " + current.Name + " " + string.Join(",",current.Actions.Where(a=>a.Enabled).Select(a=>a.GetType().Name)) +
                            " -> " + string.Join(",",current.Transitions.Select(t=>t.EventName+"="+t.ToState)));
                    }
                    last = state;
                }
                yield return new WaitForSecondsRealtime(.12f);
            }
            Report($"outro-fade #{index} duration={elapsed:F2} wall={sinceResult:F2} veil={veil} state={State(endingControl)}");
            while (phase == Phase.Returning) yield return null;
            if (args.Contains("-capture"))
            {
                yield return new WaitForSecondsRealtime(.26f);
                ScreenCapture.CaptureScreenshot(Application.consoleLogPath + $"-{index}-reveal.png");
                yield return new WaitForSecondsRealtime(.38f);
                ScreenCapture.CaptureScreenshot(Application.consoleLogPath + $"-{index}-restored.png");
            }
        }
    }
}
