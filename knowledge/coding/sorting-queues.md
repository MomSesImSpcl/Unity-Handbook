# Sorting, ordered sets and priority queues in detail

For large or frequent sorts, sorted containers with many inserts, and priority extraction (pathfinding open lists, timers, turn order). The rules for most code: [find, store and order things](lookups.md#sorting). Figures from 6000.7.1f1 Windows x64 players, IL2CPP Master and CoreCLR ([numbers](../../numbers/coreclr-il2cpp.md#sorting-and-priority-queues)).

## Sorting

- **Large or frequent `int` sorts**: a generic introsort over a struct comparer was 1.25x faster than `Array.Sort` at 4,096 elements on IL2CPP, with `<`/`>` or `CompareTo` in the comparer; it is faster on Mono too. On CoreCLR use `Array.Sort`: the hand sort was no faster there.
- **`Comparison<T>` or comparer, and enums** (the default comparer boxes them): [sorting](lookups.md#sorting).
- **Many keys on the GPU**: [GPU sorting](../shaders/gpu-sorting.md).

## Ordered sets with frequent inserts

A hand B-tree with 31-key `int` array nodes is faster than `SortedSet<int>` and `SortedDictionary` for many inserts plus lookups, and for lookups alone, on Mono and IL2CPP (CoreCLR not measured). For few inserts: a sorted array, sorted once after a batch of changes.

## Priority queues

- **Default**: a binary heap in an array of structs with fixed capacity. A struct array heap beat BlueRaja's `FastPriorityQueue` and `StablePriorityQueue` on Mono and IL2CPP with incremental GC on (the default); CoreCLR not measured.
- **Small integer costs** (grid A*): a bucket queue, faster than a binary heap on every backend and in Burst, about 10x and more on IL2CPP and CoreCLR with 1,000 open entries whose priorities only grow by small steps.
- **Binary, not 4-ary**: a 4-ary heap was no faster than a binary one for random priorities at 64k entries on CoreCLR and IL2CPP (another implementation was faster), and slower on every backend with monotone (Dijkstra-like) priorities (1.1x on CoreCLR, 1.2x on IL2CPP).
- **Priorities that change**: Decrease-key with a position array beats duplicate inserts on random graphs (one or more decrease-keys per node); on grids they tie.
