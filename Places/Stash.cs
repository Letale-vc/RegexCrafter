using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ExileCore.PoEMemory;
using ExileCore.PoEMemory.Elements;
using ExileCore.PoEMemory.MemoryObjects;
using ExileCore.Shared;
using ExileCore.Shared.Enums;
using RegexCrafter.Game;

namespace RegexCrafter.Places
{
    public class Stash(RegexCrafter core) : ICurrencyPlace, ICraftingPlace
    {
        private const string LogName = "Stash";
        private static readonly string[] CurrencySubTabs = ["General", "Atlas"];

        private TabSettings Tabs => core.Settings.TabSettings;
        private Wait Wait => core.Wait;
        private StashElement StashUi => core.GameController.Game.IngameState.IngameUi.StashElement;
        private int CurrentIndex => StashUi.IndexVisibleStash;
        private Inventory CurrentInventory => StashUi.Inventories[CurrentIndex]?.Inventory;
        private string CurrentTabName => StashUi.Inventories[CurrentIndex]?.TabName ?? string.Empty;

        public bool IsVisible => StashUi.IsVisible;

        private IEnumerable<ServerStashTab> ServerTabs =>
            core.GameController.Game.IngameState.ServerData.PlayerStashTabs.OrderBy(x => x.VisibleIndex);

        /// <summary>Tabs that can hold currency or items to craft, for the settings combo.</summary>
        public string[] AllTabNames => ServerTabs
            .Where(x => x.TabType is InventoryTabType.Currency or InventoryTabType.Essence or InventoryTabType.Delirium
                or InventoryTabType.Normal or InventoryTabType.Premium or InventoryTabType.Quad)
            .Select(x => x.Name)
            .ToArray();

        public IReadOnlyList<ItemData> GetItems()
        {
            var inventory = CurrentInventory;
            return inventory is { IsVisible: true } ? PlaceHelper.ReadItems(inventory.VisibleInventoryItems) : [];
        }

        public SyncTask<bool> PrepareAsync(CancellationToken ct)
        {
            return SwitchTab(Tabs.WhereCraftItemTab, ct);
        }

        public async SyncTask<bool> TakeCurrencyAsync(string currency, CancellationToken ct)
        {
            var tab = currency.Contains("Delirium Orb") ? Tabs.DeliriumTab : Tabs.CurrencyTab;
            if (!await SwitchTab(tab, ct))
            {
                return false;
            }

            var item = PlaceHelper.Find(GetItems(), currency);
            if (item == null && CurrentInventory?.InvType == InventoryType.CurrencyStash)
            {
                // Currency tab has General / Atlas sub-tabs, look in the other one.
                if (await SwitchCurrencySubTab(ct))
                {
                    item = PlaceHelper.Find(GetItems(), currency);
                }
            }

            if (item is not { } found)
            {
                GlobalLog.Error($"No {currency} in stash tab '{tab}'.", LogName);
                return false;
            }

            return await PlaceHelper.TakeForUse(core, found, ct);
        }

        public async SyncTask<bool> SwitchTab(string tabName, CancellationToken ct)
        {
            if (!IsVisible)
            {
                GlobalLog.Error("Stash is not open.", LogName);
                return false;
            }

            if (CurrentTabName == tabName)
            {
                return true;
            }

            var target = ServerTabs.FirstOrDefault(x => x.Name == tabName)?.VisibleIndex ?? -1;
            if (target < 0)
            {
                GlobalLog.Error($"Stash tab '{tabName}' not found. Check tab settings.", LogName);
                return false;
            }

            for (var attempt = 0; attempt < 3 && CurrentIndex != target; attempt++)
            {
                var diff = target - CurrentIndex;
                var key = diff < 0 ? Keys.Left : Keys.Right;
                for (var i = Math.Abs(diff); i > 0; i--)
                {
                    await core.Input.KeyPress(key, ct);
                    await Wait.LatencySleep(ct);
                }

                // Wait for the game to update the index before pressing again, otherwise we overshoot.
                await Wait.For(() => CurrentIndex == target, "stash tab switch", 1000, ct);
            }

            if (CurrentIndex != target)
            {
                GlobalLog.Error($"Failed to switch to stash tab '{tabName}'.", LogName);
                return false;
            }

            return await Wait.For(() => CurrentInventory != null, "stash tab inventory", 1000, ct);
        }

        private async SyncTask<bool> SwitchCurrencySubTab(CancellationToken ct)
        {
            var inventory = CurrentInventory;
            // Children[1] is the General page, Children[2] the Atlas page.
            var generalVisible = inventory.Children.Count > 1 && inventory.Children[1].IsVisible;
            var buttonText = generalVisible ? CurrencySubTabs[1] : CurrencySubTabs[0];

            Element button = inventory.FindChildRecursive(x => x.Text == buttonText)?.Parent;
            if (button == null)
            {
                GlobalLog.Error($"Currency sub-tab button '{buttonText}' not found.", LogName);
                return false;
            }

            return await core.Input.Click(button.GetClientRectCache, ct: ct) && await Wait.Sleep(100, ct);
        }
    }
}
