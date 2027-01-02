# Numbers: loops, `Vector3`, branches: what the compilers do

Details behind the rules, for doubts about a rule. You do not need them to apply it. Timings of loops: [CoreCLR against IL2CPP](coreclr-il2cpp.md#iteration).

## `Vector3` operators

Rule: [`Vector3` operators](../knowledge/coding/managed-loops.md#vector3-operators).

- Unity's Mono inlines the `AggressiveInlining` operators but keeps the struct temporaries the inliner creates.
- il2cpp copies the operators into the caller's generated C++ as force-inline functions, so IL2CPP Master and Release both inline them and MSVC removes the temporaries. Per-component writes index the array again for each `a[i].x`: 6 bounds checks per element against 2.

## Branches

Rules: [branches](../knowledge/coding/branches.md).

- **Predictors per core**: Apple Firestorm and first-generation Qualcomm Oryon predict with about 44K- and 40K-entry TAGE tables and the last 100 taken branches of path history, against about 6K entries on Skylake, so misprediction rates measured on an M-series Mac or a Snapdragon X laptop understate an Intel desktop's (simulated MPKI over 20% higher on Skylake): measure branch-heavy systems on the target with the smallest predictor. A mispredict costs 11-18 cycles on AMD Zen 1 to 5. Code placement alone moved a branchy binary search 2-7% on Oryon, Cascade Lake and Firestorm, so differences of that size in branchy code are unproven until they survive a rebuild with shifted code.

Test notes on branchless code and on arm order:

```csharp
// Unity's Mono x64 if-converts only a diamond whose arms are single integer instructions (float selects and
// multi-instruction arms stay branches; ARM64 Mono never emits a conditional select). Burst, clang and MSVC
// (IL2CPP) already turn a ternary into a conditional move or andps, though Burst's x86 backend turns most
// branchless lower-bound shapes back into a branch. So on Mono bit-mask forms of abs, min, max and sign pay
// only with unpredictable data. A conditional move is not always faster: in a Windows x64 IL2CPP Master player
// MSVC put the range check (uint)(x - 'a') <= 25u as a cmov into the loop-carried counter chain.

// 2. Arm order: Mono and IL2CPP have no layout hint, and C# arm order is not a portable one. IL2CPP
//    (MSVC, Master and Release) puts the last-written arm (the else, the code after a guard's return, a
//    chain's final else) on the fall-through path, Mono the first arm; the body of an if without else
//    falls through on both (Windows x64 machine code). Arm order hardly moved the time, with no sign that
//    holds across Mono, IL2CPP Master and Release, so order arms for readability.
```
