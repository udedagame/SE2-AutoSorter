using DynamicData;
using Keen.Game2.Client.UI.TerminalScreen.Inventory;
using Keen.Game2.Simulation.StreamedUI.Terminal.Inventories;
using Keen.Game2.Simulation.WorldObjects.Items;
using SE2Core;

namespace AutoSorter.Game;

/// <summary>
/// Which inventories one press of the button may touch: the cargo containers of the list the
/// button belongs to, in the order the screen shows them.
/// </summary>
internal static class ContainerSource
{
    private const ItemTypes Sortable = ItemTypes.Ore | ItemTypes.Material | ItemTypes.Component;

    // The list's full, unfiltered container set (InventoryListViewModel._inventoryContainers) and
    // its "which grid" filter (PassPrimaryFilter). The visible collection hides empty containers
    // while "hide empty" is on, and empty containers are exactly the room a sort needs. Both are
    // bound by Hooks.Declare as OPTIONAL members: if a game update renames them, only the hidden
    // empty containers are left out.
    private static IEnumerable<InventoryContainerViewModel> AllContainers(InventoryListViewModel list)
        => Hooks.AllContainersField?.GetValue(list) is SourceList<InventoryContainerViewModel> all
            ? all.Items
            : Enumerable.Empty<InventoryContainerViewModel>();

    private static bool PassPrimaryFilter(InventoryListViewModel list, InventoryContainerViewModel container)
        => Hooks.PassPrimaryFilterMethod?.Invoke(list, new object[] { container }) is true;

    public static List<InventoryModel> SortableInventories(InventoryListViewModel list)
    {
        var ordered = new List<InventoryContainerViewModel>();
        var seen = new HashSet<InventoryContainerViewModel>();

        foreach (var container in list.InventoryContainers)
            if (container != null && seen.Add(container)) ordered.Add(container);

        try
        {
            foreach (var container in AllContainers(list))
                if (container != null && !seen.Contains(container) && PassPrimaryFilter(list, container) && seen.Add(container))
                    ordered.Add(container);
        }
        catch (Exception e)
        {
            // Game update renamed something: fall back to what is visible.
            Log.Write("Note: hidden (empty) containers are not used this time: " + e.GetType().Name + ": " + e.Message);
        }

        var result = new List<InventoryModel>();
        foreach (var container in ordered)
        {
            var inventory = Eligible(container, out var reason);
            if (inventory != null) result.Add(inventory);
            else Log.Write($"  skip '{container.Model?.DisplayName}': {reason}");
        }
        return result;
    }

    private static InventoryModel? Eligible(InventoryContainerViewModel container, out string reason)
    {
        reason = "";
        if (container.IsCharacter) { reason = "character"; return null; }
        if (container.IsTrader) { reason = "trader"; return null; }
        var inventories = container.Model?.Inventories;
        if (inventories == null || inventories.Count != 1) { reason = $"{inventories?.Count ?? 0} inventories (production block?)"; return null; }
        var inventory = inventories[0];
        if (inventory == null) { reason = "no inventory"; return null; }
        if (!inventory.IsConnected) { reason = "not connected"; return null; }
        // NOTE: InventoryModel.IsAccessed is NOT a permission flag: it is false for every container
        // except the one the terminal was opened through. Permissions are checked by the server
        // on each transfer anyway.
        if (SortPlan.IsExcludedName(inventory.EntityName)) { reason = "[NoSort] in name"; return null; }

        var definition = inventory.Definition;
        if (definition == null) { reason = "no definition"; return null; }
        string defName = definition.DebugNameShort ?? "";
        if (defName.Contains("Connector", StringComparison.OrdinalIgnoreCase)
            || (inventory.EntityName ?? "").Contains("Коннектор", StringComparison.OrdinalIgnoreCase)
            || (inventory.EntityName ?? "").Contains("Connector", StringComparison.OrdinalIgnoreCase))
        { reason = $"connector ({defName})"; return null; }
        if (!definition.WhitelistedItems.IsDefault && definition.WhitelistedItems.Count > 0) { reason = "item whitelist"; return null; }
        if ((definition.WhitelistedTypes & Sortable) != Sortable) { reason = $"accepts only {definition.WhitelistedTypes}"; return null; }
        if ((double)inventory.MaxMass <= 0) { reason = "no capacity"; return null; }
        Log.Write($"  use '{inventory.EntityName}' ({defName})");
        return inventory;
    }
}
