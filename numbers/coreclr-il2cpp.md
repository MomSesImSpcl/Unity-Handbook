# Numbers: CoreCLR player against IL2CPP, loops, data, lookups, garbage, calls

Measurements behind the CoreCLR rules of the pages on loops, data layout, lookups, garbage and calls, for doubts about a rule. You do not need them to apply it. Start-up, JIT warm-up, locks and the collector itself: [CoreCLR player](coreclr.md).

Setup of every table: Unity 6000.7.1f1, Windows x64 release players, CoreCLR (stripping Disabled) and IL2CPP Master with OptimizeSpeed, Incremental GC on in IL2CPP, i7-5930K. Each figure is the median of three player runs, and each run the median of 15 samples after at least 0.6 s of warm-up. Nanoseconds per element or call, and bytes allocated where there are any. `*`: the three runs differ by more than 25%. Single-method micro-loops over 4,096 elements unless the row says otherwise, so they move with code shape. Arrays of at least 1 MB are beyond the L2 cache, 128 MB ones beyond L3. Burst, ARM64 and Mono were not part of this test.

## Iteration

Rule: [arrays, lists and spans](../knowledge/coding/loops.md#arrays-lists-and-spans). A sum over 4,096 `int`s. The interface loops ran at call sites that only ever saw a `List<int>`, which CoreCLR's JIT uses; sites that see several types were not measured.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| array for | 0.35 | 0.45 |
| array foreach | 0.35 | 0.45 |
| List for | 0.54 | 0.67 |
| List for, Count local | 0.55 | 0.59 |
| List foreach | 0.58 | 1.17 |
| IList for | 1.56 | 6.24 |
| IEnumerable foreach | 0.62 | 7.95 |
| span for | 0.34 | 0.32 |
| span foreach | 0.35 | 0.32 |
| hand map-map | 0.84 | 0.57 |
| struct functor pipeline | 0.52 | 1.00 |

## Loop transforms

Rules: [before the loop](../knowledge/coding/loops.md#before-the-loop-copy-values-into-locals), [mode tests, division, sums, vectors](../knowledge/coding/loops.md#mode-tests-division-sums-vectors).

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| sum into field, field array | 2.09 | 2.39 |
| sum into static, field array | 1.97 | 2.48 |
| all in locals | 0.35 | 0.45 |
| store loop, field array | 0.46 | 2.36 |
| store loop, locals | 0.29 | 0.56 |
| span property per element | 0.84 | 1.15 |
| span local | 0.84 | 0.84 |
| mode test in loop, add | 0.41 | 0.91 |
| one loop per mode, add | 0.35 | 0.46 |
| mode test in loop, square-add | 0.49 | 1.04 |
| one loop per mode, square-add | 0.39 | 0.91 |
| int sum unrolled 4x, one sum | 0.28 | 0.39 |
| int sum unrolled 4x, four sums | 0.24 | 0.38 |
| float sum, 1 sum | 0.83 | 0.86 |
| float sum, 2 sums | 0.42 | 0.45* |
| float sum, 4 sums | 0.28 | 0.35 |

Statics of a class with and without a static constructor cost the same on CoreCLR once warm (0.83 ns for two reads).

## Division and `Vector3`

Rules: [division](../knowledge/coding/division.md), [vectors](../knowledge/coding/loops.md#mode-tests-division-sums-vectors).

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| ring (idx + 1) % n | 7.12 | 7.05 |
| ring if reset | 0.49 | 1.40 |
| modular sum % | 7.26 | 7.47 |
| modular sum conditional subtract | 2.00 | 1.14 |
| modular sum long, one % | 0.35 | 0.47 |
| int / d | 2.51 | 2.83 |
| long / d | 8.13 | 8.46 |
| int / 1000 | 0.89 | 1.14 |
| long / 1000 | 0.88 | 1.06 |
| float / 2f | 0.44 | 0.67 |
| float * 0.5f | 0.44 | 0.68 |
| v * 5 operator | 1.25 | 1.73 |
| v * 5 local + constructor | 1.25 | 1.42 |
| v * 5 per component | 1.22 | 2.30 |
| chain operator | 2.46 | 2.31 |
| chain local + constructor | 2.04 | 2.00 |

## Dirty lists

Rule: [results that can be reused](../knowledge/coding/loops.md#results-that-can-be-reused). Time per element of the whole array; the list of changed indices is ready and in random order, so the cost of building it is missing. Cheap: one multiply-add. Heavy: eight square roots.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| all cheap 4k | 0.67 | 0.99 |
| list cheap 1% 4k | 0.01 | 0.01 |
| list cheap 10% 4k | 0.08 | 0.12 |
| list cheap 50% 4k | 0.41 | 0.58 |
| all heavy 4k | 35.4 | 18.8 |
| list heavy 90% 4k | 32.3 | 18.1 |
| all cheap 4M | 0.77 | 1.12 |
| list cheap 1% 4M | 0.25 | 0.24 |
| list cheap 10% 4M | 2.59 | 2.55 |
| list cheap 50% 4M | 12.8 | 12.4 |

## Branches

Rule: [branchless code](../knowledge/coding/branches.md#branchless-code). 65,536 elements.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| sort key ternary, random signs | 3.57 | 1.02 |
| sort key mask, random signs | 0.57 | 0.78 |
| min ternary, random | 3.88 | 1.24 |
| min mask, random | 0.96 | 1.39 |
| min Mathf.Min, random | 3.93 | 1.24 |
| abs ternary, random | 3.61 | 0.98 |
| abs mask, random | 0.67 | 0.87 |
| range two branches, text | 0.59 | 0.81 |
| range unsigned, text | 0.59 | 0.95 |
| range two branches, random | 2.08 | 2.72 |
| range unsigned, random | 2.08 | 0.95 |

## Objects, references and virtual calls

Rules: [struct or class](../knowledge/coding/data-layout.md#struct-or-class), [dead elements](../knowledge/coding/data-layout.md#array-of-structs-or-one-array-per-field-aos-soa). Dead-element rows: per live element, dead slots at random places.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| struct array sum 100 | 0.58 | 0.88 |
| class array sum 100 | 0.62 | 0.95 |
| struct array sum 4M | 0.81 | 1.01 |
| class array sum 4M | 2.20 | 2.91 |
| class array sum 4M, shuffled | 20.3 | 22.1 |
| struct through interface parameter | 5.21, 24 B | 58.1, 32 B |
| struct through constraint | 0.35 | 0.57 |
| class through interface | 4.45 | 5.27 |
| 1000 sealed-typed calls | 0.65 | 1.74 |
| 1000 virtual calls, one type | 0.72 | 1.72 |
| 4000 virtual calls, 4 types mixed | 6.13 | 7.61 |
| 1000 struct updates | 0.44* | 0.69 |
| hot half update 4k | 1.37 | 2.35 |
| 64 B record update 4k | 1.96 | 2.89 |
| hot half update 2M | 2.52 | 3.27 |
| 64 B record update 2M | 5.77 | 6.84 |
| alive flag 16k 10% dead | 1.49 | 2.07 |
| packed 16k 10% dead | 0.83 | 1.65 |
| alive flag 16k 50% dead | 7.40 | 8.31 |
| packed 16k 50% dead | 0.82 | 1.61 |
| alive flag 16k 90% dead | 10.8 | 16.2 |
| packed 16k 90% dead | 0.68 | 1.61 |
| alive flag 8M 10% dead | 2.52 | 2.85 |
| packed 8M 10% dead | 1.62 | 2.26 |

## Struct parameters and copies

Rules: [pass, read and change structs](../knowledge/coding/data-layout.md#pass-read-and-change-structs-without-copies), [struct copies](../knowledge/coding/struct-copies.md). The called methods do not inline. In the first of the three runs most CoreCLR rows here were up to 1.9x slower; the other two agree within a few percent, except for the 32-byte copy and write back (1.59 and 2.05).

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| 8 B float by value | 1.69* | 1.69 |
| 8 B float in | 1.70* | 1.69 |
| 12 B float by value | 1.98* | 1.70 |
| 12 B float in | 1.71* | 1.71 |
| 16 B float by value | 1.74* | 1.73 |
| 16 B float in | 1.99* | 1.99* |
| 16 B long by value | 1.70* | 1.71* |
| 16 B long in | 1.72* | 1.98 |
| 32 B long by value | 1.71* | 1.97 |
| 32 B long in | 1.70* | 1.68 |
| 64 B long by value | 3.61* | 2.78 |
| 64 B long in | 2.59* | 2.33 |
| 32 B read, foreach copy | 0.84* | 0.85 |
| 32 B read, ref | 0.84* | 0.85 |
| 32 B read, List for | 1.06* | 0.97 |
| 32 B update, copy and write back | 2.05* | 1.58 |
| 32 B update, ref | 0.94* | 1.04 |
| 32 B update, List get and set | 2.72* | 2.45 |
| 32 B operator + | 2.25* | 0.88 |
| 32 B Add(in) | 0.83 | 0.85 |
| 64 B operator + | 9.65* | 7.92 |
| 64 B Add(in) | 0.86* | 0.85 |
| 128 B operator + | 37.2* | 23.6 |
| 128 B Add(in) | 1.43* | 11.0 |
| 24 B returned by value | 1.68* | 1.80 |
| 24 B by out | 1.97* | 1.70 |
| Vector3 returned by value | 2.27* | 2.25 |
| Vector3 by out | 1.97* | 2.24 |

## Grids

Rule: [grids](../knowledge/coding/data-layout.md#grids-2d-arrays-and-sparse-data). A sum over 4,096 `int`s.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| flat 64x64 | 0.54 | 0.65 |
| flat 512x8 | 0.59 | 0.60 |
| T[,] lengths in locals | 0.95 | 0.86 |
| T[,] GetLength in condition | 0.95 | 1.24 |
| T[,,] | 1.45 | 1.46 |
| jagged 64x64 | 0.43 | 0.78 |
| jagged 512x8 | 0.39* | 0.81 |

## Links, strides and offsets

Rules: [memory access](../knowledge/coding/memory-access.md). A class node holds a reference and an `int`, a struct element two `int`s.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| class nodes 512 in order | 1.11 | 1.18 |
| int index 512 in order | 2.55 | 1.78 |
| class nodes 512 random | 1.12 | 1.19 |
| int index 512 random | 2.56 | 1.77 |
| class nodes 1M in order | 3.35 | 5.31 |
| int index 1M in order | 2.73 | 1.86 |
| class nodes 1M random | 80.0 | 84.2 |
| int index 1M random | 46.8 | 38.6 |
| stride 256 over 512 lines | 1.83 | 1.83 |
| stride 257 over 512 lines | 0.59 | 0.91 |
| stride 256 over 2048 lines | 1.79 | 1.80 |
| stride 257 over 2048 lines | 0.86* | 1.14 |
| int indices | 0.41 | 0.66 |
| ushort indices | 0.42 | 0.65 |
| 24-bit indices, unaligned read | 0.61 | 0.69 |
| dst = f(src), dst 0 B after src mod 4096 | 0.54 | 0.40 |
| dst = f(src), dst 8 B after src mod 4096 | 0.69 | 0.51 |
| dst = f(src), dst 64 B after src mod 4096 | 0.53 | 0.39 |

## AoS, SoA and blocks

Rule: [per backend and fields used](../knowledge/coding/aos-soa.md#per-backend-and-fields-used). The array of structs holds only the 6 hot `float`s.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| 6 fields AoS 4k | 1.39 | 2.37 |
| 6 fields SoA 4k | 1.46 | 2.98 |
| 6 fields blocks of 8, pointer 4k | 1.70 | 1.42 |
| 1 field read AoS 4k | 0.85 | 0.85 |
| 1 field read SoA 4k | 0.84 | 0.84 |
| 2 fields update AoS 4k | 0.71 | 0.95 |
| 2 fields update SoA 4k | 0.60 | 1.00 |
| 6 fields AoS 2M | 2.65 | 3.30 |
| 6 fields SoA 2M | 1.95 | 3.30 |
| 6 fields blocks of 8, pointer 2M | 2.67 | 2.58 |
| 1 field read AoS 2M | 1.67 | 1.82 |
| 1 field read SoA 2M | 0.93 | 0.89 |
| 2 fields update AoS 2M | 2.18 | 2.50 |
| 2 fields update SoA 2M | 0.67 | 1.11 |

## Passes merged or split

Rule: [several steps over the same data](../knowledge/coding/data-layout.md#several-steps-over-the-same-data).

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| AoS 16 B three passes 64 KB | 1.61 | 2.58 |
| AoS 16 B one pass 64 KB | 1.08 | 2.17 |
| AoS 16 B three passes 128 MB | 4.52 | 5.70 |
| AoS 16 B one pass 128 MB | 1.78 | 2.65 |
| AoS 64 B three passes 128 MB | 17.6 | 19.4 |
| AoS 64 B one pass 128 MB | 5.93 | 6.94 |
| SoA three passes 48 MB | 1.49 | 2.18 |
| SoA one pass 48 MB | 5.20 | 2.21* |

## Bit operations

Rules: [bit operations](../knowledge/coding/bit-operations.md). Bitset rows: time per set bit. "De Bruijn array" copies the table into a local before the loop, "static per use" reads the `static readonly` field each time.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| countbits math | 1.55 | 1.67 |
| countbits hand | 1.55 | 1.70 |
| countbits byte table | 1.41 | 1.98 |
| lzcnt(uint) math | 1.43 | 1.18 |
| lzcnt(uint) bit loop | 2.02* | 5.30 |
| tzcnt(uint) math | 1.51 | 1.36 |
| tzcnt(ulong) math | 1.74 | 2.10 |
| tzcnt(ulong) De Bruijn array | 0.90 | 1.12 |
| tzcnt(ulong) De Bruijn static per use | 0.89 | 1.29 |
| tzcnt(ulong) De Bruijn span property | 0.91 | 1.26 |
| tzcnt(ulong) arithmetic | 2.06 | 2.04 |
| rol math | 0.40 | 0.75 |
| rol hand | 0.56 | 0.75 |
| set bits, math.tzcnt, 2/word | 2.38 | 2.24 |
| set bits, De Bruijn, 2/word | 1.42 | 1.35 |
| set bits, test all 64, 2/word | 24.0 | 29.0* |
| set bits, math.tzcnt, 8/word | 2.42 | 2.18 |
| set bits, De Bruijn, 8/word | 1.22 | 1.41 |
| set bits, test all 64, 8/word | 11.9 | 11.6 |
| set bits, math.tzcnt, 25/word | 2.30 | 2.13 |
| set bits, De Bruijn, 25/word | 1.14 | 1.36 |
| set bits, test all 64, 25/word | 8.58 | 7.92 |

## Block copies

Rules: [block copies](../knowledge/coding/block-copies.md). Nanoseconds per call, CoreCLR / IL2CPP.

| Call | 8 `int`s | 16 `int`s | 64 `int`s | 256 `int`s | 4096 `int`s | 65536 `int`s |
| --- | --- | --- | --- | --- | --- | --- |
| copy loop | 7.22 / 11.1 | 11.7 / 18.2 | 42.9 / 67.2 | 128 / 240 | 2122 / 3714 | 34767 / 59069 |
| copy Span.CopyTo | 5.00 / 6.45 | 4.86 / 11.4 | 8.94 / 12.3* | 16.0 / 17.5 | 862 / 224 | 12850 / 12734 |
| copy BlockCopy | 10.1 / 10.8 | 10.5 / 12.9 | 13.7 / 14.0 | 20.3 / 19.1 | 833 / 255 | 13082 / 12926 |
| copy Array.Copy | 5.55 / 18.8 | 6.35 / 21.5 | 9.77 / 22.4 | 16.8 / 29.1* | 867 / 280* | 12977 / 13320 |
| clear loop | 4.74 / 6.13 | 7.78* / 10.7* | 31.3 / 42.6 | 84.4 / 112 | 1162 / 1962* | 19876 / 23678 |
| clear Array.Clear | 4.72 / 5.14 | 5.14 / 7.50 | 8.32 / 9.57 | 14.9 / 17.8 | 163 / 161 | 8298 / 8483 |
| clear Span.Clear | 4.17 / 7.01 | 4.45 / 8.07 | 7.53 / 15.0 | 14.2 / 12.3 | 162 / 151 | 8077 / 8690 |
| clear Span.Fill(0) | 2.78 / 3.06 | 3.89 / 3.61 | 5.52 / 10.3 | 18.4 / 36.3 | 290 / 578 | 7555 / 10952 |
| fill loop | 4.61 / 6.54 | 6.98 / 10.6 | 30.9 / 44.1 | 86.3 / 107 | 1153 / 1470 | 20482 / 28756* |
| fill Span.Fill | 2.50 / 3.38 | 3.29 / 5.28 | 5.52 / 18.2 | 18.8 / 72.4 | 291 / 1161 | 7667 / 19760 |
| fill Array.Fill | 2.78 / 6.17 | 3.33 / 10.6 | 6.48 / 40.5 | 18.5 / 109 | 293 / 1474 | 7721 / 23548 |

The copies of 4,096 `int`s on CoreCLR stand out. Two arrays allocated one after the other lay 24 B apart modulo 4 KB there, which fits the 4K aliasing of [buffers in step](../knowledge/coding/memory-access.md#two-buffers-read-and-written-in-step); the cause was not isolated.

| Block | CoreCLR | IL2CPP |
| --- | --- | --- |
| 16 B struct pointer | 0.86* | 0.43 |
| 16 B Unsafe.CopyBlock | 0.86* | 0.43 |
| 16 B Buffer.MemoryCopy | 1.00* | 5.34 |
| 16 B Span.CopyTo | 1.42 | 4.50 |
| 64 B struct pointer | 2.83 | 1.22 |
| 64 B Unsafe.CopyBlock | 2.78 | 1.23 |
| 64 B Buffer.MemoryCopy | 2.47 | 12.4 |
| 64 B Span.CopyTo | 1.73 | 11.2 |
| clear 511 B Span.Clear | 9.87 | 21.8 |
| clear 512 B Span.Clear | 10.1 | 7.95 |
| clear 4096 B Span.Clear | 50.3 | 45.7 |
| clear 4096 B InitBlock | 50.3 | 40.7 |
| copy 4096 B CopyBlock | 72.2 | 44.2 |

## Scan or `Dictionary`

Rule: [`Dictionary` or a scan](../knowledge/coding/lookups.md#dictionary-or-a-scan). The scan is a loop over an array, the query order random.

| Entries | 0% misses, scan and `Dictionary` | 50% misses, scan and `Dictionary` | 100% misses, scan and `Dictionary` |
| --- | --- | --- | --- |
| 4, CoreCLR | 1.86 and 3.73 | 2.27 and 3.24 | 1.61 and 2.51 |
| 8, CoreCLR | 3.50 and 5.13 | 4.26 and 3.54 | 2.88 and 2.74 |
| 12, CoreCLR | 5.35 and 4.72 | 5.76 and 3.40 | 4.53 and 2.91 |
| 16, CoreCLR | 8.14 and 5.87 | 8.03 and 4.23 | 5.36 and 3.27 |
| 24, CoreCLR | 11.6 and 4.81 | 10.6 and 3.84 | 7.57 and 3.19 |
| 32, CoreCLR | 13.7 and 4.85 | 15.1 and 3.95 | 9.92 and 3.49 |
| 64, CoreCLR | 19.0 and 5.00 | 23.2* and 3.65 | 26.1 and 3.35 |
| 4, IL2CPP | 2.69 and 14.7 | 3.52 and 13.6 | 3.71 and 8.58 |
| 8, IL2CPP | 5.08 and 20.6 | 6.19 and 16.4 | 5.66 and 9.30 |
| 12, IL2CPP | 8.22 and 17.1 | 9.09* and 15.6 | 7.92 and 11.5 |
| 16, IL2CPP | 11.6 and 21.8 | 11.3 and 16.9* | 10.3 and 10.1 |
| 24, IL2CPP | 14.8 and 18.2 | 15.5 and 16.2* | 14.7 and 11.7* |
| 32, IL2CPP | 17.8 and 18.6 | 20.6 and 17.1 | 20.8* and 13.3 |
| 64, IL2CPP | 27.8* and 18.7 | 36.0 and 15.8 | 44.0 and 11.2 |

Keys of 12 characters that start with the same five, compared with `==`:

| Entries | 0% misses, scan and `Dictionary` | 50% misses, scan and `Dictionary` |
| --- | --- | --- |
| 2, CoreCLR | 10.5* and 12.7 | 9.95 and 11.3 |
| 4, CoreCLR | 15.8 and 16.1 | 16.2 and 12.0 |
| 8, CoreCLR | 25.6 and 16.0 | 28.0 and 11.8 |
| 16, CoreCLR | 40.8 and 16.3 | 52.5 and 12.1 |
| 2, IL2CPP | 9.75 and 24.1 | 10.3 and 28.4 |
| 4, IL2CPP | 15.2 and 27.5 | 15.3 and 30.8 |
| 8, IL2CPP | 24.2 and 30.0 | 26.5 and 30.1 |
| 16, IL2CPP | 35.8 and 32.2 | 43.9 and 30.6 |

## Hash tables, frozen tables and binary search

Rules: [faster than `Dictionary`](../knowledge/coding/fast-lookup-tables.md), [sorted data](../knowledge/coding/lookups.md#sorted-data). Random hits. String keys: 4,096 keys that start with the same five characters. Build rows: per table.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| Dictionary 1024 int keys | 10.5 | 20.3 |
| hand table 1024 int keys | 8.94 | 10.7 |
| FrozenDictionary 1024 int keys | 5.60 | 6.61 |
| Dictionary ids 1024 int keys | 9.75 | 20.5 |
| sparse set ids 1024 int keys | 1.31 | 1.71 |
| Dictionary 65536 int keys | 16.2 | 33.4 |
| hand table 65536 int keys | 18.0 | 19.6 |
| FrozenDictionary 65536 int keys | 11.0 | 14.1 |
| Dictionary ids 65536 int keys | 15.5 | 33.2 |
| sparse set ids 65536 int keys | 5.82 | 7.52 |
| Dictionary 1048576 int keys | 31.3 | 56.0 |
| hand table 1048576 int keys | 49.7 | 41.1 |
| Dictionary string, ready key | 32.4 | 45.5 |
| FrozenDictionary string | 27.6 | 55.1 |
| Dictionary + Substring | 65.7, 48 B | 131, 32 B |
| span table | 37.4 | 62.1 |
| build Dictionary copy, 4096 strings | 69005, 136240 B | 176960, 139264 B |
| build FrozenDictionary, 4096 strings | 1077700, 370872 B | 2251100, 520192 B |
| Array.BinarySearch 1024 | 60.0 | 110 |
| hand lower bound 1024 | 44.0 | 24.9 |
| Dictionary same keys 1024 | 3.65 | 14.5 |
| Array.BinarySearch 65536 | 137 | 179 |
| hand lower bound 65536 | 109 | 75.6 |
| Dictionary same keys 65536 | 9.24 | 24.6 |

## Sorting and priority queues

Rules: [sorting and priority queues](../knowledge/coding/sorting-queues.md). The rows with 8 elements show what a call allocates.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| Array.Sort 4096 ints | 38.6 | 58.5 |
| struct comparer introsort < 4096 | 41.7 | 46.4 |
| struct comparer introsort CompareTo 4096 | 40.9 | 45.3 |
| Array.Sort Comparison 4096 | 46.6 | 58.1 |
| alloc: Array.Sort(a) 8 | 14.8 | 161, 123 B |
| alloc: Array.Sort(a, IComparer) 8 | 15.4 | 113, 123 B |
| alloc: Array.Sort(a, Comparison) 8 | 21.8 | 34.3 |
| alloc: List.Sort() 8 | 15.3 | 117, 123 B |
| alloc: List.Sort(Comparison) 8 | 22.4 | 34.6 |
| binary heap 64k, random: fill and drain | 99.1 | 85.0 |
| 4-ary heap 64k, random: fill and drain | 108 | 87.5 |
| binary heap, monotone | 56.9 | 41.7 |
| 4-ary heap, monotone | 60.8 | 51.4 |
| bucket queue, monotone | 3.23 | 4.34 |

## Boxing and generic code

Rules: [boxing](../knowledge/coding/boxing.md), [`new T()`](../knowledge/coding/garbage.md#new-t-and-reference-stores).

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| default Equals, 2 ints | 13.6, 48 B | 121, 31 B |
| default Equals, int + long | 110, 200 B | 119, 46 B |
| default Equals, 2 floats | 106, 184 B | 122, 31 B |
| IEquatable Equals | 0.79 | 2.07 |
| default GetHashCode, 2 ints | 15.1, 24 B | 9.24 |
| default GetHashCode, int + long | 40.3, 32 B | 140, 75 B |
| default GetHashCode, 2 floats | 34.5, 24 B | 203, 123 B |
| HashCode.Combine | 2.39 | 6.95 |
| Dictionary hit, default struct key | 39.5*, 72 B | 167, 36 B |
| Dictionary hit, IEquatable key | 7.52* | 36.6 |
| Dictionary hit, enum key | 4.01 | 14.7 |
| EqualityComparer enum | 0.57 | 3.44 |
| HasFlag, variable flag | 0.47 | 0.66 |
| flag by & | 0.41 | 0.55 |
| enum CompareTo | 11.6, 48 B | 58.2, 31 B |
| enum ToString | 27.3*, 26 B | 471, 143 B |
| enum GetHashCode | 0.46 | 0.03 |
| generic: value is IFn f | 1.47 | 48.6, 31 B |
| generic: constrained call | 1.47 | 1.75 |
| new T() class | 14.8, 24 B | 217, 30 B |
| new class | 6.74, 24 B | 43.7, 31 B |
| new T() struct | 1.46 | 637, 69 B |

Distinct hash codes of the 65,536 keys `(x, y)` on a 256 x 256 grid: a struct of two `int`s without its own `GetHashCode` gave 65,536 on CoreCLR and 256 on IL2CPP, a struct of an `int` and a `long` 256 on both. With signed coordinates (-128 to 127) `ValueTuple<int,int>` gave 65,536 on CoreCLR and 8,448 on IL2CPP, `Vector3Int` 4,096 on both, `HashCode.Combine` 65,536 on both.

## Garbage sources and temporary memory

Rules: [zero garbage](../knowledge/coding/garbage.md), [LINQ calls](../knowledge/coding/linq-foreach.md), [buffers](../knowledge/coding/buffers.md). LINQ sources are a `List<int>` held as `IEnumerable<int>`, 1,000 elements where the row says so, again at call sites that saw one type.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| string == 9 chars, equal | 4.01 | 2.63 |
| Length + CompareOrdinal 9 chars, equal | 5.67 | 7.15 |
| string == 23 chars, equal | 3.72 | 4.30 |
| Length + CompareOrdinal 23 chars, equal | 6.97 | 8.95 |
| string == 65 chars, equal | 6.26* | 10.4 |
| Length + CompareOrdinal 65 chars, equal | 9.61 | 11.1 |
| Any() List | 7.22 | 97.5 |
| Any() array | 3.33 | 79.4 |
| Any() HashSet | 7.12 | 81.9 |
| Count() List | 3.33 | 17.1 |
| First() List | 5.16 | 20.0 |
| Last() List | 5.09 | 20.1 |
| ElementAt List | 3.61 | 16.3 |
| All(p) List 1000 | 300 | 10038 |
| TrueForAll List 1000 | 581 | 1964 |
| hand loop List 1000 | 711 | 863 |
| Where+Select+ToArray 1000 | 2445, 4176 B | 23841, 18618 B |
| OrderBy+ToArray 1000 | 80242, 16304 B | 178875, 29696 B |
| Sum() List 1000 | 108 | 9171 |
| Max() List 1000 | 61.5 | 8054 |
| foreach over IEnumerable, 1 element list | 3.06 | 90.4 |
| async Task, suspends | 125, 160 B | 623, 184 B |
| async Task awaited by async Task, suspends | 245*, 368 B | 1751, 717 B |
| async Task, completes at once | 9.74* | 114 |
| stackalloc 256 B | 5.88 | 7.84 |
| stackalloc 256 B, SkipLocalsInit | 2.65 | 2.37 |
| stackalloc 512 B | 9.24 | 8.64* |
| stackalloc 512 B, SkipLocalsInit | 2.65 | 2.38 |
| ArrayPool rent + return 1 KB | 14.2 | 41.4 |
| ArrayPool two held 1 KB | 93.1 | 303 |
| new byte[1024] | 64.3, 1048 B | 677, 1352 B |
| string.Intern hit | 77.6 | 43.4 |
| own table hit | 17.1 | 32.8 |
| BinaryPrimitives.ReadInt32LittleEndian | 0.76 | 0.69 |
| Unsafe.As<byte, int> | 0.59 | 0.25 |

`ArrayPool<byte>.Shared`, one array rented and returned in turn:

- 3,000 rounds with 1,000 small arrays allocated in between: CoreCLR kept a 64 KB array through all 58 collections, IL2CPP replaced it 12 to 13 times in about 500 collections.
- 10 forced `GC.Collect()` calls: both kept arrays of 1 KB and 64 KB. With `GC.WaitForPendingFinalizers()` after each call IL2CPP replaced them 5 times of 10, CoreCLR never.
- Arrays over 1,048,576 elements: pooled on CoreCLR (the same 2 MB array 10 times of 10), never on IL2CPP.

## Reference stores

Rule: [what Incremental GC costs your code](../knowledge/coding/gc-strategy.md#what-incremental-gc-costs-your-code).

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| int array store | 0.28 | 0.57 |
| object[] store | 4.18 | 9.70 |
| object[] store null | 0.30 | 9.09 |
| class[] store | 4.34 | 9.66 |
| sealed class[] store | 2.52 | 9.03 |
| struct field reference store | 2.54 | 9.03 |
| class field reference store | 2.66 | 9.33 |
| class field int store | 0.97 | 1.49 |
| class field reference store, new object | 3.49 | 9.48 |

## Finalizers and full collections

Rule: [finalizers and weak references](../knowledge/coding/gc-strategy.md#finalizers-and-weak-references).

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| new plain object | 6.93, 24 B | 53.6, 31 B |
| new with finalizer | 34.5, 24 B | 86.5, 74 B |
| new with finalizer, suppressed | 47.6*, 24 B | 134, 90 B |

Full collections on CoreCLR, median of 9, in milliseconds (three runs): 100,000 live plain objects 2.0, as finalizable objects 2.5-2.7, each with a `WeakReference` 3.3-3.5; an array of 1,000,000 structs without a reference 0.7, with one (`null`) 2.9-3.3.

## Calls and math

Rules: [function pointers](../knowledge/coding/function-pointers.md), [call cost](../knowledge/coding/native-plugins.md#call-cost), [calls, branches, failures](../knowledge/coding/loops.md#calls-branches-failures). The native function is `GetCurrentThreadId`.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| direct call, not inlined | 1.41 | 1.73 |
| direct call, inlined | 0.82 | 0.57 |
| delegate | 3.09 | 2.26 |
| function pointer | 1.96 | 1.69 |
| function pointer, &M per call | 2.25 | 1.42 |
| DllImport, trivial | 2.25 | 2.43* |
| DllImport, SuppressGCTransition | 1.71 | 2.14 |
| unmanaged function pointer, trivial | 2.56 | 1.41 |
| throw and catch one frame up | 1745, 192 B | 5948, 412 B |
| int.TryParse | 12.0 | 49.4 |
| Mathf.Abs | 0.84 | 0.84 |
| MathF.Abs | 0.83 | 0.84 |
| abs by ternary | 0.85 | 0.91* |
| Mathf.Sqrt | 3.90 | 1.97 |
| MathF.Sqrt | 1.99 | 1.96 |
| Mathf.Sin | 19.4 | 7.47 |
| MathF.Sin | 7.55 | 7.46 |
| Mathf.Approximately | 1.16 | 1.58 |

## Engine calls

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| Quaternion.Euler | 505 | 41.8 |
| Quaternion.AngleAxis | 26.4 | 24.7 |
| Quaternion.Slerp | 40.5 | 39.1 |
| Quaternion.LookRotation | 47.0 | 44.7 |
| Quaternion.Inverse | 7.03 | 6.54 |
| Quaternion * Vector3 | 6.66 | 4.47 |
| Matrix4x4.inverse | 138 | 82.6 |
| Matrix4x4.TRS | 66.6 | 17.3 |
| Bounds.Contains | 3.83 | 2.81 |
| Transform.position get | 13.5 | 6.57 |
| Transform.position set | 24.9* | 12.4 |
| transform property | 8.81 | 9.56 |
| GetComponent<Transform> | 13.4 | 98.3 |
| Object == null | 0.78 | 1.70 |
| Time.deltaTime | 11.0 | 4.00 |
| Random.value | 9.64 | 3.10 |
| Mathf.PerlinNoise | 16.4 | 14.9 |

## Hashes

Rules: [hashing](../knowledge/coding/hashing.md). Nanoseconds per call from managed code. Collections 6.7.0, Burst 2.0.0.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| XXH64 pointer 16 B | 8.88 | 13.0 |
| System.IO.Hashing XxHash64 16 B | 12.3 | 37.5 |
| System.IO.Hashing XxHash3 16 B | 6.58 | 8.90 |
| Collections xxHash3 16 B | 10.5* | 12.2 |
| XXH64 pointer 64 B | 18.7 | 22.1 |
| System.IO.Hashing XxHash64 64 B | 26.7 | 44.4 |
| System.IO.Hashing XxHash3 64 B | 12.0 | 19.0 |
| Collections xxHash3 64 B | 16.7 | 21.8 |
| XXH64 pointer 4096 B | 347 | 422* |
| System.IO.Hashing XxHash64 4096 B | 786 | 1724 |
| System.IO.Hashing XxHash3 4096 B | 145 | 595 |
| Collections xxHash3 4096 B | 207 | 191 |
| SHA-256 16 B GetHashAndReset | 455, 56 B | 1478, 492 B |
| SHA-256 16 B ComputeHash | 547, 112 B | 966, 225 B |
| SHA-256 16 B TryComputeHash | 432 | 988, 143 B |
| AppendData(span) 16 B | 125 | 265, 41 B |
| AppendData(array) 16 B | 124 | 186 |

## False sharing

Rule: [false sharing](../knowledge/coding/false-sharing.md). 300,000 operations per thread, time per operation of one thread, each thread its own element. Padded: 128-byte elements. Slot 0 of an array shares its line with the array's length, which the bounds check reads.

| Case | CoreCLR | IL2CPP |
| --- | --- | --- |
| counts[i]++ one line, 1 threads | 2.30 | 2.13 |
| counts[i]++ padded, 1 threads | 2.30 | 2.14 |
| Volatile.Write one line, 1 threads | 1.04 | 5.76 |
| Volatile.Write padded, 1 threads | 1.04 | 5.82 |
| Interlocked one line, 1 threads | 5.99 | 5.84 |
| Interlocked padded, 1 threads | 6.00 | 5.82 |
| counts[i]++ one line, 4 threads | 3.81 | 6.42 |
| counts[i]++ padded, 4 threads | 3.53 | 3.55 |
| Volatile.Write one line, 4 threads | 2.21* | 47.2 |
| Volatile.Write padded, 4 threads | 2.32* | 25.2 |
| Interlocked one line, 4 threads | 46.9* | 71.4 |
| Interlocked padded, 4 threads | 7.20 | 27.2 |
| Interlocked padded, slot 0 unused, 1 threads | 6.05 | 5.80 |
| Volatile.Write padded, slot 0 unused, 1 threads | 1.08 | 5.85 |
| counts[i]++ padded, slot 0 unused, 1 threads | 2.35 | 2.20 |
| Interlocked padded, slot 0 unused, 4 threads | 8.02 | 6.28 |
| Volatile.Write padded, slot 0 unused, 4 threads | 2.26 | 6.28 |
| counts[i]++ padded, slot 0 unused, 4 threads | 3.55 | 2.55 |

## Layout and runtime checks

Rules: [struct layout](../knowledge/coding/struct-layout.md), [IL2CPP checks](../knowledge/coding/il2cpp-checks.md), [buffers](../knowledge/coding/buffers.md#larger-stackalloc-recursion-and-small-thread-stacks).

| Check | CoreCLR | IL2CPP |
| --- | --- | --- |
| Struct `byte, long, byte` | 24 B, declaration order | 24 B, declaration order |
| Struct `byte, object, byte, int` | 16 B: `object`, `int`, then the bytes | 24 B, declaration order |
| Class `byte, long, byte, object, byte` | 40 B: references first, then by size | 64 B, declaration order |
| The same class fields in order of size | 40 B | 48 B |
| Class `byte, int, byte, int` | 32 B | 48 B |
| Reference field that overlaps a `long` | `TypeLoadException` at first use | loads, the reference is readable as a number |
| Integer division by zero | `DivideByZeroException` | undefined, ended the player in the test |
| `TryEnsureSufficientExecutionStack`, 1 MB thread, 1 KB buffers | false after 829 nested calls | always true (stopped at 700) |
| `&M` taken before and after the first call | equal | equal |
| `stackalloc` of 8 KB | all zero | all zero |
| Start of `long[]` data | aligned to 8 B | aligned to 16 B |
