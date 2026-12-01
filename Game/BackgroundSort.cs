using System.Diagnostics;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace AutoSorter.Game;

/// <summary>
/// The old timed sorter (AutoSort in AutoSorter.json, off by default since 0.3.0). Moves ore,
/// ingots and components into owned cargo containers that already hold only that category.
///
/// 0.6.0: runs from the plugin's 1 Hz engine-thread tick (Keen's Skill rule: read/write public
/// state from the tick instead of patching Session.Update), on the server session found by
/// SE2Core.Sessions, every IntervalSeconds. Work per pass stays inside SoftTimeBudgetMs.
/// </summary>
internal static class BackgroundSort
{
    /// <summary>BlockKind GUID of cargo containers.</summary>
    internal static readonly Guid CargoKind = new("39699122-1fe4-4ed4-a9e2-9f2797067398");

    private static Session? _session;
    private static long _nextRun, _nextReport;
    private static int _cursor;
    private static bool _failed, _threadWarned;

    public static void Tick()
    {
        var settings = Settings.Current;
        if (Stopwatch.GetTimestamp() < _nextRun) return;
        _nextRun = Stopwatch.GetTimestamp() + (long)(settings.IntervalSeconds * Stopwatch.Frequency);

        var server = Sessions.Server;
        var client = Sessions.Client;
        if (server == null || client == null || server.IsUnloading) return;
        if (!ReferenceEquals(server, _session)) { _session = server; _failed = false; _cursor = 0; }
        if (_failed || IsPausedOrSaving(server, client)) return;

        // Never turn an arbitrary thread into a DCS writer.
        if (!server.Scene.IsCurrentThreadDCS())
        {
            if (!_threadWarned) Log.Write("Background auto-sort: the tick is not on the simulation (DCS) thread here; auto-sort stays idle.");
            _threadWarned = true;
            return;
        }
        var players = client.SessionComponents?.TryGet<ClientPlayersSessionComponent>();
        if (players == null || !players.LocalPlayerIdentity.IsValid()) return;
        try
        {
            Sort(server, players.LocalPlayerIdentity, settings);
        }
        catch (Exception e)
        {
            _failed = true;
            Log.Write("Background auto-sort disabled for this world session after error; reload the world: " + e);
        }
    }

    private static bool IsPausedOrSaving(Session server, Session client)
    {
        if (Singleton<VRageCore>.Instance.Engine?.Scene?.UserObject is not GameCoreScene core) return true;
        foreach (Entity e in core.Entities)
        {
            var world = e.TryGet<WorldSessionComponent>();
            if (world == null) continue;
            if (ReferenceEquals(world.OwnedSession, server) && (world.Pause.IsPaused || world.IsSaving)) return true;
            if (ReferenceEquals(world.OwnedSession, client) && world.Pause.IsPaused) return true;
        }
        return false;
    }

    private sealed record Cargo(InventoryComponent Inventory, ContainerRule Rule, string Name);
    private sealed record Work(Cargo Source, ItemDefinition Item, Category Category);

    private static void Sort(Session session, IdentityId player, Settings settings)
    {
        Category Classify(ItemDefinition item) => ToolProtection.IsTool(item) ? Category.None : GetCategory(item.Type);
        var cargos = new Dictionary<InventoryComponent, Cargo>();
        var work = new List<Work>();
        foreach (var entity in session.GetEntitiesOfType<FunctionalBlockComponent>())
        {
            var block = entity.TryGet<FunctionalBlockComponent>();
            if (block == null || !block.Functional || block.Definition.BlockKind?.Guid != CargoKind) continue;
            // A block can supply an owner itself, otherwise ownership belongs to its grid.
            var owner = entity.TryGetOwner() ?? block.Grid?.Entity.TryGetOwner();
            if (!owner.HasValue || !owner.Value.Equals(player)) continue;
            var name = block.DisplayName.EvaluateText();
            foreach (var component in entity.Components)
            {
                if (component is not InventoryComponent inv || inv.ConveyorSystem == null) continue;
                // Classify once per pass; transfers cannot turn a source into a destination mid-pass.
                var categories = new List<Category>();
                foreach (var stack in inv.Items) categories.Add(Classify(stack.Definition));
                var rule = ContainerRule.FromContents(categories, name);
                if (rule.Excluded) continue;
                var cargo = new Cargo(inv, rule, name);
                cargos.Add(inv, cargo);
                var seen = new HashSet<ItemDefinition>();
                foreach (var stack in inv.Items)
                {
                    var item = stack.Definition;
                    var category = Classify(item);
                    if (category != Category.None && !rule.Keeps(category) && seen.Add(item))
                        work.Add(new Work(cargo, item, category));
                }
            }
        }
        if (Stopwatch.GetTimestamp() >= _nextReport)
        {
            Log.Write($"World scan: {cargos.Count} owned connected cargo inventories; {cargos.Values.Count(x => x.Rule.Accepts != Category.None)} content-assigned destinations.");
            _nextReport = Stopwatch.GetTimestamp() + 30 * Stopwatch.Frequency;
        }
        if (work.Count == 0) { _cursor = 0; return; }
        int attempts = 0, moved = 0, planned = 0, checkedItems = 0;
        var watch = Stopwatch.StartNew();
        _cursor %= work.Count;
        while (checkedItems < Math.Min(work.Count, settings.MaxItemChecks))
        {
            var task = work[_cursor];
            _cursor = Routing.Next(_cursor, work.Count);
            checkedItems++;
            var source = task.Source.Inventory;
            // Enumerate with the REAL item and outbound direction; TransferByDef itself has no path check.
            foreach (var destination in ConveyorSystemComponent.IterateReachableInventories(source, task.Item, followEdgeDirection: true))
            {
                if (attempts >= settings.MaxTransferAttempts || watch.ElapsedMilliseconds >= settings.SoftTimeBudgetMs) break;
                if (!cargos.TryGetValue(destination, out var target)
                    || !Routing.ShouldMove(task.Source.Rule, target.Rule, task.Category, ReferenceEquals(source, destination), true)) continue;
                if (!session.IsEntityInScene(source.Entity) || !session.IsEntityInScene(destination.Entity)) break;
                if (source.CountItem(task.Item) <= 0) break;
                attempts++;
                if (settings.DryRun) { planned++; continue; }
                var amount = source.TransferByDef(destination, task.Item, null, null, true);
                if (amount > 0) moved++;
            }
            if (attempts >= settings.MaxTransferAttempts || watch.ElapsedMilliseconds >= settings.SoftTimeBudgetMs) break;
        }
        if (moved > 0 || planned > 0)
            Log.Write($"Background pass: moved={moved}, dryRunCandidates={planned}, attempts={attempts}, itemChecks={checkedItems}, pendingTypes={work.Count}.");
    }

    private static Category GetCategory(ItemTypes type)
    {
        // Single category avoids mixed-flag items bouncing between distinct tagged containers.
        if ((type & ItemTypes.Ore) != 0) return Category.Ore;
        if ((type & ItemTypes.Material) != 0) return Category.Ingots;
        if ((type & ItemTypes.Component) != 0) return Category.Components;
        return Category.None;
    }
}
