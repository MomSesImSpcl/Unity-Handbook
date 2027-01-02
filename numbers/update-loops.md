# Numbers: update loops

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup: Unity 6000.7.1f1, Windows x64 release players, i7-5930K; mobile not measured.

## Projectiles and area damage

Mortar towers that each fire every 2 s, a shell flies 1.5 s and then hits every enemy around the impact. µs per frame on top of the same scene without towers, median of 5 runs, IL2CPP Master and CoreCLR, time advancing 1/60 s per frame. None allocates per frame. Three complete solutions, so small other differences between them are included.

| | IL2CPP, 60 towers and 400 enemies | CoreCLR, same | IL2CPP, 240 towers and 1,600 enemies | CoreCLR, same |
|---|---|---|---|---|
| `Update` per shell, pooled | 38 | 83 | 351 | 800 |
| One manager loop over a list of structs | 32 | 53 | 346 | 579 |
| The same, and one pass over the enemies for all impacts of a frame | 34 | 55 | 276 | 411 |

In frames where shells fly but none lands, the manager loop took 15 against 26 µs (IL2CPP) and 27 against 53 (CoreCLR) with 60 towers, 60 against 99 and 105 against 214 with 240. At 240 towers about two shells land per frame.
