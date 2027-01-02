# Numbers: LINQ calls, predicate methods of `List<T>`

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Setup: Windows x64 players. Boxing, struct parameters, reference stores, finalizers and async methods: [CoreCLR against IL2CPP](coreclr-il2cpp.md).

## LINQ calls

Rule: [LINQ and `foreach`](../knowledge/coding/linq-foreach.md).

- Mono and IL2CPP ship the pre-.NET 5 System.Linq. On sources held as `IEnumerable<int>`, `Count()`, `First()`, `Last()` and `ElementAt()` take the `ICollection<T>`/`IList<T>` path and allocate nothing on a `List<int>` and an `int[]` (`Count()` also on a `HashSet<int>`); `Any()` allocates one enumerator per call on a non-empty collection (49 B on a `List<int>` in a 6000.7.1f1 Mono player; 0 B on an empty array), so replacing it with `Count`/`Length` is a real fix (Roslynator RCS1080, off by default); `Any(p)`, `First(p)` and `Count(p)` allocate one enumerator per call and `Where(p).Any()/First()/Count()` one iterator.

## Predicate methods of `List<T>`

Rule: [where a predicate stays](../knowledge/coding/linq-foreach.md#where-a-predicate-stays).

- In 6000.7.1f1 Windows x64 players (i7-5930K) `TrueForAll` and `Find` ran 3.6-11.5x faster than `All(p)` and `FirstOrDefault(p)`, which allocated a 33-41 B enumerator per call, and matched a hand loop on IL2CPP; on Mono they beat it, as the `List<T>` indexer checks version and bounds.
