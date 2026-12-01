using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace RegexCrafter.Core
{
    /// <summary>Saved recipes in one JSON file. On first run imports the old per-craft files.</summary>
    public class RecipeStore(string directory, Action<string> logError = null)
    {
        private const string FileName = "recipes.json";

        // Replace: otherwise Newtonsoft appends loaded items to default-initialized lists (Targets = [""]).
        private static readonly JsonSerializerSettings Json = new() { ObjectCreationHandling = ObjectCreationHandling.Replace };
        private string FilePath => Path.Combine(directory, FileName);

        public List<CraftState> Recipes { get; private set; } = [];

        public void Load()
        {
            if (!File.Exists(FilePath))
            {
                Recipes = ImportLegacy();
                Save();
                return;
            }

            try
            {
                Recipes = JsonConvert.DeserializeObject<List<CraftState>>(File.ReadAllText(FilePath), Json) ?? [];
            }
            catch (Exception e)
            {
                logError?.Invoke($"Failed to read {FilePath}: {e.Message}. Backing it up and starting empty.");
                File.Copy(FilePath, FilePath + $".{DateTime.Now:yyyyMMdd_HHmmss}.bak", true);
                Recipes = [];
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(Recipes, Formatting.Indented, Json));
            }
            catch (Exception e)
            {
                logError?.Invoke($"Failed to save {FilePath}: {e.Message}");
            }
        }

        /// <summary>Adds or replaces (by name) a copy of the state.</summary>
        public void Put(CraftState state)
        {
            var copy = Clone(state);
            var idx = Recipes.FindIndex(x => x.Name == state.Name);
            if (idx >= 0)
            {
                Recipes[idx] = copy;
            }
            else
            {
                Recipes.Add(copy);
            }

            Save();
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= Recipes.Count)
            {
                return;
            }

            Recipes.RemoveAt(index);
            Save();
        }

        public static CraftState Clone(CraftState state)
        {
            return JsonConvert.DeserializeObject<CraftState>(JsonConvert.SerializeObject(state), Json);
        }

        public static string Export(CraftState state)
        {
            return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(state)));
        }

        public static CraftState Import(string base64)
        {
            var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64.Trim()));
            return JsonConvert.DeserializeObject<CraftState>(json, Json) ?? throw new FormatException("Empty recipe.");
        }

        #region Legacy files ("Default craft", "Map", "Custom Craft")

        private static readonly string[] LegacyChiselOrder =
        [
            "Maven's Chisel of Proliferation", "Maven's Chisel of Procurement", "Maven's Chisel of Threads",
            "Maven's Chisel of Divination", "Maven's Chisel of Avarice"
        ];

        private sealed class LegacyRecipe
        {
            public List<CraftStep> CraftSteps { get; set; } = [];
            public List<string> MainConditions { get; set; } = [];
            public string BaseUseCondition { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
        }

        private sealed class LegacyState
        {
            public LegacyRecipe Recipe { get; set; } = new();
            public int CurrencyMethodCraftType { get; set; }
            public bool UseAddQuality { get; set; }
            public int TypeChisel { get; set; }
        }

        private List<CraftState> ImportLegacy()
        {
            var result = new List<CraftState>();
            foreach (var (file, kind) in new[] { ("Default craft", 0), ("Map", 1), ("Custom Craft", 2) })
            {
                var path = Path.Combine(directory, file);
                if (!File.Exists(path))
                {
                    continue;
                }

                try
                {
                    var legacy = JsonConvert.DeserializeObject<List<LegacyState>>(File.ReadAllText(path), Json) ?? [];
                    result.AddRange(legacy.Select(x => FromLegacy(x, kind)));
                }
                catch (Exception e)
                {
                    logError?.Invoke($"Skip legacy recipes '{path}': {e.Message}");
                }
            }

            return result;
        }

        private static CraftState FromLegacy(LegacyState x, int kind)
        {
            var state = new CraftState
            {
                Name = x.Recipe.Name,
                Targets = x.Recipe.MainConditions.Count > 0 ? x.Recipe.MainConditions : [string.Empty]
            };

            switch (kind)
            {
                case 2:
                    state.Method = CraftMethod.Custom;
                    state.BaseFilter = x.Recipe.BaseUseCondition;
                    state.CustomSteps = x.Recipe.CraftSteps;
                    break;
                default:
                    // Old enum: 0 Chaos, 1 Scouring+Alchemy, 2 Alteration.
                    state.Method = x.CurrencyMethodCraftType is >= 0 and <= 2 ? (CraftMethod)x.CurrencyMethodCraftType : CraftMethod.Chaos;
                    state.IsMap = kind == 1;
                    if (state.IsMap && x.UseAddQuality && x.TypeChisel >= 0 && x.TypeChisel < LegacyChiselOrder.Length)
                    {
                        state.Chisel = LegacyChiselOrder[x.TypeChisel];
                    }
                    break;
            }

            return state;
        }

        #endregion
    }
}
