using GlobalEnums;
using Binding = BossSequenceController.ChallengeBindings;
using InControl;
using UnityEngine;
using System.Collections.Generic;

namespace BellheartArena
{
    internal sealed partial class Arena
    {
        bool menu, prompt, closeRequested;
        PlayMakerFSM bench;
        bool seatedMenu;
        float seatRequestUntil;
        Duel leavingBenchFor;
        string guidance;
        int index;
        const int Rows = 9;
        float previousTime;
        bool pauseAllowed, oldCursor;
        CursorLockMode oldLock;
        static InputDevice Pad => GM.inputHandler.gameController ?? InputDevice.Null;
        static bool PadMode => GM.inputHandler.lastActiveController == BindingSourceType.DeviceBindingSource;
        static bool TogglePressed => Input.GetKeyDown(KeyCode.F8) ||
            (Pad.LeftStickButton.IsPressed && Pad.RightStickButton.IsPressed &&
            (Pad.LeftStickButton.WasPressed || Pad.RightStickButton.WasPressed));

        // Vanilla locks the cursor every frame; keep it free inside the arena menu and restore on exit.
        static bool HallClosed() => !self || !self.menu;

        static Dictionary<InputControl, (float, bool)> stickFlickTime = new Dictionary<InputControl, (float, bool)>();

        void LateUpdate()
        {
            // When taking fatal damage right at battle start, vanilla can show a delayed boss area title over the black veil.
            if (hiddenHero && AreaTitle.Instance is AreaTitle title && title && title.gameObject.activeSelf)
                title.gameObject.SetActive(false);
            // Let vanilla consume this frame's Esc before re-enabling pause.
            if (closeRequested) CloseMenu();
        }

        bool StickInput(InputControl stick)
        {
            if (stick.Value >= 0.4)
            {
                float time = Time.realtimeSinceStartup;
                stickFlickTime.TryGetValue(stick, out (float, bool) stickStatus);
                float lastFlick = stickStatus.Item1;
                float scrollDelay = stickStatus.Item2 ? 0.1f : 0.3f;
                if (time - lastFlick > scrollDelay)
                {
                    stickFlickTime[stick] = (time, lastFlick > 0);
                    return true;
                }
            } else {
                stickFlickTime[stick] = (0, false);
            }
            return false;
        }

