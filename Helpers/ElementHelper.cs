using System.Windows.Forms;
using ExileCore.PoEMemory;
using ExileCore.PoEMemory.Components;
using ExileCore.Shared;
using ExileCore.Shared.Enums;
using Cursor = ExileCore.PoEMemory.MemoryObjects.Cursor;

namespace RegexCrafter.Helpers
{
    public static class ElementHelper
    {
        private const string LogName = "ElementHelper";
        private static InputSimulator _input;
        private static Cursor _cursor;
        private static Wait _wait;

        public static void Init(Cursor cursor, InputSimulator input, Wait wait)
        {
            _cursor = cursor;
            _input = input;
            _wait = wait;
        }

        public static async SyncTask<bool> MoveTo(this Element element)
        {
            if (element.IsVisible)
            {
                return await _input.MoveMouse(element.GetClientRectCache);
            }
            return false;
        }

        public static async SyncTask<bool> MoveAndClick(this Element element)
        {
            if (element.IsVisible)
            {
                return await _input.Click(element.GetClientRectCache);
            }
            return false;
        }

        public static async SyncTask<bool> MoveAndClick(this Element element, MouseButtons button)
        {
            if (element.IsVisible)
            {
                return await _input.Click(element.GetClientRectCache, button);
            }
            return false;
        }

        public static async SyncTask<bool> OnTakeForUse(this Element element)
        {
            if (!IsValidItem(element, nameof(OnTakeForUse)))
            {
                return false;
            }

            var rect = element.GetClientRectCache;
            GlobalLog.Debug($"OnTakeForUse: right click {element.Entity.Path} at {rect}", LogName);
            if (!await _input.Click(rect, MouseButtons.Right))
            {
                GlobalLog.Error($"OnTakeForUse: right click failed at {rect}", LogName);
                return false;
            }

            await _wait.SleepSafe(100, 200); // Give some time for the cursor to change action
            return true;
        }

        private static bool IsValidItem(Element element, string caller)
        {
            string error = null;
            if (element == null) error = "element is null";
            else if (!element.IsVisible) error = "element is not visible";
            else if (element.Entity == null) error = "entity is null";
            else if (element.Entity.Type != EntityType.Item) error = $"entity type is {element.Entity.Type}";

            if (error == null)
            {
                return true;
            }

            GlobalLog.Error($"{caller}: {error}", LogName);
            return false;
        }

        public static async SyncTask<bool> OnTakeForHold(this Element element)
        {
            if (!element.IsVisible)
            {
                return false;
            }
            if (element.Entity == null)
            {
                return false;
            }
            if (element.Entity.Type != EntityType.Item)
            {
                return false;
            }

            if (!await _input.Click(element.GetClientRect()))
            {
                return false;
            }

            return await _wait.For(() => _cursor.Action == MouseActionType.HoldItem, "On take for hold", 500);
        }

        public static async SyncTask<bool> FastMove(this Element element)
        {
            if (!element.IsVisible)
            {
                return false;
            }
            if (element.Entity == null)
            {
                return false;
            }
            if (element.Entity.Type != EntityType.Item)
            {
                return false;
            }

            try
            {
                return await _input.KeyDown(Keys.LControlKey) && await _input.Click(element.GetClientRect());
            }
            finally
            {
                await _input.KeyUp(Keys.LControlKey);
            }
        }
    }
}
