using System.Diagnostics;
using System.Runtime.CompilerServices;
using SE2Core;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Keen.Game2.Client.UI.TerminalScreen;
using Keen.Game2.Client.UI.TerminalScreen.Inventory;
using Keen.Game2.Simulation.StreamedUI.Terminal.Inventories;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Library.Mathematics;
using KeenTask = Keen.VRage.Library.Threading.Task<(Keen.Game2.Simulation.WorldObjects.Items.ItemTransferResult, Keen.VRage.Library.Mathematics.FixedPoint, Keen.VRage.Library.Mathematics.FixedPoint)?>;

namespace AutoSorter.Game;

/// <summary>
/// One press of the sort button: sorts the containers of ONE inventory list (the panel the
/// button sits in), using the game's own drag-and-drop transfer.
///
/// Why the game's transfer and not InventoryComponent.TransferByDef:
/// <list type="bullet">
/// <item>it is exactly what dragging an item with the mouse does, so permissions, conveyor
///   connection, filters and capacity are checked by the game itself;</item>
/// <item>it works through the same client→server path in single player and multiplayer.</item>
/// </list>
///
/// The catch: the server finds the dragged stack by its index in the inventory model. So after
/// every transfer we WAIT until the screen shows the result before looking at the inventories
/// again; acting on a stale view could move the wrong stack. Everything runs on the UI thread from
/// a DispatcherTimer; nothing here blocks or awaits.
/// </summary>
internal sealed class ManualSorter
{
    private static readonly ConditionalWeakTable<InventoryListViewModel, ManualSorter> Running = new();

    private enum Phase { NextStep, WaitTransfer, WaitScreen, Done }

    private readonly Control _owner;
    private readonly InventoryListViewModel _list;
    private readonly TerminalInventoryInteraction _interaction;
    private readonly Action<string?> _status;
    private readonly DispatcherTimer _timer;
    private readonly HashSet<(int, Guid, int)> _blocked = new();
    // 0.4.0: refusals per (from, item, to). Ice is pulled out by O2/H2 generators while we sort, so
    // a refusal is often just "the amount changed under us": try again a few times before giving up.
    private readonly Dictionary<(int, Guid, int), int> _refusals = new();
    private const int MaxRefusals = 3;
    private List<int?> _onlyRank = new();
    // 0.4.1: duplicate stacks of one item inside one container ("grid 50" + "grid 30") are merged
    // first. Pairs (container, item) the game refused to merge are not tried again this press.
    private readonly HashSet<(int, Guid)> _mergeBlocked = new();
    private bool _merging;
    // 0.4.2: only one container in the list — merge its duplicate stacks, move nothing.
    private bool _mergeOnly;
    private int _stacksBefore;
    private int _merges;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private List<InventoryModel> _inventories = new();
    private List<SortItemType> _types = new();
    private Dictionary<Guid, int> _homes = new();

    private Phase _phase = Phase.NextStep;
    private KeenTask _pending;
    private SortMove _move;
    private InventoryModel? _waitFrom, _waitTo;
    private double _fromCountBefore, _toCountBefore, _moved;
    private long _waitStarted;
    private int _transfers, _failures;

