# Numbers: string building, float text, enum text

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Figures: Unity 6000.7.1f1 Windows x64 players, i7-5930K. String comparison: [garbage sources](coreclr-il2cpp.md#garbage-sources-and-temporary-memory).

## Building a string

Rule: [string building](../knowledge/coding/string-building.md).

- Building a string: on IL2CPP ZString's `CreateStringBuilder(true)` allocates nothing beyond the string, also with one decimal, and for integers beats a cached `StringBuilder`, whose `Append(int)` allocates (log line with 4 integers: 298 against 434 ns); on CoreCLR both take 70 ns and the same bytes. `string.Create` or hand span code is faster on both (171 / 52 ns).

## Float and double text

Rule: [float and double text](../knowledge/coding/float-text.md).

- **Parsing**: Unity's `double.Parse`, `float.Parse` and `Utf8Parser.TryParse(double)` are not correctly rounded (halfway cases go wrong); `double.Parse` throws on overflow and parses "-0" as +0; `Utf8JsonReader.GetDouble` inherits the `Utf8Parser` errors. For exact float text, csFastFloat 4.1.6 (netstandard2.0, MIT, an added dependency) loads on Unity's Mono, was exact, allocates nothing and parsed faster (not tried on IL2CPP).
- **Formatting allocations**: Unity's `Utf8Formatter.TryFormat` is allocation-free only for integers and `DateTime`; for `float` and `double` it allocates temporary strings on Mono and IL2CPP, 80-111 B per `double` on IL2CPP (0 B on CoreCLR).
- **Formatting time** of a `double`, two-decimal values to random bit patterns: `TryFormat` in the default format 484-2,734 ns on IL2CPP and 115-203 ns on CoreCLR, with `"R"` 532-5,212 and 117-205 ns, both 0 B; `Utf8Formatter.TryFormat` 585-2,876 and 118-204 ns.
- Unity's `"R"` is not the shortest text either: on Mono, `"R"` prints more digits than needed for many values, 17 where 16 suffice for `double` and 9 where 8 suffice for `float` (IL2CPP runs the same class-library code), so do not diff or hash float text against .NET Core 3.0+, Python or JavaScript output. On Mono and IL2CPP every float and double format calls the C runtime (`_ecvt_s` in Windows players, `snprintf` and a re-parse elsewhere), and `TryFormat` saves only the allocation: never format floats per frame.

## Enum text

Rule: [enum text](../knowledge/coding/enum-text.md).

- For an 8-member enum (Mono / IL2CPP Master): `ToString` 713 / 535 ns, `IsDefined` 817 / 981 ns (CoreCLR player, another enum: 15 ns, with garbage), `TryParse` 917 / 613 ns, on Mono with 57, 49 and 90 B per call. A `switch` returning literals, a range test or a string `switch` allocates nothing and is faster.
