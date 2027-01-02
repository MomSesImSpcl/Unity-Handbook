## Release-player timing: ProfilerUnsafeUtility.Timestamp

Markers and recorders: [permanent instrumentation](profiler-marker.md).

- `ProfilerUnsafeUtility.Timestamp` also times release players, on the main thread and in managed and Burst jobs: in Windows x64 Mono and IL2CPP Master players it returned real 100 ns ticks, agreed with `Stopwatch` and was the cheaper read. Convert it with `TimestampToNanosecondsConversionRatio`, and never subtract a `Timestamp` from a `Stopwatch` value: IL2CPP's `Stopwatch` reads the same clock, but Mono's counts from process start and `Timestamp` from boot. To time a job over frames, store it at `Schedule`, read it when `IsCompleted` turns true: that adds a start and a poll delay to the in-job time, so use it for jobs of milliseconds, not microseconds.
