using System;
using System.Linq;
using RegexCrafter.Core;
using RegexCrafter.Game;
using Vector2 = System.Numerics.Vector2;

namespace RegexCrafter.Crafting
{
    /// <summary>ImGui editor for the current recipe plus the saved recipe list.</summary>
    public class RecipeEditor(RecipeStore store)
    {
        private const string LogName = "Recipe";
        private static readonly CraftMethod[] Methods = Enum.GetValues<CraftMethod>();
        private static readonly string[] MethodNames = Methods.Select(m => m.GetDescription()).ToArray();
        private static readonly string[] ChiselNames = ["None", .. Presets.Chisels.Keys];

        private string _importText = string.Empty;
        private int _savedIndex;

        public CraftState Current { get; private set; } = new();

        public void Draw()
        {
            DrawSaved();
            Spacer();
            DrawMethod();
            Spacer();
            DrawTargets();
            if (Current.Method == CraftMethod.Custom)
            {
                Spacer();
                DrawCustomSteps();
            }
        }

        private void DrawSaved()
        {
            var names = store.Recipes.Select(x => x.Name).ToArray();
            ImGui.Combo("Saved recipes", ref _savedIndex, names, names.Length);
            ImGui.SameLine();
            if (ImGui.Button("Load") && _savedIndex >= 0 && _savedIndex < names.Length)
            {
                Current = RecipeStore.Clone(store.Recipes[_savedIndex]);
            }

            ImGui.SameLine();
            if (ImGui.Button("Remove"))
            {
                store.RemoveAt(_savedIndex);
                _savedIndex = Math.Clamp(_savedIndex, 0, Math.Max(0, store.Recipes.Count - 1));
            }

            var name = Current.Name;
            if (ImGui.InputText("Recipe name", ref name, 100))
            {
                Current.Name = name;
            }

            ImGui.SameLine();
            if (ImGui.Button("Save"))
            {
                store.Put(Current);
            }

            ImGui.SameLine();
            if (ImGui.Button("New"))
            {
                Current = new CraftState();
            }

            ImGui.InputText("##ImportExport", ref _importText, 10240);
            ImGui.SameLine();
            if (ImGui.Button("Import"))
            {
                try
                {
                    Current = RecipeStore.Import(_importText);
                }
                catch (Exception e)
                {
                    GlobalLog.Error($"Import failed: {e.Message}", LogName);
                }
            }

            ImGui.SameLine();
            if (ImGui.Button("Export"))
            {
                _importText = RecipeStore.Export(Current);
                Clipboard.SetClipboardText(_importText);
                GlobalLog.Info("Recipe copied to clipboard.", LogName);
            }
        }

        private void DrawMethod()
        {
            var method = Array.IndexOf(Methods, Current.Method);
            if (ImGui.Combo("Craft method", ref method, MethodNames, MethodNames.Length))
            {
                Current.Method = Methods[method];
            }

            if (Current.Method == CraftMethod.Custom)
            {
                var filter = Current.BaseFilter;
                if (ImGui.InputText("Base filter", ref filter, 1024))
                {
                    Current.BaseFilter = filter;
                }

                Tooltip("Items not matching this are skipped. Empty = all items.");
                return;
            }

            var isMap = Current.IsMap;
            if (ImGui.Checkbox("Maps", ref isMap))
            {
                Current.IsMap = isMap;
            }

            if (Current.IsMap)
            {
                ImGui.SameLine();
                var chisel = Math.Max(0, Array.IndexOf(ChiselNames, Current.Chisel));
                if (ImGui.Combo("Chisel", ref chisel, ChiselNames, ChiselNames.Length))
                {
                    Current.Chisel = chisel == 0 ? string.Empty : ChiselNames[chisel];
                }
            }
        }

        private void DrawTargets()
        {
            ImGui.Text("Target (craft stops when any matches):");
            var remove = -1;
            for (var i = 0; i < Current.Targets.Count; i++)
            {
                var pattern = Current.Targets[i];
                if (ImGui.InputText($"##target{i}", ref pattern, 1024))
                {
                    Current.Targets[i] = pattern;
                }

                ImGui.SameLine();
                if (ImGui.Button($"X##target{i}"))
                {
                    remove = i;
                }
            }

            if (remove >= 0)
            {
                Current.Targets.RemoveAt(remove);
            }

            if (Current.Targets.Count == 0 || ImGui.Button("Add target"))
            {
                Current.Targets.Add(string.Empty);
            }
        }

        private void DrawCustomSteps()
        {
            ImGui.Text("Steps (the first one that applies to an item is used):");
            var steps = Current.CustomSteps;
            for (var i = 0; i < steps.Count; i++)
            {
                if (ImGui.Button($"X##step{i}"))
                {
                    steps.RemoveAt(i);
                    break;
                }

                ImGui.SameLine();
                if (ImGui.ArrowButton($"up{i}", ImGuiDir.Up) && i > 0)
                {
                    (steps[i - 1], steps[i]) = (steps[i], steps[i - 1]);
                }

                ImGui.SameLine();
                if (ImGui.ArrowButton($"down{i}", ImGuiDir.Down) && i < steps.Count - 1)
                {
                    (steps[i + 1], steps[i]) = (steps[i], steps[i + 1]);
                }

                ImGui.SameLine();
                var step = steps[i];
                if (!ImGui.CollapsingHeader($"{i + 1}: {step.Currency}###step{i}"))
                {
                    continue;
                }

                var currency = step.Currency;
                if (ImGui.InputText($"Currency##{i}", ref currency, 256))
                {
                    step.Currency = currency;
                }

                var use = step.UseCondition;
                if (ImGui.InputText($"Use if##{i}", ref use, 1024))
                {
                    step.UseCondition = use;
                }

                var stop = step.StopUseCondition;
                if (ImGui.InputText($"Don't use if##{i}", ref stop, 1024))
                {
                    step.StopUseCondition = stop;
                }

                var once = step.IsOneTimeUse;
                if (ImGui.Checkbox($"Once per item##{i}", ref once))
                {
                    step.IsOneTimeUse = once;
                }
            }

            if (ImGui.Button("Add step"))
            {
                steps.Add(new CraftStep());
            }
        }

        private static void Spacer()
        {
            ImGui.Dummy(new Vector2(0, 8));
            ImGui.Separator();
            ImGui.Dummy(new Vector2(0, 8));
        }

        private static void Tooltip(string text)
        {
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(text);
            }
        }
    }
}
