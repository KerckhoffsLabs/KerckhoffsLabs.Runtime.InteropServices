// Licensed under the MIT License

using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using static KerckhoffsLabs.Runtime.InteropServices.Tests.PlatformLayout;

namespace KerckhoffsLabs.Runtime.InteropServices.Tests;

// The edges where the two storage widths part: every test here runs on every CI leg and expects the
// 32-bit answer on Windows and 32-bit targets and the 64-bit answer on 64-bit Unix, so between the
// Windows and Unix legs both sides of each width branch in NativeCULong are exercised. One build of
// the library serves both widths, so nothing here is skipped: a leg that took the wrong side of a
// branch fails instead.
public partial class NativeCULongTests
{
    private const ulong TwoToThe32 = 0x1_0000_0000UL;

    private static ulong WidthMax => Has32BitStorage ? uint.MaxValue : ulong.MaxValue;

    [Fact]
    public void Width_LayoutIsCULongs()
    {
        int expected = Has32BitStorage ? 4 : 8;
        Assert.Equal(expected, Unsafe.SizeOf<CULong>());
        Assert.Equal(expected, Unsafe.SizeOf<NativeCULong>());
        Assert.Equal(expected, Marshal.SizeOf<NativeCULong>());

        NativeCULong max = NativeCULong.MaxValue;
        Assert.Equal((nuint)WidthMax, Unsafe.As<NativeCULong, CULong>(ref max).Value);

        CULong pattern = new(0x89AB_CDEFu);
        Assert.Equal(new NativeCULong(0x89AB_CDEFu), Unsafe.As<CULong, NativeCULong>(ref pattern));
    }

    [Fact]
    public void Width_UncheckedConversionsFromWiderTypesWrapAtTheWidth()
    {
        Assert.Equal(Has32BitStorage ? 0UL : TwoToThe32, (ulong)unchecked((NativeCULong)TwoToThe32));
        Assert.Equal(Has32BitStorage ? 5UL : TwoToThe32 + 5, (ulong)unchecked((NativeCULong)(TwoToThe32 + 5)));
        Assert.Equal(Has32BitStorage ? 0UL : TwoToThe32, (ulong)unchecked((NativeCULong)(long)TwoToThe32));
        Assert.Equal(WidthMax, (ulong)unchecked((NativeCULong)(-1)));
        Assert.Equal(WidthMax, (ulong)unchecked((NativeCULong)(-1L)));
        Assert.Equal(WidthMax, (ulong)unchecked((NativeCULong)ulong.MaxValue));
        Assert.Equal(WidthMax, (ulong)unchecked((NativeCULong)nuint.MaxValue));
    }

    [Fact]
    public void Width_CheckedConversionsFromWiderTypesThrowPastTheWidth()
    {
        Assert.Equal((ulong)uint.MaxValue, (ulong)checked((NativeCULong)(ulong)uint.MaxValue));
        Assert.Equal((ulong)uint.MaxValue, (ulong)checked((NativeCULong)(long)uint.MaxValue));
        Assert.Throws<OverflowException>(() => checked((NativeCULong)(-1L)));
        Assert.Throws<OverflowException>(() => checked((NativeCULong)(-1)));

        if (Has32BitStorage)
        {
            Assert.Throws<OverflowException>(() => checked((NativeCULong)TwoToThe32));
            Assert.Throws<OverflowException>(() => checked((NativeCULong)(long)TwoToThe32));
            Assert.Throws<OverflowException>(() => NativeCULong.CreateChecked(TwoToThe32));
        }
        else
        {
            Assert.Equal(TwoToThe32, (ulong)checked((NativeCULong)TwoToThe32));
            Assert.Equal(TwoToThe32, (ulong)checked((NativeCULong)(long)TwoToThe32));
            Assert.Equal(TwoToThe32, (ulong)NativeCULong.CreateChecked(TwoToThe32));
        }
    }

