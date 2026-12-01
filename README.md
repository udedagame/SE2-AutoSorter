# AutoSorter for Space Engineers 2

[Русская версия](README-RU.md)

**One click in the terminal inventory: iron goes to iron, nickel to nickel, components to the components container.**

AutoSorter adds a **Sort** button (three bars) to the header of every inventory list in the terminal, next to the game's own "show/hide empty" and "connected only" buttons. Press it and the containers of that list are tidied up. Nothing happens in the background unless you ask for it.

It is a manually installed **plugin** (loaded with the game's `-plugins:` launch option), not a Steam Workshop mod. BuildPlanner is not required.

## What the button does

- **Same items together.** Every kind of item gets a *home*: the container that already holds the most of it. Smaller piles of that kind are brought there.
- **Components go to the components container.** If the home is a mixed container (ore *and* components), and another container holds only components and has room, that one becomes the home.
- **Spill only when full.** If the home is full, a pile goes to a *bigger* pile of the same kind elsewhere; if there is no room anywhere, it stays where it is.
- **Calm.** Items already at home are never moved, nothing is pushed into a full container, and a second press does (almost) nothing.
- **Game-checked transfers.** Each transfer is exactly what dragging an item with the mouse does, so the game itself checks conveyors, access and capacity. After each transfer the plugin waits until the screen shows the result before the next one.
- **Only cargo containers** of the list you pressed it in. Empty containers hidden by "hide empty" are used too. The character inventory, refineries, assemblers, traders and connectors are never touched.
- **Only ore, ingots and components are sorted.** Tools and weapons (vanilla *and* modded), consumables, datapads, quest items and schematics stay exactly where they are.
- **Exclude a container** by adding `[NoSort]` or `[Не сортировать]` anywhere in its name.

## Duplicate stacks are merged (0.4.1)

In SE2 a stack has no size limit: one item can lie in a container as a single stack of any size. A second stack ("grid 50" next to "grid 30") appears when items are dropped onto a specific slot, and the game never joins them afterwards. The button first merges such stacks in every container, then sorts between containers. When an item's home is full, the rest gathers in **one** next container (the one holding most of it) instead of staying spread over several.

## Containers by name: "Ore", "Ingots", "Components" (0.4.0)

To keep ore apart from parts, put the category in the container's **name**:

| Word in the name | What goes there |
|---|---|
| `Ore`, `Ores`, `Руда` | ore only (any ore, all together: iron, nickel, ice…) |
| `Ingots`, `Ingot`, `Слитки` | ingots and materials only |
| `Components`, `Parts`, `Компоненты`, `Детали` | components only |

For example `Ore 1`, `Ore 2`, `Руда 0.50`. On a press:

- **all ore** from ordinary containers moves into the "Ore" containers — the first one, then the next when it is full (a pile may be split);
- **wire, plates, rods, grids and the rest** are never put into an "Ore" container; if they already lie there, the button moves them out to an ordinary container;
- when every "Ore" container is full, the remaining ore stays where it is — nothing is pushed into ordinary containers.

Whole words only: "Core", "Store" or "Рудник" are not tags. A name with two categories ("Ore and ingots") is an ordinary container. `[NoSort]` still wins.

## Ice and O₂/H₂ generators (fixed in 0.4.0)

An O₂/H₂ generator pulls ice out of the containers through the conveyor while the button is sorting. The game then moves "what is left" and answers "did not all fit"; 0.3.x took that as a refusal and left that ice alone for the rest of the press, so ice never finished moving. Now a partial transfer is a normal result, a refusal is retried up to 3 times with fresh amounts, and the wait for the screen allows for the generator draining ice from both containers at once.

## Tools stay in your backpack

The game's quick deposit (**Alt + right mouse button** on a container) unloads everything except a short list of "essential" items, which does not include modded tools. AutoSorter adds every tool and weapon the game has registered (including mods such as AreaTools) to that list for the duration of the deposit, so your tools stay in the backpack.

## Installation

AutoSorter is built the way Keen's official **SE2 Prototypes** are (their SE2 Prototype Skill: Harmony patches, per-feature checks): plugins are allowed by the updated Space Engineers 2 EULA. A plugin runs as real code on your PC — install it only if you trust where you got it.

**Easy way (launch.cmd):**

1. Download **`AutoSorter_v0.6.0.zip`** from the release's **Assets** (not GitHub's "Source code" archives).
2. Extract the whole **AutoSorter** folder to a permanent place, for example `D:\SE2Mods\AutoSorter`. Keep all files together.
3. Double-click **`launch.cmd`**. It finds your Steam copy of Space Engineers 2 (`find-game.ps1`), checks the game version (`built-for.txt`) and starts the game with AutoSorter. If it can't find Steam, run `.\find-game.ps1 -SteamDir "<folder containing steam.exe>"` once in PowerShell. Starting the game from Steam as usual runs it **without** AutoSorter.

