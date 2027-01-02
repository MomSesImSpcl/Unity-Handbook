# Bit operations: bit counts, bitsets, trailing zeros, small lookup tables

For bitmasks and flags, counting set bits, bitboards, `ulong` sets of slots, layers or cards, occupancy grids, `popcount`, `lzcnt`, `tzcnt`, power-of-two sizes and rotations. The rules are for `Unity.Mathematics` in IL2CPP and CoreCLR players, outside Burst; where Burst or Mono (Editor and Mono players) differs it is named. All figures are from Windows x64 players. Building masks from bytes in Burst: [byte masks](burst-intrinsics.md#byte-masks).

## Counting, scanning, rotating

- Use `math.lzcnt`, `math.tzcnt`, `math.countbits`, `math.reversebits`, `math.ceilpow2` and `math.rol`/`ror`; per-bit loops are the slow form: at least 6x slower for `lzcnt`, `countbits`, `reversebits` and `ceilpow2`, about 2.5x for `tzcnt` (IL2CPP and Mono; [numbers](../../numbers/bit-operations.md#bit-functions)). On CoreCLR the gap is smaller, about 1.4x for `lzcnt` of random values ([numbers](../../numbers/coreclr-il2cpp.md#bit-operations)). Nothing allocates.
- **No hand forms needed**: `math.lzcnt` beat a De Bruijn table, and `math.countbits` was as fast as hand SWAR on IL2CPP and CoreCLR and faster on Mono. A 256-entry byte table was slower than `math.countbits` on IL2CPP and Mono and only 1.1x faster on CoreCLR. `rol` and `ror` cost about the same as the shift form (on CoreCLR `rol` took 0.7x its time).
- Exception: `math.tzcnt(ulong)` outside Burst, in the next section.
- `System.Numerics.BitOperations` is not public in Unity 6.6.

## Bitset iteration

- Emit set-bit positions as "base plus trailing-zero count, then `m &= m - 1`", never by testing every bit position (at least 1.9x slower; [numbers](../../numbers/bit-operations.md#bitset-iteration)).
- **Outside Burst** `math.tzcnt(ulong)` runs a managed fallback (a conversion through a double), so there a De Bruijn table is faster, 1.5x or more on IL2CPP, CoreCLR and Mono (Windows x64 players; copy the table into a local before the loop): `t[((m & (0 - m)) * 0x03F79D71B4CB0A89) >> 58]`, a 64-entry `byte` table. Fill it once from the same constant, `t[(0x03F79D71B4CB0A89UL << i) >> 58] = (byte)i` for `i` from 0 to 63: a table made for another De Bruijn constant gives wrong positions without an error.
- **In Burst** keep `math.tzcnt` (one instruction, or `rep bsf` on X64_SSE4).

## Small lookup tables

Tested with a De Bruijn trailing-zero lookup against SWAR arithmetic (not `math.tzcnt`) in Windows x64 players; Burst and ARM64 not measured ([numbers](../../numbers/coreclr-il2cpp.md#bit-operations), [single calls](../../numbers/bit-operations.md#small-lookup-tables)).

- **In a loop** use the `static readonly byte[]` table and copy it into a local first: it beat the arithmetic form 1.8x on IL2CPP and 2.3x on CoreCLR (6000.7.1f1). On IL2CPP every read of the static field costs a method-metadata test, a class-init test and a null check more, 1.15x in that loop; on CoreCLR it cost nothing.
- **For single calls on IL2CPP** the arithmetic form is as good: it has no tests at all and was about 1.1x faster than the array table there (6000.6):

  ```csharp
  static int TrailingZeros(ulong m)   // m != 0
  {
      ulong v = (m & (0 - m)) - 1;    // ones below the lowest set bit: count them
      v -= (v >> 1) & 0x5555555555555555;
      v = (v & 0x3333333333333333) + ((v >> 2) & 0x3333333333333333);
      return (int)((((v + (v >> 4)) & 0x0F0F0F0F0F0F0F0F) * 0x0101010101010101) >> 56);
  }
  ```

- **On Mono** the array table was fastest too.
- **`static ReadOnlySpan<byte> T => new byte[] { ... }`** has no null or bounds check when the index is provably below the constant length, but a class-init test of its declaring class (in the test one with a static constructor) plus a metadata test for the data blob, and was still slower than the array: far slower on Mono, about 1.2x on IL2CPP Master. On CoreCLR both cost the same.