    [Fact]
    public void Width_CreateSaturatingAndTruncatingStopAtTheWidth()
    {
        Assert.Equal(NativeCULong.MaxValue, NativeCULong.CreateSaturating(ulong.MaxValue));
        Assert.Equal(NativeCULong.MaxValue, NativeCULong.CreateSaturating(UInt128.MaxValue));
        Assert.Equal(NativeCULong.MaxValue, NativeCULong.CreateSaturating(double.MaxValue));
        Assert.Equal(NativeCULong.MinValue, NativeCULong.CreateSaturating(-1L));
        Assert.Equal(Has32BitStorage ? 5UL : TwoToThe32 + 5, (ulong)NativeCULong.CreateTruncating(TwoToThe32 + 5));
        Assert.Equal(WidthMax, (ulong)NativeCULong.CreateTruncating(-1L));
    }

    [Fact]
    public void Width_ConversionsOutOfMaxValue()
    {
        NativeCULong max = NativeCULong.MaxValue;
        Assert.Equal(WidthMax, (ulong)max);
        Assert.Equal(uint.MaxValue, unchecked((uint)max));
        Assert.Equal(-1, unchecked((int)max));
        Assert.Equal(Has32BitStorage ? uint.MaxValue : -1L, unchecked((long)max));
        Assert.Throws<OverflowException>(() => checked((int)max));

        if (Has32BitStorage)
        {
            Assert.Equal(uint.MaxValue, checked((uint)max));
            Assert.Equal(uint.MaxValue, checked((long)max));
        }
        else
        {
            Assert.Throws<OverflowException>(() => checked((uint)max));
            Assert.Throws<OverflowException>(() => checked((long)max));
        }
    }

    [Fact]
    public void Width_ArithmeticWrapsAtTheWidth()
    {
        NativeCULong uintMax = new(uint.MaxValue);
        NativeCULong one = new(1u);

        Assert.Equal(Has32BitStorage ? 0UL : TwoToThe32, (ulong)unchecked(uintMax + one));
        Assert.Equal(Has32BitStorage ? 1UL : 0x2_0000_0001UL, (ulong)unchecked(uintMax * new NativeCULong(2u) + new NativeCULong(3u)));
        Assert.Equal(NativeCULong.MinValue, unchecked(NativeCULong.MaxValue + one));
        Assert.Equal(NativeCULong.MaxValue, unchecked(NativeCULong.MinValue - one));
        Assert.Equal(NativeCULong.MaxValue, ~NativeCULong.MinValue);
        Assert.Throws<OverflowException>(() => checked(NativeCULong.MaxValue + one));
        Assert.Throws<OverflowException>(() => checked(NativeCULong.MinValue - one));

        if (Has32BitStorage)
        {
            Assert.Throws<OverflowException>(() => checked(uintMax + one));
            Assert.Throws<OverflowException>(() => checked(uintMax * new NativeCULong(2u)));
        }
        else
        {
            Assert.Equal(TwoToThe32, (ulong)checked(uintMax + one));
            Assert.Equal(0x1_FFFF_FFFEUL, (ulong)checked(uintMax * new NativeCULong(2u)));
        }
    }

    [Fact]
    public void Width_IncrementAndDecrementWrapAtTheWidth()
    {
        Assert.Equal(Has32BitStorage ? 0UL : TwoToThe32, (ulong)IncrementOperatorsHelper<NativeCULong>.op_Increment(new NativeCULong(uint.MaxValue)));
        Assert.Equal(NativeCULong.MinValue, IncrementOperatorsHelper<NativeCULong>.op_Increment(NativeCULong.MaxValue));
        Assert.Equal(NativeCULong.MaxValue, DecrementOperatorsHelper<NativeCULong>.op_Decrement(NativeCULong.MinValue));
        Assert.Throws<OverflowException>(() => IncrementOperatorsHelper<NativeCULong>.op_CheckedIncrement(NativeCULong.MaxValue));
        Assert.Throws<OverflowException>(() => DecrementOperatorsHelper<NativeCULong>.op_CheckedDecrement(NativeCULong.MinValue));
    }

