using RegexCrafter.Core;
using Xunit;

namespace RegexCrafter.Tests;

public class RecipeTests
{
    [Fact]
    public void Validate_rejects_empty_target()
    {
        var recipe = Presets.Build(new CraftState { Targets = ["", " "] });
        Assert.False(recipe.Validate(out var error));
        Assert.Contains("Target", error);
    }

    [Fact]
    public void Validate_rejects_bad_regex()
    {
        var recipe = Presets.Build(new CraftState { Targets = ["\"a(b\""] });
        Assert.False(recipe.Validate(out var error));
        Assert.Contains("a(b", error);
    }

    [Fact]
    public void Validate_rejects_custom_without_steps()
    {
        var recipe = Presets.Build(new CraftState { Method = CraftMethod.Custom, Targets = ["\"x\""] });
        Assert.False(recipe.Validate(out _));
    }

    [Theory]
    [InlineData(CraftMethod.Chaos)]
    [InlineData(CraftMethod.ScouringAndAlchemy)]
    [InlineData(CraftMethod.AlterationSpam)]
    public void Presets_are_valid(CraftMethod method)
    {
        foreach (var chisel in Presets.Chisels.Keys.Append(""))
        {
            var recipe = Presets.Build(new CraftState { Method = method, IsMap = true, Chisel = chisel, Targets = ["\"x\""] });
            Assert.True(recipe.Validate(out var error), error);
        }
    }

    [Fact]
    public void Export_import_round_trip()
    {
        var state = new CraftState
        {
            Name = "maps",
            Method = CraftMethod.AlterationSpam,
            IsMap = true,
            Chisel = "Maven's Chisel of Threads",
            Targets = ["\"a\"", "\"b\""]
        };

        var copy = RecipeStore.Import(RecipeStore.Export(state));
        Assert.Equal(state.Name, copy.Name);
        Assert.Equal(state.Method, copy.Method);
        Assert.Equal(state.Chisel, copy.Chisel);
        Assert.Equal(state.Targets, copy.Targets);
    }
}

public class RecipeStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "RegexCrafterTests_" + Guid.NewGuid().ToString("N"));

    public RecipeStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Imports_legacy_files_once()
    {
        File.WriteAllText(Path.Combine(_dir, "Map"), """
            [{ "Recipe": { "CraftSteps": [], "MainConditions": ["\"pack size\""], "BaseUseCondition": "", "Name": "old map" },
               "CurrencyMethodCraftType": 2, "UseAddQuality": true, "TypeChisel": 2 }]
            """);
        File.WriteAllText(Path.Combine(_dir, "Custom Craft"), """
            [{ "Recipe": { "CraftSteps": [{ "Currency": "Regal Orb", "UseCondition": "\"magic\"" }],
                           "MainConditions": ["\"x\""], "BaseUseCondition": "\"!corrupted\"", "Name": "old custom" } }]
            """);

        var store = new RecipeStore(_dir);
        store.Load();

        var map = Assert.Single(store.Recipes, r => r.Name == "old map");
        Assert.True(map.IsMap);
        Assert.Equal(CraftMethod.AlterationSpam, map.Method);
        Assert.Equal("Maven's Chisel of Threads", map.Chisel);
        Assert.Equal(["\"pack size\""], map.Targets);

        var custom = Assert.Single(store.Recipes, r => r.Name == "old custom");
        Assert.Equal(CraftMethod.Custom, custom.Method);
        Assert.Equal("\"!corrupted\"", custom.BaseFilter);
        Assert.Equal("Regal Orb", Assert.Single(custom.CustomSteps).Currency);

        Assert.True(File.Exists(Path.Combine(_dir, "recipes.json")));
    }

    [Fact]
    public void Put_replaces_by_name_and_persists()
    {
        var store = new RecipeStore(_dir);
        store.Load();
        store.Put(new CraftState { Name = "a", Targets = ["\"1\""] });
        store.Put(new CraftState { Name = "a", Targets = ["\"2\""] });

        var reloaded = new RecipeStore(_dir);
        reloaded.Load();
        Assert.Equal(["\"2\""], Assert.Single(reloaded.Recipes).Targets);
    }

    [Fact]
    public void Put_stores_a_copy()
    {
        var store = new RecipeStore(_dir);
        store.Load();
        var state = new CraftState { Name = "a" };
        store.Put(state);
        state.Name = "changed";
        Assert.Equal("a", store.Recipes[0].Name);
    }
}
