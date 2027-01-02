# `Span<T>`, `ReadOnlySpan<T>`, `Memory<T>`: slice, parse and format without copies

Every API that works on a contiguous run of memory takes a `ReadOnlySpan<T>` or writes into a `Span<T>`. Callers can then pass an array, a slice, stack memory or pooled memory, with no copy and no allocation. Strings, comparisons and searches in text: [text](text.md).

## Parse and format

```csharp
// Parsing (replaces the whole Substring/Split family):
ReadOnlySpan<char> line = raw;
int comma = line.IndexOf(',');
int id = int.Parse(line[..comma], NumberStyles.Integer, CultureInfo.InvariantCulture); // on the slice — no substring allocation
// InvariantCulture for protocol text: correctness, not speed.

// Formatting (replaces ToString + concatenation):
Span<char> buf = stackalloc char[32];
value.TryFormat(buf, out int written);                 // int, float, double → characters, 0 B (Unity's DateTime.TryFormat allocates)

// string.Create: string construction with one allocation, written in place
string s = string.Create(len, state, (span, st) => { /* fill span directly */ });
// Pass data through state so the lambda captures nothing (C# 9 static lambdas enforce it).
```

- **Input in UTF-8 bytes**: `Utf8Parser.TryParse` on the bytes was faster than `int.TryParse` on characters: 2.0x on IL2CPP, 1.6x on CoreCLR, also faster on Mono ([numbers](../../numbers/switching-points.md#parsing-exceptions-and-async)).
- **`TryFormat` instead of `ToString()`** for an `int`: 3.5x faster on IL2CPP, 1.9x on CoreCLR, also faster on Mono, and 0 B. For `float`, `"G9"` with `InvariantCulture` was measured on Mono x64 only (0 B). `float` and `double` text loses precision by default: [float and double text](float-text.md).
- **`string.Create`** is fast for text with numbers: a log line with 4 `int`s took less time than with a cached `StringBuilder` (2.5x faster on IL2CPP, 1.3x on CoreCLR, 6000.7.1f1). For joining strings it was not faster than `string.Join` or a cached `StringBuilder` on Mono x64.

## What a span cannot do

- Limits and workarounds: `Span<T>` is a ref struct — it can't go in a field, into an async method, or into a lambda capture. When you need to "store it," use `Memory<T>` (which can be a field; take `.Span` when using it).
- Other ref struct limits in C# 9 (Unity 6.6): no boxing or conversion to an interface, no use as a type argument, tuple element or array element, no fields outside another ref struct, no locals across `await` or `yield` (move span work into a synchronous helper; the C# 13 relaxation is unavailable). To keep span data beyond a call, store the owner (array, `Memory<T>`, pointer plus length) and recreate the span.
- **Unity versions**: Span is fully available from 2021.2; `CollectionsMarshal` is unavailable in Unity, also for the CoreCLR player, whose scripts compile against .NET Standard 2.1: use an array instead of `List<T>`. In .NET servers and tools:

```csharp
// Interop with collections:
Span<int> sl = CollectionsMarshal.AsSpan(list);        // the List<T>'s backing array (.NET 5+; no add/remove meanwhile)
ref var v = ref CollectionsMarshal.GetValueRefOrNullRef(dict, key);   // update a dictionary value without a second lookup (.NET 6+)
```

## Cost per backend

On IL2CPP an `int` sum over a span was 1.4x faster than over an array, on CoreCLR both cost the same ([numbers](../../numbers/coreclr-il2cpp.md#iteration)). On Mono a loop that indexes a span is slower than an array loop, and slicing removes no check. Which loop to write over a span: [arrays, lists and spans](loops.md#arrays-lists-and-spans).
