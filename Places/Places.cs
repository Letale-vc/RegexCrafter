using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ExileCore.PoEMemory;
using ExileCore.PoEMemory.Components;
using ExileCore.Shared;
using RegexCrafter.Game;
using SharpDX;

namespace RegexCrafter.Places
{
    public readonly record struct ItemData(string BaseName, RectangleF ClickRect);

    /// <summary>Where the items to craft are.</summary>
    public interface ICraftingPlace
    {
        /// <summary>Make the items visible (e.g. switch stash tab). Called again after taking currency.</summary>
        SyncTask<bool> PrepareAsync(CancellationToken ct);

        IReadOnlyList<ItemData> GetItems();
    }

    /// <summary>Where the currency is.</summary>
    public interface ICurrencyPlace
    {
        /// <summary>Right clicks the currency so it is ready to be applied.</summary>
        SyncTask<bool> TakeCurrencyAsync(string currency, CancellationToken ct);
    }

    internal static class PlaceHelper
    {
        private const string LogName = "Place";

        public static List<ItemData> ReadItems(IEnumerable<Element> elements)
        {
            var result = new List<ItemData>();
            foreach (var element in elements ?? [])
            {
                var entity = element?.Entity;
                if (entity == null || entity.Address == 0)
                {
                    continue;
                }

                result.Add(new ItemData(entity.GetComponent<Base>()?.Name ?? string.Empty, element.GetClientRectCache));
            }

            // Column by column: top to bottom, then the next column to the right.
            return result.OrderBy(x => (int)x.ClickRect.Left).ThenBy(x => x.ClickRect.Top).ToList();
        }

        public static ItemData? Find(IEnumerable<ItemData> items, string currency)
        {
            foreach (var item in items)
            {
                if (item.BaseName.Contains(currency, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }

            return null;
        }

        public static async SyncTask<bool> TakeForUse(RegexCrafter core, ItemData item, CancellationToken ct)
        {
            GlobalLog.Debug($"Take {item.BaseName} for use.", LogName);
            if (!await core.Input.Click(item.ClickRect, MouseButtons.Right, ct))
            {
                return false;
            }

            return await core.Wait.SleepSafe(100, 200, ct);
        }
    }
}
