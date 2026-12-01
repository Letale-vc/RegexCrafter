using ExileCore.Shared;
using ImGuiNET;
using Newtonsoft.Json;
using RegexCrafter.Enums;
using RegexCrafter.Helpers;
using RegexCrafter.Interface;
using RegexCrafter.Models;
using RegexCrafter.Places;
using RegexCrafter.Services;
using SharpDX;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Encoding = System.Text.Encoding;
using Vector2 = System.Numerics.Vector2;

namespace RegexCrafter.Crafting
{
    public class CraftState
    {
        public Recipe Recipe { get; set; } = new();
    }

    public abstract class CraftBase<TState> : ICrafting where TState : CraftState, new()
    {
        private const string LogName = "Craft";
        private readonly RegexCrafter _core;
        private readonly List<TState> _stateList;
        private string _importExportText = string.Empty;
        private int _stateIndex;

        protected CraftBase(RegexCrafter core)
        {
            _core = core;
            _stateList = GetFileState();
        }

        private List<RectangleF> DoneRenderRects { get; } = [];
        private List<RectangleF> InvalidItemsRects { get; } = [];
        private Dictionary<long, InventoryItemData> DoneCraftItem { get; } = [];
        private Dictionary<long, InventoryItemData> NoValidItems { get; } = [];
        protected abstract TState CurrentState { get; set; }
        private Scripts Scripts => _core.Scripts;
        private Stash Stash => _core.Stash;
        private PlayerInventory PlayerInventory => _core.PlayerInventory;
        protected Settings Settings => _core.Settings;
        protected ICurrencyPlace CurrencyPlace => _core.CurrencyPlace;
        private ICraftingPlace CraftingPlace => _core.CraftingPlace;
        private string PathFileState => Path.Combine(_core.ConfigDirectory, Name);


        public abstract string Name { get; }

        public void Clean()
        {
            DoneRenderRects.Clear();
            InvalidItemsRects.Clear();
            NoValidItems.Clear();
            DoneCraftItem.Clear();
        }

        public void Render()
        {
            if (!Stash.IsVisible && !PlayerInventory.IsVisible)
            {
                Clean();
                return;
            }

            foreach (var rect in DoneRenderRects)
            {
                _core.Graphics.DrawFrame(rect, Color.Green, 2);
            }

            foreach (var rect in InvalidItemsRects)
            {
                _core.Graphics.DrawFrame(rect, Color.Red, 2);
            }
        }

        public virtual void DrawSettings()
        {
            ImGui.InputText("Import/export##ImportExportText", ref _importExportText, 10240);
            if (ImGui.Button("Import##Import"))
            {
                Import();
            }

            ImGui.SameLine();
            if (ImGui.Button("Export##Export"))
            {
                Export();
            }

            ImGui.Dummy(new Vector2(0, 20));
            var stateNameList = _stateList.Select(x => x.Recipe.Name).ToArray();
            ImGui.Combo("Saved crafts", ref _stateIndex, stateNameList, _stateList.Count);
            ImGui.SameLine();
            if (ImGui.Button("Load") && _stateIndex >= 0 && _stateIndex < _stateList.Count)
            {
                CurrentState = _stateList[_stateIndex];
            }

            ImGui.SameLine();
            if (ImGui.Button("Remove") && _stateIndex >= 0 && _stateIndex < _stateList.Count)
            {
                _stateList.RemoveAt(_stateIndex);
                _stateIndex = Math.Clamp(_stateIndex, 0, Math.Max(0, _stateList.Count - 1));
                UpdateFileState();
            }

            var nameTemp = CurrentState.Recipe.Name;
            if (ImGui.InputText("Recipe Name", ref nameTemp, 100))
            {
                CurrentState.Recipe.Name = nameTemp;
            }

            if (ImGui.Button("Save"))
            {
                UpdateLocalState(CurrentState);
            }

            ImGui.SameLine();
            if (ImGui.Button("Reset"))
            {
                CurrentState = new TState();
            }

            ImGui.Dummy(new Vector2(0, 10));
            ImGui.Separator();
            ImGui.Dummy(new Vector2(0, 10));
        }


