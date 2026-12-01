using System;
using System.Threading;
using System.Windows.Forms;
using ExileCore.Shared;
using ExileCore.Shared.Enums;
using ExileCore.Shared.Helpers;
using SharpDX;
using GameInput = ExileCore.Input;
using Vector2 = System.Numerics.Vector2;

namespace RegexCrafter.Helpers
{
    /// <summary>
    /// Simple input with random delays and smooth mouse movement.
    /// </summary>
    public class InputSimulator(RegexCrafter core)
    {
        private const string LogName = "Input";
        private static readonly Keys[] Modifiers =
            [Keys.Alt, Keys.Control, Keys.Shift, Keys.LShiftKey, Keys.LControlKey, Keys.RShiftKey, Keys.RControlKey];

        private Wait Wait => core.Wait;
        private Vector2 WindowOffset => core.GameController.Window.GetWindowRectangleTimeCache.TopLeft.ToVector2Num();

        private MouseSettings Settings => core.Settings.Mouse;

        private SyncTask<bool> Delay(CancellationToken ct) =>
            RandomSleep(Settings.ActionDelayMin.Value, Settings.ActionDelayMax.Value, ct);

        private SyncTask<bool> ClickHold(CancellationToken ct) =>
            RandomSleep(Settings.ClickHoldMin.Value, Settings.ClickHoldMax.Value, ct);

        private SyncTask<bool> RandomSleep(int a, int b, CancellationToken ct)
        {
            // Guard against min > max in the settings.
            return Wait.Sleep(Math.Min(a, b), Math.Max(a, b) + 1, ct);
        }

        public async SyncTask<bool> KeyDown(Keys key, CancellationToken ct = default)
        {
            GameInput.KeyDown(key);
            return await Delay(ct);
        }

        public async SyncTask<bool> KeyUp(Keys key, CancellationToken ct = default)
        {
            GameInput.KeyUp(key);
            return await Delay(ct);
        }

        public async SyncTask<bool> KeyPress(Keys key, CancellationToken ct = default)
        {
            return await KeyDown(key, ct) && await KeyUp(key, ct);
        }

        public async SyncTask<bool> KeyPress(Keys key, Keys modifier, CancellationToken ct = default)
        {
            try
            {
                return await KeyDown(modifier, ct) && await KeyPress(key, ct);
            }
            finally
            {
                GameInput.KeyUp(modifier);
            }
        }

        public void CleanKeys()
        {
            foreach (var key in Modifiers)
            {
                GameInput.KeyUp(key);
            }
        }

        /// <summary>
        /// Releases modifiers and drops currency that is still "in use" on the cursor (right click cancels it).
        /// Synchronous, so it can run from Render when a craft is aborted.
        /// </summary>
        public void ReleaseAll()
        {
            CleanKeys();
            var ui = core.GameController?.Game?.IngameState?.IngameUi;
            // Right click outside of a panel would hit the game world (skills / movement).
            var panelOpen = ui != null && (ui.InventoryPanel.IsVisible || ui.StashElement.IsVisible);
            if (panelOpen && ui.Cursor is { Action: MouseActionType.UseItem })
            {
                GlobalLog.Debug("Cancel currency on cursor.", LogName);
                GameInput.RightDown();
                GameInput.RightUp();
            }
        }

        /// <summary>Moves the cursor to a random point inside a client rect (game window coordinates).</summary>
        public async SyncTask<bool> MoveMouse(RectangleF rec, CancellationToken ct = default)
        {
            if (rec.Width <= 0 || rec.Height <= 0)
            {
                GlobalLog.Error($"Invalid rect for mouse move: {rec}", LogName);
                return false;
            }

            var padding = Settings.ClickPadding.Value;
            var target = rec.ClickRandomNum(padding, padding) + WindowOffset;
            var start = GameInput.MousePositionNum + WindowOffset;
            // One step per frame.
            var steps = Settings.SmoothMove
                ? Math.Clamp((int)(Vector2.Distance(start, target) / Settings.PixelsPerFrame.Value), 1, Settings.MaxMoveFrames.Value)
                : 1;

            for (var i = 1; i < steps; i++)
            {
                ct.ThrowIfCancellationRequested();
                var t = (float)i / steps;
                t = t * t * (3 - 2 * t); // ease in-out
                GameInput.SetCursorPos(Vector2.Lerp(start, target, t));
                await TaskUtils.NextFrame();
            }

            GameInput.SetCursorPos(target);
            return await Delay(ct);
        }

        public async SyncTask<bool> Click(MouseButtons button = MouseButtons.Left, CancellationToken ct = default)
        {
            switch (button)
            {
                case MouseButtons.Left:
                    GameInput.LeftDown();
                    await ClickHold(ct);
                    GameInput.LeftUp();
                    break;
                case MouseButtons.Right:
                    GameInput.RightDown();
                    await ClickHold(ct);
                    GameInput.RightUp();
                    break;
                default:
                    GlobalLog.Error($"Unsupported mouse button {button}", LogName);
                    return false;
            }

            return await Delay(ct);
        }

        public async SyncTask<bool> Click(RectangleF rec, MouseButtons button = MouseButtons.Left,
            CancellationToken ct = default)
        {
            return await MoveMouse(rec, ct) && await Click(button, ct);
        }
    }
}
