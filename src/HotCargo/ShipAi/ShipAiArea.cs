using System.Runtime.CompilerServices;
using Cosmoteer.Game;
using Cosmoteer.Game.Gui;
using Cosmoteer.Gui;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Halfling.Graphics;
using Halfling.Gui;
using Halfling.Gui.Components.Rects;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.ShipAi;

/// <summary>Player ship tactics (spec 400 to 412). Mod.Boot calls Register once at startup.</summary>
public static class ShipAiArea
{
    public static void Register() => ShipAiAutotest.Register();

    /// <summary>The tactics run in every career game, also after a win: the career goes on.</summary>
    [HarmonyPatch(typeof(CareerGameModeManager), nameof(CareerGameModeManager.OnGameStarting))]
    static class TickHook
    {
        static EventHandler<SimRoot>? _tick;

        static void Postfix(CareerGameModeManager __instance)
        {
            var game = __instance.Game;
            game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("ship tactics tick", ShipAiController.OnTick);
            game.Popping += (_, _) =>
            {
                game.EventHub.Tick -= _tick;
                TacticsEditor.Close();
            };
        }
    }

    /// <summary>Frame hook of the editor. UI only: it reads sim state and sends inputs.</summary>
    [HarmonyPatch(typeof(CareerGameModeManager), nameof(CareerGameModeManager.Update))]
    static class FrameHook
    {
        static void Postfix(CareerGameModeManager __instance)
        {
            if (Run.Current is not { } run || run.Mode != __instance) return;
            Errors.Guard("tactics editor", () => TacticsEditor.OnFrame(run));
        }
    }

    /// <summary>
    /// Spec 410: the AI button of the ships card, a vanilla command button (ShipGui.SHIP_COMMAND_BUTTON, 50 x 50, as the halt button)
    /// with an icon: green when every selected own ship has Auto on, HUD blue when none has, half and half when some have. One selected
    /// ship: a 50 px slot in the info row, which stretches its children, so the slot centres the button. Several selected ships: vanilla
    /// hides the info row (ShipsCard.UpdateForMultipleShips), so a second button sits in its own box at the card's right edge. A click
    /// opens the editor like Ctrl+K: for the first selected own ship; its "Apply to selected" reaches the others.
    /// </summary>
    [HarmonyPatch(typeof(ShipsCard), MethodType.Constructor, typeof(GameRoot), typeof(GameGui), typeof(IRectProvider))]
    internal static class CardButton
    {
        internal sealed class Pair(ImageButton single, LayoutBox singleSlot, ImageButton multi, LayoutBox multiBox)
        {
            public ImageButton Single { get; } = single;
            public LayoutBox SingleSlot { get; } = singleSlot;
            public ImageButton Multi { get; } = multi;
            public LayoutBox MultiBox { get; } = multiBox;
            /// <summary>The state that each button shows; null before its first update.</summary>
            public CardState? SingleState { get; set; }
            public CardState? MultiState { get; set; }
        }

        internal static readonly ConditionalWeakTable<ShipsCard, Pair> Buttons = new();
        static Dictionary<CardState, ISprite>? _icons; // static-state: process-lifetime UI sprite cache

        static void Postfix(ShipsCard __instance) => Errors.Guard("tactics card button", () =>
        {
            var single = NewButton();
            var slot = Slot(single);
            slot.Width = Size;
            __instance._infoIconsBox.Children.Add(slot);
            var multi = NewButton();
            var box = Slot(multi);
            box.SelfActive = false;
            box.DockMode = DockMode.Right;
            box.AutoSize.AutoWidthMode = AutoSizeMode.Enable;
            box.Children.BorderPadding = new Borders(10f, 10f, 0f, 0f);
            __instance.DockedChildren.Add(box);
            Buttons.AddOrUpdate(__instance, new Pair(single, slot, multi, box));
        });

        const float Size = 50f;

        /// <summary>A box without a frame that keeps the button at its own size in its middle.</summary>
        static LayoutBox Slot(ImageButton button)
        {
            var box = new LayoutBox();
            box.NineSlice.Flags = NineSliceFlags.None;
            box.Children.LayoutAlgorithm = LayoutAlgorithms.CenterMiddleByColumn;
            box.AddChild(button);
            return box;
        }

        static ImageButton NewButton()
        {
            var b = new ImageButton(Icon(CardState.Off), ShipGui.SHIP_COMMAND_BUTTON);
            // The game reads the tooltip text once while it builds the card, before the card has a sim: the ships come from the run.
            b.ToolTips.TextProvider = new Ui.LiveText(() => Run.Current is { } run ? Tip(Selected(run.Game.Sim)) : "");
            b.Clicked += (_, _) => Errors.Guard("tactics card click", Click);
            return b;
        }

