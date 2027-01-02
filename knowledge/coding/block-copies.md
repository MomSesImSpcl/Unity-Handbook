# Copy, clear or fill a large array or memory block fast: `Span.CopyTo`, `Array.Copy`, `Buffer.BlockCopy`, `Unsafe.CopyBlock`, `Clear`, `Fill`

For copies and clears in hot managed code, by size and backend (6000.7.1f1 Windows x64 players, IL2CPP Master and CoreCLR; Burst, ARM64, IL2CPP Release and arrays of references not measured; [numbers](../../numbers/coreclr-il2cpp.md#block-copies)). Mono is the backend of the Editor and of Mono players.

## Copy or clear an array (`int[]`)

- **CoreCLR**: no hand loop needed from 8 elements on. Copy with `Span<T>.CopyTo` or `Array.Copy`, fill with span `Fill` or `Array.Fill`, clear with span `Fill(0)` up to about 64 elements and `Clear()` or `Array.Clear` above. `Buffer.BlockCopy` has the highest fixed cost there (10 ns).
- **Few elements, other backends**: each call has a fixed cost. On IL2CPP span `CopyTo` and `Fill` still beat a hand loop from 8 elements on, and span `Fill(0)` was the fastest clear at 8 and 16. On Mono a hand loop beat every API for a few elements, for copies and clears.
- **From 256 elements**: every built-in copy beat a `for` loop, by at least 2.4x on CoreCLR and 4x on IL2CPP. On Mono they won for large arrays too.
- **Copy**: For disjoint copies use `Span<T>.CopyTo` or `Buffer.BlockCopy`: `Array.Copy` cost 1.5-2.9x them on IL2CPP up to 256 elements and more than them on Mono, nothing extra on CoreCLR; overlapping shifts cost the same through all three.
- **Clear**: span `Clear()`. It equalled `Array.Clear(a, 0, n)` on CoreCLR, was as fast or faster on IL2CPP from 256 elements, beat it at every size on Mono, and beat `Fill(0)` from 256 elements on IL2CPP and CoreCLR (at 65,536 both cost the same on CoreCLR), on Mono for large arrays. Below 256 elements on IL2CPP `Array.Clear` was up to 1.6x faster than span `Clear()`.
- Fill with span `Fill`, not `Array.Fill`: that is a checked loop no faster than a hand loop on IL2CPP and Mono. On CoreCLR both are equally fast, about 4-5x faster than a loop at 64 to 4,096 elements.

## Small blocks (16-64 B) through pointers or refs

- Assign a struct of that size through typed pointers or refs, or on IL2CPP and CoreCLR use a constant-size `Unsafe.CopyBlock`.
- **CoreCLR**: a 16 B struct assignment and `CopyBlock` cost the same (0.9 ns), and every form stayed below 3 ns at 64 B, where `Span<byte>.CopyTo` was the fastest (1.7 ns against 2.8).
- **Mono**: a struct-typed pointer copy was faster than `Unsafe.CopyBlock`, `Buffer.MemoryCopy` or `Span.CopyTo` at 16-64 B.
- **IL2CPP** (MSVC): constant-size `Unsafe.CopyBlock` and `InitBlock` up to 64 B compile to inline SSE moves and cost the same as a struct assignment. `Buffer.MemoryCopy`, `Span<byte>.CopyTo` and `Span<byte>.Clear` stay calls (the two copies took 4.5-12 ns at 16 and 64 B). Other C++ compilers may expand other sizes.

## Larger byte blocks

- **Mono**: clear with `Span<T>.Clear`, which uses native memset from 512 B; `Unsafe.InitBlock` is a managed 4-byte loop there.
- **IL2CPP**: constant-size `Unsafe.CopyBlock` and `InitBlock` call `memcpy`/`memset` from 512 B. `Span.Clear` has a step at 512 B: clearing 511 B took more than twice as long as 512 B.
- **CoreCLR**: `Span.Clear` and `InitBlock` cost the same at 4 KB, and there is no step at 512 B.
