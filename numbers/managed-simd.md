# Numbers: SIMD without Burst

Measurements behind [SIMD without Burst](../knowledge/coding/managed-simd.md), for doubts about a rule. You do not need them to apply it.

## Vector types

- Hand-written `Vector<T>` vectorizes only in the CoreCLR player ([measured](../knowledge/coding/coreclr-player.md#speed)): on Mono and IL2CPP it is a 16-byte software type (`IsHardwareAccelerated` false), and a library whose `Vector<T>` path skips that check runs slower than its scalar path (a `Vector<float>` sum took 7.39 ns per element on Mono and 4.89 on IL2CPP against 4.31 and 0.86 for a scalar loop; 6000.7.1f1, i7-5930K).