        public void OnClose()
        {
            UpdateFileState();
        }

        public async SyncTask<bool> Start(CancellationToken ct = default)
        {
            Clean();
            BeforeStart();
            if (!PreCraftCheck())
            {
                return false;
            }

            var (success, items) = await CraftingPlace.GetItemsAsync();
            if (!success || items == null || items.Count == 0)
            {
                GlobalLog.Error("No items found to craft.", LogName);
                return false;
            }

            var resolved = new HashSet<int>(items.Count);
            var usedOneTime = new HashSet<string>();
            try
            {
                while (resolved.Count < items.Count)
                {
                    // Items that got at least one click in this pass. An item nobody clicked is stuck: no step applies to it.
                    var progressed = new HashSet<int>();

                    foreach (var step in CurrentState.Recipe.CraftSteps)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (step.IsOneTimeUse && !usedOneTime.Add(step.Currency))
                        {
                            continue;
                        }

                        if (!await Scripts.TakeCurrencyForUse(step.Currency, false, ct))
                        {
                            return false;
                        }

                        // Currency may live in another stash tab, switch back to the items before holding Shift.
                        if (!await CraftingPlace.PrepareCraftingPlace())
                        {
                            GlobalLog.Error("Failed to prepare crafting place.", LogName);
                            return false;
                        }

                        if (!await Scripts.HoldShift(ct))
                        {
                            return false;
                        }

                        for (var i = 0; i < items.Count; i++)
                        {
                            if (resolved.Contains(i)) continue;

                            var idx = i;
                            var result = await Scripts.ClickUntilCondition(items[idx].ClickRect,
                                text => Evaluate(step, text, idx, items[idx].ClickRect, resolved, progressed), 5000, ct);

                            if (result == ClickResult.Failed)
                            {
                                return false;
                            }

                            if (result == ClickResult.ItemUnchanged)
                            {
                                MarkInvalid(idx, items[idx].ClickRect, resolved);
                            }
                        }

                        Scripts.ClearInput();
                    }

                    for (var i = 0; i < items.Count; i++)
                    {
                        if (!resolved.Contains(i) && !progressed.Contains(i))
                        {
                            GlobalLog.Error($"No craft step applies to item {items[i].BaseName}, skipping it.", LogName);
                            MarkInvalid(i, items[i].ClickRect, resolved);
                        }
                    }

                    await TaskUtils.NextFrame();
                }
            }
            finally
            {
                // Runs on success, error and exceptions: never leave Shift held or currency on the cursor.
                Scripts.ReleaseAll();
            }

            GlobalLog.Info($"Craft finished: {DoneRenderRects.Count} done, {InvalidItemsRects.Count} skipped.", LogName);
            return true;
        }

        private CraftingAction Evaluate(CraftStep step, string text, int idx, RectangleF rect,
            HashSet<int> resolved, HashSet<int> progressed)
        {
            if (!CurrentState.Recipe.IsBaseUseCondition(text))
            {
                MarkInvalid(idx, rect, resolved);
                return CraftingAction.Skip;
            }

            if (CurrentState.Recipe.IsMainCondition(text))
            {
                DoneRenderRects.Add(rect);
                resolved.Add(idx);
                return CraftingAction.Complete;
            }

            if (!step.IsUseCondition(text) || step.IsStopUseCondition(text))
            {
                return CraftingAction.Skip;
            }

            progressed.Add(idx);
            return CraftingAction.Continue;
        }

        private void MarkInvalid(int idx, RectangleF rect, HashSet<int> resolved)
        {
            if (resolved.Add(idx))
            {
                InvalidItemsRects.Add(rect);
            }
        }

