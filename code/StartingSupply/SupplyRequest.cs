using System;
using System.Collections.Generic;
using Il2CppMenace.Items;
using Il2CppMenace.Strategy;

namespace HeadstartOverhaul.StartingSupply;

/// <summary>
/// One item the random picker may choose, priced as the Black Market would sell it. The game's
/// own item template is left untouched: <see cref="TradeValue"/> lives on this wrapper only.
/// </summary>
public sealed class SupplyCandidate
{
    internal SupplyCandidate(BaseItemTemplate item, int tradeValue)
    {
        Item = item;
        TradeValue = tradeValue;
    }

    /// <summary>The game's item template. Return this from the picker to grant the item.</summary>
    public BaseItemTemplate Item { get; }

    /// <summary>
    /// The Black Market price: the item's base trade value multiplied by the campaign's merchant
    /// multiplier (the same value the Black Market screen uses). This is what the budget is spent in.
    /// </summary>
    public int TradeValue { get; }

    /// <summary>The item's base trade value, as stored on its template.</summary>
    public int BaseTradeValue => SupplyCatalog.TradeValue(Item);

    /// <summary>The item's template id, for example <c>weapon.generic_battle_rifle_tier1_crowbar</c>.</summary>
    public string Id => SupplyCatalog.Id(Item);

    /// <summary>The equipment slot the item goes into, for example <c>ItemSlot.InfantrySpecial</c>.</summary>
    public ItemSlot? Slot => SupplyCatalog.Slot(Item);
}

/// <summary>Everything the random picker gets for one new campaign.</summary>
public sealed class SupplyRequest
{
    internal SupplyRequest(int budget, GlobalDifficultyTemplate difficulty, Random rng, IReadOnlyList<SupplyCandidate> candidates, float merchantMultiplier)
    {
        Budget = budget;
        Difficulty = difficulty;
        Rng = rng;
        Candidates = candidates;
        MerchantMultiplier = merchantMultiplier;
    }

    /// <summary>
    /// Spending power, in Black Market prices: compare it with <see cref="SupplyCandidate.TradeValue"/>.
    /// Always a multiple of 5, from 5 to <see cref="SupplySettings.MaxValue"/> (1000), so it buys what the same amount of barter goods would.
    /// </summary>
    public int Budget { get; }

    /// <summary>The campaign's difficulty template (its id is e.g. <c>global_difficulty.expert</c>).</summary>
    public GlobalDifficultyTemplate Difficulty { get; }

    /// <summary>Seeded from the campaign seed: the same seed gives the same draws. Use only this for randomness.</summary>
    public Random Rng { get; }

    /// <summary>
    /// The infantry item pool (<see cref="SupplyCatalog.Candidates"/>), each priced at Black Market prices,
    /// minus any item the difficulty already starts the player with.
    /// </summary>
    public IReadOnlyList<SupplyCandidate> Candidates { get; }

    /// <summary>The merchant multiplier the prices were computed with (the game's, normally 4).</summary>
    public float MerchantMultiplier { get; }

    /// <summary>The Black Market price of any item, for items outside <see cref="Candidates"/>.</summary>
    public int MarketPrice(BaseItemTemplate item) => SupplyCatalog.MarketPrice(item, MerchantMultiplier);
}
