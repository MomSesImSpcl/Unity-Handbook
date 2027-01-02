# Numbers: GCHandle, weak references, pinning

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Figures: Unity 6000.7.1f1 Windows x64 players, i7-5930K. Rules: [GCHandle](../knowledge/coding/gchandle.md).

## Handles and weak references

- **`GCHandle` and weak references** (Mono and IL2CPP; Burst and ARM64 not measured): a strong (Normal or Pinned) `GCHandle.Target` is an inline load or store with no lock on both backends; a set is dearer than a get, above all under Incremental GC.
- Weak handles take a lock: a weak get cost 70 ns on Mono and 34 ns on IL2CPP Master, `WeakReference.Target` 72 and 40 ns; a weak set is dearer than a get.
- `ConditionalWeakTable` locks on every lookup (a hit 61 ns on Mono and 111 ns on IL2CPP, against 37 and 24 ns for a `Dictionary`).

## Pinning

- A pinned handle (alloc, address, free) of a 1,024-int array cost 86-113 ns on Mono and IL2CPP, where the old calls cost 59-102 ns, and 39 ns in the CoreCLR player; `fixed` cost about 1 ns on every backend (release players, CoreCLR stripping Disabled).
