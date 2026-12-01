using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace RegexCrafter.Core
{
    public enum CraftMethod
    {
        [Description("Chaos spam")] Chaos,
        [Description("Scouring + Alchemy")] ScouringAndAlchemy,
        [Description("Alteration spam")] AlterationSpam,
        [Description("Custom")] Custom
    }

    /// <summary>One currency and when to use it. Property names are kept for saved-recipe compatibility.</summary>
    public class CraftStep
    {
        public string Currency { get; set; } = string.Empty;

        /// <summary>Use the currency only if the item matches this. Empty = always.</summary>
        public string UseCondition { get; set; } = string.Empty;

        /// <summary>Don't use the currency if the item matches this. Empty = never stop.</summary>
        public string StopUseCondition { get; set; } = string.Empty;

        /// <summary>Apply at most once per item.</summary>
        public bool IsOneTimeUse { get; set; }

        public bool Applies(string text)
        {
            var use = string.IsNullOrWhiteSpace(UseCondition) || RegexFinder.ContainsPatternInText(text, UseCondition);
            var stop = !string.IsNullOrWhiteSpace(StopUseCondition) && RegexFinder.ContainsPatternInText(text, StopUseCondition);
            return use && !stop;
        }
    }

    /// <summary>What the user edits and saves.</summary>
    public class CraftState
    {
        public string Name { get; set; } = string.Empty;
        public CraftMethod Method { get; set; } = CraftMethod.Chaos;
        public bool IsMap { get; set; }

        /// <summary>Chisel used on maps before rolling. Empty = none.</summary>
        public string Chisel { get; set; } = string.Empty;

        /// <summary>Only for <see cref="CraftMethod.Custom"/>: items not matching it are skipped.</summary>
        public string BaseFilter { get; set; } = string.Empty;

        /// <summary>Craft is done when any of these matches.</summary>
        public List<string> Targets { get; set; } = [string.Empty];

        /// <summary>Only for <see cref="CraftMethod.Custom"/>.</summary>
        public List<CraftStep> CustomSteps { get; set; } = [];
    }

    /// <summary>Resolved recipe the crafter runs: filter, targets and ordered steps (first applicable wins).</summary>
    public sealed record Recipe(string BaseFilter, IReadOnlyList<string> Targets, IReadOnlyList<CraftStep> Steps)
    {
        public bool Validate(out string error)
        {
            var targets = Targets.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            if (targets.Count == 0)
            {
                error = "Target regex is empty.";
                return false;
            }

            if (Steps.Count == 0)
            {
                error = "No craft steps.";
                return false;
            }

            if (Steps.Any(s => string.IsNullOrWhiteSpace(s.Currency)))
            {
                error = "A craft step has no currency.";
                return false;
            }

            var patterns = targets
                .Append(BaseFilter)
                .Concat(Steps.SelectMany(s => new[] { s.UseCondition, s.StopUseCondition }))
                .Where(p => !string.IsNullOrWhiteSpace(p));
            foreach (var pattern in patterns)
            {
                if (!RegexFinder.Validate(pattern, out var regexError))
                {
                    error = $"Invalid regex \"{pattern}\": {regexError}";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}
