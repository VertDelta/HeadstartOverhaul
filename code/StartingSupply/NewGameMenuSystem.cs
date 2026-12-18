using System;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMenace;
using Il2CppMenace.Strategy;
using Il2CppMenace.Tools;
using Il2CppMenace.UI;
using Il2CppMenace.UI.Menu;
using Jiangyu.Game.Ui;
using Jiangyu.Sdk;
using UnityEngine.UIElements;
using Log = Jiangyu.Sdk.Log;
using Tooltip = Jiangyu.Game.Ui.Components.Tooltip;

namespace HeadstartOverhaul.StartingSupply;

/// <summary>
/// Adds the Additional Starting Equipment block to the New Game screen's custom-difficulty
/// settings, directly above the Black Market block, hides the vanilla Black Market Headstart
/// it replaces, and captures the player's choices when the screen builds the campaign's difficulty.
/// </summary>
public sealed class NewGameMenuSystem : JiangyuSystem
{
    internal const string GroupName = "StartingSupplyGroup";
    private const int TooltipWidth = 300;

    private UiInjection _injection;
    private LabeledToggle _enabled;
    private LabeledDropdown _mode;
    private LabeledIntSlider _value;
    private LabeledToggle _reveal;

    public override void OnInit()
    {
        // The rows' container has a unique name; the block is moved into place in Attach.
        _injection = UI.Inject(
            UiTarget.Screen<TitleUIScreen>().AppendTo(UiSelector.Name("SettingsContainer")),
            BuildGroup,
            BindGroup);

        // Jiangyu re-applies injections on screen activation and layout changes; the New Game
        // window can open inside an already-active title screen, so make sure on open as well.
        Context.Patches.Postfix("Il2CppMenace.UI.Menu.TitleScreenWindow", "OnOpen", info =>
        {
            var window = AsNewGameWindow(info.Instance);
            if (window != null)
                EnsureRows(window);
        });

        Context.Patches.Postfix("Il2CppMenace.UI.Menu.NewGameWindow", "ApplySelectedDifficultyTemplateToElements", info =>
        {
            var window = AsNewGameWindow(info.Instance);
            if (window == null)
                return;
            EnsureRows(window);
            ApplyDifficultyDefault(window);
        });

        // The vanilla head start is replaced: it must never add its Spare Parts.
        Context.Patches.Prefix("Il2CppMenace.UI.Menu.NewGameWindow", "CreateGlobalDifficultyObject", info =>
            AsNewGameWindow(info.Instance)?.m_BlackMarketHeadstartToggle?.SetValue(false));

        Context.Patches.Postfix("Il2CppMenace.UI.Menu.NewGameWindow", "CreateGlobalDifficultyObject", info =>
            Snapshot(info.Result as GlobalDifficulty, AsNewGameWindow(info.Instance)));
    }