        void TownInput(bool toggle = false)
        {
            if (veil > 0) veil = Mathf.Clamp01(1 - (Time.realtimeSinceStartup - revealAt) / .55f);
            prompt = false;
            guidance = null;
            if (menu)
            {
                var pad = Pad;
                if (toggle || TogglePressed || Input.GetKeyDown(KeyCode.Escape) || pad.Action2.WasPressed) { closeRequested = true; return; }
                if (Input.GetKeyDown(KeyCode.UpArrow) || StickInput(pad.DPadUp) || StickInput(pad.LeftStickUp)) Select(index - 1);
                if (Input.GetKeyDown(KeyCode.DownArrow) || StickInput(pad.DPadDown) || StickInput(pad.LeftStickDown)) Select(index + 1);
                if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.mouseScrollDelta.y > 0 || StickInput(pad.DPadLeft) || StickInput(pad.LeftStickLeft)) Page(-1);
                if (Input.GetKeyDown(KeyCode.RightArrow) || Input.mouseScrollDelta.y < 0 || StickInput(pad.DPadRight) || StickInput(pad.LeftStickRight)) Page(1);
                if (Input.GetKeyDown(KeyCode.Alpha1) || pad.LeftBumper.WasPressed) bindings ^= Binding.Shell;
                if (Input.GetKeyDown(KeyCode.Alpha2) || pad.LeftTrigger.WasPressed) bindings ^= Binding.Charms;
                if (Input.GetKeyDown(KeyCode.Alpha3) || pad.RightTrigger.WasPressed) bindings ^= Binding.Soul;
                if (Input.GetKeyDown(KeyCode.Alpha4) || pad.RightBumper.WasPressed) bindings ^= Binding.Nail;
                if (Input.GetKeyDown(KeyCode.Alpha0) || pad.Action4.WasPressed) bindings = Binding.None;
                if (Input.GetKeyDown(KeyCode.H) || pad.Action3.WasPressed) ToggleFightPanel();
                var mods = ModsAt(index);
                for (int k = 0; k < 5 && k < mods.Length; k++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha5 + k))) ToggleMod(index, k);
                if (mods.Length > 0)
                {
                    if (StickInput(pad.RightStickLeft)) modCursor = (modCursor + mods.Length - 1) % mods.Length;
                    if (StickInput(pad.RightStickRight)) modCursor = (modCursor + 1) % mods.Length;
                    if (pad.RightStickButton.WasPressed) ToggleMod(index, modCursor % mods.Length);
                    if (mods.Length > 2)
                    {
                        if (StickInput(pad.RightStickUp))
                        {
                            int column = modCursor % 2;
                            int rows = (mods.Length + 1) / 2;
                            int row = (modCursor / 2 + rows - 1) % rows;
                            int target = row * 2 + column;
                            modCursor = target < mods.Length ? target : row * 2;
                        }
                        if (StickInput(pad.RightStickDown))
                        {
                            int column = modCursor % 2;
                            int rows = (mods.Length + 1) / 2;
                            int row = (modCursor / 2 + 1) % rows;
                            int target = row * 2 + column;
                            modCursor = target < mods.Length ? target : row * 2;
                        }
                    }
                }
                if (Input.GetKeyDown(KeyCode.Return) || pad.Action1.WasPressed) Challenge();
                return;
            }
            if (GM.IsInSceneTransition || GM.GetSceneNameString() != Home || GM.GameState != GameState.PLAYING ||
                GM.isPaused || GM.playerData.isInventoryOpen || Time.timeScale <= 0)
            {
                leavingBenchFor = null;
                seatRequestUntil = 0;
                return;
            }
            var p = GM.playerData;
            if (leavingBenchFor != null)
            {
                // Vanilla handles saving and control handoff when standing up; wait until Hornet lands before snapshotting.
                if (Time.realtimeSinceStartup >= seatRequestUntil || !bench) leavingBenchFor = null;
                else if (!p.atBench && !p.disablePause && Hero.CanInteract() && !Busy)
                {
                    var target = leavingBenchFor;
                    leavingBenchFor = null;
                    seatRequestUntil = 0;
                    Begin(target);
                }
                return;
            }
            if (!p.atBench && (p.disablePause || !Hero.CanInteract())) return;
            var pos = Hero.transform.position;
            if (Mathf.Abs(pos.x - 68.91f) >= 6 || Mathf.Abs(pos.y - 7.8f) >= 3)
            {
                if (Time.realtimeSinceStartup < welcomeUntil) guidance = "Echoes awakened  ·  Go right to the bench";
                return;
            }
            if (!Unlocked(GM.sceneData))
            {
                guidance = "Go left to Wishwall  ·  \"Pact of Echoes\"";
                return;
            }
            toggle |= TogglePressed;
            if (p.atBench)
            {
                if (!bench) bench = GameObject.Find("RestBench")?.LocateMyFSM("Bench Control");
                // Pressing right after sitting down still queues the menu until sitting and saving finish.
                if (toggle) seatRequestUntil = Time.realtimeSinceStartup + 5f;
                if (!bench || bench.ActiveStateName != "Resting" || p.disablePause) return;
                toggle |= Time.realtimeSinceStartup < seatRequestUntil;
            }
            else seatRequestUntil = 0;
            prompt = !Busy;
            if (prompt && toggle) OpenMenu();
        }
        void OpenMenu()
        {
            if (menu || !Unlocked(GM.sceneData)) return;
            seatedMenu = GM.playerData.atBench;
            if (seatedMenu && (!bench || bench.ActiveStateName != "Resting")) return;
            PrepareMenu();
            seatRequestUntil = 0;
            welcomeUntil = 0;
            guidance = null;
            menu = true;
            prompt = false;
            pauseAllowed = GM.inputHandler.PauseAllowed;
            GM.inputHandler.PreventPause();
            // Directional/jump inputs normally make Hornet stand up; ask the bench FSM to relinquish control while the menu is open.
            if (seatedMenu) bench.SendEvent("BENCH RELINQUISH CONTROL");
            else Hero.RelinquishControl();
            previousTime = Time.timeScale;
            GM.SetTimeScale(0);
            oldCursor = Cursor.visible;
            oldLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        void CloseMenu()
        {
            if (!menu) return;
            closeRequested = menu = false;
            Cursor.lockState = oldLock;
            Cursor.visible = oldCursor;
            GM.SetTimeScale(previousTime);
            if (pauseAllowed) GM.inputHandler.AllowPause();
            if (seatedMenu)
            {
                if (bench) bench.SendEvent("BENCH REGAIN CONTROL");
                seatedMenu = false;
            }
            else if (Hero) Hero.RegainControl();
        }
        void Challenge()
        {
            if (!menu || Busy) return;
            bool seated = seatedMenu;
            CloseMenu();
            if (!seated) Begin(roster[index]);
            else if (bench)
            {
                leavingBenchFor = roster[index];
                seatRequestUntil = Time.realtimeSinceStartup + 6f;
                bench.SendEvent("GET UP");
            }
        }
        void ToggleFightPanel()
        {
            // BepInEx writes the config file immediately on change, so the choice survives restarts.
            if (fightPanel != null) fightPanel.Value = !fightPanel.Value;
        }
        void Select(int i)
        {
            index = (i + roster.Length) % roster.Length;
            modCursor = 0;
        }
        void Page(int step)
        {
            int pages = (roster.Length + Rows - 1) / Rows;
            index = ((index / Rows + step + pages) % pages) * Rows;
            modCursor = 0;
        }
    }
}
