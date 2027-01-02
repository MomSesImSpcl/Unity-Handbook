# Array of structs, struct of arrays, blocks (AoS, SoA, AoSoA): which one per backend

For the layout of many equal elements in a hot loop. The short rules and the code: [data layout](data-layout.md#array-of-structs-or-one-array-per-field-aos-soa). The figures are from a particle update in 6000.7.1f1 Windows x64 players, one thread ([numbers](../../numbers/coreclr-il2cpp.md#aos-soa-and-blocks)). "Lean struct" is an array of a struct that holds only the hot fields, here 6 floats.

## Per backend and fields used

| The loop uses | Burst | IL2CPP | CoreCLR | Mono |
| --- | --- | --- | --- | --- |
| all 6 fields | SoA: 1.7x faster than a struct of six `float`s (24 B) at 1 million particles, 10x at 1,024 | 4,096 particles: lean struct, SoA is 1.25x slower (7 null and bounds checks per particle against 1); 2 million: both equal | 4,096 particles: both equal; 2 million: SoA 1.4x faster than the lean struct | lean struct: SoA is slower |
| 1 or 2 of 6 fields | SoA against the lean struct: 9-14x faster at 1 million particles, 8-14x at 1,024; against a 64-byte record 22-36x and 29-42x ([numbers](../../numbers/switching-points.md#aos-and-soa-in-burst)) | SoA against the lean struct: equal at 4,096 particles, where blocks of 4 walked through a pointer were faster for the update; at 2 million a one-field read 2.0x and a two-field update 2.3x faster | SoA against the lean struct: a one-field read equal at 4,096 particles and 1.8x faster at 2 million, a two-field update 1.2x and 3.2x | lean struct: SoA was never faster |

- **In short** (without CoreCLR, where SoA never lost by more than 5%): particles with 6 hot fields, one thread, Windows x64 players: in Burst SoA was faster than an array of structs, 1.7x or more for a pass over all fields and 8x or more for a pass over 1 or 2 fields. In managed loops, against a struct that holds only the hot fields, SoA was never faster for a pass over all fields; for a pass over 1 or 2 fields it was at most 2.3x faster on IL2CPP and never faster on Mono.
- Burst SoA needs x, y and z as separate `float` arrays (or blocks), not `Vector3[]` or `float3` arrays: SIMD across elements takes the same field of several elements per vector, and Burst kept loops over arrays of structs with `float3` or `float4` fields at one element per iteration. An array of structs must stay: [which fields](burst-vectorize.md#array-of-structs-which-fields).
- Mono and CoreCLR do not auto-vectorize; IL2CPP does only through clang (not MSVC), once null and bounds checks are gone.
- Without SIMD the gain comes from bytes that are not loaded and pointer hops that are gone, so a pass or random access that uses the whole record favors AoS.

## SoA arrays in Burst: job fields

- SoA arrays in a struct passed by `ref` to a static `[BurstCompile]` method get overlap checks for every array pair and vectorize only from 20-32 elements; as job fields they do not.

## Blocks (AoSoA)

- **Hybrid AoSoA** (blocks of 4 or 8 elements per field, `struct { float4 px, py, pz, vx, vy, vz; }` or `fixed float px[8]`) serves code that needs both SIMD width and random access to whole elements.
- **Burst**: both block forms were slower than SoA and ran at about the same speed, so `float4` blocks are enough ([machine code](../../numbers/data-layout.md#blocks)).
- **IL2CPP**: `fixed float[8]` blocks walked through a pointer were the fastest managed layout for a pass over all fields: 1.7x faster than the lean struct in cache, 1.3x beyond it (unsafe code). **CoreCLR**: they gained nothing (1.2x slower than the lean struct in cache, equal beyond it).
- Entities chunks hold SoA per component type within 16 KiB.

## Hot and cold fields

- The generalization of hot/cold separation: store hot fields (touched every frame) apart from cold ones (touched occasionally).
- The split pays mostly once the walked array leaves L2 ([numbers](../../numbers/coreclr-il2cpp.md#objects-references-and-virtual-calls)).
- **Parallel jobs on DRAM-sized data**: the split gained even more there. With 6 parallel Burst jobs SoA, the lean struct and blocks were about equally fast, while splitting off the cold fields still gained: once memory bandwidth binds, bytes per element decide.
