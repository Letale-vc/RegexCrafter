using System.Collections.Generic;
using System.Threading;
using ExileCore.Shared;

namespace RegexCrafter.Places
{
    /// <summary>Crafts the single item under the cursor at start.</summary>
    public class MousePosition(RegexCrafter core) : ICraftingPlace
    {
        public SyncTask<bool> PrepareAsync(CancellationToken ct)
        {
            return SyncTask.FromResult(true);
        }

        public IReadOnlyList<ItemData> GetItems()
        {
            var hover = core.GameController.Game.IngameState.UIHover;
            if (hover?.Tooltip == null || !hover.IsValid || hover.Entity == null || hover.Entity.Address == 0)
            {
                return [];
            }

            return PlaceHelper.ReadItems([hover]);
        }
    }
}
