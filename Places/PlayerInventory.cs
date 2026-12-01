using System.Collections.Generic;
using System.Threading;
using ExileCore.Shared;
using ExileCore.Shared.Enums;
using RegexCrafter.Game;

namespace RegexCrafter.Places
{
    public class PlayerInventory(RegexCrafter core) : ICurrencyPlace, ICraftingPlace
    {
        private const string LogName = "PlayerInventory";

        public bool IsVisible => core.GameController.Game.IngameState.IngameUi.InventoryPanel.IsVisible;

        public IReadOnlyList<ItemData> GetItems()
        {
            var inventory = core.GameController.IngameState.IngameUi.InventoryPanel[InventoryIndex.PlayerInventory];
            return PlaceHelper.ReadItems(inventory?.VisibleInventoryItems);
        }

        public SyncTask<bool> PrepareAsync(CancellationToken ct)
        {
            return SyncTask.FromResult(IsVisible);
        }

        public async SyncTask<bool> TakeCurrencyAsync(string currency, CancellationToken ct)
        {
            if (PlaceHelper.Find(GetItems(), currency) is not { } item)
            {
                GlobalLog.Error($"No {currency} in player inventory.", LogName);
                return false;
            }

            return await PlaceHelper.TakeForUse(core, item, ct);
        }
    }
}
