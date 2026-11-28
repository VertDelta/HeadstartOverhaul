using System;
using System.Linq;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppMenace.UI;
using Jiangyu.Game.Ui;
using Jiangyu.Game.Ui.Components;
using Jiangyu.Sdk;
using UnityEngine;
using UnityEngine.UIElements;
using Log = Jiangyu.Sdk.Log;
using TextButton = Jiangyu.Game.Ui.Components.TextButton;

namespace StartingEquipmentOverhaul.StartingSupply;

/// <summary>
/// Tells the player what the Starting Supply gave them: a pop-up once the starting leaders
/// are picked, or (when the player chose so) a panel inside the leader-pick dialog.
/// </summary>
[DependsOn(typeof(SupplyGrantSystem))]
public sealed class SupplyPopupSystem : JiangyuSystem
{
    private const string RevealName = "StartingSupplyReveal";
    private const float RevealWidth = 320f;
    private const float RevealMinWidth = 180f;
    private const float RevealGap = 16f;
    private static readonly Color HeadingColour = new(0.94f, 0.95f, 0.96f, 1f);
    private static readonly Color BodyColour = new(0.80f, 0.83f, 0.86f, 1f);
    private UiInjection _modal;

    public override void OnInit()
    {
        Context.Patches.Postfix("Il2CppMenace.States.StrategyState", "CompletePickingInitialLeaders", _ => OnPickingCompleted());
        Context.Patches.Postfix("Il2CppMenace.UI.PickInitialLeadersDialog", "Init", info => OnPickDialogInit(info.Instance));
    }

    private void OnPickingCompleted()
    {
        var state = SupplyStore.Persist(Context);
        if (!state.Granted || state.Shown)
            return;
        state.Shown = true;
        if (state.RevealBeforePick)
            return;

        _modal?.Remove();
        _modal = UI.Inject(UiTarget.Overlay(), () => BuildModal(state));
    }

    private void OnPickDialogInit(object instance)
    {
        var state = SupplyStore.Peek(Context);
        if (!state.Granted || state.Shown || !state.RevealBeforePick)
            return;

        var dialog = (instance as Il2CppObjectBase)?.TryCast<PickInitialLeadersDialog>();
        if (dialog == null)
            return;
        for (var i = 0; i < dialog.childCount; i++)
        {
            if (dialog[i]?.name == RevealName)
                return;
        }

        var panel = BuildPanel(state, compact: true);
        panel.name = RevealName;
        panel.style.position = Position.Absolute;
        panel.style.visibility = Visibility.Hidden;
        dialog.Add(panel);

        // The pick window is only measurable once the game lays the dialog out, and it may move
        // (resolution change, layout settling), so place the panel on every geometry change.
        var place = DelegateSupport.ConvertDelegate<EventCallback<GeometryChangedEvent>>(
            new Action<GeometryChangedEvent>(_ => PlaceLeftOfWindow(dialog, panel)));
        dialog.RegisterCallback(place);
        panel.RegisterCallback(place);
    }

    // Put the panel just left of the leader-pick window, top-aligned with it, so it covers none of
    // the portraits. With too little room on the left it sits in the top-left corner instead.
    private static void PlaceLeftOfWindow(VisualElement dialog, VisualElement panel)
    {
        var root = dialog.worldBound;
        if (float.IsNaN(root.xMin) || root.width <= 0f)
            return;

        var window = FindPickWindow(dialog, panel);
        var bounds = window?.worldBound ?? default;
        var room = window != null ? bounds.xMin - root.xMin - 2f * RevealGap : -1f;
        if (window == null && !_warnedNoWindow)
        {
            _warnedNoWindow = true;
            Log.Warn("[supply] could not find the leader-pick window; showing the reveal panel in the top-left corner");
        }

        if (room >= RevealMinWidth)
        {
            var width = System.Math.Min(RevealWidth, room);
            panel.style.width = width;
            panel.style.left = bounds.xMin - root.xMin - RevealGap - width;
            panel.style.top = bounds.yMin - root.yMin;
        }
        else
        {
            panel.style.width = RevealWidth;
            panel.style.left = RevealGap;
            panel.style.top = RevealGap;
        }
        panel.style.visibility = Visibility.Visible;
    }

