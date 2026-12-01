using Keen.Game2.Game.DefaultDefinitions;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Library.Collections.Readers;
using Keen.VRage.Library.Definitions;
using SE2Core;

namespace AutoSorter.Game;

/// <summary>
/// Tools and weapons are never moved by AutoSorter, and are kept in the backpack by the game's
/// quick deposit (Alt + right mouse button on a container).
///
/// "Is it a tool" comes from the game's own registry - ToolsConfiguration.ItemPrefabs (hand tools)
/// and GunItems (weapons) - which mods such as AreaTools also register into. Item type flags are
/// NOT trusted: a mod may flag its tool as a component.
///
/// Quick deposit (InProcessGameServerSessionComponent.TryDepositAllNonEssentialItemsImpl) moves
/// everything except InventoryConfiguration.EssentialItems. That list knows the vanilla tools only,
/// so for the duration of ONE deposit (Harmony prefix -> postfix, see Hooks) every registered tool
/// is added to it, then the original list is put back.
/// </summary>
internal static class ToolProtection
{
    private static readonly object Gate = new();
    private static HashSet<Guid>? _protected;
    private static InventoryConfiguration? _config;
    private static object? _saved; // boxed original HashSetReader<ItemDefinition>, while a deposit runs

    /// <summary>Registered tools and weapons (vanilla and modded).</summary>
    public static bool IsTool(ItemDefinition? definition)
        => definition != null && Registry().Contains(definition.Guid);

    private static HashSet<Guid> Registry()
    {
        if (_protected != null) return _protected;
        var set = new HashSet<Guid>();
        try
        {
            foreach (var item in Tools()) set.Add(item.Guid);
            Log.Write($"Tool registry: {set.Count} tool/weapon item(s) protected.");
        }
        catch (Exception e)
        {
            Log.Write("Tool registry unavailable (only type/stack checks protect tools now): " + e.Message);
            return set; // do not cache a failure; retry next time
        }
        return _protected = set;
    }

    private static IEnumerable<ItemDefinition> Tools()
    {
        var tools = Keen.VRage.Library.Utils.Singleton<DefinitionManager>.Instance.GetConfiguration<ToolsConfiguration>();
        foreach (var item in tools.ItemPrefabs.Values) if (item != null) yield return item;
        foreach (var item in tools.GunItems.Values) if (item != null) yield return item;
    }

    /// <summary>Harmony prefix: widen the essential list for this one deposit.</summary>
    public static void BeforeDeposit()
    {
        // Never let a failure here stop the deposit itself: protection is skipped, the game's code runs.
        try { Widen(); }
        catch (Exception e) { Log.Write("Quick deposit tool protection skipped: " + e.Message); }
    }

    private static void Widen()
    {
        var field = Hooks.EssentialItemsField!;
        lock (Gate)
        {
            var config = Keen.VRage.Library.Utils.Singleton<DefinitionManager>.Instance.GetConfiguration<InventoryConfiguration>();
            // If an earlier deposit threw before our postfix ran, the list is still widened:
            // keep the ORIGINAL we saved then, never save the widened one as "original".
            if (_saved == null || !ReferenceEquals(_config, config))
                _saved = field.GetValue(config);
            _config = config;
            var original = (HashSetReader<ItemDefinition>)_saved!;
            var widened = new HashSet<ItemDefinition>();
            if (!original.IsDefault) foreach (var item in original) widened.Add(item);
            int before = widened.Count;
            foreach (var tool in Tools()) widened.Add(tool);
            field.SetValue(config, new HashSetReader<ItemDefinition>(widened));
            Log.Write($"Quick deposit: keeping {widened.Count - before} extra tool kind(s) in the backpack.");
        }
    }

    /// <summary>Harmony postfix: put the game's own list back.</summary>
    public static void AfterDeposit()
    {
        lock (Gate)
        {
            if (_saved == null || _config == null) return;
            Hooks.EssentialItemsField!.SetValue(_config, _saved);
            _saved = null;
        }
    }
}