    // A shift count is masked to the width (count & 31 or count & 63), as for uint and ulong, so a shift
    // by 32 is the identity at 32 bits and a real shift at 64.
    [Fact]
    public void Width_ShiftsAndRotatesUseTheWidth()
    {
        NativeCULong one = new(1u);
        Assert.Equal(Has32BitStorage ? 1UL : TwoToThe32, (ulong)(one << 32));
        Assert.Equal(1UL, (ulong)(one << 64));
        Assert.Equal(Has32BitStorage ? 1UL : 0UL, (ulong)(one >> 32));
        Assert.Equal(Has32BitStorage ? 1UL : TwoToThe32, (ulong)BinaryIntegerHelper<NativeCULong>.RotateLeft(one, 32));
        Assert.Equal(Has32BitStorage ? 0x8000_0000UL : 0x8000_0000_0000_0000UL, (ulong)BinaryIntegerHelper<NativeCULong>.RotateRight(one, 1));
    }

    [Fact]
    public void Width_BitCountsUseTheWidth()
    {
        int bits = Has32BitStorage ? 32 : 64;
        Assert.Equal((ulong)bits, (ulong)BinaryIntegerHelper<NativeCULong>.TrailingZeroCount(NativeCULong.MinValue));
        Assert.Equal((ulong)bits, (ulong)BinaryIntegerHelper<NativeCULong>.LeadingZeroCount(NativeCULong.MinValue));
        Assert.Equal((ulong)(bits - 1), (ulong)BinaryIntegerHelper<NativeCULong>.LeadingZeroCount(new NativeCULong(1u)));
        Assert.Equal((ulong)bits, (ulong)BinaryIntegerHelper<NativeCULong>.PopCount(NativeCULong.MaxValue));
        Assert.Equal((ulong)(bits - 1), (ulong)BinaryNumberHelper<NativeCULong>.Log2(NativeCULong.MaxValue));
        Assert.Equal(bits / 8, BinaryIntegerHelper<NativeCULong>.GetByteCount(NativeCULong.MinValue));
        Assert.Equal(bits, BinaryIntegerHelper<NativeCULong>.GetShortestBitLength(NativeCULong.MaxValue));
        Assert.Equal(1, BinaryIntegerHelper<NativeCULong>.GetShortestBitLength(new NativeCULong(1u)));
    }

    [Fact]
    public void Width_BytesAreTheWidth()
    {
        int size = Has32BitStorage ? 4 : 8;
        Span<byte> buffer = stackalloc byte[16];
        buffer.Fill(0xAA);

        Assert.True(BinaryIntegerHelper<NativeCULong>.TryWriteLittleEndian(new NativeCULong(0x0102_0304u), buffer, out int written));
        Assert.Equal(size, written);
        byte[] little32 = [4, 3, 2, 1, 0xAA];
        byte[] little64 = [4, 3, 2, 1, 0, 0, 0, 0, 0xAA];
        Assert.Equal(Has32BitStorage ? little32 : little64, buffer[..(size + 1)].ToArray());

        buffer.Fill(0xAA);
        Assert.True(BinaryIntegerHelper<NativeCULong>.TryWriteBigEndian(new NativeCULong(0x0102_0304u), buffer, out written));
        Assert.Equal(size, written);
        byte[] big32 = [1, 2, 3, 4, 0xAA];
        byte[] big64 = [0, 0, 0, 0, 1, 2, 3, 4, 0xAA];
        Assert.Equal(Has32BitStorage ? big32 : big64, buffer[..(size + 1)].ToArray());

        Assert.False(BinaryIntegerHelper<NativeCULong>.TryWriteLittleEndian(NativeCULong.MaxValue, buffer[..(size - 1)], out written));
        Assert.Equal(0, written);

        // Eight little-endian bytes with the fifth set: 2^32, which fits only the 64-bit width.
        byte[] fifthByteSet = [0, 0, 0, 0, 1, 0, 0, 0];
        Assert.Equal(Has64BitStorage, BinaryIntegerHelper<NativeCULong>.TryReadLittleEndian(fifthByteSet, isUnsigned: true, out NativeCULong read));
        if (Has64BitStorage)
        {
            Assert.Equal(TwoToThe32, (ulong)read);
        }
    }

