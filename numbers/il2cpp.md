# Numbers: IL2CPP code size and stripping

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Each entry names its setup.

## Generic code size

Rule: [code size](../knowledge/coding/il2cpp-generics.md#code-size).

- Added `GameAssembly.dll` bytes per `Where`/`Select`/`Sum` site (6000.7.1f1, IL2CPP Release, Windows x64, stripping Minimal): hand loop 0.7 KB, LinqGen 0.3.1 3.2 KB, ZLinq 6.0 KB, System.Linq 15.5 KB.

## Stripping level High

Rule: [managed stripping](../knowledge/coding/build-settings.md#managed-stripping-and-linker-files).

- In a small project (one scene with Burst, Collections and Mathematics code; 6000.7.1f1, Windows x64, i7-5930K) High against Minimal cut the IL2CPP Release player by 2.4% (`GameAssembly.dll` -13.3%, `global-metadata.dat` -16.4%) and the Mono player by 0.77% (`Managed/` -7.1%), every other shipped file unchanged, and shortened a clean IL2CPP Release build from a median 110.1 to 103.9 s, about 6% (3 builds per level; IL2CPP Master, incremental builds and larger projects not measured), although the Manual says High builds longest.
