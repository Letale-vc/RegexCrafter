using System;
using System.Threading;
using System.Windows.Forms;
using ExileCore.Shared;
using WinApi = ExileCore.Shared.WinApi;
using SharpDX;

namespace RegexCrafter.Game
{
    public enum ApplyResult
    {
        Changed,

        /// <summary>Clicked, but the item stayed the same (currency not applicable or ran out).</summary>
        Unchanged,

        /// <summary>Item can't be hovered/read anymore. Craft should stop.</summary>
        Failed
    }

    /// <summary>Hovers items, reads their text with Ctrl+C and clicks currency on them.</summary>
    public class ItemReader(RegexCrafter core)
    {
        private const string LogName = "ItemReader";
        private const int Timeout = 1000;

        private InputSimulator Input => core.Input;
        private Wait Wait => core.Wait;

        /// <summary>Hovers the item and returns its clipboard text, or null on failure.</summary>
        public async SyncTask<string> Read(RectangleF rect, CancellationToken ct)
        {
            var (address, text) = await Hover(rect, ct);
            return address == 0 ? null : text;
        }

        /// <summary>Clicks the held currency on the item and returns the new item text.</summary>
        public async SyncTask<(ApplyResult Result, string Text)> Apply(RectangleF rect, CancellationToken ct)
        {
            if (!await EnsureHovered(rect, ct) || !TryGetHoveredAddress(out var before))
            {
                return (ApplyResult.Failed, null);
            }

            await Input.Click(ct: ct);

            long after = 0;
            if (!await Wait.For(() => TryGetHoveredAddress(out after) && after != before, "item change", Timeout, ct))
            {
                return (ApplyResult.Unchanged, null);
            }

            var text = await CopyText(ct);
            return text == null ? (ApplyResult.Failed, null) : (ApplyResult.Changed, text);
        }

        private async SyncTask<(long Address, string Text)> Hover(RectangleF rect, CancellationToken ct)
        {
            if (!await EnsureHovered(rect, ct) || !TryGetHoveredAddress(out var address))
            {
                return (0, null);
            }

            var text = await CopyText(ct);
            return text == null ? (0, null) : (address, text);
        }

        private async SyncTask<bool> EnsureHovered(RectangleF rect, CancellationToken ct)
        {
            var mouse = core.GameController.Game.IngameState.IngameUi.Cursor.GetClientRectCache.TopLeft;
            if (!rect.Contains(mouse.X, mouse.Y) && !await Input.MoveMouse(rect, ct))
            {
                return false;
            }

            // The tooltip disappears for a moment after each click. If it doesn't come back,
            // move the mouse again: the game sometimes ignores a single synthetic move.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                if (await Wait.For(() => TryGetHoveredAddress(out _), "hovered item", Timeout / 2, ct))
                {
                    return true;
                }

                await Input.MoveMouse(rect, ct);
            }

            GlobalLog.Error($"No item tooltip at {rect} (game focused: {core.GameController.Window.IsForeground()}).", LogName);
            return false;
        }

        /// <summary>The game ignores hover while the HUD window has focus (e.g. after editing settings).</summary>
        public async SyncTask<bool> EnsureGameFocused(CancellationToken ct)
        {
            var window = core.GameController.Window;
            if (window.IsForeground())
            {
                return true;
            }

            WinApi.SetForegroundWindow(window.Process.MainWindowHandle);
            return await Wait.For(window.IsForeground, "game window focus", Timeout, ct);
        }

        private async SyncTask<string> CopyText(CancellationToken ct)
        {
            // Clear first, otherwise a slow copy leaves the previous item's text in the clipboard.
            Clipboard.CleanClipboard();
            await Input.KeyPress(Keys.C, Keys.LControlKey, ct);

            var text = string.Empty;
            if (!await Wait.For(() => !string.IsNullOrEmpty(text = Clipboard.GetClipboardText()), "clipboard", Timeout, ct))
            {
                GlobalLog.Error("Ctrl+C did not copy the item text.", LogName);
                return null;
            }

            return text;
        }

        private bool TryGetHoveredAddress(out long address)
        {
            var hover = core.GameController.Game.IngameState.UIHoverTooltip;
            address = hover?.Tooltip != null && hover.IsValid ? hover.Entity?.Address ?? 0 : 0;
            return address != 0;
        }
    }
}
