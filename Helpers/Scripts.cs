using ExileCore.Shared;
using RegexCrafter.Enums;
using RegexCrafter.Interface;
using SharpDX;
using System;
using System.Threading;
using System.Windows.Forms;
using Cursor = ExileCore.PoEMemory.MemoryObjects.Cursor;

namespace RegexCrafter.Helpers
{
    public enum ClickResult
    {
        /// <summary>Condition returned Complete or Skip.</summary>
        Done,

        /// <summary>Clicked, but the item did not change (currency not applicable / ran out).</summary>
        ItemUnchanged,

        /// <summary>Crafting place is gone or the item can't be read. Craft should stop.</summary>
        Failed
    }

    public class Scripts(RegexCrafter core)
    {
        private const string LogName = "Scripts";
        private InputSimulator Input => core.Input;
        private Cursor Cursor => core.GameController.Game.IngameState.IngameUi.Cursor;
        private Wait Wait => core.Wait;
        private ICurrencyPlace CurrencyPlace => core.CurrencyPlace;
        private ICraftingPlace CraftingPlace => core.CraftingPlace;

        public async SyncTask<bool> TakeCurrencyForUse(string currencyUseName, bool multiUse = false,
            CancellationToken ct = default)
        {
            if (!await CurrencyPlace.TakeCurrencyForUseAsync(currencyUseName))
            {
                GlobalLog.Error($"Failed to take {currencyUseName} for use.", LogName);
                return false;
            }

            return !multiUse || await Input.KeyDown(Keys.LShiftKey, ct);
        }

        public SyncTask<bool> HoldShift(CancellationToken ct = default)
        {
            return Input.KeyDown(Keys.LShiftKey, ct);
        }

        public void ClearInput()
        {
            Input.CleanKeys();
        }

        /// <summary>Release keys and drop currency from the cursor. Call when a craft ends for any reason.</summary>
        public void ReleaseAll()
        {
            Input.ReleaseAll();
        }

        public async SyncTask<ClickResult> ClickUntilCondition(RectangleF rect,
            Func<string, CraftingAction> condition,
            int maxCountClick = 5000, CancellationToken ct = default)
        {
            GlobalLog.Debug("Clicking on item until condition is met.", LogName);
            for (var countClick = 0; countClick < maxCountClick; countClick++)
            {
                ct.ThrowIfCancellationRequested();

                if (!IsMouseInside(rect) && !await Input.MoveMouse(rect, ct))
                {
                    return ClickResult.Failed;
                }

                // Tooltip disappears for a moment after each click, so give it time to come back.
                if (!await Wait.For(CraftingPlace.CanCraft, "crafting place ready", 1000, ct))
                {
                    GlobalLog.Error("Crafting place is not ready (no tooltip / window closed).", LogName);
                    return ClickResult.Failed;
                }

                var (ok, address, text) = await GetHoveredItemData(ct);
                if (!ok)
                {
                    GlobalLog.Error("Failed to read hovered item.", LogName);
                    return ClickResult.Failed;
                }

                if (condition(text) is CraftingAction.Complete or CraftingAction.Skip)
                {
                    return ClickResult.Done;
                }

                GlobalLog.Debug($"Click on item pos {rect}.", LogName);
                await Input.Click(ct: ct);

                if (await WaitAddressChange(address, ct) == 0)
                {
                    GlobalLog.Error("Item did not change after click (currency not applicable or ran out).", LogName);
                    return ClickResult.ItemUnchanged;
                }
            }

            GlobalLog.Error($"Too many clicks. Max clicks: {maxCountClick}", LogName);
            return ClickResult.Failed;
        }

        private bool IsMouseInside(RectangleF rect)
        {
            var cursor = Cursor.GetClientRectCache.TopLeft;
            return rect.Contains(cursor.X, cursor.Y);
        }

        public async SyncTask<long> WaitAddressChange(long oldAddress, CancellationToken ct = default)
        {
            long resultAddress = 0;
            await Wait.For(() =>
            {
                if (TryGetHoveredItemAddress(out var current) && current != oldAddress)
                {
                    resultAddress = current;
                    return true;
                }
                return false;
            }, "address change", 1000, ct);

            return resultAddress;
        }

        public async SyncTask<(bool isSuccess, string text)> GetHoverClipboardText(CancellationToken ct = default)
        {
            try
            {
                // Clear first, otherwise a slow copy leaves the previous item's text in the clipboard.
                Clipboard.CleanClipboard();
                if (!await Input.KeyPress(Keys.C, Keys.LControlKey, ct))
                {
                    GlobalLog.Error("Failed to simulate Ctrl+C.", LogName);
                    return (false, string.Empty);
                }

                var text = string.Empty;
                if (!await Wait.For(() => !string.IsNullOrEmpty(text = Clipboard.GetClipboardText()),
                        "clipboard text", 1000, ct))
                {
                    return (false, string.Empty);
                }

                GlobalLog.Debug($"Clipboard text: {text}", LogName);
                return (true, text);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                GlobalLog.Error($"Failed to get clipboard text: {ex.Message}", LogName);
                return (false, string.Empty);
            }
        }

        public async SyncTask<(bool success, long address, string text)> GetHoveredItemData(CancellationToken ct = default)
        {
            long address = 0;
            if (!await Wait.For(() => TryGetHoveredItemAddress(out address), "hovered item", 1000, ct))
            {
                return (false, 0, string.Empty);
            }

            var (isOk, text) = await GetHoverClipboardText(ct);
            return isOk ? (true, address, text) : (false, 0, string.Empty);
        }

        public bool TryGetHoveredItemAddress(out long address)
        {
            address = 0;
            var uiHover = core.GameController.Game.IngameState.UIHoverTooltip;
            if (uiHover?.Tooltip == null || uiHover.Entity == null)
            {
                return false;
            }

            if (uiHover.Entity.Address == 0 || !uiHover.IsValid)
            {
                return false;
            }

            address = uiHover.Entity.Address;
            return true;
        }
    }
}
