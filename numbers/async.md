# Numbers: async methods, UniTask, Awaitable

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup: Unity 6000.7.1f1, Windows x64 release players (IL2CPP is Master), UniTask 2.5.11, i7-5930K.

## UniTask against Awaitable

- UniTask was 25-36x faster than `Awaitable` per synchronous completion and 3x per suspend-resume on Mono and IL2CPP; on CoreCLR 30x and 6x.
- UniTask is the pick: a synchronous completion costs 33 / 39 / 11 ns against 832 / 1,412 / 338 ns with `Awaitable` (Mono / IL2CPP / CoreCLR); `Awaitable` allocates less per dropped result (111 / 111 / 96 against 238 / 406 / 160 B) and nothing per same-frame resume, where UniTask allocates 421 B on IL2CPP ([coroutines and async](../knowledge/coding/async-threads.md)).
- UniTask's 33 injected PlayerLoop systems cost 10.6 / 9.9 / 6.3 µs per idle frame.

## Waits per frame

1,000 loops that each wait once per frame, and 1,000 pending waits of one hour; µs per frame above an idle frame, 0 B everywhere.

| 1,000 of them | Mono | IL2CPP | CoreCLR |
| --- | --- | --- | --- |
| `UniTask.Yield` | 84 | 118 | 21 |
| `UniTask.NextFrame` | 368 | 374 | 110 |
| coroutine `yield return null` | 430 | 340 | 415 |
| `Awaitable.NextFrameAsync` | 829 | 1,520 | 437 |
| pending `UniTask.Delay` | 42 | 17 | 21 |
| pending `Awaitable.WaitForSecondsAsync` | 3 (noise) | 0 | 0.1 |

## Exceptions in await chains

Each level cost 14.8 µs on Mono and 24.6 µs on IL2CPP with `Task`, 9.3 and 29.4 µs with `Awaitable`; a 20-deep failing chain 0.19-0.58 ms.
