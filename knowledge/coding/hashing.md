# Hashes and checksums of bytes: `Hash128`, xxHash, MD5, SHA-256

For hashes of byte buffers: asset or save checksums, cache keys, message IDs. Except for those under [Cryptographic hashes](#cryptographic-hashes), none of these hashes is cryptographic: do not use them where an attacker picks the input. Not worth tuning for a hash computed once per load that does not show in a profile. Hash codes of dictionary keys (`GetHashCode`): [structs as keys](boxing.md#structs-as-keys-default-equality).

## Which hash

- **Managed code**: XXH64 over a pointer (the K4os.Hash.xxHash package, suggested before adding, or a hand C# 9 port) is the stable choice that is fast on every backend. Two others were faster in some cases (6000.7.1f1, Collections 6.7.0; [numbers](../../numbers/coreclr-il2cpp.md#hashes)): `System.IO.Hashing.XxHash3` on CoreCLR (1.3-2.4x from 16 B to 4 KB) and, for buffers of about 4 KB, Collections `xxHash3.Hash64` (about 2x on IL2CPP, 1.7x on CoreCLR). In Unity 6.6 that one cost 20-82 ns per call before hashing anything; with Collections 6.7.0 a 16 B key took 10-12 ns in all. Avoid the auto-referenced `System.IO.Hashing.XxHash64`: 1.4-2.3x slower than the pointer port on CoreCLR, at least 1.7x on IL2CPP and 8x on Mono from 64 bytes on ([numbers](../../numbers/bytes-files.md#hashes)). Hashes of different algorithms differ, so the choice fixes your stored values.
- **`UnityEngine.Hash128`** (SpookyHash V2): every buffer overload of `Compute`/`Append` is a native engine call, so call it once over a contiguous buffer, through the pointer overload. 4 KB in `Append` chunks of 16-256 bytes took 2.5-19x as long as in one call, `int` by `int` 33-160x, and `Compute(byte[])` 1.6-1.8x the pointer form. Only the `int` and `float` overloads run managed. A persisted `Hash128` ties the data to Unity keeping SpookyHash V2 and the same input encoding.
- **Inside Burst jobs** (Windows x64 players, AVX2): Collections `xxHash3.Hash64` was 1.4-1.6x faster than an XXH64 pointer port for 64-byte and 4 KB keys, 6-10% slower for 4- and 16-byte keys and 7% slower at 256 bytes; for short keys either is fine.

## Cryptographic hashes

- For `IncrementalHash` and `HashAlgorithm` (MD5, SHA-1, SHA-256/384/512). Where the hash is no security boundary, use one of the hashes above.
- **Feed one reused `byte[]`** through `AppendData(buffer, 0, n)`: on IL2CPP and Mono the span overloads are base-class fallbacks that copy, so `AppendData(ReadOnlySpan<byte>)` allocates the input's size per call. On CoreCLR they allocate nothing.
- **Every finalization allocates more than the digest** (per 16-byte SHA-256 hash on Mono and IL2CPP): most with `GetHashAndReset` (390-496 B), then `ComputeHash` (204-257 B), least with `TryComputeHash` (140-176 B), whose pooled input copy is re-allocated after collections. On CoreCLR the three took 56 B, 112 B and 0 B. Other algorithms: [numbers](../../numbers/bytes-files.md#cryptographic-hashes).

ARM64 and 32-bit targets: not measured.