    [Fact]
    public void Width_ParseAndFormatUseTheWidth()
    {
        Assert.Equal(new NativeCULong(uint.MaxValue), NativeCULong.Parse("4294967295", CultureInfo.InvariantCulture));
        Assert.Equal(Has32BitStorage ? "FFFFFFFF" : "FFFFFFFFFFFFFFFF", NativeCULong.MaxValue.ToString("X", CultureInfo.InvariantCulture));
        Assert.Equal(Has32BitStorage ? "4294967295" : "18446744073709551615", NativeCULong.MaxValue.ToString(CultureInfo.InvariantCulture));

        Span<char> chars = stackalloc char[32];
        Assert.True(NativeCULong.MaxValue.TryFormat(chars, out int charsWritten, "D", CultureInfo.InvariantCulture));
        Assert.Equal(Has32BitStorage ? 10 : 20, charsWritten);

        Assert.Equal(Has64BitStorage, NativeCULong.TryParse("4294967296", CultureInfo.InvariantCulture, out NativeCULong parsed));
        Assert.Equal(Has64BitStorage, NativeCULong.TryParse("4294967296"u8, CultureInfo.InvariantCulture, out NativeCULong parsedUtf8));
        if (Has32BitStorage)
        {
            Assert.Throws<OverflowException>(() => NativeCULong.Parse("4294967296", CultureInfo.InvariantCulture));
            Assert.Throws<OverflowException>(() => NativeCULong.Parse("4294967296"u8, CultureInfo.InvariantCulture));
        }
        else
        {
            Assert.Equal(TwoToThe32, (ulong)parsed);
            Assert.Equal(TwoToThe32, (ulong)parsedUtf8);
            Assert.Throws<OverflowException>(() => NativeCULong.Parse("18446744073709551616", CultureInfo.InvariantCulture));
        }
    }

    // The deployment the per-RID package got wrong: a host that loads the assembly from a path into an
    // AssemblyLoadContext with no dependency resolver, as PowerShell's Import-Module and plugin hosts
    // do, never consults the RID graph. Up to 1.6.0 such a host loaded the lib/net10.0 build, nuint
    // wide, on 64-bit Windows. Loaded that way, the type must still be the width of C's unsigned long.
    [Fact]
    public void Width_IsRightInAnAssemblyLoadContextWithNoResolver()
    {
        string path = typeof(NativeCULong).Assembly.Location;
        AssemblyLoadContext context = new("no-resolver", isCollectible: true);
        try
        {
            Assembly loaded = context.LoadFromAssemblyPath(path);
            Type type = loaded.GetType(typeof(NativeCULong).FullName!, throwOnError: true)!;
            Assert.NotSame(typeof(NativeCULong), type);

            int expected = Has32BitStorage ? 4 : 8;
            MethodInfo sizeOf = typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type);
            Assert.Equal(expected, (int)sizeOf.Invoke(null, null)!);
            Assert.Equal(expected, Marshal.SizeOf(type));

            object fromUInt = Activator.CreateInstance(type, uint.MaxValue)!;
            Assert.Equal((nuint)uint.MaxValue, (nuint)type.GetProperty(nameof(NativeCULong.Value))!.GetValue(fromUInt)!);

            MethodInfo fromULong = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m.Name == "op_Explicit" && m.ReturnType == type && m.GetParameters()[0].ParameterType == typeof(ulong));
            object wrapped = fromULong.Invoke(null, [TwoToThe32 + 7])!;
            Assert.Equal((nuint)(Has32BitStorage ? 7UL : TwoToThe32 + 7), (nuint)type.GetProperty(nameof(NativeCULong.Value))!.GetValue(wrapped)!);
        }
        finally
        {
            context.Unload();
        }
    }
}
