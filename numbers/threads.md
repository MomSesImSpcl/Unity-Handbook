# Numbers: locks and atomics under contention

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup: Unity 6000.7.1f1, Windows x64 release players (IL2CPP is Master), i7-5930K (6 cores, 12 threads).

## Locks

Threads that all enter the same lock for a very short section, ns per operation at 1 / 2 / 6 / 12 threads:

| | Mono | IL2CPP | CoreCLR |
| --- | --- | --- | --- |
| `lock` | 64 / 149 / 246 / 267 | 99 / 267 / 345 / 301 | 23 / 40 / 65 / 53 |
| `SpinLock` | 62 / 38 / 45 / 60 | 131 / 97 / 122 / 198 | 15 / 23 / 86 / 164 |
| `Interlocked.Increment` | 10 / 21 / 17 / 21 | 11 / 14 / 17 / 18 | 8 / 16 / 19 / 22 |

## Volatile and Interlocked

On IL2CPP every volatile access carries a full fence, on Windows x64 a locked instruction. One thread, ns per operation: `Volatile.Write` 5.76 on IL2CPP and 1.04 on CoreCLR, `Interlocked.Increment` 5.84 and 5.99 ([with more threads](coreclr-il2cpp.md#false-sharing)).
