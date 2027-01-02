# Memory access: random lookups, prefetch, index or reference, strides, buffer offsets, code cache

For loops that jump through memory instead of walking one array from start to end. Layout first: [data layout](data-layout.md). All figures are from 6000.7.1f1 Windows x64 players on a Haswell-E desktop CPU ([numbers](../../numbers/coreclr-il2cpp.md#links-strides-and-offsets)).

## Links between elements: index or reference

- An `int` index into a struct array beat a class reference past L2 on every backend: 1.7x on CoreCLR and 2.2x on IL2CPP in random order, 1.2x and 2.9x in allocation order. In L1 a class node is the faster link: a walk over 512 nodes took 2.3x as long by index on CoreCLR and 1.5x on IL2CPP; on Mono class nodes won there only in allocation order.
- Untimed on Apple, whose cores speed up reference chasing, not index walks.
- **Packed indices**: `ushort` was as fast as `int` on CoreCLR and IL2CPP or faster. A 24-bit index read with `Unsafe.ReadUnaligned<uint>` plus a mask cost about the same as an `int` index on IL2CPP and 1.5x on CoreCLR. On Mono it was slower than an `int` index, and three byte loads were cheaper.

## Many independent random lookups in Burst

For a frame that performs many independent random lookups (hash probes, tree descents, spatial-grid queries for many agents) over data beyond L2. Tested with Burst 2.0.0, AVX2, one thread, on tables of 128 KB to 256 MB ([numbers](../../numbers/switching-points.md#random-lookups-and-prefetch-in-burst)).

- **Batch independent lookups**: advance a batch of queries one step each per iteration, with per-lane state in local variables, instead of finishing one query before starting the next. The core overlaps independent misses; a dependent chain exposes each one.
- **Batch size**: 32 queries at a time were fastest up to 1 MB (about 6x against one at a time), 16 to 32 at 8 MB (2.2x). At 256 MB batching gained almost nothing (at most 1.08x): with a short loop body the core already overlaps whole queries by itself. A body with more work per step leaves it less to overlap and was not timed there.

## Prefetch in Burst

- **Default: leave prefetch out.** Exceptions, described below: batches of 8 lanes over a table up to 8 MB, independent lookups with a heavy body, a bare lookup body over a table far beyond the cache.
- **`Common.Prefetch`** in Burst (`Unity.Burst.Intrinsics`): `Common.Prefetch(pointer, ReadWrite, Locality)` compiles to `prefetcht0`/`t1`/`t2`/`nta` by locality on X64_SSE4 and AVX2 (the write hint gives the same instructions as a read, never `prefetchw`) and to `prfm` on ARM64; which cache level each hint fills differs by microarchitecture.
- **With batched lookups**: batch first, with 16 or 32 lanes and without prefetch. A prefetch of each lane's next address one round ahead made 8 lanes 1.2-1.5x faster up to 8 MB, but 16 or 32 lanes without it were faster still. With 16 lanes it gained only over 1 MB (1.14x), where 32 lanes without it were still faster. With 4 lanes it gained nothing, and at 256 MB it slowed every batch by 6-13%.
- **With independent lookups and a heavy body** (`acc += Mix(T[Idx[i]])`, a 12-step dependent body, prefetching `T + Idx[i + d]`): 1.9-2.1x faster at 8 MB (L3) with a distance `d` of 4 to 16, 1.13-1.15x at 256 MB (DRAM) with any `d` from 2 to 32. Start with 8. At 8 MB distance 1 gave only 1.3-1.4x, and 32 lost about 6-9% again.
- **With a bare lookup-and-add body**: `HighTemporalLocality` gained nothing at any distance. `NoTemporalLocality` gained 1.1x over a 256 MB table and about 1.05x over an 8 MB one, so leave prefetch out except for tables far beyond the cache.
- So prefetch paid only when the body left misses exposed, placed several iterations ahead. In other loop shapes leave it out: it can slow the code down. If you time one, keep a prefetch only when it gains.

## Power-of-two strides and row widths

- Pad power-of-two row widths and chunk strides that a loop walks across rows (down a column) when the touched lines fit L1 or L2. Such strides cost while the touched lines would fit a cache level: every 256th against every 257th `int` cost 2.0x on IL2CPP and 3.1x on CoreCLR over 32 KB of lines, 1.6x and 2.1x over 128 KB (32 KB L1D and 256 KB L2; [numbers](../../numbers/coreclr-il2cpp.md#links-strides-and-offsets)), and nothing past L2. They cost time on Mono too.
- Binary search over 2^20 elements was slower than over 2^20 + 123.

## Two buffers read and written in step

- Keep buffers read and written in step off small positive offsets: in a forward `dst[i] = f(src[i])` loop a destination 4-16 bytes after the source modulo 4 KB cost time on every backend (4K aliasing), about 28% on CoreCLR and IL2CPP at 8 bytes. Equal offsets and offsets of 64 bytes or more cost nothing; other loop shapes not timed ([numbers](../../numbers/coreclr-il2cpp.md#links-strides-and-offsets)).
- Unity's allocators (managed arrays on IL2CPP and Mono, not on CoreCLR) put equal-size buffers at equal offsets modulo 4 KB (managed arrays of 2-4 KB, `UnsafeUtility.Malloc`, `NativeArray` Persistent and Temp; not TempJob), so two whole buffers of equal size from one of these allocators, walked from index 0, are fine. A destination slice that starts 4-16 bytes further in than the source slice is not.

## Code cache

- Code must be loaded from memory when not cached. Calling a function from few places, ideally in one loop per frame, means it is loaded at most about once per frame instead of at scattered call sites, which eases instruction-cache and decoded-µop-cache pressure.
- Inlining and unrolling pull the other way: they remove calls and enable vectorization but grow the code. Forcing `[MethodImpl(AggressiveInlining)]` on a large helper called from several sites makes the copies compete for instruction cache; Burst already inlines small helpers itself. Which wins depends on the workload and the core.
- Many MonoBehaviours of one type work against this: [one loop per type](data-layout.md#struct-or-class).