        private bool PreCraftCheck()
        {
            var recipe = CurrentState.Recipe;
            if (recipe.MainConditions.All(string.IsNullOrWhiteSpace))
            {
                GlobalLog.Error("Regex pattern is empty.", LogName);
                return false;
            }

            if (recipe.CraftSteps.Count == 0)
            {
                GlobalLog.Error("Craft steps are empty.", LogName);
                return false;
            }

            var patterns = recipe.MainConditions
                .Append(recipe.BaseUseCondition)
                .Concat(recipe.CraftSteps.SelectMany(s => new[] { s.UseCondition, s.StopUseCondition }))
                .Where(p => !string.IsNullOrWhiteSpace(p));
            foreach (var pattern in patterns)
            {
                if (!RegexFinder.Validate(pattern, out var error))
                {
                    GlobalLog.Error($"Invalid regex \"{pattern}\": {error}", LogName);
                    return false;
                }
            }

            return true;
        }

        protected virtual void BeforeStart()
        {
        }

        private void Import()
        {
            try
            {
                var jsonStr = Encoding.UTF8.GetString(Convert.FromBase64String(_importExportText.Trim()));
                CurrentState = JsonConvert.DeserializeObject<TState>(jsonStr) ?? throw new Exception("empty recipe");
            }
            catch (Exception e)
            {
                GlobalLog.Error($"Import failed: {e.Message}", LogName);
            }
        }

        private void Export()
        {
            var jsonStr = JsonConvert.SerializeObject(CurrentState);
            _importExportText = Convert.ToBase64String(Encoding.UTF8.GetBytes(jsonStr));
            Clipboard.SetClipboardText(_importExportText);
            GlobalLog.Info($"Copy to clipboard: {_importExportText}", LogName);
        }

        private void UpdateLocalState(TState state)
        {
            var idx = _stateList.FindIndex(x => x.Recipe.Name == state.Recipe.Name);
            if (idx >= 0)
            {
                _stateList[idx] = state;
            }
            else
            {
                _stateList.Add(state);
            }

            UpdateFileState();
        }

        private void UpdateFileState()
        {
            try
            {
                File.WriteAllText(PathFileState, JsonConvert.SerializeObject(_stateList, Formatting.Indented));
                GlobalLog.Debug($"Update file: {PathFileState}.", LogName);
            }
            catch (Exception ex)
            {
                GlobalLog.Error($"Failed to update state file '{PathFileState}': {ex.Message}", LogName);
            }
        }

        private void CreateFile()
        {
            try
            {
                File.WriteAllText(PathFileState, JsonConvert.SerializeObject(new List<TState>(), Formatting.Indented));
                GlobalLog.Debug($"Created file: {PathFileState}.", LogName);
            }
            catch (Exception ex)
            {
                GlobalLog.Error($"Failed to create state file '{PathFileState}': {ex.Message}", LogName);
            }
        }

        private bool TryLoadStateFile(out List<TState> list)
        {
            list = [];
            try
            {
                var content = File.ReadAllText(PathFileState);
                var deserialized = JsonConvert.DeserializeObject<List<TState>>(content);
                if (deserialized == null)
                {
                    throw new Exception("Deserialized list is null");
                }

                list = deserialized;
                return true;
            }
            catch (Exception ex)
            {
                HandleCorruptedStateFile(ex);
                return false;
            }
        }

        private void HandleCorruptedStateFile(Exception ex)
        {
            GlobalLog.Error($"Failed to deserialize state file '{PathFileState}': {ex.Message}", LogName);
            TryBackupCorruptedFile();
            CreateFile();
        }

        private void TryBackupCorruptedFile()
        {
            try
            {
                if (!File.Exists(PathFileState))
                {
                    return;
                }

                var backupPath = PathFileState + ".old";
                if (File.Exists(backupPath))
                {
                    var ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    backupPath = PathFileState + $".{ts}.old";
                }

                File.Move(PathFileState, backupPath);
                GlobalLog.Debug($"Corrupted state file renamed to: {backupPath}", LogName);
            }
            catch (Exception renameEx)
            {
                GlobalLog.Error($"Failed to rename corrupted state file: {renameEx.Message}", LogName);
            }
        }

        private List<TState> GetFileState()
        {
            if (!Path.Exists(PathFileState))
            {
                CreateFile();
            }

            return TryLoadStateFile(out var list) ? list : [];
        }
    }
}
