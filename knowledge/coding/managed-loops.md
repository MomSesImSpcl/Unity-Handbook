# Managed loops on Mono and IL2CPP: bounds checks, spans, unrolling, accumulators, `Vector3`

For the hottest loops that stay plain C#. First the rules in [loops](loops.md); numeric loops that can move belong in [Burst](burst-jobs.md). The timed figures are from 6000.7.1f1 Windows x64 players; other IL2CPP targets were not built unless named ([numbers](../../numbers/coreclr-il2cpp.md#loop-transforms)).

## What each compiler does with a loop

- **Burst** hoists invariant arithmetic and splits a loop per invariant `bool` or `switch` mode test (unswitching).
- **Mono**: Unity's Mono applies no loop transforms. On Mono and IL2CPP hoist invariant work into locals by hand ([locals](loops.md#before-the-loop-copy-values-into-locals)).
- **IL2CPP** gets loop transforms from the platform C++ compiler: MSVC leaves a loop rolled and unswitched while its body keeps il2cpp's bounds or null checks (default `T[]` and `Span` indexer loops) or stores per element. With no check left (raw pointers, `[Il2CppSetOption]` checks off) it unrolls `int` reductions 2x with two accumulators and `float` reductions 4-8x into one serial accumulator, fully unrolls a constant 8-trip loop and unswitches an invariant `bool` test (not a `switch`), with no vector instructions.

## Bounds checks

Every index into a managed array implies a compare and a branch to a throw (on IL2CPP one unsigned compare, `(uint)i >= (uint)arr.Length`, which also catches negative indexes). CoreCLR's JIT can eliminate it in shapes it can **prove safe** ([.NET and the CoreCLR player](#net-and-the-coreclr-player)); Unity's Mono and IL2CPP differ:

