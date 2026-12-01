using System;
using System.Linq;
using System.Threading;
using ExileCore;
using ExileCore.Shared;
using RegexCrafter.Core;
using RegexCrafter.Crafting;
using RegexCrafter.Game;
using RegexCrafter.Places;
using Vector2 = System.Numerics.Vector2;

namespace RegexCrafter
{
    public class RegexCrafter : BaseSettingsPlugin<Settings>
    {
        private const string LogName = "RegexCrafter";

        private static readonly string[] CraftPlaceNames =
            Enum.GetValues<CraftPlaceType>().Select(x => x.GetDescription()).ToArray();

        private static readonly string[] CurrencyPlaceNames =
            Enum.GetValues<CurrencyPlaceType>().Select(x => x.GetDescription()).ToArray();

        private CancellationTokenSource _cts;
        private SyncTask<bool> _operation;
        private bool _startKeyWasDown;
        private RecipeEditor _editor;
        private Crafter _crafter;

        public Wait Wait { get; private set; }
        public InputSimulator Input { get; private set; }
        public ItemReader ItemReader { get; private set; }
        public Stash Stash { get; private set; }
        public PlayerInventory PlayerInventory { get; private set; }
        private MousePosition MousePosition { get; set; }

        public ICurrencyPlace CurrencyPlace => Settings.CurrencyPlace == CurrencyPlaceType.Stash ? Stash : PlayerInventory;

        public ICraftingPlace CraftingPlace => Settings.CraftPlace switch
        {
            CraftPlaceType.Stash => Stash,
            CraftPlaceType.MousePosition => MousePosition,
            _ => PlayerInventory
        };

        public override bool Initialise()
        {
            Name = "RegexCrafter";
            GlobalLog.Init(this);
            RegexFinder.Log = msg => GlobalLog.Debug(msg, "RegexFinder");

            Wait = new Wait(GameController);
            Input = new InputSimulator(this);
            ItemReader = new ItemReader(this);
            Stash = new Stash(this);
            PlayerInventory = new PlayerInventory(this);
            MousePosition = new MousePosition(this);
            _crafter = new Crafter(this);

            var store = new RecipeStore(ConfigDirectory, msg => GlobalLog.Error(msg, LogName));
            store.Load();
            _editor = new RecipeEditor(store);
            return base.Initialise();
        }

        public override void OnClose()
        {
            CancelCraft();
        }

        public override void DrawSettings()
        {
            base.DrawSettings();
            ImGui.Dummy(new Vector2(0, 10));

            var craftPlace = (int)Settings.CraftPlace;
            if (ImGui.Combo("Craft item place", ref craftPlace, CraftPlaceNames, CraftPlaceNames.Length))
            {
                Settings.CraftPlace = (CraftPlaceType)craftPlace;
            }

            var currencyPlace = (int)Settings.CurrencyPlace;
            if (ImGui.Combo("Currency place", ref currencyPlace, CurrencyPlaceNames, CurrencyPlaceNames.Length))
            {
                Settings.CurrencyPlace = (CurrencyPlaceType)currencyPlace;
            }

            if (ImGui.CollapsingHeader("Stash tabs"))
            {
                DrawTabCombo("Currency tab", () => Settings.TabSettings.CurrencyTab, v => Settings.TabSettings.CurrencyTab = v);
                DrawTabCombo("Delirium tab", () => Settings.TabSettings.DeliriumTab, v => Settings.TabSettings.DeliriumTab = v);
                DrawTabCombo("Craft items tab", () => Settings.TabSettings.WhereCraftItemTab, v => Settings.TabSettings.WhereCraftItemTab = v);
            }

            ImGui.Dummy(new Vector2(0, 10));
            ImGui.Separator();
            ImGui.Dummy(new Vector2(0, 10));
            _editor.Draw();
        }

        private void DrawTabCombo(string label, Func<string> get, Action<string> set)
        {
            var tabs = Stash.AllTabNames;
            var idx = Array.IndexOf(tabs, get());
            if (ImGui.Combo(label, ref idx, tabs, tabs.Length))
            {
                set(tabs[idx]);
            }
        }

        public override void Render()
        {
            if (Stash.IsVisible || PlayerInventory.IsVisible)
            {
                _crafter.Render();
            }
            else
            {
                _crafter.Clear();
            }

            if (_operation != null)
            {
                StepCraft();
            }

            var startDown = ExileCore.Input.IsKeyDown(Settings.StartCraftHotKey.Value.Key);
            if (startDown && !_startKeyWasDown && _operation == null)
            {
                StartCraft();
            }

            _startKeyWasDown = startDown;
        }

        private void StartCraft()
        {
            var recipe = Presets.Build(_editor.Current);
            if (!recipe.Validate(out var error))
            {
                GlobalLog.Error(error, LogName);
                return;
            }

            _cts = new CancellationTokenSource();
            _operation = _crafter.Run(recipe, _cts.Token);
        }

        private void StepCraft()
        {
            if ((!Stash.IsVisible && !PlayerInventory.IsVisible) ||
                ExileCore.Input.IsKeyDown(Settings.StopCraftHotKey.Value.Key))
            {
                CancelCraft();
                return;
            }

            try
            {
                TaskUtils.RunOrRestart(ref _operation, () => null);
                if (_operation == null)
                {
                    _cts?.Dispose();
                    _cts = null;
                }
            }
            catch (OperationCanceledException)
            {
                CancelCraft();
            }
            catch (Exception e)
            {
                GlobalLog.Error($"Craft crashed: {e.Message}", LogName);
                CancelCraft();
            }
        }

        private void CancelCraft()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            _operation = null;
            // An abandoned task never reaches its finally block, so clean up here.
            Input?.ReleaseAll();
            Clipboard.Instance.Dispose();
        }
    }
}
