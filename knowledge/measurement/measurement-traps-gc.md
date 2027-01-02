## GC measurement traps

Other traps: [common measurement traps](measurement-traps.md), [more measurement traps](measurement-traps-more.md).

| Trap | Symptom | Avoidance |
|------|------|------|
| GC measured in the Editor | Editor scripts run in Mono's "Unity Child Domain", where every object that holds a reference is scanned conservatively, word by word: a `long` field holding an address kept dead arrays alive in the Editor but not in a Mono player, and marking live objects takes longer in a child domain than in the root domain | Measure GC retention and mark time in a player (a Development Build for the Profiler): Mono players run in the root domain with precise bitmaps, and IL2CPP always uses its descriptors |
| Heap counters as allocation measurements | `GC.GetTotalMemory(false)`, `Profiler.GetMonoUsedSizeLong` and used-heap counters move in whole 4 KB blocks and miss allocations that refill slots freed by a collection (Mono and IL2CPP) | Count allocations with the Profiler's `GC.Alloc` samples or the development player's "GC Allocated In Frame" counter; read the used heap only for trends and leaks, at the same point after a full collection |
| Counting collections under Incremental GC | `MONO_LOG_MASK=gc` logs only stop-the-world collections, while `GC.CollectionCount` counts every incremental cycle | Time incremental work with the Profiler's GC markers or frame timing; never compare `GC.CollectionCount` between incremental and non-incremental runs |
