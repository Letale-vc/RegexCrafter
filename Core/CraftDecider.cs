using System.Collections.Generic;
using System.Linq;

namespace RegexCrafter.Core
{
    public enum DecisionKind
    {
        /// <summary>Item matches a target.</summary>
        Done,

        /// <summary>Item is filtered out or no step applies to it.</summary>
        Skip,

        /// <summary>Apply <see cref="Decision.Currency"/>.</summary>
        Use
    }

    public readonly record struct Decision(DecisionKind Kind, string Currency = null, string Reason = null)
    {
        public static Decision Done() => new(DecisionKind.Done);
        public static Decision Skip(string reason) => new(DecisionKind.Skip, Reason: reason);
        public static Decision Use(string currency) => new(DecisionKind.Use, currency);
    }

    /// <summary>Pure crafting logic: what to do with an item, given its clipboard text.</summary>
    public static class CraftDecider
    {
        /// <param name="usedOnce">Currencies of one-time steps already applied to this item.</param>
        public static Decision Decide(Recipe recipe, string itemText, IReadOnlySet<string> usedOnce = null)
        {
            if (!string.IsNullOrWhiteSpace(recipe.BaseFilter) &&
                !RegexFinder.ContainsPatternInText(itemText, recipe.BaseFilter))
            {
                return Decision.Skip("does not match base filter");
            }

            if (recipe.Targets.Any(t => !string.IsNullOrWhiteSpace(t) && RegexFinder.ContainsPatternInText(itemText, t)))
            {
                return Decision.Done();
            }

            foreach (var step in recipe.Steps)
            {
                if (step.IsOneTimeUse && usedOnce?.Contains(step.Currency) == true)
                {
                    continue;
                }

                if (step.Applies(itemText))
                {
                    return Decision.Use(step.Currency);
                }
            }

            return Decision.Skip("no craft step applies");
        }
    }
}