    private VisualElement BuildGroup()
    {
        var group = new VisualElement { name = GroupName };
        group.style.flexDirection = FlexDirection.Column;

        // Off by default, like the vanilla custom-difficulty options: a customized campaign starts
        // from the base game's settings. The sub-options stay greyed out until this is ticked.
        _enabled = new LabeledToggle("- " + Locale.Text("menu.equipment", "Additional Starting Equipment"), false, true);
        // In SupplyMode order. Each label is a literal Locale.Text call so the compiler finds it for the
        // translation catalogue (keys passed as variables never reach it).
        var modeLabels = new[]
        {
            Locale.Text("menu.equipment_type.random", "Random Equipment"),
            Locale.Text("menu.equipment_type.barter_goods", "Barter Goods"),
        };
        _mode = new LabeledDropdown("- " + Locale.Text("menu.equipment_type", "Type"), new Il2CppStringArray(modeLabels), (int)SupplyMode.RandomEquipment, true);
        _value = new LabeledIntSlider(
            "- " + Locale.Text("menu.equipment_value", "Trade Value"),
            SupplySettings.FallbackDefault / SupplySettings.Step,
            0,
            SupplySettings.MaxSteps,
            DelegateSupport.ConvertDelegate<Il2CppSystem.Func<int, string>>(
                new Func<int, string>(steps => (steps * SupplySettings.Step).ToString())),
            true);
        _reveal = new LabeledToggle("- " + Locale.Text("menu.equipment_reveal", "Reveal Early"), false, true);

        AttachTooltip(_enabled, "seo-equipment",
            Locale.Text("tooltip.equipment.heading", "Additional Starting Equipment"),
            Locale.Text("tooltip.equipment", "Start the campaign with extra randomized equipment or barter goods. Does not replace the default equipment provided by the base game."));
        AttachTooltip(_mode, "seo-equipment-type",
            Locale.Text("tooltip.equipment_type.heading", "Type"),
            Locale.Text("tooltip.equipment_type.random", "Random Equipment: a random selection of equipment worth up to the Trade Value."),
            Locale.Text("tooltip.equipment_type.barter_goods", "Barter Goods: Weapon Parts and Spare Parts worth the Trade Value, for bartering at the Black Market. Weapon Parts are given first, and any remainder is paid in Spare Parts."));
        AttachTooltip(_value, "seo-equipment-value",
            Locale.Text("tooltip.equipment_value.heading", "Trade Value"),
            Locale.Text("tooltip.equipment_value", "The total trade value of the additional starting equipment priced by the Black Market. Default: 100 on every difficulty."));
        AttachTooltip(_reveal, "seo-equipment-reveal",
            Locale.Text("tooltip.equipment_reveal.heading", "Reveal Early"),
            Locale.Text("tooltip.equipment_reveal", "Reveal your random equipment before you pick your initial leaders. Only available with Random Equipment."));

        _enabled.SetOnValueChangedAction(DelegateSupport.ConvertDelegate<Il2CppSystem.Action<bool>>(
            new Action<bool>(_ => UpdateDependentRows())));
        _mode.SetOnValueChangedAction(DelegateSupport.ConvertDelegate<Il2CppSystem.Action<int>>(
            new Action<int>(_ => UpdateDependentRows())));

        // The block's own divider, separating it from the Black Market block below. It sits inside
        // the group so it hides and shows with the block.
        var divider = new VisualElement();
        divider.AddToClassList("scroll-divider");

        group.Add(_enabled);
        group.Add(_mode);
        group.Add(_value);
        group.Add(_reveal);
        group.Add(divider);
        UpdateDependentRows();
        return group;
    }

    // Hovering the row shows a tooltip built the way the vanilla custom-difficulty rows build theirs:
    // a TextTooltip (heading + text) turned into TooltipData by the game's own GetTooltipData, so the
    // text style, colour and width are the game's. The game's hover system calls this function, so
    // the delay and middle-click pinning match too. If that path fails, Jiangyu's Tooltip with the
    // game's Description paragraph style stands in.
    private static void AttachTooltip(InteractiveElement row, string name, string heading, params string[] paragraphs)
    {
        var text = string.Join("\n\n", paragraphs);
        TextTooltip native = null;
        try
        {
            var headingLine = new LocalizedLine(LocaCategory.Settings, "TooltipHeading", false);
            headingLine.SetDefaultTranslation(heading);
            var body = new LocalizedMultiLine(LocaCategory.Settings, "TooltipText", false);
            body.SetDefaultTranslation(text);
            native = new TextTooltip { LinkId = name, TooltipHeading = headingLine, TooltipText = body };
        }
        catch (Exception ex)
        {
            Log.Warn($"[supply] could not build the native tooltip '{name}', using the fallback: {ex.Message}");
        }

        row.SetCreateTooltipFunc(DelegateSupport.ConvertDelegate<Il2CppSystem.Func<TooltipData>>(
            new Func<TooltipData>(() =>
            {
                TooltipData data = null;
                try { data = native?.GetTooltipData(); }
                catch (Exception ex) { Log.Warn($"[supply] native tooltip '{name}' failed, using the fallback: {ex.Message}"); }
                if (data != null)
                    return data;

                var tooltip = new Tooltip(name, TooltipWidth, true).Heading(heading);
                foreach (var paragraph in paragraphs)
                    tooltip.Paragraph(paragraph, Tooltip.Style.Description);
                return tooltip.Data;
            })));
    }

