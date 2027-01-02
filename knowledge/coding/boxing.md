# Boxing in detail: struct keys, enums, interface casts in generic code

When a struct, enum or number becomes an `object` or an interface: struct keys in `Dictionary` and `HashSet`, `Contains`, `IndexOf`, `EqualityComparer<T>.Default`, `is` tests in generic methods. Also how to find boxing in existing code. The usual cases, with code: [zero garbage](garbage.md#boxing).

## Structs as keys: default equality

- A struct without its own `Equals`/`GetHashCode` used as a key (`Dictionary`, `HashSet`, `Contains`, `IndexOf`, `EqualityComparer<T>.Default`) takes the slow `ValueType` path on every backend: 30-2,400 ns and 0-176 B per `Equals`/`GetHashCode` call on IL2CPP and Mono (Unity 6.6 x64 players), 14-110 ns and 24-200 B on CoreCLR ([numbers](../../numbers/coreclr-il2cpp.md#boxing-and-generic-code)), against 1-23 ns and 0 B with `IEquatable<T>`. IL2CPP boxes the argument, Mono and CoreCLR receiver and argument; fields other than `int` (`long`, `float`, enums, nested structs) come back boxed in a new `object[]` on IL2CPP and Mono.
- **Equal hashes**: on IL2CPP and Mono the hash XORs all fields, so swapped or equal values collide, and dictionary hits ran at least 100 times slower. On IL2CPP the hash is a per-type constant XOR the fields, so an `(x, y)` key on a 256 x 256 grid has only 256 distinct hashes ([numbers](../../numbers/garbage.md#default-struct-equality)). On CoreCLR a struct of two `int`s hashed without a collision on that grid, but an `int` plus a `long` (padding between the fields) gave only 256 distinct values there too.
- The hash seed is a runtime address: never persist it.
- Fix: `IEquatable<T>`, `Equals(object)` and a mixing `GetHashCode` (`System.HashCode.Combine`). Hashes for grid coordinates: [sparse data](data-layout.md#grids-2d-arrays-and-sparse-data).
- In `Dictionary` a struct key without `IEquatable<T>` boxes the argument per hash-matching entry (hashing bypasses the comparer); a key with only `Equals(object)` boxes per compared entry.

## Enums

- As dictionary keys and in `EqualityComparer<TEnum>.Default` enums do not box (Unity 6.6 and 6.7; IL2CPP, CoreCLR and Mono): no custom comparer.
- `Equals((object)f)` and `CompareTo(f)` box the enum; on Mono also `HasFlag` with a non-constant argument, and `ToString` ([enum text](enum-text.md)). On CoreCLR `HasFlag` does not box, while `CompareTo` and `ToString` do. Test flags with `(f & F) != 0`.

## Generic value cast to an interface

`value is IFoo f` or `(IFoo)(object)value` (IL `box !T`, then `isinst` or `castclass`) allocates on every call on IL2CPP and Mono, even when `T` is a struct (a struct-functor LINQ library: 32-64 B and 99-226 ns per element). CoreCLR removed the box in a generic method with a struct `T`, which then cost as much as a constrained call. A bare `value is IFoo` with no binding does not box in IL2CPP value-type instantiations: it folds to a constant (6.6 and 6.7). Call through a constrained type parameter instead (`where TFunc : struct, IFunc<T>`): no box. `if (typeof(T) == typeof(int)) { int v = (int)(object)value; }` is folded and does not box.

## Signs of boxing in existing code

**Boxing signs**: CPU traces show `Box(...)` calls; IL shows the `box` instruction. Compilers and IDEs do not warn unless an allocation analyzer is installed: PerformanceSensitiveAnalyzers (HAA rules) report boxing and other allocations in Unity 6.6's compile inside members marked `[PerformanceSensitive]` ([analyzer severity](allocation-analyzers.md)).
