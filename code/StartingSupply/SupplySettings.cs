using System.Collections.Generic;

namespace HeadstartOverhaul.StartingSupply;

/// <summary>What the Additional Starting Equipment option hands out.</summary>
public enum SupplyMode
{
    RandomEquipment = 0,
    /// <summary>Weapon Parts first, then Spare Parts for the remainder.</summary>
    BarterGoods = 1,
}

/// <summary>Fixed rules and defaults for the Additional Starting Equipment option.</summary>
public static class SupplySettings
{
    /// <summary>Trade value of one Spare Parts unit, and the slider's step. Fixed by design.</summary>
    public const int Step = 5;

    /// <summary>Highest selectable amount, in trade value.</summary>
    public const int MaxValue = 1000;

    public const int MaxSteps = MaxValue / Step;

    public const string SparePartsId = "commodity.spare_parts";

    /// <summary>
    /// The Weapon Parts barter item: handed out before Spare Parts in Barter Goods and in the
    /// Random Equipment leftovers. Despite the "rogue_army_trash" id, this is the Weapon Parts the
    /// vanilla v0.8.1 start grants (confirmed in game by its description).
    /// </summary>
    public const string WeaponPartsId = "commodity.rogue_army_trash_weapon_parts";

    /// <summary>Trade value of one Weapon Parts unit. Fixed by design, like <see cref="Step"/> for Spare Parts.</summary>
    public const int WeaponPartsValue = 25;

    /// <summary>Used when the selected difficulty is not one of the three vanilla ones.</summary>
    public const int FallbackDefault = 100;

    // 100 on every difficulty, in line with the vanilla v0.8.1 starting Weapon Parts (worth 100 at the Black Market).
    private static readonly Dictionary<string, int> Defaults = new()
    {
        ["global_difficulty.normal"] = 100,
        ["global_difficulty.challenging"] = 100,
        ["global_difficulty.expert"] = 100,
    };

    /// <summary>Default amount (trade value) for a difficulty template id.</summary>
    public static int DefaultFor(string difficultyId) =>
        difficultyId != null && Defaults.TryGetValue(difficultyId, out var value) ? value : FallbackDefault;
}

/// <summary>The player's Additional Starting Equipment choices, captured when the New Game screen builds the difficulty.</summary>
public sealed class PendingSupply
{
    public bool Customized;
    public bool Enabled;
    public SupplyMode Mode;
    public int Value;
    public bool RevealBeforePick;
    public string DifficultyId;

    /// <summary>
    /// The New Game screen's Random Seed toggle was ticked. The game then passes a placeholder seed
    /// to campaign creation and rolls its real one later, so the grant rolls its own instead.
    /// </summary>
    public bool RandomSeed;
}

/// <summary>
/// What a campaign was granted, persisted per save through <c>Context.State</c> so the
/// summary still appears after a save and reload before the starting leaders are picked.
/// </summary>
public sealed class StartingSupplyState
{
    public bool Granted;
    public string Mode;
    public int Value;
    public string DifficultyId;
    public int Seed;
    public List<string> ItemIds = new();
    public bool RevealBeforePick;
    public bool Shown;

    public void CopyFrom(StartingSupplyState other)
    {
        Granted = other.Granted;
        Mode = other.Mode;
        Value = other.Value;
        DifficultyId = other.DifficultyId;
        Seed = other.Seed;
        ItemIds = new List<string>(other.ItemIds);
        RevealBeforePick = other.RevealBeforePick;
        Shown = other.Shown;
    }
}

/// <summary>
/// Hand-off between the three systems within one game session. The New Game screen
/// fills <see cref="Pending"/>; campaign creation turns it into <see cref="LastGrant"/>;
/// that is copied into the save's state once the loader's new-game state reset has run.
/// </summary>
internal static class SupplySession
{
    internal static PendingSupply Pending;
    internal static StartingSupplyState LastGrant;
}
