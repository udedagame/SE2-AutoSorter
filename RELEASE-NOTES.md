# AutoSorter 0.6.0 — built with Keen's SE2 Prototype Skill

**English** · [Русский ниже](#русский)

## English

AutoSorter is now built exactly the way Keen's official **SE2 Prototypes** are: on their SE2 Prototype Skill, with Harmony and Keen's SE2Core.

- **Safer after game updates.** Every feature (sort button, keeping tools on Alt + right click deposit) is checked before anything is patched. If a game update changes something a feature needs, only that feature switches off, with a log line saying what is gone. An error inside AutoSorter's own hook can no longer break the game.
- **Same sorting as before:** one home per item, spill only when full, duplicate stacks merged, "Ore"/"Руда" containers, tools and weapons (vanilla and modded) never moved.
- **`launch.cmd`** finds your Steam copy of Space Engineers 2 and starts it with AutoSorter. Steam launch options (`"-plugins:...\AutoSorter.dll"`) still work: the DLL name did not change.
- The log moved to `%APPDATA%\SpaceEngineers2\AutoSorter\`. Settings stay in `AutoSorter.json` next to the DLL.

### Install / update

Download **AutoSorter_v0.6.0.zip** below (not "Source code"), extract the **AutoSorter** folder somewhere permanent (e.g. `D:\SE2Mods\AutoSorter`) and run **`launch.cmd`**. Updating: close the game and replace the files; `AutoSorter.json` keeps working. Files from older versions (`MonoMod.*.dll`, `Mono.Cecil*.dll`) are no longer needed and can be deleted.

A plugin is real code running on your PC: run it only if you trust the source. Big game updates (one is planned for December 2026) may switch features off until a new build is out.

## Русский

AutoSorter теперь устроен ровно так же, как официальные **SE2 Prototypes** от Keen: на их SE2 Prototype Skill, с Harmony и ядром SE2Core.

- **Надёжнее после обновлений игры.** Каждая функция (кнопка сортировки, защита инструментов при Alt + ПКМ) проверяется до установки патчей. Если обновление игры меняет что-то нужное функции, отключается только она, а в журнале написано, что именно пропало. Ошибка внутри перехвата AutoSorter больше не может сломать игру.
- **Сортировка та же:** у каждого предмета один «дом», перенос дальше только при заполнении, одинаковые стопки сливаются, контейнеры «Руда»/«Ore», инструменты и оружие (ваниль и моды) не трогаются никогда.
- **`launch.cmd`** сам находит Space Engineers 2 в Steam и запускает с AutoSorter. Параметры запуска Steam (`"-plugins:...\AutoSorter.dll"`) работают по-прежнему: имя DLL не изменилось.
- Журнал переехал в `%APPDATA%\SpaceEngineers2\AutoSorter\`. Настройки по-прежнему в `AutoSorter.json` рядом с DLL.

### Установка / обновление

Скачайте **AutoSorter_v0.6.0.zip** ниже (не «Source code»), распакуйте папку **AutoSorter** в постоянное место (например, `D:\SE2Mods\AutoSorter`) и запустите **`launch.cmd`**. Обновление: закройте игру и замените файлы, `AutoSorter.json` подходит. Файлы старых версий (`MonoMod.*.dll`, `Mono.Cecil*.dll`) больше не нужны, их можно удалить.

Плагин — это настоящий код на вашем компьютере: запускайте, только если доверяете источнику. Крупные обновления игры (одно запланировано на декабрь 2026) могут отключить функции до новой сборки.
