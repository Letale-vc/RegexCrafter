using RegexCrafter.Core;
using Xunit;

namespace RegexCrafter.Tests;

public class CraftDeciderTests
{
    private const string Threads = "Maven's Chisel of Threads";

    private static Recipe MapRecipe(CraftMethod method = CraftMethod.Chaos, string chisel = "", string target = "\"nothing matches this\"")
    {
        return Presets.Build(new CraftState { Method = method, IsMap = true, Chisel = chisel, Targets = [target] });
    }

    [Fact]
    public void Map_fragment_is_not_a_map()
    {
        var decision = CraftDecider.Decide(MapRecipe(), ItemTexts.BlightThread);
        Assert.Equal(DecisionKind.Skip, decision.Kind);
    }

    [Fact]
    public void Currency_is_not_a_map()
    {
        Assert.Equal(DecisionKind.Skip, CraftDecider.Decide(MapRecipe(), ItemTexts.ChiselOfThreads).Kind);
    }

    [Fact]
    public void Corrupted_map_is_skipped()
    {
        Assert.Equal(DecisionKind.Skip, CraftDecider.Decide(MapRecipe(), ItemTexts.CorruptedMap).Kind);
    }

    [Fact]
    public void Target_match_is_done()
    {
        var recipe = MapRecipe(target: "\"pack size: \\+2[5-9]\"");
        Assert.Equal(DecisionKind.Done, CraftDecider.Decide(recipe, ItemTexts.RareMapThreads20).Kind);
    }

    [Fact]
    public void Any_of_several_targets_is_done()
    {
        var recipe = Presets.Build(new CraftState { IsMap = true, Targets = ["\"nope\"", "", "\"more threads\""] });
        Assert.Equal(DecisionKind.Done, CraftDecider.Decide(recipe, ItemTexts.RareMapThreads20).Kind);
    }

    [Theory]
    [MemberData(nameof(ChaosCases))]
    public void Chaos_spam_picks_currency_by_rarity(string text, string expected)
    {
        Assert.Equal(Decision.Use(expected), CraftDecider.Decide(MapRecipe(), text));
    }

    public static TheoryData<string, string> ChaosCases => new()
    {
        { ItemTexts.RareMapThreads20, Currency.Chaos },
        { ItemTexts.MagicMap, Currency.Scouring },
        { ItemTexts.NormalMap, Currency.Alchemy },
    };

    [Fact]
    public void Rare_map_with_magic_monsters_mod_gets_chaos_not_scouring()
    {
        Assert.Equal(Decision.Use(Currency.Chaos), CraftDecider.Decide(MapRecipe(), ItemTexts.RareMapWithMagicMonstersMod));
    }

    [Fact]
    public void Alteration_spam_scours_rare_and_alts_magic()
    {
        var recipe = MapRecipe(CraftMethod.AlterationSpam);
        Assert.Equal(Decision.Use(Currency.Scouring), CraftDecider.Decide(recipe, ItemTexts.RareMapThreads20));
        Assert.Equal(Decision.Use(Currency.Transmutation), CraftDecider.Decide(recipe, ItemTexts.NormalMap));
        Assert.Equal(Decision.Use(Currency.Alteration), CraftDecider.Decide(recipe, ItemTexts.MagicMap));
    }

    [Fact]
    public void Chisel_is_used_below_20_percent()
    {
        Assert.Equal(Decision.Use(Threads), CraftDecider.Decide(MapRecipe(chisel: Threads), ItemTexts.RareMapThreads10));
    }

    [Fact]
    public void Chisel_is_not_used_at_20_percent()
    {
        Assert.Equal(Decision.Use(Currency.Chaos), CraftDecider.Decide(MapRecipe(chisel: Threads), ItemTexts.RareMapThreads20));
    }

    [Fact]
    public void Chisel_is_ignored_for_non_map_recipes()
    {
        var recipe = Presets.Build(new CraftState { IsMap = false, Chisel = Threads, Targets = ["\"x\""] });
        Assert.DoesNotContain(recipe.Steps, s => s.Currency == Threads);
    }

    [Fact]
    public void One_time_step_is_not_repeated()
    {
        var recipe = new Recipe("", ["\"nothing\""],
        [
            new CraftStep { Currency = "Once", IsOneTimeUse = true },
            new CraftStep { Currency = "Then" },
        ]);

        Assert.Equal(Decision.Use("Once"), CraftDecider.Decide(recipe, ItemTexts.NormalMap));
        Assert.Equal(Decision.Use("Then"), CraftDecider.Decide(recipe, ItemTexts.NormalMap, new HashSet<string> { "Once" }));
    }

    [Fact]
    public void Stop_condition_blocks_step()
    {
        var recipe = new Recipe("", ["\"nothing\""],
        [
            new CraftStep { Currency = "A", StopUseCondition = "\"^rarity: rare\"" },
        ]);

        Assert.Equal(DecisionKind.Skip, CraftDecider.Decide(recipe, ItemTexts.RareMapThreads20).Kind);
        Assert.Equal(Decision.Use("A"), CraftDecider.Decide(recipe, ItemTexts.MagicMap));
    }

    [Fact]
    public void No_applicable_step_is_skip()
    {
        var recipe = MapRecipe(CraftMethod.ScouringAndAlchemy);
        var unique = ItemTexts.RareMapThreads20.Replace("Rarity: Rare", "Rarity: Unique");
        Assert.Equal(DecisionKind.Skip, CraftDecider.Decide(recipe, unique).Kind);
    }
}
