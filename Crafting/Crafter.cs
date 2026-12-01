using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ExileCore.Shared;
using RegexCrafter.Core;
using RegexCrafter.Game;
using RegexCrafter.Places;
using SharpDX;

namespace RegexCrafter.Crafting
{
    /// <summary>
    /// Runs a recipe: reads every item, then repeatedly takes the currency most items need
    /// and applies it (Shift held) until each of them needs something else.
    /// </summary>
    public class Crafter(RegexCrafter core)
    {
        private const string LogName = "Crafter";
        private const int MaxClicksPerItem = 5000;

        private readonly List<RectangleF> _done = [];
        private readonly List<RectangleF> _skipped = [];

        private ItemReader Reader => core.ItemReader;

        public void Clear()
        {
            _done.Clear();
            _skipped.Clear();
        }

        public void Render()
        {
            foreach (var rect in _done)
            {
                core.Graphics.DrawFrame(rect, Color.Green, 2);
            }

            foreach (var rect in _skipped)
            {
                core.Graphics.DrawFrame(rect, Color.Red, 2);
            }
        }

        public async SyncTask<bool> Run(Recipe recipe, CancellationToken ct)
        {
            Clear();
            if (!await Reader.EnsureGameFocused(ct))
            {
                GlobalLog.Error("Game window is not focused.", LogName);
                return false;
            }

            var place = core.CraftingPlace;
            if (!await place.PrepareAsync(ct))
            {
                return false;
            }

            var items = place.GetItems();
            if (items.Count == 0)
            {
                GlobalLog.Error("No items found to craft.", LogName);
                return false;
            }

            var pending = new Dictionary<int, string>(); // item index → currency it needs next
            var usedOnce = items.Select(_ => new HashSet<string>()).ToArray();

            try
            {
                for (var i = 0; i < items.Count; i++)
                {
                    var text = await Reader.Read(items[i].ClickRect, ct);
                    if (text == null)
                    {
                        return false;
                    }

                    Resolve(i, CraftDecider.Decide(recipe, text, usedOnce[i]), items[i], pending);
                }

                while (pending.Count > 0)
                {
                    var currency = pending.Values.GroupBy(c => c).MaxBy(g => g.Count())!.Key;
                    if (!await TakeCurrency(currency, ct))
                    {
                        return false;
                    }

                    var oneTime = recipe.Steps.Any(s => s.Currency == currency && s.IsOneTimeUse);
                    foreach (var i in pending.Where(p => p.Value == currency).Select(p => p.Key).Order().ToList())
                    {
                        if (!await ApplyUntilChanged(recipe, i, items[i], currency, oneTime, usedOnce[i], pending, ct))
                        {
                            return false;
                        }
                    }

                    core.Input.CleanKeys();
                }
            }
            finally
            {
                // Runs on success, error and exception: never leave Shift held or currency on the cursor.
                core.Input.ReleaseAll();
            }

            GlobalLog.Info($"Craft finished: {_done.Count} done, {_skipped.Count} skipped.", LogName);
            return true;
        }

        /// <summary>Applies the currency until the item needs something else. False = stop the craft.</summary>
        private async SyncTask<bool> ApplyUntilChanged(Recipe recipe, int i, ItemData item, string currency, bool oneTime,
            HashSet<string> usedOnce, Dictionary<int, string> pending, CancellationToken ct)
        {
            for (var click = 0; click < MaxClicksPerItem; click++)
            {
                var (result, text) = await Reader.Apply(item.ClickRect, ct);
                switch (result)
                {
                    case ApplyResult.Failed:
                        return false;
                    case ApplyResult.Unchanged:
                        GlobalLog.Error($"{currency} did not change {item.BaseName}, skipping it.", LogName);
                        Skip(i, item, pending);
                        return true;
                }

                if (oneTime)
                {
                    usedOnce.Add(currency);
                }

                var decision = CraftDecider.Decide(recipe, text, usedOnce);
                if (decision.Kind != DecisionKind.Use || decision.Currency != currency)
                {
                    Resolve(i, decision, item, pending);
                    return true;
                }
            }

            GlobalLog.Error($"Too many clicks on {item.BaseName}.", LogName);
            Skip(i, item, pending);
            return true;
        }

        private async SyncTask<bool> TakeCurrency(string currency, CancellationToken ct)
        {
            // Take without Shift: the stash may need arrow keys to come back to the craft tab.
            return await core.CurrencyPlace.TakeCurrencyAsync(currency, ct)
                   && await core.CraftingPlace.PrepareAsync(ct)
                   && await core.Input.KeyDown(System.Windows.Forms.Keys.LShiftKey, ct);
        }

        private void Resolve(int i, Decision decision, ItemData item, Dictionary<int, string> pending)
        {
            switch (decision.Kind)
            {
                case DecisionKind.Done:
                    pending.Remove(i);
                    _done.Add(item.ClickRect);
                    break;
                case DecisionKind.Skip:
                    GlobalLog.Debug($"Skip {item.BaseName}: {decision.Reason}.", LogName);
                    Skip(i, item, pending);
                    break;
                default:
                    pending[i] = decision.Currency;
                    break;
            }
        }

        private void Skip(int i, ItemData item, Dictionary<int, string> pending)
        {
            pending.Remove(i);
            _skipped.Add(item.ClickRect);
        }
    }
}
