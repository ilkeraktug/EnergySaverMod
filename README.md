# Energy Saver

RimWorld mod: work tables and research benches use power only while someone works at them.
[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3268291365)

## Development

One branch (`main`), one code base for every supported game version.

| Folder | What |
|---|---|
| `Source/EnergySaver/` | the mod's code, shared by all versions |
| `1.5/Assemblies`, `1.6/Assemblies`, `1.7/Assemblies` | built DLLs (RimWorld picks the folder matching the game) |
| `Tests/` | in-game test runner (see `Tests/README.md`) |
| `Steam/` | Workshop upload |

```bash
./build.sh            # builds 1.5 and 1.6 (Unity/Mono, net472) and 1.7 (.NET 10 runtime)
./build.sh 1.7        # one version
Tests/run-tests.sh    # build, deploy and run the in-game tests on the installed RimWorld
```

Version-specific code goes behind `#if RW_1_5` / `#if RW_1_6` / `#if RW_1_7`. 1.5 and 1.6 compile against the
`Krafs.Rimworld.Ref` NuGet package; 1.7 against the installed game (`RimWorldDir` in the csproj), so it only builds
while 1.7 is installed.