    // Vanilla custom rows are indented relative to the basic rows. Copy that from a vanilla row of
    // the same kind, at the row and at its label, so ours line up with their neighbours.
    private static void MatchIndent(VisualElement reference, VisualElement row)
    {
        if (reference == null || row == null)
            return;
        row.MatchStyle(reference);
        row.style.marginLeft = reference.style.marginLeft;
        row.style.paddingLeft = reference.style.paddingLeft;

        var referenceLabel = UI.Find(reference, UiSelector.Name("Label"));
        var label = UI.Find(row, UiSelector.Name("Label"));
        if (referenceLabel == null || label == null)
            return;
        label.MatchStyle(referenceLabel);
        label.style.marginLeft = referenceLabel.style.marginLeft;
        label.style.paddingLeft = referenceLabel.style.paddingLeft;
    }

    private void BindGroup(VisualElement group)
    {
        var window = FindWindowAbove(group);
        if (window == null)
        {
            Log.Warn("[supply] injected rows have no New Game window above them; leaving them where they landed");
            return;
        }
        Attach(window, group);
    }

    // Make sure the rows exist on this window: Jiangyu first, a direct insert if the injection did not land.
    private void EnsureRows(NewGameWindow window)
    {
        var container = SettingsContainer(window);
        if (container == null || HasGroup(container))
            return;

        _injection?.Refresh();
        if (HasGroup(container))
            return;

        var group = BuildGroup();
        container.Add(group);
        Attach(window, group);
    }

    // Place the block directly above the Black Market block, hide the vanilla Headstart row,
    // and join the custom-settings list so the block hides and shows with Customize Difficulty.
    private void Attach(NewGameWindow window, VisualElement group)
    {
        var container = SettingsContainer(window);
        var headstart = window.m_BlackMarketHeadstartToggle;
        var custom = window.m_CustomDifficultySettings;
        if (container == null)
            return;

        // Keep exactly one group: drop any other copy (an earlier direct insert, or a stale one).
        for (var i = container.childCount - 1; i >= 0; i--)
        {
            var child = container[i];
            if (child != null && child.name == GroupName && child.Pointer != group.Pointer)
            {
                custom?.Remove(child);
                child.RemoveFromHierarchy();
            }
        }

        if (headstart != null)
        {
            headstart.SetValue(false);
            custom?.Remove(headstart);
            headstart.SetVisible(false);
        }

        // The Black Market block starts with Restock Black Market After Each Mission; the divider
        // above it closes the previous block, so the group lands between that divider and the row.
        VisualElement anchor = window.m_RestockBlackMarketAfterMissionsToggle;
        group.RemoveFromHierarchy();
        var index = anchor != null ? container.IndexOf(anchor) : -1;
        if (index >= 0)
            container.Insert(index, group);
        else
        {
            container.Add(group);
            Log.Warn("[supply] the Black Market block was not found; Additional Starting Equipment appended at the end");
        }

        if (custom != null && !custom.Contains(group))
            custom.Add(group);

        var customize = window.m_CustomizeDifficultyToggle;
        group.SetVisible(customize == null || customize.GetValue());

        MatchIndent(window.m_CheapBlackMarketRestockToggle, _enabled);
        MatchIndent(window.m_EnemyActivityAmountDropdown, _mode);
        MatchIndent(window.m_BlackMarketResaleSlider, _value);
        MatchIndent(window.m_CheapBlackMarketRestockToggle, _reveal);

        ApplyDifficultyDefault(window);
    }

    private void ApplyDifficultyDefault(NewGameWindow window)
    {
        if (_value == null)
            return;
        var amount = SupplySettings.DefaultFor(SelectedDifficultyId(window));
        _value.SetValue(amount / SupplySettings.Step);
    }