**Steam launch options (if you want Steam's Play button, or several plugins):**
In Steam: **Space Engineers 2 → Properties → General → Launch Options**, enter:

   ```text
   "-plugins:D:\SE2Mods\AutoSorter\AutoSorter.dll"
   ```

   With BuildPlanner, use **one** argument with both paths separated by `;`:

   ```text
   "-plugins:D:\SE2Mods\BuildPlanner\BuildPlanner.dll;D:\SE2Mods\AutoSorter\AutoSorter.dll"
   ```

   Use your real paths. If you already have a `-plugins:` argument, add the path to it with `;` — do not add a second `-plugins:`.

Then open a container, **Inventory** tab: the three-bar button is at the top right of each list.

The plugin log is in `%APPDATA%\SpaceEngineers2\AutoSorter\` (one file per game start; the newest is the real game). It should contain `Plugin loaded. AutoSorter 0.6.0`, `Feature "Sort button": ON (0 hooks)` and `Feature "Keep tools on deposit (Alt+RMB)": ON (2 hooks)`. Settings stay in `AutoSorter.json` next to the DLL.

**Updating from 0.2.x:** close the game and replace the files. Your old `AutoSorter.json` keeps working; with it the button is on and the old timed auto-sort is **off**.

**Uninstall:** remove the path from `-plugins:`. The plugin adds no blocks and changes no game files; items it moved stay where they are in your save.

## Settings

`AutoSorter.json` next to the DLL (restart the game after editing). Missing keys use the defaults.

| Setting | Default | Meaning |
|---|---|---|
| `Enabled` | `true` | Master switch |
| `ManualButton` | `true` | The Sort button |
| `AutoSort` | `false` | Legacy background sorter (every `IntervalSeconds`). It is the 0.2.1 sorter **without** the 0.2.2 docking fixes: it may move cargo between a station and a docked ship. Not recommended |
| `StepDelayMs` | `50` | Pause between transfers of one press, 16–2000 ms |
| `TransferTimeoutMs` | `5000` | Max wait for the game to confirm and show a transfer; the press stops safely when exceeded |
| `MaxTransfersPerPress` | `500` | Safety cap for one press |
| `DryRun` | `false` | Log what would be moved, move nothing |
| `IntervalSeconds`, `MaxTransferAttempts`, `MaxItemChecks`, `SoftTimeBudgetMs` | | Only used by `AutoSort` |

## Log

The plugin log (`%APPDATA%\SpaceEngineers2\AutoSorter\`) lists, for every press: the containers used (numbered top to bottom), skipped inventories and why, the decision for each item kind (`sort` / `KEEP IN PLACE`), and every transfer (`Move 173 x SteelTube_Item: #1 -> #2`). Please attach it when reporting a problem, with your game version.

## Limits

- Local worlds (server running inside the game process). Remote and dedicated servers are not supported.
- Containers with more than one inventory (production blocks) are not sorted.
- The button sorts every container shown in that list. If the list shows several grids (for example your station **and** a docked ship), pick a single grid in the list's dropdown first.
- Built against Space Engineers 2 4.0.0.3169 (Steam). After a game update every feature is checked before anything is patched: a feature whose game code changed switches off with a log line naming what is gone, and the rest keeps working.

## Building from source

Requires the .NET 9 SDK and your own installed copy of Space Engineers 2.

```powershell
dotnet build SE2AutoSorter.csproj -c Release      # finds the Steam install itself (tools\find-game.ps1)
dotnet run --project tests/AutoSorter.Tests.csproj -c Release
```

Layout (Keen's SE2 Prototype Skill): `Game\` is the only code that touches the game (`Game\Hooks.cs` declares the features and their hooks), the sorting rules (`SortPlan.cs`, `Rules.cs`) work on plain data and are covered by the tests, `SE2Core\` is Keen's shared core (vendored, unchanged). `run-game.ps1` builds, deploys and launches the game.

`package.ps1` builds, runs the tests and creates `dist\AutoSorter_v<version>.zip`; `build.cmd` does the same with a double click and installs into `D:\SE2Mods\AutoSorter` if that folder exists.

## Credits and licenses

MIT licensed (`LICENSE`). [BuildPlanner by Vito Pistelli](https://github.com/viligante8/SpaceEngineers2BuildPlanner) was the reference for plugin loading and the terminal UI (MIT, `LICENSE-BuildPlanner.txt`). Bundled [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`, MIT, `0Harmony-LICENSE.txt`); `SE2Core` comes from Keen's SE2 Prototype Skill (MIT). See `THIRD-PARTY-NOTICES.txt`. No game files are distributed.
