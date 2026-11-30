# In-game tests (RimWorld 1.5, 1.6, 1.7)

`EnergySaver.Tests` is a dev-only mod that plays the real game and checks Energy Saver. Never publish it.
The framework comes from Storage Item Limiter's test runner.

## Run

```bash
Tests/run-tests.sh                      # everything, compared with known-failures.txt
Tests/run-tests.sh work.                # tests whose name starts with "work."  (a.,b. = several)
Tests/run-tests.sh --repeat 3           # 3 runs (2nd in reverse order) -> lists FLAKY tests
Tests/run-tests.sh --control            # mod's patches removed -> every test must fail (lists CONTROL-SUSPECTs)
Tests/run-tests.sh --update-baseline    # accept current failures as Tests/known-failures.txt
Tests/run-tests.sh --keep-open work.    # leave the game open afterwards to look at the map
Tests/run-tests.sh --trace work.        # log the jobs of the test colonists
Tests/run-tests.sh --mods a.b,c.d       # also load these Workshop mods
Tests/run-compat.sh [set]               # whole suite once per other-mod set (LightsOut, ...)
Tests/run-tests.sh demo.screenshots     # in-game screenshots -> Tests/Profile/ESTests/shots
Tests/run-tests.sh demo.preview         # the small colony at work -> shots/preview.png; then
                                        # powershell -File Steam/make-preview.ps1 -> About/Preview.png
Tests/open-demo.bat                     # a demo map to try the mod by hand
```

Needs Steam running. The script builds both mods, copies them to `<RimWorld>/Mods`, and starts the game with its
own profile in `Tests/Profile` (your saves and mod list are never touched). It refuses to start while RimWorld is
already running. Results: `Tests/Profile/ESTests/run1.txt`.

### Other game versions

The tests run on whatever version Steam has installed (read from the game's `Version.txt`). To switch:

```bash
Tests/switch-rimworld-version.sh 1.6    # closes Steam, picks branch version-1.6, waits for the download
Tests/run-tests.sh
Tests/switch-rimworld-version.sh 1.7    # back to "unstable"
```

- 1.5 and 1.6 get their own profile (`Tests/Profile-1.5`, `Tests/Profile-1.6`): an older game must not read a newer
  game's prefs or saves.
- 1.7 builds against the installed game, so it only builds while 1.7 is installed; 1.5/1.6 always build.
- On 1.5 Odyssey is switched off.
- 1.5 cannot load a fixture save written by a newer game, so `persistence.v1_save_still_loads` is skipped there.
- A failed check logs what each test colonist was doing and what job it would pick right now.
- A game version with its own known failures can have `known-failures-<version>.txt`.

The script ends with **NEW FAILURES** (not in `known-failures.txt`) and **NOW PASSING** lists; exit code 1 when
something needs attention. After fixing a bug, its test moves from the baseline to "now passing".

## Why the results can be trusted

- **Repeatable:** test steps run inside the game tick and every test seeds the random generator from its name.
- **Every test fails without the mod:** the control run removes the mod's Harmony patches; tests that still pass are
  reported. Tests that *should* pass without the mod (vanilla behaviour the mod must not break) are marked
  `PassesWithoutMod = true`.
- **Game errors fail the test:** any `Log.Error` during a test makes it ERROR with the message.
- **Behaviour, not stored values:** where it matters a test lets a real colonist try to use the building.
- **Setup problems can't pass:** `t.Require(...)` ("test setup: …").

## How a test looks

```csharp
[EsTest("work.smelter_on_only_while_used", About = "why this test exists")]
static IEnumerable<object> X(TestContext t)
{
    PowerSupply();                                   // conduit row + full battery
    Building table = BuildTable("smelter");          // spawned like a finished construction
    AddBill(table, "ExtractMetalFromSlag");          // bill + ingredients
    yield return Wait.Ticks(30);
    Pawn worker = Worker(Crafting);                  // skilled colonist with only this work
    yield return WaitAtBench(worker, table);
    t.Expect(Powered(table), "smelter powered while in use");
}
```

Tests describe the **correct** behaviour, so known bugs stay red until fixed.

## Every building

`Cases/AllBuildingsTests.cs` generates tests from the game's defs (`[EsTestCases]`), so a new DLC or a `--mods`
building is covered without editing the tests. What is expected follows `CLAUDE.md`, not the mod's code. A building
the test cannot set up is a failure, not a skip.

## Fixtures

`Tests/Fixtures` holds saves written by an older save format, so format changes can be checked against them.
`Tests/run-tests.sh --make-fixtures` writes them; only do that deliberately.

## Groups

| prefix | what |
|---|---|
| `all.switch.` | one test per building with a power switch, every loaded DLC and mod: state after building, buttons, toggles |
| `all.use.` | one test per work table: a colonist does a real bill on it (gestators: every forming cycle) |
| `all.research.` `all.projects.` `all.save_load.` | every research bench; every project with bench/facility needs; every switch through save/load |
| `spawn.` | power state of newly built buildings |
| `work.` | power while colonists work, and after the job ends or is interrupted |
| `research.` | hi-tech bench, multi-analyzer, item analysis, bench search |
| `power.` `forbid.` | when a switched-off table may be used; "Allow Use Building" |
| `gizmo.` | which buttons each building shows |
| `persistence.` | save → load, adding the mod to a save, old save format |
| `mech.` | mech gestator (Biotech) |
| `ui.` `perf.` `demo.` | drawing, translations, tick time, scenes to look at |
