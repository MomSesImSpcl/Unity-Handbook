# Numbers: AoS, SoA and blocks in Burst: what the compilers do

Details behind [AoS, SoA, AoSoA](../knowledge/coding/aos-soa.md), for doubts about a rule. You do not need them to apply it. Timings in managed code: [CoreCLR against IL2CPP](coreclr-il2cpp.md#aos-soa-and-blocks).

## Blocks

Rule: [blocks (AoSoA)](../knowledge/coding/aos-soa.md#blocks-aosoa).

- Burst 2.0.0 machine code (X64_SSE2, X64_SSE4, AVX2, ARMV8A): `fixed float[8]` blocks unroll to one 256-bit op per field on AVX2, `float4` blocks stay 128-bit (also on AVX2), AoS `float3` stays one element per iteration on every target.

## SIMD across elements

- SIMD across elements needs the same field of several elements per vector (per-component `float` arrays or AoSoA blocks, not `Vector3[]`). Mono does not auto-vectorize; IL2CPP only through clang (not MSVC) once null and bounds checks are gone.
- Burst vectorized x, y, z `float` arrays 8 per iteration on AVX2 and kept `float3` and `float4` AoS loops at one element per iteration. Plain-`float` AoS loops that read 3 fields into one output, or scale all fields, vectorized on X64_SSE4 and AVX2. Loops that update two 3-`float` groups in place, over plain `float` or `Vector3` fields, form interleaved groups on AVX2 only (not X64_SSE4), which is slower than `float3`.
