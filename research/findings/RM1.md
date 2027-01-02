# RM1: switching points measured again in Unity 6.7 (CoreCLR and IL2CPP)

Status: complete (2027-01-02). Own measurement; no source rows. All results: [numbers/switching-points.md](../../numbers/switching-points.md).

- Setup: scratch project in 6000.7.1f1 with Burst 2.0.0, Collections 6.7.0 and Mathematics 1.4.0; two Windows x64 release players, CoreCLR (stripping Disabled) and IL2CPP Master with OptimizeSpeed (stripping Minimal, Incremental GC on); i7-5930K, Windows power plan High performance, no other load, 11 job workers.
- Method: per case three warm rounds of 200 ms, then 15 samples of about 1 ms, median; three player runs per backend, median of the three. Random picks and engine calls come from a second set of three runs, after a third tree form was added. Before timing, all forms of the picks, the text searches and the batched lookups were checked to return the same result.
- Evidence: E4 (timed in Windows x64 Release players).

## What differs from the earlier findings

- **Weighted picks** (V35, V36, V40): the shift mask `~((r - v) >> 31)` is as fast as the ternary on IL2CPP and 1.7-2x as fast on CoreCLR. Likely CoreCLR compiles the ternary to a branch: its time equals that of the `if` form. The machine code was not read.
- **Many needles** (E07, V03, V18): CoreCLR's `IndexOf` is 8-13x as fast as IL2CPP's, so the automaton pays from between 16 and 32 needles there, from about 4 on IL2CPP.
- **Prefetch** (G07, G11, V26): 4 lanes no longer gain from it. Over 256 MB neither batching nor prefetch helped the short test body: one query at a time already reached about 25 ns per read, the same as fully independent reads, so the core overlaps whole queries.
- **`TransformPoints`**: one point costs more through the span form (1.1x on IL2CPP, 3x on CoreCLR).

## Limits

- One desktop CPU with AVX2 and quad-channel memory. Job and DRAM figures move most on other machines.
- Micro-loops: figures move with code shape. The random operation sequence of the picks is 2,048 long and repeats; the `if` form in Burst still paid about one misprediction per two levels, so the predictor did not learn it.
- The native container reads use one loop form each. On CoreCLR the native indexers may inline differently in larger methods.
- Mono, ARM64, consoles and Web were not measured.
