using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Keen.Game2.Client.UI.TerminalScreen.Inventory;
using Keen.Game2.Game.DefaultDefinitions;
using Keen.Game2.Simulation.StreamedUI.Terminal.Inventories;
using SE2Core;

namespace AutoSorter.Game;

/// <summary>
/// AutoSorter's features and every game hook/member each one needs (Keen's SE2 Prototype Skill
/// layout). SE2Core checks EVERYTHING exists before patching anything, then patches only complete
/// features; a game update that removes something switches off just that feature, with a log line
/// naming what's gone.
///
///   "Sort button"           no patch: an Avalonia class handler on Control.LoadedEvent for
///                           InventoryList adds the button (Keen's route for precompiled XAML views).
///   "Keep tools on deposit" prefix + postfix on the server's quick deposit (Alt + right click):
///                           every registered tool/weapon counts as "essential" for that one call.
///   "Background auto-sort"  the old timed sorter; defined only when AutoSort is on in AutoSorter.json.
///                           No hooks: it runs from the plugin's 1 Hz engine-thread tick.
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    public static Feature? SortButton;
    public static Feature KeepTools = null!;
    public static Feature? AutoSort;

    /// <summary>InventoryListViewModel._inventoryContainers (optional: without it hidden empty
    /// containers are not used, everything else works).</summary>
    internal static FieldInfo? AllContainersField;
    /// <summary>InventoryListViewModel.PassPrimaryFilter (optional, goes with the field above).</summary>
    internal static MethodBase? PassPrimaryFilterMethod;
    /// <summary>InventoryConfiguration.EssentialItems backing field (required by KeepTools).</summary>
    internal static FieldInfo? EssentialItemsField;

    public static void Declare()
    {
        var settings = Settings.Current;

        if (settings.ManualButton)
            SortButton = Feature.Define("Sort button", f =>
            {
                // No patch: InventoryList is built by precompiled XAML, and Harmony cannot patch its
                // InitializeComponent ("patching failed: Win32Exception" in 0.6.0 testing; Keen's
                // cookbook: such views are inlined). Keen's recommended route instead: an Avalonia
                // class handler on Control.LoadedEvent, filtered to InventoryList (registered in Tick).
                f.Need("Avalonia Control.LoadedEvent", () => Control.LoadedEvent != null);
                AllContainersField = Bind.Field(typeof(InventoryListViewModel), "_inventoryContainers", out var why1);
                PassPrimaryFilterMethod = Bind.Method(typeof(InventoryListViewModel), "PassPrimaryFilter", null, null, out var why2);
                if (why1 != null || why2 != null)
                    Log.Write($"Note: hidden empty containers will not be used ({why1 ?? why2}).");
            });

        KeepTools = Feature.Define("Keep tools on deposit (Alt+RMB)", f =>
        {
            const string server = "Keen.Game2.Game.SessionComponents.InProcessGameServerSessionComponent";
            f.Prefix(server, "TryDepositAllNonEssentialItemsImpl", typeof(Hooks), nameof(DepositPrefix));
            f.Postfix(server, "TryDepositAllNonEssentialItemsImpl", typeof(Hooks), nameof(DepositPostfix));
            EssentialItemsField = f.NeedField(typeof(InventoryConfiguration), "<EssentialItems>k__BackingField");
        });

        if (settings.AutoSort)
            AutoSort = Feature.Define("Background auto-sort", f =>
                f.Need("cargo block kind GUID", () => BackgroundSort.CargoKind != Guid.Empty));
    }

    // ------------------------------------------------------------------ hooks

    private static int _loadedHandler; // 0 = not yet, 1 = registered

    /// <summary>Registers the InventoryList "Loaded" class handler once, on the UI thread.</summary>
    private static void EnsureSortButtonHandler()
    {
        var feature = SortButton;
        if (feature is not { On: true } || Interlocked.Exchange(ref _loadedHandler, 1) != 0)
            return;
        Dispatcher.UIThread.Post(() => feature.Run(() =>
        {
            Control.LoadedEvent.AddClassHandler<InventoryList>((list, _) =>
                feature.Run(() => ManualSortButton.AddButton(list)));
            Log.Write("Sort button: listening for terminal inventory lists (Control.LoadedEvent).");
        }));
    }

    private static void DepositPrefix() => ToolProtection.BeforeDeposit();

    private static void DepositPostfix() => ToolProtection.AfterDeposit();

    // ------------------------------------------------------------------ tick

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump).</summary>
    public static void Tick()
    {
        EnsureSortButtonHandler();
        AutoSort?.Run(BackgroundSort.Tick);
    }
}
