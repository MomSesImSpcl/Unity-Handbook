# Struct and class layout: `[StructLayout]`, `Pack`, unions, `bool`, file and network formats

For types whose exact bytes matter: read from files or packets, shared with native code or between threads, or stored by the million. Field order, flags and `readonly struct` for every struct: [data layout](data-layout.md#define-the-struct).

## Size and field order

- **Check the size**: `Unsafe.SizeOf<T>()` (the true managed size) / `sizeof(T)` (in an unsafe context). `UnsafeUtility.SizeOf<T>()` also gives the managed size; `Marshal.SizeOf` gives the marshalled one (bool: 4 B).
- For structs held in arrays (millions of them), every byte saved is a megabyte of bandwidth saved — layout optimization pays off most here.
- `bool` occupies 1 B in managed memory (4 B, a Win32 `BOOL`, under default marshalling, so it is not blittable) but often induces padding; for large-scale data, merge them into bit flags (`byte flags`).
- **Struct fields keep declaration order** on IL2CPP and Mono (C# emits structs as Sequential). **CoreCLR keeps it only for structs without references**: one that holds a reference is laid out by the runtime, references first, then by size (`byte, object, byte, int` took 16 B there and 24 B on IL2CPP; [numbers](../../numbers/coreclr-il2cpp.md#layout-and-runtime-checks)).
- **Auto-layout classes differ by backend**: IL2CPP keeps declaration order, Mono puts reference fields first (each group in declaration order), CoreCLR puts references first and then sorts by size.
- Anything that depends on a layout (interop, unsafe offsets, serialization, overlap) must use types without references and, for classes, `LayoutKind.Sequential` (which also turns Mono's grouping off) or `Explicit`.

## `Pack`, alignment and fields shared between threads

```csharp
[StructLayout(LayoutKind.Sequential, Pack = 4)]     // explicit control; mandatory for network/file binary layouts
                                                    // Pack below natural alignment creates unaligned fields: keep
                                                    //   Interlocked and wide atomic fields naturally aligned (misaligned atomics fault on ARM64)
struct Packet { /* ... */ }
```

- Keep explicit-layout fields naturally aligned when the struct is shared between threads or used with `Interlocked`: misaligned offsets are accepted on every backend and lose the atomicity guarantee.

## Unions: `LayoutKind.Explicit` and `FieldOffset`

- `LayoutKind.Explicit` + `FieldOffset` can build a union (for example reinterpreting float/int bits; the more modern route is `BitConverter.SingleToInt32Bits` / `Unsafe.As`).
- **Never overlap a reference field with a value field**: the spec forbids it, and CoreCLR throws a `TypeLoadException` when the type is first used, so such code fails only in that player. IL2CPP and Mono do not reject it (Unity's Mono checks only that references are pointer-aligned; IL2CPP emits a C++ `union` with no diagnostic). In Windows x64 Mono and IL2CPP Master players such a type loads, the GC keeps objects referenced through that field alive, and one value write leaves a forged reference that the GC scans and later reads would follow.
- A union written as two `int` and read as a `long` makes the read wait for the writes on x64: [narrow writes, wide reads](struct-copies.md#narrow-writes-wide-reads).

## File and network formats

- **Reading little-endian values**: `BinaryPrimitives.ReadInt32LittleEndian` is the safe default on IL2CPP and CoreCLR: it cost 1.24x as much per read as `Unsafe.As<byte, int>` after one record check on IL2CPP Master, and against unchecked reads in a row 2.8x on IL2CPP and 1.3x on CoreCLR (0.7-0.8 ns per read; [numbers](../../numbers/coreclr-il2cpp.md#garbage-sources-and-temporary-memory)). Keep it out of Mono hot loops: there it cost about 18x as much (Windows x64 players; [numbers](../../numbers/struct-copies.md#reading-binary-layouts), [serialization and packets](bytes-files.md#read-messages-and-binary-files)).
- **Serialization and transport**: no JSON on hot protocols (it loses on both size and allocation); use binary (a hand-rolled Span reader-writer on hot paths and for messages from other players, else MemoryPack; protobuf only for interop); use varints for small non-negative fields (a negative `int32`/`int64` varint always takes 10 bytes: use zigzag `sint32`/`sint64` for signed fields that can go negative, and fixed width `fixed32`/`fixed64` for hashes, ids and floats as bits; the same holds for hand-rolled LEB128 writers); maintain version compatibility by adding fields, never by changing the meaning of old ones.
