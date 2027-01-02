# Text parsing: read and write text data in bulk, UTF-8 bytes, search for many words

For protocols, large text files, chat filters and other text read or written at high frequency. Slicing and parsing `char` spans: [spans](spans.md). Rules for all text: [text](text.md).

## Read

- Use `ReadOnlySpan<char>` / `Utf8Parser` end to end (parsing bytes directly, avoiding an Encoding round trip); `ISpanParsable<T>` (.NET 7+) does not exist in Unity 6.6 (CS0246).
- **A large file while the game runs: parse on a worker.** `Schedule()` the Burst job into a second array, ask `IsCompleted` once per frame, then `Complete()` and swap the arrays. The main thread then pays only a small part of the time; the same job with `.Run()` blocks one frame for all of it. `.Run()` fits a loading screen. Until the arrays are swapped, everybody reads the old data. A second load that arrives while the worker reads: remember it (only the newest) and start it when the first is done. Refused, it would leave the data of the wrong file in the game.
- In Unity the `float` and `double` parsers are not exact: [float and double text](float-text.md#parsing).

## Write

- On the output side: write directly into a buffer with `IBufferWriter<byte>` + `Utf8Formatter`. In Unity it is allocation-free only for integers and `DateTime`, not floats: [float and double text](float-text.md#formatting-without-garbage).
- Interpolated strings have a handler optimization in .NET 6+ (C# 10, so not in Unity 6.6, which compiles C# 9), but hot paths should still prefer TryFormat into a pooled buffer.

## Strings that repeat

- For masses of small strings, consider an interning table or converting `string` to an `int` ID (hash once, compare ints everywhere).
- `string.Intern` never frees its strings on either backend, its hits were no faster than a `Dictionary<string,string>` table on Mono and slower on IL2CPP, and on IL2CPP every call takes a lock: use your own table, which can be cleared, when strings come and go.

## Search for many substrings

Unity 6.6 has no `SearchValues`.

- **For many needles, don't run one full search per needle** (many: from about 4 on IL2CPP, more than 16 on CoreCLR). Build an Aho-Corasick automaton once in flat arrays (`int[] next` indexed `state * alphabet + symbol`), one load per character. In a text of 4,096 characters it beat one ordinal `IndexOf` per needle from about 4 needles on IL2CPP and from between 16 and 32 on CoreCLR, whose `IndexOf` is about 8-13x as fast ([numbers](../../numbers/switching-points.md#search-for-many-substrings)). Its time does not grow with the number of needles; below those counts keep one `IndexOf` per needle. On Mono the automaton needs more needles than on IL2CPP.
- **Without an automaton**, if the first characters of the needles are rare in the text: a first-character prefilter. On IL2CPP it beat `IndexOf` per needle from 4 needles and was at most as fast as the automaton from 8; on CoreCLR it was never the fastest, and on Mono about as fast as the automaton. With common first characters it lost to `IndexOf` per needle at every count on both.
