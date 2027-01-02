# Numbers: inlining, virtual calls, throw helpers

Measurements behind [method calls](../knowledge/coding/method-calls.md), for doubts about a rule. You do not need them to apply it. Each entry names its setup.

## Call cost

- The cost of calling a small function is mostly not the `call` itself (an empty, predicted call and return costs about 3.3 cycles on Haswell and 4.25 on Sandy Bridge to Ivy Bridge in native x86 timings, and those cores keep at most 14-15 calls in flight, so a non-inlined call every 13 or fewer instructions can cap overlap in miss-bound loops; inferred, not measured in Unity) — it's that the call **blocks cross-function optimization** (register allocation, bounds check elimination, and constant propagation all stop at the function boundary).

## Math calls on Mono

- **Math calls that never inline on Mono**: `MathF.*` and float overloads such as `Math.Abs(float)` are icalls behind a managed-to-native wrapper (`Mathf.Abs` about 19 ns on 6000.7.1f1, i7-5930K); `Mathf`'s trig wrappers call icalls and `Mathf` has no `AggressiveInlining`; many UnityEngine math methods (`Quaternion.Euler`, `Slerp`, `LookRotation`, `Matrix4x4.inverse`, `TRS`, `Bounds.Contains` and others) are native calls.

## Stores into arrays of a sealed class

Timings: [reference stores](coreclr-il2cpp.md#reference-stores). Test notes on `sealed`:

```csharp
// 1. Non-virtual targets: `sealed` does not make override calls direct on IL2CPP or Mono (Roslyn emits the
//    base method's token and both backends decide from it; MSVC /LTCG in Windows Master builds does not
//    devirtualize either); it turns an IL2CPP type test against the class into one pointer compare, and
//    IL2CPP emits no store check for reference stores into an array of a sealed class. With Incremental GC on
//    the write barrier comes on top. On Mono sealing makes the store check cheaper, not free.
```

## Throw helpers

- On IL2CPP the inline throw is already a cold block after the return; a `NoInlining` helper in the same class shrinks the function, but one in another assembly adds register saves and loop reloads unless the build uses full LTO; ThinLTO (Android Master default) does not help.
- Windows x64 (MSVC 14.52): Master (`/LTCG`) gives the cross-assembly helper the same loop as a same-class one (known not to return); Release (no `/GL`) keeps it as a call in the loop's slow path followed by a second bounds compare.

Test notes on a helper in another assembly:

```csharp
//    A NoInlining helper helps only when the C++ compiler sees it never returns (same generated .cpp file,
//    full LTO, or MSVC /LTCG in Windows Master builds). A helper in another assembly makes the calling loop
//    save callee-saved registers and reload memory each iteration (ARM64, -O2),
//    and Android Master's default ThinLTO does not fix that; in a Windows Release build (no /GL) it stays a
//    call in the loop's slow path with a second bounds compare, while Windows Master gives it the same loop
//    as a same-class helper. Keep rare non-throwing calls out of hot loops.
```
