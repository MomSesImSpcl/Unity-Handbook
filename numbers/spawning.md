# Numbers: object pools

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup: Unity 6000.7.1f1, Windows x64 IL2CPP Master player, i7-5930K.

## Object pool

Rule: [example](../knowledge/coding/spawning.md#example-a-pool-with-unityenginepool).

- **The pick, measured**: `ObjectPool<T>` and a hand `Stack<T>` tie at 19-40 ns per get and release.
- For GameObjects `SetActive` over the hierarchy decides (0.65 µs with 1 child, 1.1 µs with 10, 5.4 µs with 100), so keep pooled hierarchies small instead of tuning the pool.
