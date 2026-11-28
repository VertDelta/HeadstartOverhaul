using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppMenace.Items;
using Il2CppMenace.States;
using Il2CppMenace.Strategy;
using Jiangyu.Game.Strategy;
using Jiangyu.Sdk;
using UnityEngine;
using Log = Jiangyu.Sdk.Log;

namespace StartingEquipmentOverhaul.StartingSupply;

/// <summary>
/// Adds the Starting Supply items to the new campaign. Runs just before the game creates
/// the campaign, appending to the same starting-item list the difficulty's own items use,
/// and records what was granted for the summary pop-up.
/// </summary>
[DependsOn(typeof(NewGameMenuSystem))]
public sealed class SupplyGrantSystem : JiangyuSystem
{
    public override void OnInit()
    {
        Context.Patches.Prefix("Il2CppMenace.States.StrategyState", "CreateNewGame", 6, OnCreateNewGame);
    }

    private void OnCreateNewGame(PatchInfo info)
    {
        var pending = SupplySession.Pending;
        SupplySession.Pending = null;
        SupplySession.LastGrant = null;

        var difficulty = info.Args.Count > 1 ? info.Args[1] as GlobalDifficulty : null;
        if (pending == null || difficulty == null)
            return;
        if (!pending.Customized || !pending.Enabled || pending.Value <= 0)
            return;

        // A seed the player typed in reaches us as-is, so the same seed gives the same pull. With
        // Random Seed ticked the game passes a placeholder (always 9000) and rolls its real seed
        // later, so roll our own here; it is recorded in the save state below.
        var seed = pending.RandomSeed
            ? System.Random.Shared.Next()
            : info.Args.Count > 0 && info.Args[0] is int s ? s : Environment.TickCount;
        List<BaseItemTemplate> items;
        if (pending.Mode == SupplyMode.SpareParts)
        {
            items = SpareParts(pending.Value);
        }
        else
        {
            var state = (info.Instance as Il2CppObjectBase)?.TryCast<StrategyState>();
            var merchantMultiplier = SupplyCatalog.MerchantMultiplier(state);
            items = RandomEquipment(pending.Value, difficulty, seed, merchantMultiplier);
        }

        var list = difficulty.InitialAdditionalItems;
        if (list == null)
        {
            Log.Warn("[supply] the difficulty has no starting-item list; nothing granted");
            return;
        }
        foreach (var item in items)
            list.Add(item);

        var ids = items.Select(SupplyCatalog.Id).ToList();
        SupplySession.LastGrant = new StartingSupplyState
        {
            Granted = true,
            Mode = pending.Mode.ToString(),
            Value = pending.Value,
            DifficultyId = pending.DifficultyId,
            Seed = seed,
            ItemIds = ids,
            RevealBeforePick = pending.RevealBeforePick,
            Shown = false,
        };

        Context.Coroutines.Start(PersistWhenCampaignReady());
    }

    private static List<BaseItemTemplate> SpareParts(int value)
    {
        var spareParts = SupplyCatalog.Get(SupplySettings.SparePartsId);
        if (spareParts == null)
        {
            Log.Warn($"[supply] '{SupplySettings.SparePartsId}' not found; nothing granted");
            return new List<BaseItemTemplate>();
        }
        return Enumerable.Repeat(spareParts, value / SupplySettings.Step).ToList();
    }

    // Candidates are priced at Black Market prices (base trade value x the game's merchant
    // multiplier), so the budget buys what the same amount of Spare Parts would at the market.
    // Items the difficulty already starts the player with are left out, for variety.
    private static List<BaseItemTemplate> RandomEquipment(int budget, GlobalDifficulty difficulty, int seed, float merchantMultiplier)
    {
        var alreadyGiven = StartingItemIds(difficulty);
        var candidates = SupplyCatalog.Candidates()
            .Where(t => !alreadyGiven.Contains(SupplyCatalog.Id(t)))
            .Select(t => new SupplyCandidate(t, SupplyCatalog.MarketPrice(t, merchantMultiplier)))
            .ToList();

        IReadOnlyList<BaseItemTemplate> picked;
        try
        {
            picked = RandomSupplyPicker.Pick(new SupplyRequest(budget, difficulty.m_Template, new System.Random(seed), candidates, merchantMultiplier));
        }
        catch (Exception ex)
        {
            Log.Error($"[supply] the random picker threw; nothing granted: {ex}");
            return new List<BaseItemTemplate>();
        }

        var items = (picked ?? Array.Empty<BaseItemTemplate>()).Where(i => i != null).ToList();
        if (items.Count == 0)
            Log.Warn("[supply] the random picker returned nothing");
        var total = items.Sum(i => SupplyCatalog.BudgetValue(i, merchantMultiplier));
        if (total > budget)
            Log.Warn($"[supply] the random picker spent {total} at market prices, over the {budget} budget");
        return items;
    }

    // The ids in the difficulty's own starting-item list (for example Normal's CMG50 and PAL).
    // Read before the supply is appended to that list, so it holds only the difficulty's items.
    private static HashSet<string> StartingItemIds(GlobalDifficulty difficulty)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var list = difficulty.InitialAdditionalItems;
        if (list == null)
            return ids;
        for (var i = 0; i < list.Count; i++)
        {
            var id = SupplyCatalog.Id(list[i]?.TryCast<BaseItemTemplate>());
            if (id != null)
                ids.Add(id);
        }
        return ids;
    }

    // The loader resets mod state for a new game just after campaign creation starts, so the
    // grant is written to the save's state once the campaign holds its starting items.
    private IEnumerator PersistWhenCampaignReady()
    {
        var waited = 0f;
        while (waited < 180f && !(Campaign.Active && Inventory.All().Count > 0))
        {
            yield return new WaitForSeconds(1f);
            waited += 1f;
        }
        SupplyStore.Persist(Context);
    }
}

/// <summary>Reads and writes the campaign's <see cref="StartingSupplyState"/>.</summary>
internal static class SupplyStore
{
    /// <summary>Write the session's pending grant (if any) into the save's state, then return that state.</summary>
    internal static StartingSupplyState Persist(ModContext context)
    {
        var state = context.State.Get<StartingSupplyState>();
        var pending = SupplySession.LastGrant;
        if (pending != null)
        {
            state.CopyFrom(pending);
            SupplySession.LastGrant = null;
        }
        return state;
    }

    /// <summary>The grant for the current campaign without persisting it: the session's copy first, else the save's.</summary>
    internal static StartingSupplyState Peek(ModContext context) =>
        SupplySession.LastGrant ?? context.State.Get<StartingSupplyState>();
}