    // The dropdown shows each difficulty template's translated name; match it back to the template id.
    private static string SelectedDifficultyId(NewGameWindow window)
    {
        string shown;
        try { shown = window.m_DifficultyDropdown?.m_Dropdown?.value; }
        catch { shown = null; }
        if (string.IsNullOrEmpty(shown))
            return null;

        foreach (var template in SupplyCatalog.All<GlobalDifficultyTemplate>())
        {
            var name = template.Name;
            if (name == null)
                continue;
            if (string.Equals(name.GetTranslated(null), shown, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name.GetDefaultTranslation(), shown, StringComparison.OrdinalIgnoreCase))
                return template.GetID();
        }
        return null;
    }

    // Type and Trade Value follow the main toggle. Reveal Early also needs Random Equipment: it exists
    // so players can tailor their leader picks to random pulls, which Barter Goods never are.
    private void UpdateDependentRows()
    {
        var on = _enabled != null && _enabled.GetValue();
        _mode?.SetEnabled(on);
        _value?.SetEnabled(on);
        _reveal?.SetEnabled(on && IsRandomMode());

        // Barter Goods cannot be revealed early, so clear the tick rather than leave a greyed-out
        // checked box that reads as if it still applies.
        if (!IsRandomMode() && _reveal != null && _reveal.GetValue())
            _reveal.SetValue(false);
    }

    private bool IsRandomMode() =>
        _mode == null || _mode.GetValueIdx() == (int)SupplyMode.RandomEquipment;

    private void Snapshot(GlobalDifficulty difficulty, NewGameWindow window)
    {
        if (difficulty == null)
            return;
        if (_enabled == null || _mode == null || _value == null || _reveal == null)
        {
            SupplySession.Pending = null;
            Log.Warn("[supply] the Additional Starting Equipment rows were never built; this campaign gets none");
            return;
        }

        var modeIndex = System.Math.Clamp(_mode.GetValueIdx(), 0, Enum.GetValues<SupplyMode>().Length - 1);
        SupplySession.Pending = new PendingSupply
        {
            Customized = difficulty.IsCustomized,
            Enabled = _enabled.GetValue(),
            Mode = (SupplyMode)modeIndex,
            Value = _value.GetValue() * SupplySettings.Step,
            RevealBeforePick = _reveal.GetValue() && (SupplyMode)modeIndex == SupplyMode.RandomEquipment,
            DifficultyId = difficulty.m_Template?.GetID(),
            RandomSeed = IsRandomSeedTicked(window),
        };
    }

    // If the toggle can't be read, the game's seed is used as before.
    private static bool IsRandomSeedTicked(NewGameWindow window)
    {
        try
        {
            return window?.m_RandomSeedToggle?.GetValue() ?? false;
        }
        catch (Exception ex)
        {
            Log.Warn($"[supply] could not read the Random Seed toggle; using the game's seed: {ex.Message}");
            return false;
        }
    }

    // The scroll container holding the settings rows: the element named SettingsContainer in the
    // window's UXML, the same one the injection targets. MENACE v0.8.2 removed the window's own
    // m_SettingsContainer field, so it is looked up by name.
    private static VisualElement SettingsContainer(NewGameWindow window) =>
        window == null ? null : UI.Find(window, UiSelector.Name("SettingsContainer"));

    private static bool HasGroup(VisualElement container)
    {
        for (var i = 0; i < container.childCount; i++)
        {
            var child = container[i];
            if (child != null && child.name == GroupName)
                return true;
        }
        return false;
    }

    private static NewGameWindow FindWindowAbove(VisualElement element)
    {
        for (var current = element?.parent; current != null; current = current.parent)
        {
            var window = current.TryCast<NewGameWindow>();
            if (window != null)
                return window;
        }
        return null;
    }

    private static NewGameWindow AsNewGameWindow(object instance) =>
        (instance as Il2CppObjectBase)?.TryCast<NewGameWindow>();
}