    private ManualSorter(Control owner, InventoryListViewModel list, TerminalInventoryInteraction interaction, Action<string?> status)
    {
        _owner = owner;
        _list = list;
        _interaction = interaction;
        _status = status;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(16, Settings.Current.StepDelayMs)) };
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>
    /// Entry point from the button. <paramref name="owner"/> is the button itself: it inherits the
    /// list's DataContext (the InventoryListViewModel Keen's own header buttons bind to).
    /// Returns false if nothing could be started.
    /// </summary>
    public static bool Start(Control owner, Action<string?> status)
    {
        if (owner.DataContext is not InventoryListViewModel list)
        {
            Log.Write("Sort: the inventory list has no view model; nothing to sort.");
            return false;
        }
        if (Running.TryGetValue(list, out var already) && already._phase != Phase.Done)
        {
            Log.Write("Sort: already running for this list.");
            return false;
        }

        var terminal = FindTerminalViewModel(owner);
        var interaction = terminal?.InventoryInteraction;
        if (interaction == null)
        {
            Log.Write("Sort: terminal inventory interaction not found; is the terminal open?");
            return false;
        }

        var sorter = new ManualSorter(owner, list, interaction, status);
        if (!sorter.Prepare()) return false;
        Running.AddOrUpdate(list, sorter);
        sorter._timer.Start();
        return true;
    }

    private static TerminalScreenViewModel? FindTerminalViewModel(Control control)
    {
        foreach (var visual in control.GetVisualAncestors())
            if (visual is Control { DataContext: TerminalScreenViewModel vm }) return vm;
        for (var logical = control.Parent; logical != null; logical = logical.Parent)
            if (logical.DataContext is TerminalScreenViewModel vm) return vm;
        return null;
    }

    // ---- planning -------------------------------------------------------------------------

    private bool Prepare()
    {
        _inventories = ContainerSource.SortableInventories(_list);
        if (_inventories.Count == 0)
        {
            Log.Write("Sort: 0 sortable container(s) in this list.");
            // 0.3.2: say it on screen, not only in the log — a silent button looks broken.
            _status("AutoSorter: в этом списке нет грузовых контейнеров\nNo cargo containers in this list");
            return false;
        }
        // 0.4.2: with ONE container there is nothing to move between, but its duplicate stacks
        // ("ore 300" + "ore 5000") must still be merged. 0.4.1 stopped here and did nothing.
        _mergeOnly = _inventories.Count == 1;
        LogDuplicates();
        if (_mergeOnly)
        {
            Log.Write($"Sort started (merge only): 1 container '{_inventories[0].EntityName}' {(double)_inventories[0].Mass:0}/{(double)_inventories[0].MaxMass:0}kg.");
            return true;
        }

        var current = Snapshot(out var types);
        var totals = new Dictionary<Guid, double>();
        foreach (var inv in current)
            foreach (var (key, amount) in inv) totals[key] = SortPlan.Get(totals, key) + amount;

        _types = SortPlan.Order(types.Values, totals);
        // Items the button never moves (tools, consumables, ...) keep their mass and slots.
        var capacity = _inventories.Select(i =>
        {
            double fixedMass = 0;
            int fixedStacks = 0;
            foreach (var item in i.Items)
            {
                var def = item?.Definition;
                if (def == null || IsSortable(item!)) continue;
                fixedMass += (double)item!.TotalMass;
                fixedStacks++;
            }
            int? stacks = i.MaxStacks.HasValue ? Math.Max(0, i.MaxStacks.Value - fixedStacks) : null;
            return new SortContainer(Math.Max(0, (double)i.MaxMass - fixedMass), stacks, SortPlan.NameRank(i.EntityName));
        }).ToList();
        _onlyRank = capacity.Select(c => c.OnlyRank).ToList();
        _homes = SortPlan.Homes(capacity, _types, current);

        LogKinds();
        Log.Write($"Sort started: {_inventories.Count} container(s), {_types.Count} item kind(s): "
            + string.Join(", ", _inventories.Select((i, n) => $"#{n + 1} '{i.EntityName}' {(double)i.Mass:0}/{(double)i.MaxMass:0}kg"
                + (_onlyRank[n] is int r ? $" [only {RankName(r)}]" : ""))));
        // 0.3.1: what lies where, and each kind's home — so a "stuck" pile can be explained from the log.
        var names = _types.ToDictionary(t => t.Key, t => t.Name);
        for (int n = 0; n < current.Count; n++)
            Log.Write($"  #{n + 1}: " + (current[n].Count == 0 ? "(empty)" : string.Join(", ",
                current[n].OrderByDescending(kv => kv.Value).Select(kv => $"{(names.TryGetValue(kv.Key, out var nm) ? nm : kv.Key.ToString())} {kv.Value:0.##}"))));
        Log.Write("  homes: " + string.Join(", ", _types.Where(t => _homes.ContainsKey(t.Key)).Select(t => $"{t.Name}->#{_homes[t.Key] + 1}")));
        return true;
    }

    /// <summary>
    /// 0.4.2: log every item kind that lies in two or more stacks in one container, with slot
    /// numbers and amounts, so a "did not merge" report can be checked against the log.
    /// </summary>
    private void LogDuplicates()
    {
        int found = 0;
        for (int c = 0; c < _inventories.Count; c++)
        {
            var inv = _inventories[c];
            var items = inv.Items.ToList();
            var seen = new HashSet<Guid>();
            foreach (var item in items)
            {
                var def = item?.Definition;
                if (def == null || !seen.Add(def.Guid)) continue;
                var stacks = Stacks(inv, def.Guid);
                if (stacks.Count < 2) continue;
                found++;
                Log.Write($"  duplicate stacks in #{c + 1} '{inv.EntityName}': {def.DebugNameShort} "
                    + string.Join(" + ", stacks.Select(s => $"slot {s + 1}={(double)items[s]!.Amount:0.##}")));
            }
        }
        if (found == 0) Log.Write("  duplicate stacks: none found.");
    }

    private static string RankName(int rank) => rank switch { 0 => "ore", 1 => "ingots", 2 => "components", _ => "other" };

    /// <summary>One line per item kind with the decision, so a wrongly moved mod item is easy to spot.</summary>
    private void LogKinds()
    {
        var seen = new HashSet<Guid>();
        foreach (var inv in _inventories)
            foreach (var item in inv.Items)
            {
                var def = item?.Definition;
                if (def == null || !seen.Add(def.Guid)) continue;
                Log.Write($"  kind {def.DebugNameShort}: type={def.Type}, stackable={def.IsStackable}, meta={(item!.MetaData != null || def.DefaultMetaData != null)} -> {(IsSortable(item) ? "sort" : "KEEP IN PLACE")}");
            }
    }

    private const ItemTypes NeverMove = ItemTypes.Item | ItemTypes.Consumable | ItemTypes.Datapad | ItemTypes.Quest | ItemTypes.BlockSchematic;

    /// <summary>
    /// Only ore, ingots/materials and components are sorted. Tools and weapons (vanilla AND modded:
    /// decided by the item's type, not its name), consumables, datapads, quest items and schematics
    /// are never moved by the button.
    /// </summary>
    internal static bool IsSortable(InventoryItemModel item)
    {
        var def = item.Definition;
        if (def == null) return false;
        var type = def.Type;
        if ((type & (ItemTypes.Ore | ItemTypes.Material | ItemTypes.Component)) == 0 || (type & NeverMove) != 0) return false;
        // Mods sometimes type a tool as a component. A tool is still recognisable: it does not
        // stack (shows "x1") and carries per-item state (durability etc.). Resources always stack.
        if (ToolProtection.IsTool(def)) return false; // game's tool/weapon registry, mods included
        if (!def.IsStackable) return false;
        if (item.MetaData != null || def.DefaultMetaData != null) return false;
        return true;
    }

    /// <summary>Current amounts per container, read from the models the screen shows.</summary>
    private List<IReadOnlyDictionary<Guid, double>> Snapshot(out Dictionary<Guid, SortItemType> types)
    {
        types = new();
        var result = new List<IReadOnlyDictionary<Guid, double>>();
        foreach (var inv in _inventories)
        {
            var amounts = new Dictionary<Guid, double>();
            foreach (var item in inv.Items)
            {
                var def = item?.Definition;
                if (def == null || !IsSortable(item!)) continue; // tools etc. stay where they are
                double amount = (double)item!.Amount;
                if (amount <= 0) continue;
                amounts[def.Guid] = SortPlan.Get(amounts, def.Guid) + amount;
                if (!types.ContainsKey(def.Guid))
                {
                    var t = def.Type;
                    types[def.Guid] = new SortItemType(def.Guid,
                        SortPlan.Rank((t & ItemTypes.Ore) != 0, (t & ItemTypes.Material) != 0, (t & ItemTypes.Component) != 0),
                        def.DebugNameShort ?? def.Guid.ToString(),
                        Math.Max(0, (double)def.MassPerUnit),
                        def.IsDivisible);
                }
            }
            result.Add(amounts);
        }
        return result;
    }

    // ---- the step machine -----------------------------------------------------------------

    private void Tick()
    {
        try
        {
            if (!_owner.IsAttachedToVisualTree() || !ReferenceEquals(_owner.DataContext, _list))
            {
                Finish("terminal closed");
                return;
            }
            switch (_phase)
            {
                case Phase.NextStep: Step(); break;
                case Phase.WaitTransfer: WaitTransfer(); break;
                case Phase.WaitScreen: WaitScreen(); break;
            }
        }
        catch (Exception e)
        {
            Log.Write("Sort aborted after error: " + e);
            Finish("error");
        }
    }

    private void Step()
    {
        if (_transfers + _merges + _failures >= Settings.Current.MaxTransfersPerPress)
        {
            Finish($"stopped at the limit of {Settings.Current.MaxTransfersPerPress} transfers; press again to continue");
            return;
        }

        if (TryMergeStep()) return;
        if (_mergeOnly)
        {
            Finish("done");
            return;
        }

        var current = Snapshot(out _);
        // Real free room right now, as the game shows it (includes tools and anything else).
        var free = _inventories.Select(i => Math.Max(0, (double)i.MaxMass - (double)i.Mass)).ToList();
        var move = SortPlan.NextMove(current, free, _types, _homes, _blocked, _onlyRank);
        if (move == null)
        {
            Finish("done");
            return;
        }

        var m = move.Value;
        var from = _inventories[m.From];
        var to = _inventories[m.To];

        // Biggest stack of that kind first, so one transfer usually covers it.
        InventoryItemModel? stack = null;
        foreach (var item in from.Items)
            if (item?.Definition?.Guid == m.Item && !item.Disabled && (stack == null || item.Amount > stack.Amount))
                stack = item;
        if (stack == null)
        {
            _blocked.Add((m.From, m.Item, m.To));
            return;
        }

        double stackAmount = (double)stack.Amount;
        FixedPoint amount = m.Amount >= stackAmount - SortPlan.Epsilon ? stack.Amount : (FixedPoint)m.Amount;
        if (amount <= FixedPoint.Zero)
        {
            _blocked.Add((m.From, m.Item, m.To));
            return;
        }

        _move = m;
        _waitFrom = from;
        _waitTo = to;
        _fromCountBefore = Count(from, m.Item);
        _toCountBefore = Count(to, m.Item);
        if (Settings.Current.DryRun)
        {
            Log.Write($"DryRun: would move {(double)amount:0.##} x {stack.Definition.DebugNameShort} '{from.EntityName}' -> '{to.EntityName}'");
            _blocked.Add((m.From, m.Item, m.To));
            _transfers++;
            return;
        }

        Log.Write($"Move {(double)amount:0.##} x {stack.Definition.DebugNameShort}: #{m.From + 1} -> #{m.To + 1}");
        _merging = false;
        _pending = _interaction.TransferItemAsync(to, stack, amount, null);
        _waitStarted = _clock.ElapsedMilliseconds;
        _phase = Phase.WaitTransfer;
        _status($"AutoSorter: {_transfers + 1}…");
    }

    private void WaitTransfer()
    {
        if (!_pending.IsCompleted)
        {
            if (_clock.ElapsedMilliseconds - _waitStarted > Settings.Current.TransferTimeoutMs)
                Finish("the game did not answer a transfer in time");
            return;
        }

        (ItemTransferResult, FixedPoint, FixedPoint)? outcome;
        if (!_pending.TryGetResult(out outcome)) outcome = null;
        var result = outcome?.Item1 ?? ItemTransferResult.ErrorMissingItem;
        var moved = outcome?.Item2 ?? FixedPoint.Zero;

        if (_merging)
        {
            if (result != ItemTransferResult.Success || moved <= FixedPoint.Zero)
            {
                _mergeBlocked.Add((_move.From, _move.Item));
                Log.Write($"Merge in '{_waitFrom?.EntityName}': {result}, moved {(double)moved:0.##}; not merging this item here.");
                _phase = Phase.NextStep;
                return;
            }
            _waitStarted = _clock.ElapsedMilliseconds;
            _phase = Phase.WaitScreen;
            return;
        }

        var key = (_move.From, _move.Item, _move.To);
        if (moved > FixedPoint.Zero)
        {
            _transfers++;
            _moved = (double)moved;
            _refusals.Remove(key);
            // Room was freed in the source: earlier refusals INTO it may succeed now.
            _blocked.RemoveWhere(b => b.Item3 == _move.From);
            // 0.4.0: the game moves "as much as there is" and then reports ErrorFit when that was
            // less than asked — e.g. a generator took some ice in the meantime. That is not a refusal:
            // the next step simply looks again. (0.3.x blocked the pile here, so ice "never finished".)
            if (result != ItemTransferResult.Success)
                Log.Write($"  partial: {result}, moved {(double)moved:0.###} of {_move.Amount:0.###} (amount changed meanwhile?)");
            _waitStarted = _clock.ElapsedMilliseconds;
            _phase = Phase.WaitScreen;
            return;
        }

        _failures++;
        int tries = _refusals.TryGetValue(key, out int t) ? t + 1 : 1;
        _refusals[key] = tries;
        if (tries >= MaxRefusals || result is ItemTransferResult.ErrorFull or ItemTransferResult.ErrorFilter
            or ItemTransferResult.ErrorConnection or ItemTransferResult.ErrorFunctional)
            _blocked.Add(key);
        Log.Write($"Transfer '{_waitFrom?.EntityName}' -> '{_waitTo?.EntityName}': {result}, moved 0 (try {tries}).");
        // Give the screen a moment to catch up before the retry reads the inventories again.
        _waitStarted = _clock.ElapsedMilliseconds;
        _moved = 0;
        _phase = Phase.WaitScreen;
    }

    /// <summary>
    /// Wait until both inventories on screen show the transfer. Only then is the model (and with
    /// it every stack index the server uses) up to date for the next step.
    /// </summary>
    private void WaitScreen()
    {
        long waited = _clock.ElapsedMilliseconds - _waitStarted;
        if (_merging)
        {
            int stacks = _waitFrom == null ? 0 : Stacks(_waitFrom, _move.Item).Count;
            if (stacks < _stacksBefore)
            {
                _merges++;
                _phase = Phase.NextStep;
                return;
            }
            if (waited > Settings.Current.TransferTimeoutMs)
            {
                // The game kept two stacks (e.g. it put the items into a new slot): do not loop.
                _mergeBlocked.Add((_move.From, _move.Item));
                Log.Write($"Merge in '{_waitFrom?.EntityName}' did not reduce the stacks; not merging this item here.");
                _phase = Phase.NextStep;
            }
            return;
        }
        if (_moved <= 0)
        {
            // After a refusal: a short pause, so a retry sees fresh amounts.
            if (waited >= 250) _phase = Phase.NextStep;
            return;
        }

        // 0.4.0: an O2/H2 generator pulls ice out of BOTH containers while we sort, so "the count
        // changed" alone is not proof that the screen shows OUR transfer. The source must have lost
        // at least what was moved (a generator can only make it less); the target must show a gain
        // — or, when a generator drains it at the same time, at least some change after a while.
        double tol = Math.Max(1e-3, _moved * 1e-4);
        double fromNow = _waitFrom == null ? double.NaN : Count(_waitFrom, _move.Item);
        double toNow = _waitTo == null ? double.NaN : Count(_waitTo, _move.Item);
        bool fromDone = _waitFrom == null || _fromCountBefore - fromNow >= _moved - tol;
        bool toDone = _waitTo == null || toNow - _toCountBefore >= _moved - tol
            || (waited > 500 && Math.Abs(toNow - _toCountBefore) > SortPlan.Epsilon);
        if (fromDone && toDone)
        {
            _phase = Phase.NextStep;
            return;
        }
        if (waited > Settings.Current.TransferTimeoutMs)
        {
            bool anyChange = Math.Abs(fromNow - _fromCountBefore) > SortPlan.Epsilon || Math.Abs(toNow - _toCountBefore) > SortPlan.Epsilon;
            if (!anyChange)
            {
                Finish("the screen did not update after a transfer; stopped for safety");
                return;
            }
            Log.Write($"  screen shows a partial change ({_fromCountBefore:0.###}->{fromNow:0.###}, {_toCountBefore:0.###}->{toNow:0.###}); continuing");
            _phase = Phase.NextStep;
        }
    }

    /// <summary>Indexes (screen order) of the stacks of one item kind in one inventory.</summary>
    private static List<int> Stacks(InventoryModel inventory, Guid item)
    {
        var result = new List<int>();
        int i = 0;
        foreach (var stack in inventory.Items)
        {
            if (stack?.Definition?.Guid == item && !stack.Disabled && IsSortable(stack)) result.Add(i);
            i++;
        }
        return result;
    }

    /// <summary>
    /// 0.4.1: if some container holds one item kind in two or more stacks, drop its LAST stack onto
    /// its FIRST one (the game adds onto the stack in the target slot). Last-onto-first matters: the
    /// server removes the source stack before adding, so a source BEFORE the target would shift the
    /// target's slot number and the items would land in a new stack instead.
    /// </summary>
    private bool TryMergeStep()
    {
        for (int c = 0; c < _inventories.Count; c++)
        {
            var inv = _inventories[c];
            var kinds = new HashSet<Guid>();
            foreach (var item in inv.Items)
                if (item?.Definition is { IsStackable: true } d && IsSortable(item)) kinds.Add(d.Guid);
            foreach (var kind in kinds)
            {
                if (_mergeBlocked.Contains((c, kind))) continue;
                var stacks = Stacks(inv, kind);
                if (stacks.Count < 2) continue;
                var items = inv.Items.ToList();
                var target = items[stacks[0]];
                var source = items[stacks[^1]];
                if (target == null || source == null) continue;

                _merging = true;
                _move = new SortMove(c, c, kind, (double)source.Amount);
                _waitFrom = inv;
                _waitTo = inv;
                _stacksBefore = stacks.Count;
                if (Settings.Current.DryRun)
                {
                    Log.Write($"DryRun: would merge {(double)source.Amount:0.##} x {source.Definition.DebugNameShort} onto slot {stacks[0] + 1} in '{inv.EntityName}'");
                    _mergeBlocked.Add((c, kind));
                    _merging = false;
                    return true;
                }
                Log.Write($"Merge {(double)source.Amount:0.##} x {source.Definition.DebugNameShort}: #{c + 1} slot {stacks[^1] + 1} -> slot {stacks[0] + 1} ({stacks.Count} stacks)");
                _pending = _interaction.TransferItemAsync(inv, source, source.Amount, stacks[0]);
                _waitStarted = _clock.ElapsedMilliseconds;
                _phase = Phase.WaitTransfer;
                _status($"AutoSorter: {_transfers + _merges + 1}…");
                return true;
            }
        }
        return false;
    }

    private static double Count(InventoryModel inventory, Guid item)
    {
        double sum = 0;
        foreach (var stack in inventory.Items)
            if (stack?.Definition?.Guid == item) sum += (double)stack.Amount;
        return sum;
    }

    private void Finish(string why)
    {
        if (_phase == Phase.Done) return;
        _phase = Phase.Done;
        _timer.Stop();
        Running.Remove(_list);
        Log.Write($"Sort finished ({why}): {_transfers} transfer(s), {_merges} stack merge(s), {_failures} refused, {_clock.ElapsedMilliseconds} ms.");
        _status(null);
    }
}
