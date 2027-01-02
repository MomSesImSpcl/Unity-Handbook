# Numbers: switching points, and rules measured again in Unity 6.7

Measurements behind rules on random picks, text search, random lookups, jobs, layout in Burst, containers, allocators and engine calls, for doubts about a rule. You do not need them to apply it.

Setup of every table: Unity 6000.7.1f1, Burst 2.0.0, Collections 6.7.0, Windows x64 release players, CoreCLR (stripping Disabled) and IL2CPP Master with OptimizeSpeed, Incremental GC on in IL2CPP, i7-5930K (6 cores, AVX2), 11 job workers. Each figure is the median of three player runs, and each run the median of 15 samples after at least 0.6 s of warm-up. Nanoseconds per operation unless the table says otherwise, and bytes allocated where there are any. Two figures in one cell: CoreCLR / IL2CPP. `*`: the three runs differ by more than 25%. Variants of one case were checked to return the same result. Burst code is the same in both players, so its two figures show the noise. Mono, ARM64 and consoles were not part of this test.

## Weighted picks with changing weights

Rule: [weights that change](../knowledge/coding/random-picks.md#weights-that-change). One weight update plus one pick, `int` weights from 1 to 256, random order. Mask: `~((r - v) >> 31)`; ternary: `v <= r ? -1 : 0`.

| Items | scan | tree, mask | tree, ternary | tree, `if` | Burst scan | Burst tree, mask | Burst tree, `if` |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 8 | 6.51 / 9.34 | 10.5 / 11.6 | 21.4* / 11.7 | 18.4 / 11.9 | 9.15 / 9.27 | 10.5 / 10.8 | 18.4 / 17.9 |
| 16 | 12.1 / 14.3 | 13.2 / 14.5 | 25.7 / 14.7 | 23.3 / 16.4 | 14 / 13.9 | 13.4 / 13.8 | 24.1 / 24.3 |
| 32 | 16.8 / 20 | 16.6 / 18.4 | 30.1 / 18.5 | 28.1 / 17.7 | 20 / 20.2 | 15.7 / 16.3 | 29.4 / 29.2 |
| 64 | 22.3 / 29.8 | 20 / 22 | 35 / 22.2 | 33.3 / 21.8 | 29.7 / 29.7 | 18.7 / 19.4 | 34 / 34.2 |
| 128 | 34.1 / 46 | 23.1 / 26.4 | 43.7 / 26.3 | 40 / 25 | 50.4 / 50.6 | 22 / 22.5 | 39.2 / 39.1 |
| 256 | 57.2 / 75.1 | 27.1 / 30.4 | 49.7 / 30.6 | 46.6 / 29.2 | 92.7 / 90.9 | 25.8 / 26.4 | 45.8 / 45.8 |
| 1,024 | 199 / 246 | 34.1 / 39.2 | 59.9 / 38 | 57.9 / 35.8 | 338 / 338 | 32.8 / 34 | 58.5 / 57.7 |

## Search for many substrings

Rule: [search for many substrings](../knowledge/coding/text-parsing.md#search-for-many-substrings). Microseconds to count all hits in a text of 4,096 letters and spaces; needles of 6 characters. The automaton is built before the test. `span.IndexOf` was within 20% of `IndexOf` with `StringComparison.Ordinal`.

Needles starting with common letters:

| Needles | `IndexOf` per needle | automaton | first-character prefilter |
| --- | --- | --- | --- |
| 1 | 0.36 / 4.26* | 8.04 / 9.18 | 4.15 / 8.36 |
| 2 | 0.667 / 8.73 | 8.04 / 9.16 | 5.02 / 12.4 |
| 4 | 1.39 / 18.5 | 8.04 / 9.14 | 10.7 / 24.8 |
| 8 | 2.8 / 34.2 | 7.99 / 9.12 | 34.9 / 47.3 |
| 16 | 5.65 / 71.5 | 8.02 / 9.16 | 72.4 / 104 |
| 32 | 11.4 / 137 | 8.06 / 9.37 | 143 / 204 |
| 64 | 23.7 / 271 | 8.09 / 9.24 | 268 / 404 |

Needles starting with one of four rare letters:

| Needles | `IndexOf` per needle | automaton | first-character prefilter |
| --- | --- | --- | --- |
| 1 | 0.305 / 2.61 | 8.1 / 9.31 | 3.31 / 5.16 |
| 2 | 0.615 / 5.17 | 8.09 / 9.16 | 3.39 / 5.72 |
| 4 | 1.26 / 10.6 | 8.04 / 9.21 | 4 / 7.13 |
| 8 | 2.52 / 21.1 | 8.05 / 9.18 | 4.86 / 9.58 |
| 16 | 4.99 / 42.4 | 8.08 / 9.15 | 6.39 / 14.1 |
| 32 | 10 / 84.7 | 8.05 / 9.16 | 9.68 / 22.9 |
| 64 | 20 / 169 | 8.07 / 9.13 | 15.2 / 39.6 |

## Random lookups and prefetch in Burst

Rule: [many independent random lookups](../knowledge/coding/memory-access.md#many-independent-random-lookups-in-burst). Queries of 8 dependent reads each with one multiply between them, `uint` table, nanoseconds per query:

Without prefetch:

| Table | 1 at a time | 4 at a time | 8 at a time | 16 at a time | 32 at a time |
| --- | --- | --- | --- | --- | --- |
| 128 KB | 28.3 / 27.7 | 12 / 12 | 11.3 / 11.2 | 6.88 / 6.84 | 4.61 / 4.67 |
| 1 MB | 69.1 / 70 | 29.2* / 29.5 | 24 / 24.2 | 15.4 / 15.3 | 12 / 12 |
| 8 MB | 99.5 / 102* | 51.4 / 52.4 | 58.8 / 60.3 | 46.2 / 46.5 | 46.9 / 46.8 |
| 256 MB | 202 / 207 | 193 / 191 | 207 / 208 | 198 / 198 | 206 / 209 |

With a prefetch of the next address:

| Table | 4 at a time | 8 at a time | 16 at a time | 32 at a time |
| --- | --- | --- | --- | --- |
| 128 KB | 12.1 / 12.1 | 7.54 / 7.5 | 7.18 / 7.24 | 6.93 / 6.94 |
| 1 MB | 28.6 / 28.6* | 18.1 / 18.2 | 13.4 / 13.5 | 13.3 / 13.2 |
| 8 MB | 55.2 / 55.4 | 50.8 / 51 | 51 / 51.5 | 51.3 / 52.4* |
| 256 MB | 214 / 216 | 220 / 220 | 222 / 222 | 226 / 227 |

Independent lookups through an index array, nanoseconds per lookup, by prefetch distance (0: none). Heavy: 12 dependent steps on each value; bare: only an add.

| Distance | 8 MB, heavy | 256 MB, heavy |
| --- | --- | --- |
| 0 | 16.8 / 16.4 | 27.2 / 26.8 |
| 1 | 12.6 / 11.8 | 24.1 / 24.1 |
| 2 | 10 / 9.39 | 23.8 / 23.8 |
| 4 | 8.73 / 7.91* | 23.9 / 23.6 |
| 8 | 8.79 / 7.8 | 23.9 / 23.8 |
| 16 | 8.89 / 7.93 | 23.6 / 23.7 |
| 32 | 9.49 / 8.28 | 23.8 / 23.7 |

| Distance | 8 MB, bare, high locality | 8 MB, bare, no locality | 256 MB, bare, high locality | 256 MB, bare, no locality |
| --- | --- | --- | --- | --- |
| 0 | 5.82 / 5.73 | - | 24.4 / 24.2 | - |
| 4 | 5.77 / 5.75 | 5.46 / 5.56 | 24.3 / 24.1 | 22 / 21.8 |
| 16 | 5.61 / 5.72 | 5.4 / 5.45 | 24.6 / 24.2 | 22 / 21.7 |
| 32 | 5.63 / 5.69 | 5.41 / 5.31 | 24.5 / 24.4 | 21.9 / 22 |

## Jobs: dispatch and batch size

Rules: [where the work runs](../knowledge/coding/burst-jobs.md), [batch size](../knowledge/coding/burst-jobs.md#schedule-and-complete). Burst jobs, `Schedule` followed at once by `Complete`.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| direct Burst call, empty | 10.6 | 8.61 |
| `IJob.Run`, empty | 159 | 108 |
| `IJob.Schedule().Complete()`, empty | 3,122 | 2,959 |

Light work, one multiply and add per `float`, microseconds:

| Elements | one thread | batch 64 | batch 1,024 | batch 4,096 | batch 16,384 |
| --- | --- | --- | --- | --- | --- |
| 1,000 | 0.29 / 0.229 | 3.98 / 4.17 | - | - | - |
| 4,000 | 0.745 / 0.706 | 4.94 / 5.04 | 3.23 / 3.27 | - | - |
| 16,000 | 2.53 / 2.47 | 6.26 / 6.76 | 4.71 / 4.65 | 8.37 / 7.12 | - |
| 64,000 | 17 / 17 | 9.56 / 10.4 | 7.36 / 7.42 | 6.98 / 7.33 | 18.2 / 18.1 |
| 256,000 | 66.7 / 66.6 | 20.1 / 24 | 15.9 / 16.5 | 15.8 / 17 | 26.7 / 27.3 |
| 1,000,000 | 264 / 267 | 61.7 / 70.6 | 54.5 / 52.9 | 53.6 / 52.1 | 65 / 65.4 |

Heavy work, 24 sines per element, microseconds:

| Elements | one thread | batch 1 | batch 4 | batch 16 | batch 64 | batch 256 |
| --- | --- | --- | --- | --- | --- | --- |
| 10 | 5.73 / 5.6 | 3.68 / 3.67 | 9.05 / 8.82 | - | - | - |
| 30 | 16.5 / 16.4 | 5.11 / 5.04 | 5.21 / 5.46 | 12.6 / 12.7 | - | - |
| 100 | 54.2 / 54.2 | 8.59 / 8.46 | 9.5 / 9.03 | 21.7 / 21.4 | 40.7 / 41.4* | - |
| 300 | 162 / 162 | 18.9 / 19.6 | 19.6 / 19.2 | 29.7 / 28.8 | 51.3 / 51.6 | 146 / 146 |
| 1,000 | 540 / 542 | 54.1 / 58.8 | 54.7 / 53.1* | 69.3 / 69.6 | 90.3 / 90.3 | 156 / 156 |
| 10,000 | 5,410 / 5,408 | 509 / 503 | 508 / 489 | 510 / 527 | 528 / 569 | 602 / 612 |

## AoS and SoA in Burst

Rule: [per backend and fields used](../knowledge/coding/aos-soa.md#per-backend-and-fields-used). Particles with six `float` fields, one thread, nanoseconds per particle. All six: position += velocity * step. Two: the same for x. One: a multiply on y. 1,048,576 particles take 24 MB as 24-byte structs.

| Particles, fields used | 24 B structs | 64 B structs | SoA |
| --- | --- | --- | --- |
| 1,024, six fields | 2.13 / 2.1 | 1.85 / 1.85 | 0.202 / 0.195 |
| 1,024, two fields | 0.846 / 0.843 | 1.85 / 1.86 | 0.064 / 0.061 |
| 1,024, one field | 0.372 / 0.368 | 1.82 / 1.82 | 0.047 / 0.043 |
| 1,048,576, six fields | 2.91 / 2.92 | 5.95 / 5.91 | 1.7 / 1.7 |
| 1,048,576, two fields | 2.37 / 2.32 | 5.98 / 5.88 | 0.271 / 0.264 |
| 1,048,576, one field | 2.19 / 2.19 | 5.85 / 5.85 | 0.162 / 0.162 |

## One `Update` per object, or a manager

Rule: [many objects that update every frame](../knowledge/coding/timers-events.md#many-objects-that-update-every-frame). Microseconds per whole frame of an otherwise empty scene without VSync, median of 301 frames and of 5 rounds per run; subtract the first column for the cost of the updates. Each `Update` reads `Time.deltaTime` and adds it to a field; the managers read it once.

| Objects | objects without script | `Update` on each | manager over components | manager over a `float[]` |
| --- | --- | --- | --- | --- |
| 100 | 26.2 / 21.6 | 42.8 / 33.3 | 27 / 22.6 | 26.7 / 22.1 |
| 1,000 | 21.9 / 21.5 | 172 / 127 | 26.1 / 24.9 | 23.2 / 22.8 |
| 10,000 | 21.9 / 21.8 | 1,514 / 1,066 | 52.3 / 46.8 | 27.1 / 29.5 |

## Culture or ordinal

Rule: [compare and search strings](../knowledge/coding/text.md#compare-and-search-strings). Culture `en-US`, ASCII text. Compared strings are equal and 14-16 characters long; `IndexOf` searches 200 characters without a hit.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| `string.Compare(a, b)` | 32.3 | 297 |
| `string.CompareOrdinal(a, b)` | 8.61 | 7.68 |
| `StartsWith(s)` | 13.3 | 282 |
| `StartsWith(s, Ordinal)` | 1.98 | 4.2 |
| `IndexOf(s)` | 364 | 549 |
| `IndexOf(s, Ordinal)` | 23.5 | 189 |
| sort 1,000 strings, no comparer | 594,500 | 6,705,100 |
| sort 1,000 strings, `CompareOrdinal` | 157,500 | 154,800 |

## Containers and struct keys

Rules: [queues](../knowledge/coding/lookups.md#queues-and-ring-buffers), [struct keys](../knowledge/coding/boxing.md#structs-as-keys-default-equality), [IL2CPP checks](../knowledge/coding/il2cpp-checks.md). Reads and adds over 4,096 `int`s, per element; lookups in a `Dictionary` of 1,000.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| `Queue<int>` enqueue and dequeue | 4.56 | 7.84 |
| ring buffer with a mask, push and pop | 1.96 | 2.56 |
| read `int[]` | 0.344 | 0.446 |
| read `List<int>` | 0.538 | 0.659 |
| read `NativeArray` | 0.621 | 0.274 |
| read `NativeList` | 0.592 | 0.273 |
| read `UnsafeList` | 0.617 | 0.273 |
| read `NativeList.AsArray()` | 0.626 | 0.275 |
| `List.Add` | 1.67 | 1.68 |
| `NativeList.Add` | 1.65 | 2.52 |
| `UnsafeList.Add` | 1.73 | 2.04 |
| key of two `int`s, no `Equals` | 49.1*, 72 B | 214, 46 B |
| key of `int`, `long`, `byte`, no `Equals` | 211, 312 B | 430, 188 B |
| key of two `int`s, `IEquatable<T>` and own hash | 5.67 | 28.4 |

`Il2CppSetOption` for `ArrayBoundsChecks` and `NullChecks`, both off or both on, per element:

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| `int[]` sum, checks on | 0.344 | 0.448 |
| `int[]` sum, checks off | 0.346 | 0.274 |
| `a[i] = b[i] * 2 + 1`, checks on | 0.464 | 0.845 |
| `a[i] = b[i] * 2 + 1`, checks off | 0.467 | 0.593 |

## Parsing, exceptions and async

Rules: [spans](../knowledge/coding/spans.md), [exceptions](../knowledge/coding/method-calls.md), [methods that usually complete at once](../knowledge/coding/async-threads.md#methods-that-usually-complete-at-once). Integers from 0 to 7.9 million.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| `Utf8Parser.TryParse`, `int` | 7.76 | 16.5 |
| `int.TryParse` on a span, invariant culture | 12.8 | 33 |
| `int.TryFormat` | 5.89 | 18.5 |
| `int.ToString` | 11.4, 40 B | 64.7, 43 B |
| `throw`, caught 1 frame up | 2,270, 296 B | 5,832, 396 B |
| `throw`, caught 2 frames up | 2,876, 464 B | 5,999, 388 B |
| `throw`, caught 11 frames up | 7,101, 1312 B | 7,969, 525 B |
| `throw`, caught 31 frames up | 15,105, 2376 B | 12,631, 819 B |
| `async Task<int>`, completes at once | 17.4, 72 B | 172, 82 B |
| `async ValueTask<int>`, completes at once | 8.95 | 113 |
| `ValueTask<int>` returned without `async` | 2.22 | 14.4 |

## Native allocations and subnormal floats

Rules: [native allocations](../knowledge/coding/memory-cost.md#native-allocations-from-c), [subnormal floats](../knowledge/networking/float-determinism.md). The first rows: `MallocTracked` and `FreeTracked` inside a Burst job, per pair.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| Temp 64 B | 20.2 | 16.9 |
| Persistent 64 B | 38.6 | 35 |
| TempJob 64 B | 52.4 | 47.8 |
| Temp 1024 B | 20.4 | 16.8 |
| Persistent 1024 B | 46.2 | 42.5 |
| TempJob 1024 B | 64.7 | 61.3 |
| Persistent 65536 B | 265 | 256 |
| TempJob 65536 B | 58.9 | 55.4 |
| `new NativeArray` 1 KB and `Dispose`, main thread, `Persistent`, cleared | 77.7 | 54.6 |
| the same, not cleared | 57.3 | 43.3 |
| `new NativeArray` 1 KB and `Dispose`, main thread, `TempJob`, cleared | 112* | 89.3 |
| the same, not cleared | 71 | 54.6 |
| Burst, 2 multiplies and an add on normal `float`s, per element | 0.092 | 0.086 |
| Burst, the same on subnormal `float`s | 9.22 | 9.19 |
| managed, normal `float`s | 0.68 | 1.14 |
| managed, subnormal `float`s | 79.5 | 77.7 |

## Engine calls

Rules: [Transforms and cameras](../knowledge/coding/unity-api-calls.md), [many points through one Transform](../knowledge/coding/update-loops.md#many-points-or-vectors-through-one-transform), [spawning](../knowledge/coding/spawning.md). A scene with one camera. The prefab has a `BoxCollider` and one script; creating and destroying it (`DestroyImmediate`) are timed together.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| `TransformPoint` in a loop over 1, per point | 28.1 | 20 |
| `TransformPoints` with spans of 1, per point | 87.3 | 22.3 |
| `TransformPoint` in a loop over 10, per point | 25.8 | 17.8 |
| `TransformPoints` with spans of 10, per point | 10 | 4.17 |
| `TransformPoint` in a loop over 1,000, per point | 25.4 | 17.5 |
| `TransformPoints` with spans of 1,000, per point | 1.98 | 1.94 |
| `Camera.main` | 23.1* | 28.9 |
| `GetComponent<Transform>()` | 14.4 | 102 |
| `position` and `rotation`, 0 children | 40.2 | 25.3 |
| `SetPositionAndRotation`, 0 children | 29.2 | 21.1 |
| `position` and `rotation`, 20 children | 77.3 | 61.6 |
| `SetPositionAndRotation`, 20 children | 63.1 | 54.8 |
| `SetActive` in a loop over 200, per call | 347* | 285 |
| `SetGameObjectsActive` with 200, per object | 334 | 288 |
| `Instantiate(prefab, position, rotation, parent)` | 14,770, 78 B | 10,544, 48 B |
| `Instantiate(prefab)`, then `SetParent`, `position`, `rotation` | 18,589, 109 B | 12,698, 57 B |
| `new GameObject`, `AddComponent` twice | 16,443, 103 B | 10,783, 94 B |
