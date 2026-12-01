using System.Collections.Generic;
using System.Linq;

namespace RegexCrafter.Core
{
    public static class Currency
    {
        public const string Chaos = "Chaos Orb";
        public const string Alteration = "Orb of Alteration";
        public const string Transmutation = "Orb of Transmutation";
        public const string Scouring = "Orb of Scouring";
        public const string Alchemy = "Orb of Alchemy";
    }

    /// <summary>Turns a <see cref="CraftState"/> into a runnable <see cref="Recipe"/>.</summary>
    public static class Presets
    {
        public const string DefaultBaseFilter = "\"!corrupted|currency\"";
        public const string MapBaseFilter = "\"!corrupted\" \"item class: maps\"";

        // Anchored to the "Rarity: X" line, otherwise map mods like "more Magic Monsters" match.
        private const string Normal = "\"^rarity: normal\"";
        private const string Magic = "\"^rarity: magic\"";
        private const string Rare = "\"^rarity: rare\"";

        /// <summary>Chisel name → regex fragment of its "Quality (...)" line on a map, e.g. "Quality (Threads): +20%".</summary>
        public static readonly IReadOnlyDictionary<string, string> Chisels = new Dictionary<string, string>
        {
            ["Maven's Chisel of Proliferation"] = @"ze\)",   // (Pack Size)
            ["Maven's Chisel of Procurement"] = @"ty\)",     // (Rarity)
            ["Maven's Chisel of Threads"] = @"\(threads\)",
            ["Maven's Chisel of Divination"] = "div",
            ["Maven's Chisel of Avarice"] = "urr",           // (Currency)
        };

        public static Recipe Build(CraftState state)
        {
            if (state.Method == CraftMethod.Custom)
            {
                return new Recipe(state.BaseFilter, state.Targets, state.CustomSteps);
            }

            var steps = new List<CraftStep>();
            if (state.IsMap && Chisels.TryGetValue(state.Chisel ?? string.Empty, out var quality))
            {
                steps.Add(ChiselStep(state.Chisel, quality));
            }

            steps.AddRange(MethodSteps(state.Method));
            return new Recipe(state.IsMap ? MapBaseFilter : DefaultBaseFilter, state.Targets, steps);
        }

        /// <summary>Order matters: the first step that applies to an item is used.</summary>
        public static IEnumerable<CraftStep> MethodSteps(CraftMethod method)
        {
            return method switch
            {
                CraftMethod.Chaos =>
                [
                    Step(Currency.Scouring, Magic),
                    Step(Currency.Alchemy, Normal),
                    Step(Currency.Chaos, Rare),
                ],
                CraftMethod.ScouringAndAlchemy =>
                [
                    Step(Currency.Scouring, "\"^rarity: (rare|magic)\""),
                    Step(Currency.Alchemy, Normal),
                ],
                CraftMethod.AlterationSpam =>
                [
                    Step(Currency.Scouring, Rare),
                    Step(Currency.Transmutation, Normal),
                    Step(Currency.Alteration, Magic),
                ],
                _ => Enumerable.Empty<CraftStep>()
            };
        }

        /// <summary>Use the chisel until the map has at least 20% of its quality type.</summary>
        public static CraftStep ChiselStep(string chisel, string qualityRegex)
        {
            return new CraftStep
            {
                Currency = chisel,
                UseCondition = $"\"!{qualityRegex}.*([2-9]\\d|\\d{{3}})%\""
            };
        }

        private static CraftStep Step(string currency, string useCondition)
        {
            return new CraftStep { Currency = currency, UseCondition = useCondition };
        }
    }
}
