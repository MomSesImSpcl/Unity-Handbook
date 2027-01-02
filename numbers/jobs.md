# Numbers: job workers, Transforms, procedural meshes

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup unless stated: Unity 6000.7.1f1, Burst 2.0.0, Windows x64 release players, i7-5930K.

## Workers and scaling

- By default the job system keeps one worker thread per logical processor minus one (12 logical processors, 6 cores with SMT: 11 workers in release players on Windows x64; other platforms and big.LITTLE not checked).
- Threads share memory bandwidth: a task that splits across 10 threads rarely runs 10x faster; the e-book suggests 5-7x as more realistic, depending on the case.

## Transforms

Figures: 10,000 root Transforms (no renderers, no hierarchy) given a new position each frame, 6000.7.1f1 Windows x64 Release players (IL2CPP Master and Mono), Burst 2.0.0, i7-5930K; 0 B per frame in every variant. Deep hierarchies and rotations were not measured.

- **`IJobParallelForTransform` over a `TransformAccessArray`**: 0.42-0.43 ms on both backends. A plain main-thread loop over a `Transform[]` tied it on IL2CPP (0.42 ms) and took twice as long on Mono (0.84 ms); copying positions to a `NativeArray`, a Burst loop and copying back cost 0.60 ms on IL2CPP and 0.88 ms on Mono.
- **`TransformHandle`** (`GetTransformHandle`): no faster. A Burst loop over handles on the main thread was the slowest variant on IL2CPP (0.89 ms) and tied the managed loops on Mono (0.88 ms), likely because each get and set is still a native call. Use it to keep transforms in native containers for Burst-only code, not for speed.

## Procedural meshes

**Procedural meshes** (1,000,000 vertices, position and normal; 6000.7.1f1 IL2CPP Master, i7-5930K, GTX 1080 Ti, D3D12; same order on CoreCLR and at 160,000):

- **Built once**: `Mesh.AllocateWritableMeshData`, a Burst job, `Mesh.ApplyAndDisposeWritableMeshData`: 6.0 ms, against 10.6 ms for a Burst job plus `SetVertexBufferData` and 84 ms plus 48 MB of garbage for `Vector3[]` arrays.
- **Deformed every frame**: a compute shader writing the mesh's own vertex buffer (`vertexBufferTarget |= GraphicsBuffer.Target.Raw`, one cached `GetVertexBuffer()`): 0.27 ms per frame. Where the CPU needs the result (collision, gameplay) or compute is missing: Burst plus `SetVertexBufferData` (8.6 ms), not a MeshData rebuild (10.7 ms: it replaces the whole mesh, indices included).
