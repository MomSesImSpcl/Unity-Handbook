# Numbers: messages, serializers, spans, hashes, unsafe code

Measurements behind the rules, for doubts about a rule. You do not need them to apply it. Figures: Unity 6000.7.1f1, Windows x64 players, i7-5930K.

Reading one value: [CoreCLR against IL2CPP](coreclr-il2cpp.md#garbage-sources-and-temporary-memory), rows `BinaryPrimitives` and `Unsafe.As`.

## A `bool` with another byte value

- A byte of 2 reads differently per backend and site (Windows x64 players): true for `if (b)` but unequal to `true` on Mono and in IL2CPP fields and array elements, `b ? 1 : 0` = 2 for an IL2CPP `bool` parameter (MSVC; other C++ compilers may differ), `false` for a `NativeArray<bool>` element in Burst.

## Hand-written code and MemoryPack

- "Above" are the rules in [bytes and files](../knowledge/coding/bytes-files.md). **Hot paths**: the hand reader and writer above (1.2-1.8x faster than MemoryPack on IL2CPP Master, 0 B). Elsewhere MemoryPack, the fastest library both ways on Mono, IL2CPP and CoreCLR (64-entity message on IL2CPP Master: write 8.5 µs, 0 B into an `IBufferWriter`; read into existing objects 17.5 µs; [library selection table](../knowledge/coding/data-libraries.md#memorypack)).

## JSON

- **JSON** (off hot paths; System.Text.Json 10.0.8 ships with 6000.7.1f1): the pick is STJ with `[JsonSerializable]` generated contexts, the `JsonTypeInfo<T>` overloads, a reused `Utf8JsonWriter` and cached `JsonSerializerOptions` (a new options object per call was slower and allocated more). It writes fastest (one small object: 1,039 ns and 96 B on IL2CPP Master) and on CoreCLR also reads fastest (3.1x). `JsonUtility.FromJsonOverwrite` reads faster on Mono and IL2CPP (1,770 against 1,895-2,125 ns, 112 against 905 B): use it only for flat Unity-serializable types read into an existing object.

## YAML

- VYaml 1.6.2: Against YamlDotNet it parsed 13-14x and wrote 31-39x faster on IL2CPP (CoreCLR 4.6-5x and 12-15x), and it passed Managed Stripping High without a `link.xml` (6000.7.1f1, i7-5930K).

## FlatSharp reads

- A message of 64 entities, every field read once, IL2CPP Master / CoreCLR: Lazy 48.8 / 12.5 µs, Greedy 66.1 / 24.9 µs.

## Text through spans

```csharp
// InvariantCulture for protocol text: correctness, not speed. From UTF-8 bytes, Utf8Parser.TryParse was faster
// than int.TryParse(chars, NumberStyles.Integer, InvariantCulture)
// TryFormat into a Span<char>: faster than ToString() for an int, and 0 B
// string.Create: text with
// numbers is where it is fast: a log line with 4 ints took 171 / 52 ns (IL2CPP / CoreCLR), a cached
// StringBuilder 434 / 70. Joining strings on Mono x64 it was not faster than string.Join or a cached StringBuilder.
```

- Index loop, ns per element, IL2CPP / CoreCLR: span 0.32 / 0.34, array 0.45 / 0.35 ([all forms](coreclr-il2cpp.md#iteration)). On Mono a span index loop is slower than an array loop, and slicing removes no check.

## Hashes

- `Hash128`: one `Compute(void*, n)` over the whole buffer is faster than the same bytes in small `Append` chunks, slowest `int` by `int`, and faster than `Compute(byte[])`.
- **Managed code**: XXH64 over a pointer, `System.IO.Hashing` and Collections `xxHash3` at 16, 64 and 4,096 bytes: [CoreCLR against IL2CPP](coreclr-il2cpp.md#hashes).

## Cryptographic hashes

- SHA-256 of 16 bytes, bytes allocated per call, IL2CPP / CoreCLR: `AppendData(ReadOnlySpan<byte>)` 41 / 0, `AppendData(byte[])` 0 / 0, `GetHashAndReset` 492 / 56, `ComputeHash` 225 / 112, `TryComputeHash` 143 / 0 ([times](coreclr-il2cpp.md#hashes)). On IL2CPP and Mono `AppendData(ReadOnlySpan<byte>)` allocates the input's size per call, so feed one reused `byte[]` through `AppendData(buffer, 0, n)`.

## Read-only data written through a pointer

- After `Unsafe.AsRef(in V) = 7` on `static readonly int V = 42` (Windows x64 players), Mono returned 42 from a method compiled before the write and 7 from one first compiled after it, IL2CPP 7 from both, and a Burst job 42; an element of a `static readonly` array written at run time was seen by Mono and IL2CPP, not by Burst.