        static ISprite Icon(CardState state)
        {
            _icons ??= Enum.GetValues<CardState>().ToDictionary(s => s, s => Ui.ModSprite.Read("shipai/card_icons.rules", s.ToString()));
            return _icons[state];
        }

        /// <summary>Shows the state on the button: a new icon only when the state changes.</summary>
        internal static CardState Show(ImageButton button, CardState? shown, CardState state)
        {
            if (shown != state) button.ImageSprite.CopySpriteFrom(Icon(state));
            return state;
        }

        /// <summary>Same ship as Ctrl+K: the first selected own ship.</summary>
        internal static void Click()
        {
            if (Run.Current is { } run && Selected(run.Game.Sim).FirstOrDefault() is { } ship) TacticsEditor.Open(run, ship);
        }

        /// <summary>The selected human ships that the local player commands, by ID.</summary>
        internal static List<Ship> Selected(SimRoot sim) =>
            sim.PlayerInput.SelectedCommandableShips.Where(s => s.IsHumanPlayerShip).OrderBy(s => s.UniqueID).ToList();

        /// <summary>The button state for these ships; null hides the button.</summary>
        internal static CardState? State(IReadOnlyList<Ship> ships) =>
            Run.Current is null || ships.Count == 0 ? null : ShipAiModel.CardStateOf(ships.Count(s => ShipTactics.Of(s) is { Auto: true }), ships.Count);

        /// <summary>The tooltip: the state, the preset of each ship, and what a click does.</summary>
        static string Tip(IReadOnlyList<Ship> ships)
        {
            if (State(ships) is not { } state) return "";
            int on = ships.Count(s => ShipTactics.Of(s) is { Auto: true });
            string line = state switch
            {
                CardState.On => Strings.GetText("HotCargoShipAi/CardOn"),
                CardState.Off => Strings.GetText("HotCargoShipAi/CardOff"),
                CardState.Mixed => Strings.FormatText("HotCargoShipAi/CardMixedFmt", on, ships.Count),
                _ => throw new ArgumentOutOfRangeException(nameof(ships), state, null),
            };
            // The personal presets file is small and read only while the tooltip shows.
            var personal = TacticsPresets.Load();
            string presets = string.Join(", ", ships.Select(s => PresetName(s, personal)).Distinct());
            return line + "\n" + Strings.FormatText(ships.Count == 1 ? "HotCargoShipAi/CardTipFmt" : "HotCargoShipAi/CardMultiTipFmt", presets);
        }

        static string PresetName(Ship ship, IEnumerable<(string Name, string Text)> personal)
        {
            string text = ShipTactics.Of(ship)?.Text ?? "";
            var (builtIn, own) = ShipAiModel.PresetOf(text, personal);
            return builtIn is { } p ? Strings.GetText("HotCargoShipAi/Preset_" + p)
                : own ?? Strings.GetText(text.Length == 0 ? "HotCargoShipAi/CardNoRows" : "HotCargoShipAi/CardCustom");
        }
    }

    [HarmonyPatch(typeof(ShipsCard), nameof(ShipsCard.UpdateForSingleShip))]
    static class CardUpdate
    {
        static void Postfix(ShipsCard __instance, Ship ship) => Errors.Guard("tactics card update", () =>
        {
            if (!CardButton.Buttons.TryGetValue(__instance, out var pair)) return;
            bool own = ship.Commands.IsCommandableByLocalPlayer && ship.IsHumanPlayerShip;
            var state = own ? CardButton.State([ship]) : null;
            pair.SingleSlot.SelfActive = state is not null;
            if (state is { } s) pair.SingleState = CardButton.Show(pair.Single, pair.SingleState, s);
            pair.MultiBox.SelfActive = false;
        });
    }

    [HarmonyPatch(typeof(ShipsCard), nameof(ShipsCard.UpdateForMultipleShips))]
    static class CardUpdateMulti
    {
        static void Postfix(ShipsCard __instance) => Errors.Guard("tactics card update", () =>
        {
            if (!CardButton.Buttons.TryGetValue(__instance, out var pair)) return;
            var state = CardButton.State(CardButton.Selected(__instance.Sim));
            pair.MultiBox.SelfActive = state is not null;
            if (state is { } s) pair.MultiState = CardButton.Show(pair.Multi, pair.MultiState, s);
        });
    }
}
