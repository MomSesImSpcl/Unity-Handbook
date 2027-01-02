# Numbers: bit operations: what IL2CPP emits

Details behind [bit operations](../knowledge/coding/bit-operations.md), for doubts about a rule. You do not need them to apply it. Timings: [CoreCLR against IL2CPP](coreclr-il2cpp.md#bit-operations).

## Bit functions

- IL2CPP Master and Release on Windows x64 inline `math.lzcnt` and `math.countbits` and emit no `lzcnt`, `bsr` or `popcnt` (SSE2 baseline); Release still calls `math.tzcnt(ulong)` out of line.
