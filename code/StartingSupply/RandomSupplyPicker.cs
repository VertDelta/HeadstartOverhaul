using System;
using System.Linq;
using System.Collections.Generic;
using Il2CppMenace.Items;

namespace HeadstartOverhaul.StartingSupply;

/// <summary>
/// Chooses the random starting equipment. Yours to write.
///
/// Contract:
/// - <c>request.Candidates</c> is a list of <see cref="SupplyCandidate"/>: each wraps an item
///   (<c>candidate.Item</c>) with <c>candidate.TradeValue</c> already at Black Market prices
///   (base trade value x the game's merchant multiplier, normally 4).
/// - Return the items to add to the starting inventory (<c>candidate.Item</c>). Repeat an item to grant several copies.
/// - Keep the total of their <c>TradeValue</c> at or under <c>request.Budget</c>; the caller logs a warning when it is over.
///   Barter goods count as in the Barter Goods mode: Weapon Parts (<c>SupplySettings.WeaponPartsId</c>) 25 each,
///   Spare Parts (<c>SupplySettings.SparePartsId</c>) <c>SupplySettings.Step</c> (5) each.
/// - Use <c>request.Rng</c> for every random choice, so a fixed campaign seed reproduces the pull.
/// - Pure logic only: no UI, hooks or game-state changes. The caller adds the items to the campaign.
///
/// Helpers: <see cref="SupplyCatalog.Id"/>, <see cref="SupplyCatalog.Get"/>, <see cref="SupplyCatalog.All{T}"/>,
/// <see cref="SupplyCatalog.BudgetValue"/> (what an item counts for against the budget: market price, Weapon Parts 25, Spare Parts 5),
/// <see cref="SupplyCatalog.BarterGoods"/> (barter goods worth a given value).
/// </summary>
public static class RandomSupplyPicker
{
    public static IReadOnlyList<BaseItemTemplate> Pick(SupplyRequest request)
    {
        int budget = request.Budget;
        var result = new List<BaseItemTemplate>();

        // Category (equipment slot) -> the candidates in it (only those affordable at the start).
        // TradeValue > 0 guards against a price rounding to 0.
        // Sorting by id (and the categories below) makes the pull depend only on the seed and the
        // pool's contents, not on the order the game happens to load its templates in.
        var byCategory = request.Candidates
            .Where(c => c.Slot != null && c.TradeValue > 0 && c.TradeValue <= budget)
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .GroupBy(c => c.Slot.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Buy equipment until nothing more fits: pick a random category that still has something
        // affordable, then a random affordable item in it. Every category gets an equal chance,
        // however many items it holds.
        var categories = byCategory.Keys.OrderBy(s => s).ToList();
        while (true)
        {
            foreach (var items in byCategory.Values)
                items.RemoveAll(c => c.TradeValue > budget);
            categories.RemoveAll(s => byCategory[s].Count == 0);
            if (categories.Count == 0)
                break;

            var pick = PickOne(byCategory[PickOne(categories)]);
            result.Add(pick.Item);
            budget -= pick.TradeValue;
        }

        // Spend what is left on barter goods: Weapon Parts first, then Spare Parts, as in Barter Goods.
        result.AddRange(SupplyCatalog.BarterGoods(budget));

        return result;

        T PickOne<T>(IReadOnlyList<T> list) => list[request.Rng.Next(list.Count)];
    }
}
