# Numbers: Entities (ECS)

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup unless stated: Windows x64 release players, i7-5930K (12 hardware threads); Entities 6.7.0 on Unity 6000.7.1f1.

## Entities, Arch and a hand-written job

Rule: [Entities or Arch](../knowledge/coding/ecs-ecosystem.md#entities-or-arch).

One step of `Pos += Vel * dt` on two `float3` components, scheduled in parallel and completed (Entities 6.7.0, Arch 3.2.0; Windows x64 release players, 6000.7.1f1, i7-5930K, 12 hardware threads), IL2CPP / CoreCLR:

| Variant | 10,000 entities | 100,000 | 1,000,000 |
|---|---|---|---|
| hand Burst `IJobParallelFor` over arrays | 7.0 / 6.7 µs | 29.5 / 33.8 µs | 0.81 / 0.85 ms |
| hand Burst `IJob.Run` over arrays, one thread | 11.7 / 11.5 µs | 126 / 124 µs | 2.07 / 2.28 ms |
| Entities `IJobEntity.ScheduleParallel` | 8.9 / 8.6 µs | 34.7 / 38.2 µs | 1.00 / 1.00 ms |
| Arch `InlineParallelQuery` | 10.6 / 11.5 µs | 43.3 / 42.1 µs | 0.90 / 0.91 ms |

Entities leads at 10,000 entities on both backends and at 100,000 on IL2CPP; against Arch the other three pairs are within noise.

- **Keep the job plain**: `[EntityIndexInQuery]` together with a per-entity `if` took up to 2x as long on IL2CPP (68.1 against 34.7 µs at 100,000).
- **One thread at 1,000,000 entities**: a managed loop over whole chunk spans led (Barrage 0.0.3: 2.6-2.7 ms against 4.0-4.1 ms for `IJobEntity.Run`): schedule in parallel at that size.
- **Structural changes** (per entity, at 10,000): Entities is fastest for batches (create 7.0-9.0 ns, add a tag by query 1.6 ns, [one by one](#structural-changes)); one-by-one add, remove and destroy are 1.4-2x faster in Arch on IL2CPP and 5.8-7.6x on CoreCLR.

## Structural changes

Rule: [structural changes](../knowledge/coding/ecs.md#structural-changes). ns per entity at 10,000 entities, IL2CPP / CoreCLR:

| Change | one call per entity | one call for all |
|---|---|---|
| create | 95 / 90 | 7.0 / 9.0 |
| add a tag | 399 / 330 | 1.6 / 1.6 (by query) |
| remove a tag | 323 / 381 | not measured |
| destroy | 247 / 273 | 13.6 / 14.0 (by query) |

## Spawning and destroying

Rule: [spawning and destroying](../knowledge/coding/ecs.md#spawning-destroying-command-buffers).

Figures: Windows x64 IL2CPP Master / CoreCLR release players, 6000.7.1f1, Entities 6.7.0, i7-5930K, one prefab, main thread, recording and playback included. 100,000 clones, each with two own values and one added tag (IL2CPP / CoreCLR):

| Route | ms |
|---|---|
| instantiate one, add the tag to it, `Instantiate(first, rest)`, Burst job writing values per chunk run | 4.7 / 5.1 |
| `EntityManager.Instantiate(prefab, array)`, `AddComponent(array)`, Burst job writing through `ComponentLookup` | 10.7 / 12.3 |
| command buffer with the array overloads, `SetComponent` per entity | 15.3 / 16.8 |
| command buffer, every command per entity | 76 / 78 |

- Destroying scattered entities: From about 10,000 entities sort the array by chunk and index in a Burst job first: 100,000 random ones took 36 / 38 ms, sort included, against 56 / 63 ms unsorted; at 1,000 it made no clear difference.

## Events

Rule: [events between systems](../knowledge/coding/ecs.md#events-between-systems).

- Measured with 20-byte events in Windows x64 IL2CPP Master and CoreCLR release players, 6000.7.1f1, i7-5930K; both backends rank alike.
- **About 100,000 events on the main thread or from parallel jobs**: a `NativeStream` from `WorldUpdateAllocator`, one index per batch: 259 / 246 µs from parallel jobs, 12x faster than `NativeList.ParallelWriter.AddNoResize` per event, which fights over one counter.
- **Few tiny events in jobs**: at 1,000, one single job beats parallel writing; at 10, stay on the main thread (0.15 against 5-6 µs for scheduling two jobs).

## Chunk culling

Rule: [cull chunks before entities](../knowledge/coding/ecs-chunks.md#cull-chunks-before-entities).

- **Cull chunks before entities**: with the bounds of its entities in a chunk component, testing the chunk first cut a Burst frustum job 2.6-3.0x where chunks were spatially tight (1,000,000 static AABBs, one thread: 14.2 to 4.7 ms) and cost about 10% more where entities were scattered over chunks (6000.7.1f1, i7-5930K; keeping bounds and order current not included).
