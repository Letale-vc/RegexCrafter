using System.Windows.Forms;
using ExileCore.Shared.Attributes;
using ExileCore.Shared.Interfaces;
using ExileCore.Shared.Nodes;
using RegexCrafter.Enums;

namespace RegexCrafter
{
    public class Settings : ISettings
    {
        public ToggleNode Debug { get; set; } = new(false);
        public HotkeyNodeV2 StartCraftHotKey { get; set; } = new(Keys.F9);
        public HotkeyNodeV2 StopCraftHotKey { get; set; } = new(Keys.Delete);
        public TabSettings TabSettings { get; set; } = new();

        [Submenu(CollapsedByDefault = true)]
        public MouseSettings Mouse { get; set; } = new();
        public CraftPlaceType CraftPlace { get; set; } = 0;
        public CurrencyPlaceType CurrencyPlace { get; set; } = 0;
        public ToggleNode Enable { get; set; } = new(true);
    }

    [Submenu(CollapsedByDefault = true)]
    public class MouseSettings
    {
        [Menu("Smooth mouse move", "Off = cursor jumps to the target instantly.")]
        public ToggleNode SmoothMove { get; set; } = new(true);

        [Menu("Max move frames", "Upper limit of frames one mouse move takes. Lower = faster.")]
        public RangeNode<int> MaxMoveFrames { get; set; } = new(5, 1, 20);

        [Menu("Pixels per frame", "Distance covered per frame. Higher = faster.")]
        public RangeNode<int> PixelsPerFrame { get; set; } = new(200, 20, 1000);

        [Menu("Click padding (px)", "Random click point stays this far from the item edge.")]
        public RangeNode<int> ClickPadding { get; set; } = new(20, 0, 40);

        [Menu("Click hold min (ms)")]
        public RangeNode<int> ClickHoldMin { get; set; } = new(20, 0, 300);

        [Menu("Click hold max (ms)")]
        public RangeNode<int> ClickHoldMax { get; set; } = new(45, 0, 300);

        [Menu("Action delay min (ms)", "Pause after every key press, click and mouse move.")]
        public RangeNode<int> ActionDelayMin { get; set; } = new(15, 0, 500);

        [Menu("Action delay max (ms)")]
        public RangeNode<int> ActionDelayMax { get; set; } = new(35, 0, 500);
    }

    public class TabSettings
    {
        public string CurrencyTab { get; set; } = string.Empty;
        public string DeliriumTab { get; set; } = string.Empty;

        // public string DumpTab { get; set; } = string.Empty;
        // public string DelveTab { get; set; } = string.Empty;
        public string WhereCraftItemTab { get; set; } = string.Empty;
        // public string WhereDoneItemTab { get; set; } = string.Empty;
    }
}
