## Permanent instrumentation: ProfilerMarker

Mark hotspots in your own systems so the Profiler shows business names instead of one lump of `Update()`, at a cost that depends on the build (below):

```csharp
using Unity.Profiling;

static readonly ProfilerMarker s_SimMarker = new("Game.BattleSim");

void Update()
{
    using (s_SimMarker.Auto())
    {
        // code under measurement
    }
}
```

Paired with `ProfilerRecorder` you can read metrics at runtime (frame time, GC, DrawCalls) for water-level monitoring and automated performance tests. A recorder on `GC.Alloc` gives nanoseconds and a call count, never bytes ([bytes per frame](../coding/zero-gc-tiers.md#monitoring-in-players)). Script markers record only in the Editor and Development players; release players offer only the counters available there (filter `ProfilerRecorderHandle.GetAvailable` by `AvailabilityNonDevelopment`, for example `GC Used Memory`, `System Used Memory`), and a recorder that is not `Valid` reads 0 silently: check `Valid` first.

- In Development players each marker pair costs time even when idle (more on Mono than on IL2CPP), and more with a `ProfilerRecorder` attached or while recording; `Profiler.BeginSample(string)` costs more than a marker. Mark blocks of several microseconds to keep the marker's share small, and compare within one run: markers in hot, frequent calls add up and make marked code look costlier.
- Release players with the Release managed code variant drop `Begin`/`End`, but the `using (...Auto())` form above still costs time per pair. With the Instrumented variant a release player records nothing (no Profiler connection), yet pays for every pair.
- Metadata markers built on `ProfilerUnsafeUtility` (`CreateMarker` with a metadata count, `SetMarkerMetadata`, `BeginSampleWithMetadata`) cost more per pair than plain markers in Development players, idle and while recording; captures carry the value. In release players with the Release variant they cost next to nothing with the bodies under `#if ENABLE_PROFILER`; Instrumented ones pay for them and record nothing. Check `CreateMarker`'s result for zero before `SetMarkerMetadata`: non-development players return zero, and `SetMarkerMetadata` on it crashed Instrumented Mono and IL2CPP Master players at scene load. Profiling Core 1.0.3's `ProfilerMarker<T…>` and `ProfilerCounter<T>` constructors skip that check (guard with `#if DEVELOPMENT_BUILD || UNITY_EDITOR`); its markers cost the same in Development players.
- Profiling Core's `ProfilerMarker<T…>` keeps its parameter type in an instance field so it can be used in Burst code (package source read; not measured in Burst).
- Markers are the way to see a real allocation cost (GC.Alloc sample times are artificial) and to go deeper where [deep profiling](deep-profiling.md) is too slow; adding one and rebuilding often beats reaching the scene with deep profiling on.

Release-player and job timing with `ProfilerUnsafeUtility.Timestamp`: [Timestamp](profiler-timestamp.md).
