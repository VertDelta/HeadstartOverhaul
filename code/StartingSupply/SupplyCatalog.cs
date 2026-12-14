using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppMenace.Items;
using Il2CppMenace.Tools;
using Log = Jiangyu.Sdk.Log;

namespace HeadstartOverhaul.StartingSupply;

/// <summary>
/// Read-only helpers over the game's templates, for the starting-supply code and for
/// <see cref="RandomSupplyPicker"/>. Nothing here changes game state.
/// </summary>
public static class SupplyCatalog
{
    /// <summary>An item template by id (for example <c>commodity.spare_parts</c>), or null.</summary>
    public static BaseItemTemplate Get(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        try
        {
            return DataTemplateLoader.Get<BaseItemTemplate>(id, false);
        }
        catch (Exception ex)
        {
            Log.Warn($"[supply] template lookup '{id}' failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>Every live template of type <typeparamref name="T"/>, mod clones included.</summary>
    public static List<T> All<T>() where T : DataTemplate
    {
        var result = new List<T>();
        try
        {
            var collection = DataTemplateLoader.GetAll<T>();
            var enumerable = collection?.TryCast<Il2CppSystem.Collections.IEnumerable>();
            if (enumerable == null)
                return result;
            var enumerator = enumerable.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var item = enumerator.Current?.TryCast<T>();
                if (item != null)
                    result.Add(item);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[supply] listing {typeof(T).Name} templates failed: {ex.Message}");
        }
        return result;
    }

    /// <summary>
    /// The slots random equipment may come from: infantry gear only. Vehicles, vehicle weapons,
    /// vehicle accessories and slotless items (such as squaddie recruitment) are left out.
    /// </summary>
    public static readonly IReadOnlyCollection<ItemSlot> CandidateSlots = new HashSet<ItemSlot>
    {
        ItemSlot.InfantryWeapon,
        ItemSlot.InfantrySpecial,
        ItemSlot.InfantryArmor,
        ItemSlot.InfantryAccessory,
    };

    /// <summary>
    /// The random-equipment pool handed to the picker: every item the Black Market can stock
    /// (<c>BlackMarketMaxQuantity &gt; 0</c>) that has a trade value and fits one of the
    /// <see cref="CandidateSlots"/>.
    /// </summary>
    public static List<BaseItemTemplate> Candidates() =>
        All<BaseItemTemplate>()
            .Where(t => t.BlackMarketMaxQuantity > 0 && t.TradeValue > 0 && Slot(t) is { } slot && CandidateSlots.Contains(slot))
            .ToList();

    /// <summary>
    /// The equipment slot an item goes into (for example <c>ItemSlot.InfantrySpecial</c>), or null for
    /// items with no slot. <c>SlotType</c> is declared on <c>ItemTemplate</c>, hence the cast.
    /// </summary>
    public static ItemSlot? Slot(BaseItemTemplate item) => item?.TryCast<ItemTemplate>()?.SlotType;

    /// <summary>The item's base trade value, as stored on its template.</summary>
    public static int TradeValue(BaseItemTemplate item) => item?.TradeValue ?? 0;

    /// <summary>Used only if the game's own merchant multiplier can't be read. Matches vanilla.</summary>
    public const float DefaultMerchantMultiplier = 4f;

    /// <summary>The Black Market price of an item: base trade value times the merchant multiplier.</summary>
    public static int MarketPrice(BaseItemTemplate item, float merchantMultiplier) =>
        (int)System.Math.Round(TradeValue(item) * merchantMultiplier, MidpointRounding.AwayFromZero);

    /// <summary>
    /// What an item counts for against the starting budget: Weapon Parts are worth
    /// <see cref="SupplySettings.WeaponPartsValue"/> and Spare Parts <see cref="SupplySettings.Step"/>
    /// each (as in Barter Goods); everything else is valued at its <see cref="MarketPrice"/>.
    /// </summary>
    public static int BudgetValue(BaseItemTemplate item, float merchantMultiplier) => Id(item) switch
    {
        SupplySettings.WeaponPartsId => SupplySettings.WeaponPartsValue,
        SupplySettings.SparePartsId => SupplySettings.Step,
        _ => MarketPrice(item, merchantMultiplier),
    };

    /// <summary>
    /// Barter goods worth <paramref name="value"/>: as many Weapon Parts as fit, then Spare Parts for
    /// the remainder. If Weapon Parts can't be found, the whole value is paid in Spare Parts.
    /// Used by the Barter Goods mode and for the Random Equipment leftovers.
    /// </summary>
    public static List<BaseItemTemplate> BarterGoods(int value)
    {
        var result = new List<BaseItemTemplate>();
        if (value <= 0)
            return result;

        var weaponParts = Get(SupplySettings.WeaponPartsId);
        if (weaponParts != null)
        {
            var count = value / SupplySettings.WeaponPartsValue;
            result.AddRange(Enumerable.Repeat(weaponParts, count));
            value -= count * SupplySettings.WeaponPartsValue;
        }
        else
        {
            Log.Warn($"[supply] '{SupplySettings.WeaponPartsId}' not found; paying in Spare Parts only");
        }

        var spareParts = Get(SupplySettings.SparePartsId);
        if (spareParts != null)
            result.AddRange(Enumerable.Repeat(spareParts, value / SupplySettings.Step));
        else
            Log.Warn($"[supply] '{SupplySettings.SparePartsId}' not found; {value} trade value not granted");
        return result;
    }

    /// <summary>
    /// The campaign's merchant multiplier, from the game's own
    /// <c>StrategyState.CalcItemsTradeValueMultipliers</c>: the value the Black Market screen applies
    /// to its stock. Falls back to <see cref="DefaultMerchantMultiplier"/> if it can't be read.
    /// </summary>
    public static float MerchantMultiplier(Il2CppMenace.States.StrategyState state)
    {
        try
        {
            if (state != null)
            {
                float player = 0f, merchant = 0f;
                state.CalcItemsTradeValueMultipliers(out player, out merchant);
                if (merchant > 0f && !float.IsNaN(merchant) && !float.IsInfinity(merchant))
                    return merchant;
            }
            Log.Warn($"[supply] the game's merchant multiplier was unavailable; using {DefaultMerchantMultiplier}");
        }
        catch (Exception ex)
        {
            Log.Warn($"[supply] reading the game's merchant multiplier failed; using {DefaultMerchantMultiplier}: {ex.Message}");
        }
        return DefaultMerchantMultiplier;
    }

    /// <summary>The item's template id.</summary>
    public static string Id(BaseItemTemplate item) => item?.GetID();
}