    // The dialog spans the screen and holds full-screen layers (a dimmed backdrop) besides the
    // visible pick window, so search its whole tree for the largest window-sized element: between
    // 30% and 90% of the screen's width and at least half its height. Our own panel is skipped.
    private static VisualElement FindPickWindow(VisualElement dialog, VisualElement panel)
    {
        var screen = dialog.worldBound;
        VisualElement best = null;
        var bestArea = 0f;
        var pending = new System.Collections.Generic.Queue<(VisualElement Element, int Depth)>();
        pending.Enqueue((dialog, 0));
        while (pending.Count > 0)
        {
            var (element, depth) = pending.Dequeue();
            if (depth >= 8)
                continue;
            for (var i = 0; i < element.childCount; i++)
            {
                var child = element[i];
                if (child == null || child.Pointer == panel.Pointer)
                    continue;
                var b = child.worldBound;
                if (!float.IsNaN(b.width) && !float.IsNaN(b.height)
                    && b.width >= screen.width * 0.3f && b.width <= screen.width * 0.9f
                    && b.height >= screen.height * 0.5f)
                {
                    var area = b.width * b.height;
                    if (area > bestArea)
                    {
                        bestArea = area;
                        best = child;
                    }
                }
                pending.Enqueue((child, depth + 1));
            }
        }
        return best;
    }

    private static bool _warnedNoWindow;

    private VisualElement BuildModal(StartingSupplyState state)
    {
        var backdrop = new VisualElement { name = "StartingSupplyModal" };
        backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
        backdrop.style.justifyContent = Justify.Center;
        backdrop.style.alignItems = Align.Center;

        var panel = BuildPanel(state, compact: false);
        var close = new TextButton(Locale.Text("popup.continue", "CONTINUE")).OnClick(() =>
        {
            _modal?.Remove();
            _modal = null;
        });
        close.Root.style.marginTop = 16f;
        close.Root.style.alignSelf = Align.Center;
        panel.Add(close.Root);

        backdrop.Add(panel);
        return backdrop;
    }

    // Heading and one tile per item type with a count (or a "nothing received" line). No trade values:
    // the total of the items' own values would not match the Trade Value setting, which is in market prices.
    // Colours are set explicitly and the panel is fully opaque: the game's inherited label colour
    // is too dark to read on this background.
    private static VisualElement BuildPanel(StartingSupplyState state, bool compact)
    {
        var panel = new VisualElement();
        panel.style.opacity = 1f;
        panel.style.backgroundColor = new Color(0.04f, 0.05f, 0.06f, 1f);
        SetBorder(panel, new Color(0.45f, 0.48f, 0.52f, 1f), 1f);
        SetPadding(panel, compact ? 14f : 24f);
        panel.style.maxWidth = compact ? RevealWidth : 720f;

        panel.Add(MakeLabel(Locale.Text("popup.heading", "ADDITIONAL STARTING EQUIPMENT"), HeadingColour, compact ? 15f : 18f));

        if (state.ItemIds.Count == 0)
        {
            panel.Add(MakeLabel(Locale.Text("popup.nothing", "Nothing was received."), BodyColour, 13f));
            return panel;
        }

        var tiles = new VisualElement();
        tiles.style.flexDirection = FlexDirection.Row;
        tiles.style.flexWrap = Wrap.Wrap;
        tiles.style.marginTop = 8f;
        foreach (var group in state.ItemIds.GroupBy(id => id))
        {
            var template = SupplyCatalog.Get(group.Key);
            if (template == null)
                continue;
            var tile = new ItemTile(template, group.Count());
            tile.Root.style.marginRight = 4f;
            tile.Root.style.marginBottom = 4f;
            tiles.Add(tile.Root);
        }
        panel.Add(tiles);
        return panel;
    }

    private static Label MakeLabel(string text, Color colour, float size)
    {
        var label = new Label(text);
        label.style.color = colour;
        label.style.fontSize = size;
        label.style.whiteSpace = WhiteSpace.Normal;
        label.style.marginBottom = 4f;
        return label;
    }

    private static void SetPadding(VisualElement element, float value)
    {
        element.style.paddingTop = value;
        element.style.paddingBottom = value;
        element.style.paddingLeft = value;
        element.style.paddingRight = value;
    }

    private static void SetBorder(VisualElement element, Color color, float width)
    {
        element.style.borderTopColor = color;
        element.style.borderBottomColor = color;
        element.style.borderLeftColor = color;
        element.style.borderRightColor = color;
        element.style.borderTopWidth = width;
        element.style.borderBottomWidth = width;
        element.style.borderLeftWidth = width;
        element.style.borderRightWidth = width;
    }
}
