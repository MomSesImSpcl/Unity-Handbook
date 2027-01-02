# Faster than `Dictionary`: hand hash tables, span keys, frozen tables, sparse sets, membership filters

For lookups that are among your hottest code. The rules that come first (capacity, keys, scan or hash): [find, store and order things](lookups.md). Figures from 6000.7.1f1 Windows x64 players, IL2CPP Master and CoreCLR ([numbers](../../numbers/coreclr-il2cpp.md#hash-tables-frozen-tables-and-binary-search)).

## Hand hash table

For lookup-heavy hot paths on IL2CPP, not on CoreCLR: there the same table was only 1.2x faster than `Dictionary<int,int>` at 1k keys and slower at 64k (1.1x) and 1M (1.6x). A power-of-two chained table (fmix32 hash, `ref` return) beat `Dictionary<int,int>` at least 1.3x on IL2CPP Master at 1k to 1M random keys (1.9x at 1k). On Mono it is faster too, except for very large tables with separate key, next and value arrays.

## Keys that are spans

6.6 has no alternate lookup, so a `Dictionary<string,T>` needs a string per span query. Write a span-aware hand table: `string[]` keys, `int[]` buckets, `SequenceEqual`, `ref` return. It was 2.1x (IL2CPP Master) and 1.8x (CoreCLR) faster than a `Substring` per lookup, on Mono faster too, allocated nothing (`Substring`: 32 B per lookup on IL2CPP, 48 B on CoreCLR), and cost about 1.2-1.4x a lookup with a ready string. Value-type id keys were faster still, so convert the text to an id once where you can.

## Frozen collections

`FrozenDictionary` and `FrozenSet`, for tables that never change after start-up:

- **`int` keys**: lookups faster than `Dictionary` on every backend: 3.1x at 1k keys and 2.4x at 64k on IL2CPP Master, 1.9x and 1.5x on CoreCLR.
- **String keys**: the gain depends on the keys. With 4,096 keys that share their first five characters they were 1.2x faster on CoreCLR but 1.2x slower on IL2CPP; with other keys they were faster on IL2CPP. On Mono they were sometimes faster, sometimes slower.
- **Building is slow**: 13-16x a `Dictionary` copy, 2.3 ms on IL2CPP and 1.1 ms on CoreCLR for a table with 4,096 string keys. Build once at startup.
- The shipped build targets netstandard2.0 (specialized string and integer strategies, no vector code).

## Entity ids and pool slots

- **Small integer handles** (entity ids, pool slots): a sparse set or a generation-handle slot pool answers random lookups faster than `Dictionary<int,T>` on IL2CPP and Mono (sparse set on IL2CPP: 12x at 1k ids, 4.4x at 64k; on CoreCLR 7x and 2.7x; slot pool not measured there), also with ids spread far wider than the live count; the limit there is memory (4 B per possible id), not speed.
- Holes cost iteration: with 10% dead slots at random places a scan over 16k slots took 1.3x (IL2CPP) and 1.8x (CoreCLR) as long per live item as over a packed (swap-removed) array ([numbers](../../numbers/coreclr-il2cpp.md#objects-references-and-virtual-calls)). So iterate a packed array where the pass over all items matters more than stable indices.

## Filters in front of an expensive lookup

**Approximate membership** in front of an expensive lookup over a static key set: a binary fuse 8 or a 12-bit word-aligned Bloom filter answers faster than `HashSet<ulong>` on Mono and IL2CPP (CoreCLR not measured); inside Burst jobs they beat `NativeHashSet` only for very large key sets, for smaller ones `NativeHashSet` is equal or faster.
