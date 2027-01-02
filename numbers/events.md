# Numbers: events

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup: Unity 6000.7.1f1, Windows x64 release players (IL2CPP is Master), i7-5930K, one thread.

## Publish and subscribe

Patterns A to D: [events](../knowledge/coding/timers-events.md#patterns-without-allocations).

- **The pick** (Mono and IL2CPP, `int` payload, 0 B per publish on every path): a cached `Action` when listeners rarely change, the fastest publish (IL2CPP 2.3 / 15.7 / 117 ns at 1 / 8 / 64 listeners) but 176-2,418 B per subscribe and unsubscribe; pattern A when listeners churn (19-49 ns and 0 B per subscribe and unsubscribe, publish 1.6-3x the `Action`).
- Bytes per listener subscribed and unsubscribed with a cached `Action`: 175 / 521 / 2,359 on Mono and 210 / 574 / 2,418 on IL2CPP at 1 / 8 / 64 listeners, 104-1,184 on CoreCLR.
- In the CoreCLR player pattern A also publishes faster than the `Action` at 8 and 64 listeners (9.4 and 80 against 21.7 and 154 ns).
- Library: [R3](../knowledge/coding/data-libraries.md#event-streams-r3) `Subject`, the fastest library publish on IL2CPP (4.6 / 33 / 288 ns) at 127 B per subscription; MessagePipe publishes faster on Mono and on CoreCLR at 8-64 listeners. The three R3 values are for 1, 8 and 64 listeners; the 490 ns in the next point are for 100 subscribers.
- **Commands that need ordering or interceptors**: VitalRouter 2.8.0 (MIT) is a command router, not a faster event bus: on IL2CPP a publish cost 99-124 ns at 0-10 subscribers against 1.8-39 ns for R3, and was faster only at 100 (362 against 490 ns).

## UnityEvent

- **`UnityEvent`**: with runtime listeners (`AddListener`) `UnityEvent<int>.Invoke` allocates nothing per call but cost 4-6.5x a cached `Action<int>` at 1, 8 and 64 listeners (21.6 against 3.3 ns on Mono, 11.2 against 2.3 ns on IL2CPP with one).
- One `AddListener` and one `RemoveListener`, each followed by an `Invoke` that rebuilds the list, allocate 381-652 B per listener on Mono, 431-683 B on IL2CPP and 200-428 B on CoreCLR at 1-64 listeners.