- **Unity's Mono (x64)** removes no bounds check: every element keeps its check, and instance fields, statics, a field-held array and its `Length` are reloaded every iteration; a `try` around the loop moves the accumulator to the stack. Copy field-held arrays and `Length` into locals before hot loops.
- **Without the check**: on Mono only `fixed` or other pointers avoid it: `fixed` over `int[]` beat `for` 1.4-1.5x on Mono and 1.9-2.4x on IL2CPP (6000.7.1f1, i7-5930K); a `ref` walk (`Unsafe.Add`) matched it only on IL2CPP and never paid on class arrays. On IL2CPP `[Il2CppSetOption(Option.ArrayBoundsChecks, false)]` on a narrow hot method or class drops the array checks, not those in `List<T>` or spans; copy `Il2CppSetOptionAttribute.cs` from the IL2CPP install directory into the project first. Every index must be proven safe outside the method: one out of range then corrupts memory instead of throwing ([IL2CPP check stripping](il2cpp-checks.md)). Pointers are [the last resort](unsafe.md).
- **IL2CPP on Windows**: IL2CPP generates its own checks and the C++ compiler decides: MSVC 14.52 (Windows x64 Release) removes none; in read loops it hoists the field, null test and `Length` and folds the check into the loop compare, while store loops reload a field array and `Length` every iteration.
- **IL2CPP on Android**: NDK clang removes the check only in simple read loops and vectorizes them only at `-O2` without LTO or with full LTO, not in Android Release (`-Os`) or Master (ThinLTO) builds. In those Android builds (ARM64, NDK clang 18.0.3, generated code read, not timed) a store loop over an array stays scalar with its bounds check and a `Length` reload every iteration, because under `-fno-strict-aliasing` the store may change the length; a `Span<T>` store loop gets full-width stores (or a `memset` call) only in Master, Release turns every `Span<T>` and `fixed` store loop into masked per-lane scalar stores, and a `fixed` zero loop stores 8 bytes per iteration in Master.
- Jagged against flat arrays: [array shapes](data-layout.md#grids-2d-arrays-and-sparse-data); `List<T>`: [arrays, lists and spans](loops.md#arrays-lists-and-spans).

### .NET and the CoreCLR player

```csharp
// ✓ Eliminable on CoreCLR (RyuJIT): a forward for over 0..Length that doesn't reassign arr inside the loop
for (int i = 0; i < arr.Length; i++) sum += arr[i];

// ✗ Not eliminable (checked on every access):
for (int i = 0; i < count; i++) sum += arr[i];        // the JIT can't prove the relation between count and arr.Length
for (int i = arr.Length - 1; i >= 0; i--) …           // reverse (newer JITs handle some cases — don't bet on it)
sum += arr[i] + arr[i + 1];                            // compound indexing

// CoreCLR fix: slice a Span first to fix the range, then iterate in the standard shape (Unity: spans below)
var s = arr.AsSpan(0, count);
for (int i = 0; i < s.Length; i++) sum += s[i];
```

## Spans

- **Mono**: slicing a span first removes no check there: a span index loop was slower than an array loop in every loop shape tried, so prefer the array or pointers in Mono-only hot loops.
- On IL2CPP span indexing is the inline `il2cpp_span_get_item` helper (one unsigned compare). An `int` sum over a span was 1.4x faster than over an array in a Master player ([numbers](../../numbers/coreclr-il2cpp.md#iteration)); in Release both cost the same. `[Il2CppSetOption(Option.ArrayBoundsChecks, false)]` does not remove it (identical Master and Release machine code), so a check-free IL2CPP loop needs the backing array under that attribute, or a pointer. Read on MSVC (Windows x64) only.
- Over a span use `foreach`: faster than an index loop on Mono, equally fast on IL2CPP and CoreCLR: [arrays, lists and spans](loops.md#arrays-lists-and-spans).

## One loop per mode

- **Unswitching**: where a mode test in a hot loop matters, write one loop per mode ([numbers](../../numbers/coreclr-il2cpp.md#loop-transforms)).
- On bounds-checked loops it ran 2x faster on IL2CPP and 1.2x on CoreCLR with an `int` add body, 1.14x and 1.25x with a square-and-add body; on Mono it was faster with both.
- Unchecked IL2CPP loops still gain with reduction bodies or `switch` tests, not store bodies, and most with a 4-way `switch`.

## Unrolling

- Not by default. A 4x hand unroll of an `int` sum gained 1.15x on IL2CPP and 1.25x on CoreCLR (1.2x and 1.5x with four accumulators), and a little on Mono too. For a store loop it gained on IL2CPP and nothing on Mono, so it depends on the body ([numbers](../../numbers/coreclr-il2cpp.md#loop-transforms)).
- In unchecked IL2CPP loops on Windows a hand unroll gains little for `int` reductions over MSVC's own 2x unroll, but more for `float` reductions with 2 and 4 accumulators (MSVC never splits an accumulator).
- Keep hot loop bodies within the micro-op cache (about 1.5K to 6K ops depending on core, halved under SMT).

## Several accumulators

- One accumulator is one loop-carried chain, and neither Mono nor IL2CPP vectorized or reassociated a `float` sum. Use several scalar accumulators and combine them pairwise after the loop ([numbers](../../numbers/coreclr-il2cpp.md#loop-transforms)): 2 ran it about 2x faster on IL2CPP and CoreCLR, 4 ran it 2.5x and 3x faster; both gained on Mono too. 8 gained nothing over 4 on IL2CPP with bounds checks and little on Mono.
- The last bits of the result change with the accumulator count.

## `Vector3` operators

For loops with `Vector3` arithmetic per element (Windows x64 players; [numbers](../../numbers/coreclr-il2cpp.md#division-and-vector3), [what the compilers do](../../numbers/loops.md#vector3-operators)).

- **Code that runs on both backends**: the constructor from a local copy, `var v = a[i]; b[i] = new Vector3(v.x * 5f, v.y * 5f, v.z * 5f);`. It was about 1.2x faster than the operators on IL2CPP Master, faster in Release too, and the only form not slower than the operators on either backend, except a single multiply on Mono.
- **Mono-only loops**: per-component writes (`b[i].x = a[i].x * 5f;` ...) were faster than the operators, most for a chain, because Mono inlines the `AggressiveInlining` operators but keeps the struct temporaries the inliner creates. On IL2CPP they were slower than the operators (1.3x for one multiply): each `a[i].x` indexes the array again.
- **Rounding**: expanding a chain into one expression changed the last bits of some results on Mono.
- Expand by hand only in hot loops, or move those loops to Burst with `float3`.
