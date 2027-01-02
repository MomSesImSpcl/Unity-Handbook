# Numbers: Burst, math, intrinsics

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Figures: Unity 6000.7.1f1, Burst 2.0.0, X64_SSE4 and AVX2 targets, jobs with `Run()` in Windows x64 Mono release players, i7-5930K (Haswell-E), unless stated; other CPUs, X64_SSE2 and Arm not timed. Findings without a figure come from earlier tests with Burst 2.0.0.

## How much Burst gains

The gain has no fixed factor (the common "10–100×" is an unmeasured rule of thumb): it depends on whether loops vectorize, on aliasing, on the IL2CPP settings it is compared against and on where it is measured (the Editor runs Mono with Burst safety checks On by default, so Editor ratios differ from player ratios), and branchy scalar code with random memory access gains far less. Unity's DOTS e-book example (a nearest-target search, 342.9 ms on Mono and 1.4 ms as a Burst-compiled job) is one historical Editor measurement of main-thread Mono code against a job, not a Burst-versus-Mono codegen ratio. State the baseline backend and re-measure per workload on the target backend.

## Calling from managed code

- Each call is an interop transition, so a small function can be slower than plain C#: pass a batch per call, never one element, and prefer jobs (in the Burst manual's sqrt kernel a plain `IJobParallelFor` beat a batched function pointer 1.26x and an unbatched one 1.93x).
- With `FunctionPointer<T>`, call `BurstCompiler.CompileFunctionPointer` once per method into a `static readonly` field (each call repeats reflection and, with Burst disabled, pins the delegate with a `GCHandle` that is never freed) and cache `Invoke` in a static field: each read creates a new delegate.

## Fields in array-of-struct loops

Rule: [which fields](../knowledge/coding/burst-vectorize.md#array-of-structs-which-fields). ns per record: 512 records (L1) and 4,096 records (L2); records of three `float3`, in the last two rows of a position and a velocity.

| Loop | X64_SSE4: `float3` / plain `float` / SoA | AVX2: `float3` / plain `float` / SoA |
| --- | --- | --- |
| length of one `float3` of three, L1 | 2.09 / 0.87 / 0.53 | 2.20 / 0.95 / 0.50 |
| the same, L2 | 2.08 / 1.41 / 0.52 | 2.02 / 1.00 / 0.51 |
| scale all 9 fields, L1 | 2.18 / 1.26 / 0.75 | 2.07 / 0.90 / 0.35 |
| `pos += vel * k`, L1 | 1.13 / 0.99 / 0.35 | 1.10 / 2.17 / 0.22 |
| the same, L2 | 1.19 / 1.12 / 0.62 | 1.35 / 2.18 / 0.46 |

- `Vector3` fields, timed only in the update: 0.93 and 1.12 ns on X64_SSE4, 2.16 and 2.19 ns on AVX2, like plain `float` fields.
- SoA comes first: store x, y and z as separate arrays or `float4` packs ([AoS to SoA](../knowledge/coding/data-layout.md#array-of-structs-or-one-array-per-field-aos-soa)).
- The in-place update vectorizes plain `float` or `Vector3` fields as interleaved groups on the AVX2 target only, the slow form.

## Aliasing bug

- Burst gives the raw pointer `noalias` in the copy of the helper compiled for that caller, the loop vectorizes without an overlap check, and overlapping inputs give a wrong result: a shift loop returned `0,0,1,2,3,...` instead of all zeros in a Windows x64 Mono player and in the Editor JIT with safety checks on and off, also when both pointers came in as parameters of the entry point (a `NativeArray` form was correct with Editor safety checks on).

## Loop tails

Rule: [order](../knowledge/coding/burst-vectorize.md#short-arrays-and-loop-tails). `o = a * k + b`, ns per call at 25 / 51 / 93 floats. Several AVX2 cases varied between runs; medians.

| Form | X64_SSE4 | AVX2 |
| --- | --- | --- |
| hand `float4` loop, scalar tail | 8.64 / 13.5 / 22.1 | 6.46 / 12.0 / 19.0 |
| hand `float4` loop, overlapping last `float4` | 5.99 / 10.1 / 21.2 | 5.63 / 10.2 / 19.3 |
| plain loop, vectorized by Burst | 4.66 / 9.12 / 14.7 | 4.63 / 6.42 / 9.41 |

## Math outside Burst

- Outside Burst `math` gains nothing over `Mathf`: its transcendentals and rounding call `System.Math` in double, `float4x4` products run scalar, and on Mono every `float3`/`float4` operator is a struct-returning call evaluated in double: a managed `pos += vel * dt` over 4,096 records took 23.8 ns per record with `float3`, 16.7 ns with `Vector3` and 7.3 ns with plain `float` fields. Prefer `math` in Burst code.
- **`System.Numerics` in Burst**: Burst AOT resolves the player's `System.Numerics` 4.0.0.0 class library, and `Vector2/3/4` and `Matrix4x4` compile to packed code: `Vector4` loops were instruction-identical to `float4` loops.

## Random numbers

IL2CPP and CoreCLR players, 100,000 values per run.

- `Unity.Mathematics.Random`: It is xorshift32: a zero state returns 0 forever (the Editor throws on a zero seed, players do not check), small consecutive seeds give near-zero first draws (hash the seed), and it fails BigCrush and PractRand; where quality matters use [NRandom](https://github.com/nuskey8/NRandom)'s `Xoshiro256StarStar` struct (1.3 ns in Burst, 2.0-2.2 managed, against 1.7-1.8).
- On CoreCLR `System.Random()` is faster without a seed (4.5 against 8.6 ns).

## Ladders that abort

- Test outside the loop, one loop per tier (dispatch at the Burst entry point): in Burst 2.0.0 a ladder in a loop can turn the whole method into `burst_abort`, silently; an X64_SSE4-only Mono player crashed, and so did a default-target non-development Mono player on an AVX2 CPU (one shape, 3 of 3 runs, exit code 0x80000003, "burst will now abort the Application"), so it is not limited to older CPUs.
- All aborted shapes had an unguarded lower tier holding a loop; not all such shapes aborted.
- An in-loop `else if (Sse2.IsSse2Supported)` is no fix: an AVX2, SSE2, Neon, plain C# ladder still aborted on ARM64; hoisted, every tested ladder compiled on all 7 x64/Arm targets (Inspector, Arm compile only).

## `math.any` guards

Keep cheap lane logic branch-free (`math.select`), but wrap a masked block in `if (math.any(mask))` when it costs clearly more per vector than a mispredict. ns per `float4`, `math.select` / `math.any` guard, data in random order:

| Block | X64_SSE4 | AVX2 |
| --- | --- | --- |
| 8 dependent square roots, half of the lanes on at random | 16.6 / 15.4 | 16.4 / 15.3 |
| the same, half of the whole vectors on at random | 16.6 / 8.85 | 16.4 / 8.28 |
| the same, all lanes on | 16.3 / 16.4 | 16.4 / 16.3 |
| `x * 1.5 + 2`, all lanes on | 1.34 / 1.43 | 1.31 / 1.37 |
| the same, half of the lanes on at random | 1.45 / 1.78 | 1.30 / 1.68 |
| the same, half of the whole vectors on at random | 1.64 / 5.71 | 1.30 / 4.86 |
