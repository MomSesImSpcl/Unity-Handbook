# Numbers: hash map or scan in Burst, grids, weighted picks

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup: Unity 6000.7.1f1 Windows x64 players, i7-5930K. Scans and hash tables in managed code, frozen tables, binary search, sorting and priority queues: [CoreCLR against IL2CPP](coreclr-il2cpp.md#scan-or-dictionary).

## Scan or hash table

Rule: [`Dictionary` or a scan](../knowledge/coding/lookups.md#dictionary-or-a-scan).

- In Burst (`Run()`, safety checks off) `NativeHashMap<int,int>` beat an early-exit `NativeArray` scan from 4 entries: 1.5x for hits, 3.7x at 50% misses, 12-24x at 64.

## Grids and trees

Rule: [spatial grids](../knowledge/coding/spatial-grids.md).

- **Grid or tree in Burst** (IL2CPP Master, single-threaded jobs, full rebuild; Mono and CoreCLR within 6% in most rows): at 1k to 100k points a flat grid (about 2 points per cell, counting sort) beat NativeTrees 0.1.2's octree and quadtree 3.9-10x in build, 1.9-5.1x in range queries (1.6-2.7x for small boxes) and 2.8-11x in nearest queries, clustered points included. One exception: nearest queries on strongly clustered 3D points at 100k, where the octree was up to 17% faster on Mono and within noise on IL2CPP.

## Weighted random picks

Rule: [weighted random picks](../knowledge/coding/random-picks.md).

- **Fixed weights** (table fixed after build, random picks): precompute once. A prefix-sum array with binary search and a Vose alias table were within 1.3x of each other at 5 entries; from 16 entries (Mono, Burst) or 64 (IL2CPP) the alias table won, 2.2-6x at 256. Draw the alias once (integer part = column, fraction = coin): with `System.Random` the two-draw form lost 1.2x to the prefix array at 5 entries on Mono and IL2CPP.
- **Fixed weights, hand or library** (8 to 100,000 entries, sample generation excluded, 0 B per pick): a hand alias table cost 7.6-10.9 ns per pick on IL2CPP, 12.3-25.8 on Mono and 7.7-11.1 on CoreCLR; the prefix array 6.9-110, 19-131 and 16.7-114 ns (it ties at 8 entries on IL2CPP). Library pick: [Moira](https://github.com/mackysoft/Moira) 1.0.0 (MIT) `AliasWeightedSelector`, 12.2-18.7 ns on IL2CPP. It throws on a sample of exactly 1.0, which `UnityEngine.Random.value` can return: pass `Random.value * 0.99999994f` or a `[0, 1)` generator. Check any other library's picker before per-frame use: linear scans cost 0.6-1.0 µs per pick at 1,000 entries on IL2CPP, and one allocated 32-49 B per pick.
