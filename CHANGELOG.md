# Changelog / История изменений

## 0.6.1 — 2026-12-01 (safe start / безопасный запуск)

**Fix: possible black screen at game start with more than one prototype loaded.** 0.6.0 patched the game from a background timer 2 s after load, while the game was still creating its window and UI; with a second prototype doing the same at the same moment, some starts hung on a black screen. Now AutoSorter waits until the engine is running and the game UI exists, plus 5 quiet seconds, and installs its hooks on the engine thread. If the UI never appears it installs anyway after 90 s. Each step is logged with its time ("Start: …"). Sorting unchanged.

**Исправление: возможный чёрный экран при запуске игры с несколькими прототипами.** 0.6.0 ставил хуки с фонового таймера через 2 с после загрузки, пока игра ещё создавала окно и интерфейс; если второй прототип делал то же в тот же миг, часть запусков зависала на чёрном экране. Теперь AutoSorter ждёт, пока заработает движок и появится интерфейс игры, плюс 5 спокойных секунд, и ставит хуки в потоке движка. Если интерфейс так и не появился — ставит через 90 с. Каждый шаг пишется в журнал со временем («Start: …»). Сортировка не менялась.

## 0.6.0 — 2026-11-30 (built with Keen's SE2 Prototype Skill)

**Rebuilt on Keen's official SE2 Prototype Skill.** Same sorting rules as 0.5.0; what changed is how the plugin hooks into the game:
- Harmony instead of MonoMod, through Keen's SE2Core: every feature ("Sort button", "Keep tools on deposit (Alt+RMB)", "Background auto-sort") is checked before anything is patched. After a game update a feature whose game code changed switches off with a log line naming what is gone; the rest keeps working, and an error inside AutoSorter's own hook can no longer break the game's method.
- The sort button is no longer a patch at all: it listens to Avalonia's `Control.LoadedEvent` for terminal inventory lists (Keen's route for precompiled XAML views, which Harmony cannot patch).
- All game code lives in `Game\`; the sorting rules stay plain data with tests.
- The old background auto-sort (off by default) now runs from the plugin's 1 Hz engine-thread tick instead of a Session.Update hook.
- Package as in Keen's template: `AutoSorter.dll` + `0Harmony.dll` + `launch.cmd` (finds the Steam install with `find-game.ps1`, checks `built-for.txt`). The DLL keeps its name, so existing `-plugins:` launch options keep working.
- The plugin log moved to `%APPDATA%\SpaceEngineers2\AutoSorter\` (Keen's standard place, one file per game start). Settings stay in `AutoSorter.json` next to the DLL.

**Пересобран на официальном SE2 Prototype Skill от Keen.** Правила сортировки те же, что в 0.5.0; изменилось, как плагин встраивается в игру:
- Harmony вместо MonoMod, через ядро SE2Core от Keen: каждая функция («Sort button», «Keep tools on deposit (Alt+RMB)», «Background auto-sort») проверяется до установки патчей. После обновления игры функция, чей код в игре изменился, отключается со строкой в журнале, что именно пропало; остальное работает, а ошибка внутри перехвата AutoSorter больше не может сломать метод игры.
- Кнопка сортировки больше вообще не патч: она слушает событие Avalonia `Control.LoadedEvent` для списков инвентаря терминала (способ Keen для окон из скомпилированного XAML, которые Harmony пропатчить не может).
- Весь код, который трогает игру, — в `Game\`; правила сортировки — простые данные с тестами.
- Старая фоновая автосортировка (по умолчанию выключена) теперь работает от секундного тика плагина в потоке движка, а не от перехвата Session.Update.
- Пакет как в шаблоне Keen: `AutoSorter.dll` + `0Harmony.dll` + `launch.cmd` (находит игру в Steam через `find-game.ps1`, сверяет `built-for.txt`). Имя DLL прежнее, поэтому старые параметры запуска `-plugins:` работают.
- Журнал плагина переехал в `%APPDATA%\SpaceEngineers2\AutoSorter\` (стандартное место Keen, файл на каждый запуск). Настройки по-прежнему в `AutoSorter.json` рядом с DLL.

## 0.5.0 — 2026-11-30 (SE2 Prototype edition)

**Packaged as an SE2 Prototype.** Keen launched SE2 Prototypes and updated the EULA to allow plugins. The zip now contains `launch.cmd`: it finds the Steam copy of Space Engineers 2, checks that the game is not older than the build AutoSorter was compiled for (`BUILT-FOR.txt`) and starts the game with `-plugins:`. Steam launch options still work. Includes the 0.4.2 fix (duplicate stacks merged with a single container). Sorting logic unchanged.

**Упакован как SE2 Prototype.** Keen запустили SE2 Prototypes и обновили лицензионное соглашение: плагины разрешены. В архиве теперь есть `launch.cmd`: он находит Space Engineers 2 в Steam, проверяет, что игра не старше версии, под которую собран AutoSorter (`BUILT-FOR.txt`), и запускает игру с `-plugins:`. Параметры запуска Steam по-прежнему работают. Включает исправление 0.4.2 (слияние стопок при одном контейнере). Логика сортировки не менялась.

## 0.4.2 — 2026-11-26 (internal test / внутренний тест)

**Fix: duplicate stacks were not merged when the list had only one cargo container.** 0.4.1 merged stacks, but only after checking for at least 2 containers, so in a list with one big container ("ore 300" + "ore 5000") the button did nothing. Now one container is enough: its duplicate stacks are merged, nothing is moved anywhere else. The log lists every duplicate stack (slot and amount) at the start of each press.

**Исправлено: одинаковые стопки не сливались, если в списке один грузовой контейнер.** В 0.4.1 слияние было, но шло после проверки «минимум 2 контейнера», поэтому в списке с одним большим контейнером («руда 300» + «руда 5000») кнопка ничего не делала. Теперь достаточно одного контейнера: его одинаковые стопки сливаются, больше ничего никуда не переносится. В журнале при каждом нажатии видны все повторяющиеся стопки (ячейка и количество).

## 0.4.1 — 2026-11-24

**New: duplicate stacks are merged.** In Space Engineers 2 a stack has no size limit; a second stack of the same item (e.g. "grid 50" + "grid 30") appears when items are dropped onto a specific slot, and the game never joins them afterwards. Each press now first merges such stacks inside every container (the last stack is dropped onto the first one, so slot numbers cannot shift).

**Changed: overflow gathers in as few containers as possible.** When an item's home is full, two equal piles in different containers (30 + 30) are now joined too (the first one on screen wins); before, only strictly bigger piles attracted the others, so equal piles stayed apart.

**Новое: одинаковые стопки сливаются.** В Space Engineers 2 у стопки нет предела; вторая стопка того же предмета («решётка 50» + «решётка 30») появляется, когда предметы кладут в конкретную ячейку, и игра сама их уже не объединяет. Теперь каждое нажатие сначала сливает такие стопки в каждом контейнере (последняя стопка кладётся на первую, чтобы номера ячеек не сдвинулись).

**Изменено: остаток собирается в как можно меньшем числе контейнеров.** Если «дом» предмета полон, две равные кучи в разных контейнерах (30 + 30) теперь тоже объединяются (в ту, что выше на экране); раньше другие кучи тянулись только к строго большей, и равные оставались порознь.

## 0.4.0 — 2026-11-24

**New: containers by name.** A container whose name contains `Ore`/`Руда` (or `Ingots`/`Слитки`, `Components`/`Компоненты`/`Детали`/`Parts`) takes only that category. All ore goes into the "Ore" containers in screen order (Ore 1, then Ore 2 when full; piles may be split); components, ingots and anything else are never put there and are moved out if they lie there. Whole words only ("Core", "Store", "Рудник" are not tags); a name with two categories is ordinary. When ore leaves an ordinary container, the remaining components now also gather in a components-only container in the same press.

**Fix: ice never finished moving (O₂/H₂ generators).** Generators pull ice through the conveyor during the sort. The game then moves what is left and reports `ErrorFit`; 0.3.x treated that as a refusal and blocked that ice for the rest of the press. A partial transfer is now a normal result; real refusals are retried up to 3 times with fresh amounts; the screen-update wait checks the expected change instead of "any change" (a generator draining ice is no longer mistaken for our transfer), and a partial change after the timeout no longer stops the whole press.

**Новое: контейнеры по названию.** Контейнер со словом `Руда`/`Ore` (или `Слитки`/`Ingots`, `Компоненты`/`Детали`/`Components`/`Parts`) в названии принимает только эту категорию. Вся руда идёт в контейнеры «Руда» по порядку на экране (Руда 1, при заполнении — Руда 2; кучу можно разделить); компоненты, слитки и прочее туда не кладутся и выносятся, если уже лежат. Ищется целое слово («Core», «Store», «Рудник» — не метки); название с двумя категориями — обычный контейнер. Когда руда уходит из обычного контейнера, оставшиеся компоненты в том же нажатии собираются в контейнер только с компонентами.

**Исправлено: лёд не уходил до конца (генераторы O₂/H₂).** Генератор забирает лёд по конвейеру во время сортировки. Игра переносит остаток и отвечает `ErrorFit`; 0.3.x считала это отказом и до конца нажатия не трогала этот лёд. Теперь частичный перенос — нормальный результат; настоящий отказ повторяется до 3 раз со свежими количествами; ожидание окна проверяет ожидаемое изменение, а не «любое» (убыль льда от генератора больше не принимается за наш перенос), а частичное изменение после тайм-аута больше не останавливает всё нажатие.

## 0.3.2 — 2026-11-21

When the button is pressed in a list with 0 or 1 cargo containers it no longer stays silent: a hint is shown for 6 s. Sorting logic unchanged.

Если в списке 0–1 грузовой контейнер, кнопка больше не молчит: на 6 с появляется подсказка. Логика сортировки не менялась.

## 0.3.1 — 2026-11-06

**Fix: newly built containers stayed empty, items stayed "stuck".** When an item's home container was full, the rest of that item simply stayed where it was, even with empty containers on the same grid. Now such a pile — if it lies among other items — moves whole into an empty container (or, if it lies among another category, e.g. ore among components, into a container holding only that category). Full homes are still never touched, piles are never split for this, and a second press does nothing.

The log now lists what each container holds and every item's home at the start of a sort.

**Исправлено: новые контейнеры оставались пустыми, предметы «застревали».** Если «дом» предмета заполнен, остаток раньше оставался на месте, даже когда на сетке есть пустые контейнеры. Теперь такая куча (если лежит вперемешку с другими предметами) целиком переносится в пустой контейнер, а руда среди компонентов — ещё и в контейнер только с рудой, где есть место. Полные «дома» не трогаются, кучи для этого не делятся, повторное нажатие ничего не делает. В журнале теперь видно содержимое каждого контейнера и «дом» каждого предмета.

## 0.3.0 — 2026-11-05

EN: New one-click Sort button in every terminal inventory list (home-based consolidation, components to the components-only container, spill only when full, game drag-and-drop transfers with screen-update wait). Only ore/ingots/components are moved; tools, weapons (incl. modded), consumables, datapads and quest items stay. Connectors and production blocks are skipped. Timed background sorting off by default (`AutoSort`); note it is the 0.2.1 sorter without the 0.2.2 docking fixes. Alt + right click tool protection from 0.2.3 kept. Per-transfer logging.

RU: Новая кнопка «Сортировать» в каждом списке инвентаря терминала (сбор в «дом», компоненты — в контейнер только с компонентами, перенос в следующий только при заполнении, штатные переносы с ожиданием обновления окна). Переносятся только руда/слитки/компоненты; инструменты, оружие (в т.ч. модовые), расходники, датапады и квестовые предметы остаются. Коннекторы и производственные блоки пропускаются. Фоновая сортировка по таймеру выключена по умолчанию (`AutoSort`); это сортировщик 0.2.1 без исправлений 0.2.2 для стыковки. Сохранена защита инструментов при Alt + ПКМ из 0.2.3. Журнал каждого переноса.

# 0.2.3

Protect registered tools and weapons during vanilla quick deposit (Alt + RMB). Preserve explicit manual transfers. Includes 0.2.2 routing fixes.

# AutoSorter 0.2.2 — routing fixes / исправления маршрутизации

RU: Запрещён перенос с базы на пристыкованный корабль. Разрешена выгрузка однотипного груза корабля на статическую базу. Добавлено переполнение в пустые контейнеры той же конструкции с доступным складом-образцом. Приоритет более вместительных приёмников; заполненные по массе пропускаются. Защита от смешивания категорий при назначении пустого контейнера. NoSort, владение, инструменты и конвейерные ограничения сохранены.

EN: Block station-to-ship and peer-grid transfers. Allow single-category ship unloading to static stations. Add empty overflow on a grid with reachable seeded storage. Prefer larger destinations within each priority group, skip mass-full stores, and claim overflow categories immediately. Preserve NoSort, ownership, protected tools and conveyor checks.

Limit: mobile space bases are not static stations. Live-world verification is still required. See README-RU.md / README.md.



## 0.2.1 — 2026-11-03

### English

- Added an explicit exclusion for registered hand tools and weapons, including modded tools such as AreaTools. Items listed in the loaded game's `ToolsConfiguration.ItemPrefabs` or `GunItems` are protected even if their item definition uses ore, material, or component flags.
- Protected items do not establish a sorting destination and are excluded from automatic transfers between cargo containers. Normal manual inventory transfers remain available.
- Container roles still follow their current contents. A container with tools plus materials is general storage: materials may be sorted out; protected tools stay in place.
- No new settings or launch arguments are required. BuildPlanner remains optional.

**Alt+N is a separate feature of BuildPlanner.** AutoSorter 0.2.1 does not change backpack deposit. For the reported Alt+N problem, use the separately supplied, unofficial `BuildPlanner-1.1.0-tools-fix.1.zip`. Do not load the original and patched BuildPlanner simultaneously. This is not an upstream BuildPlanner release.

Validation: AutoSorter Release build succeeded, 115 routing-policy assertions passed, and isolated installation/removal of both hooks against installed game DLLs passed. The separate BuildPlanner fix passed 28 checks against its actual patched filter and game types, including three AreaTools item identifiers and deliberately incorrect category flags. These 28 checks validate the BuildPlanner patch, not live AutoSorter transfers. Live testing of both updates is still pending. NuGet's online vulnerability audit was unavailable (NU1900).

Update: close the game, back up any customized `AutoSorter.json`, and replace the AutoSorter files with the new archive. Keep the existing launch argument. Retain pre-release status while live validation is pending.

### Русский

- Добавлено явное исключение зарегистрированных инструментов и оружия, включая модовые инструменты AreaTools. Предметы из загруженных игровых списков `ToolsConfiguration.ItemPrefabs` и `GunItems` защищены, даже если в их определениях указаны категории руды, материалов или компонентов.
- Защищённые предметы не назначают категорию склада и не переносятся автоматически между грузовыми контейнерами. Обычное ручное перемещение остаётся доступным.
- Назначение контейнеров по-прежнему определяется содержимым. Контейнер с инструментами и материалами считается общим: материалы могут быть рассортированы, инструменты остаются.
- Новых настроек и параметров запуска не требуется. BuildPlanner остаётся необязательным.

**Alt+N — отдельная функция BuildPlanner.** AutoSorter 0.2.1 не меняет выгрузку рюкзака. Для исправления описанной проблемы с Alt+N предназначен отдельный неофициальный архив `BuildPlanner-1.1.0-tools-fix.1.zip`. Не загружайте оригинальный и исправленный BuildPlanner одновременно. Это не релиз от автора BuildPlanner.

Проверка: AutoSorter собран в Release, прошли 115 проверок правил и отдельная проверка установки/снятия обоих перехватчиков с DLL игры. Отдельный патч BuildPlanner прошёл 28 проверок настоящего исправленного фильтра с игровыми типами, включая три идентификатора AreaTools и заведомо неправильные флаги категорий. Эти 28 проверок относятся к патчу BuildPlanner, а не к живым переносам AutoSorter. Игровые тесты обоих обновлений ещё требуются. Онлайн-аудит зависимостей NuGet был недоступен (NU1900).

Обновление: закройте игру, сохраните копию изменённого `AutoSorter.json` и замените файлы AutoSorter новым архивом. Параметр запуска прежний. Пока игровые тесты не завершены, оставьте статус pre-release.

## 0.2.0

English: introduced content-based container roles without renaming: ore, ingots/materials, components, and general mixed storage. Emptying a container clears its role. Optional NoSort exclusion; English and Russian instructions.

Русский: назначение контейнеров по содержимому без переименования: руда, слитки/материалы, компоненты и общий смешанный склад. Опустошение сбрасывает назначение. Необязательное исключение NoSort; инструкции на английском и русском.


