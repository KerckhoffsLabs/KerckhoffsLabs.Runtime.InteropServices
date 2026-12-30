// Licensed under the MIT License

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KerckhoffsLabs.Runtime.InteropServices;

/// <summary>
/// <see cref="NativeCULong"/> is an immutable value type that represents the <c>unsigned long</c> type in C and C++.
/// It is meant to be used as an exchange type at the managed/unmanaged boundary to accurately represent
/// in managed code unmanaged APIs that use the <c>unsigned long</c> type.
/// This type has 32-bits of storage on all Windows platforms and 32-bit Unix-based platforms.
/// It has 64-bits of storage on 64-bit Unix platforms.
/// </summary>
/// <remarks>
/// The BCL ships <see cref="System.Runtime.InteropServices.CULong"/> (added in .NET 6) with the same
/// 32-/64-bit platform contract, but it is a bare struct wrapper exposing only a <see cref="System.Runtime.InteropServices.CULong.Value"/>
/// property — it does not implement <see cref="IBinaryInteger{TSelf}"/>, the generic-math interface
/// hierarchy, or <see cref="ISpanFormattable"/>. <see cref="NativeCULong"/> implements all of those,
/// so it can be used directly in generic numeric code (e.g. <c>T : IBinaryInteger&lt;T&gt;</c>) and in
/// P/Invoke marshalling without an additional unwrap step.
/// <para>
/// Its only field is a <see cref="System.Runtime.InteropServices.CULong"/>, so it has the size, alignment
/// and layout of <see cref="System.Runtime.InteropServices.CULong"/>, and through it of C's <c>unsigned long</c>,
/// on every platform. The width comes from the runtime's own CoreLib, which is built per OS, so one build
/// of this assembly is correct everywhere: it does not depend on the host selecting a per-RID asset.
/// </para>
/// </remarks>
[CLSCompliant(false)]
public readonly struct NativeCULong
    : IBinaryInteger<NativeCULong>,
      IMinMaxValue<NativeCULong>,
      IUnsignedNumber<NativeCULong>
{
    // C unsigned long as the runtime models it. CoreLib compiles CULong per OS: uint on Windows, nuint
    // elsewhere. Its Value is always an nuint, zero-extended from the storage on 64-bit Windows.
    private readonly CULong _value;

    // Every member that depends on the storage width branches on Is32Bit, and has one side for uint
    // storage (Windows, and every 32-bit platform) and one for 64-bit nuint storage (64-bit Unix). Each
    // side is what the per-RID builds of this assembly used to compile, with uint or nuint as the storage
    // type. Unsafe.SizeOf<CULong>() is a constant to the JIT and to ILC, so only one side of each branch is
    // compiled into the generated code.
    private static bool Is32Bit
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Unsafe.SizeOf<CULong>() == sizeof(uint);
    }

    // The storage as a uint: exact when Is32Bit, and used only on that side.
    private uint Value32 => unchecked((uint)_value.Value);

    private NativeCULong(CULong value)
    {
        _value = value;
    }

    private static NativeCULong FromUInt32(uint value) => new(new CULong(value));

    // Used only on the 64-bit side, where CULong stores the nuint as it is.
    private static NativeCULong FromNUInt(nuint value) => new(new CULong(value));

    /// <summary>
    /// Constructs an instance from a 32-bit unsigned integer.
    /// </summary>
    /// <param name="value">The integer value.</param>
    public NativeCULong(uint value)
    {
        _value = new CULong(value);
    }

    /// <summary>
    /// Constructs an instance from a native-sized unsigned integer.
    /// </summary>
    /// <param name="value">The integer value.</param>
    /// <exception cref="OverflowException"><paramref name="value"/> is outside the range of the underlying storage type.</exception>
    public NativeCULong(nuint value)
    {
        // 32-bit storage throws when value exceeds uint.MaxValue (only possible on 64-bit Windows); 64-bit
        // storage needs no narrowing.
        _value = Is32Bit ? new CULong(checked((uint)value)) : new CULong(value);
    }

    /// <summary>
    /// The underlying integer value of this instance.
    /// </summary>
    public nuint Value => _value.Value;

    // ---- Explicit cast operators ----
    //
    // Each lossy conversion ships as a pair: the plain `operator` wraps/truncates silently,
    // and the paired `operator checked` throws OverflowException on out-of-range values.
    // The C# compiler routes calls in a `checked` context — including the project-wide
    // <CheckForOverflowUnderflow>true</CheckForOverflowUnderflow> setting in the csproj —
    // to the `operator checked` overload. Inside the `unchecked` body itself, the
    // `unchecked(...)` literal makes the behavior explicit even when the call site is
    // compiled `checked`.
    //
    // Conversions that are always exact on every supported platform (NativeCULong ← uint,
    // NativeCULong → ulong, NativeCULong → nuint) only have the plain operator — no
    // `operator checked` is needed.
    //
    // The generic-math path is also available: NativeCULong.CreateChecked(int) and
    // int.CreateChecked(nativeCULong) work via INumberBase&lt;T&gt;.

    /// <summary>Converts an <see cref="int"/> to a <see cref="NativeCULong"/>. Negative values wrap silently; the paired <see langword="checked"/> operator throws.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator NativeCULong(int value) => Is32Bit ? FromUInt32(unchecked((uint)value)) : FromNUInt(unchecked((nuint)value));
    /// <summary>Converts a <see cref="uint"/> to a <see cref="NativeCULong"/>. Always exact; widens to <see cref="nuint"/> storage on Unix.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator NativeCULong(uint value) => FromUInt32(value);
    /// <summary>Converts a <see cref="long"/> to a <see cref="NativeCULong"/>. Out-of-range values wrap silently; the paired <see langword="checked"/> operator throws.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator NativeCULong(long value) => Is32Bit ? FromUInt32(unchecked((uint)value)) : FromNUInt(unchecked((nuint)value));
    /// <summary>Converts a <see cref="ulong"/> to a <see cref="NativeCULong"/>. On Windows (32-bit storage), values above <see cref="uint.MaxValue"/> wrap silently; the paired <see langword="checked"/> operator throws. On Unix (64-bit storage), always exact.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator NativeCULong(ulong value) => Is32Bit ? FromUInt32(unchecked((uint)value)) : FromNUInt(unchecked((nuint)value));
    /// <summary>Converts an <see cref="nuint"/> to a <see cref="NativeCULong"/>. On Windows (32-bit storage), values above <see cref="uint.MaxValue"/> wrap silently. On Unix (64-bit storage), always exact.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator NativeCULong(nuint value) => Is32Bit ? FromUInt32(unchecked((uint)value)) : FromNUInt(value);

    /// <summary>Converts an <see cref="int"/> to a <see cref="NativeCULong"/>. Throws <see cref="System.OverflowException"/> on negative values.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator checked NativeCULong(int value) => new(checked((uint)value));
    /// <summary>Converts a <see cref="long"/> to a <see cref="NativeCULong"/>. Throws <see cref="System.OverflowException"/> on out-of-range values.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator checked NativeCULong(long value) => new(checked((nuint)value));
    /// <summary>Converts a <see cref="ulong"/> to a <see cref="NativeCULong"/>. On Windows (32-bit storage), throws <see cref="System.OverflowException"/> on values above <see cref="uint.MaxValue"/>. On Unix (64-bit storage), always succeeds.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator checked NativeCULong(ulong value) => new(checked((nuint)value));

    // The conversions out of NativeCULong read _value.Value, the storage zero-extended to nuint, so each
    // gives the same result, and throws in the same cases, as the same conversion from the storage type.

    /// <summary>Converts a <see cref="NativeCULong"/> to an <see cref="int"/>. Values above <see cref="int.MaxValue"/> wrap to negative silently; the paired <see langword="checked"/> operator throws.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator int(NativeCULong value) => unchecked((int)value._value.Value);
    /// <summary>Converts a <see cref="NativeCULong"/> to a <see cref="uint"/>. On Unix (64-bit storage), values above <see cref="uint.MaxValue"/> truncate silently; the paired <see langword="checked"/> operator throws. On Windows (32-bit storage), always exact.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator uint(NativeCULong value) => unchecked((uint)value._value.Value);
    /// <summary>Converts a <see cref="NativeCULong"/> to a <see cref="long"/>. On Unix (64-bit storage), values above <see cref="long.MaxValue"/> wrap to negative silently; the paired <see langword="checked"/> operator throws. On Windows (32-bit storage), always exact.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator long(NativeCULong value) => unchecked((long)value._value.Value);
    /// <summary>Converts a <see cref="NativeCULong"/> to a <see cref="ulong"/>. Always exact.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator ulong(NativeCULong value) => value._value.Value;
    /// <summary>Converts a <see cref="NativeCULong"/> to an <see cref="nuint"/>. Always exact.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator nuint(NativeCULong value) => value._value.Value;

    /// <summary>Converts a <see cref="NativeCULong"/> to an <see cref="int"/>. Throws <see cref="System.OverflowException"/> on values above <see cref="int.MaxValue"/>.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator checked int(NativeCULong value) => checked((int)value._value.Value);
    /// <summary>Converts a <see cref="NativeCULong"/> to a <see cref="uint"/>. On Unix (64-bit storage), throws <see cref="System.OverflowException"/> on values above <see cref="uint.MaxValue"/>. On Windows (32-bit storage), always succeeds.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator checked uint(NativeCULong value) => checked((uint)value._value.Value);
    /// <summary>Converts a <see cref="NativeCULong"/> to a <see cref="long"/>. On Unix (64-bit storage), throws <see cref="System.OverflowException"/> on values above <see cref="long.MaxValue"/>. On Windows (32-bit storage), always succeeds.</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator checked long(NativeCULong value) => checked((long)value._value.Value);
    /// <summary>Converts a <see cref="NativeCULong"/> to a <see cref="ulong"/>. Always succeeds (the conversion is exact on every supported platform).</summary>
    /// <param name="value">The value to convert.</param>
    public static explicit operator checked ulong(NativeCULong value) => value._value.Value;

    /// <summary>
    /// Returns a value indicating whether this instance is equal to a specified object.
    /// </summary>
    /// <param name="obj">An object to compare with this instance.</param>
    /// <returns><see langword="true"/> if <paramref name="obj"/> is an instance of <see cref="NativeCULong"/> and equals the value of this instance; otherwise, <see langword="false"/>.</returns>
    public override bool Equals([NotNullWhen(true)] object? obj) => obj is NativeCULong other && Equals(other);

    /// <summary>
    /// Returns a value indicating whether this instance is equal to a specified <see cref="NativeCULong"/> value.
    /// </summary>
    /// <param name="other">A <see cref="NativeCULong"/> value to compare to this instance.</param>
    /// <returns><see langword="true"/> if <paramref name="other"/> has the same value as this instance; otherwise, <see langword="false"/>.</returns>
    public bool Equals(NativeCULong other) => _value.Value == other._value.Value;

    // nuint's hash of a value that fits in 32 bits is uint's hash of it, so this is the storage type's
    // hash at either width.

    /// <summary>
    /// Returns the hash code for this instance.
    /// </summary>
    /// <returns>A 32-bit signed integer hash code.</returns>
    public override int GetHashCode() => _value.Value.GetHashCode();

    /// <summary>
    /// Converts the numeric value of this instance to its equivalent string representation.
    /// </summary>
    /// <returns>The string representation of the value of this instance, consisting of a sequence of digits ranging from 0 to 9 with no leading zeroes.</returns>
    public override string ToString() => Is32Bit ? Value32.ToString() : _value.Value.ToString();

    /// <summary>Converts the numeric value of this instance to its equivalent string representation using the specified format.</summary>
    /// <param name="format">A numeric format string.</param>
    /// <returns>The string representation of the value of this instance as specified by <paramref name="format" />.</returns>
    /// <exception cref="FormatException"><paramref name="format" /> is invalid.</exception>
    public string ToString([StringSyntax(StringSyntaxAttribute.NumericFormat)] string? format) => Is32Bit ? Value32.ToString(format) : _value.Value.ToString(format);

    /// <summary>Converts the numeric value of this instance to its equivalent string representation using the specified culture-specific format information.</summary>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    /// <returns>The string representation of the value of this instance as specified by <paramref name="provider" />.</returns>
    public string ToString(IFormatProvider? provider) => Is32Bit ? Value32.ToString(provider) : _value.Value.ToString(provider);

    /// <inheritdoc cref="IFormattable.ToString(string?, IFormatProvider?)" />
    public string ToString(string? format, IFormatProvider? formatProvider) => Is32Bit ? Value32.ToString(format, formatProvider) : _value.Value.ToString(format, formatProvider);

    //
    // IAdditionOperators
    //

    /// <inheritdoc cref="IAdditionOperators{TSelf, TOther, TResult}.op_Addition(TSelf, TOther)" />
    public static NativeCULong operator +(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(unchecked(left.Value32 + right.Value32)) : FromNUInt(unchecked(left._value.Value + right._value.Value));

    /// <inheritdoc cref="IAdditionOperators{TSelf, TOther, TResult}.op_Addition(TSelf, TOther)" />
    public static NativeCULong operator checked +(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(checked(left.Value32 + right.Value32)) : FromNUInt(checked(left._value.Value + right._value.Value));

    //
    // IAdditiveIdentity
    //

    /// <inheritdoc cref="IAdditiveIdentity{TSelf, TResult}.AdditiveIdentity" />
    static NativeCULong IAdditiveIdentity<NativeCULong, NativeCULong>.AdditiveIdentity => FromUInt32(0);

    //
    // IBinaryInteger
    //

    /// <inheritdoc cref="IBinaryInteger{TSelf}.DivRem(TSelf, TSelf)" />
    public static (NativeCULong Quotient, NativeCULong Remainder) DivRem(NativeCULong left, NativeCULong right)
    {
        if (Is32Bit)
        {
            (uint quotient32, uint remainder32) = uint.DivRem(left.Value32, right.Value32);
            return (FromUInt32(quotient32), FromUInt32(remainder32));
        }

        (nuint quotient, nuint remainder) = nuint.DivRem(left._value.Value, right._value.Value);
        return (FromNUInt(quotient), FromNUInt(remainder));
    }

    /// <inheritdoc cref="IBinaryInteger{TSelf}.LeadingZeroCount(TSelf)" />
    public static NativeCULong LeadingZeroCount(NativeCULong value) => Is32Bit ? FromUInt32(uint.LeadingZeroCount(value.Value32)) : FromNUInt(nuint.LeadingZeroCount(value._value.Value));

    /// <inheritdoc cref="IBinaryInteger{TSelf}.PopCount(TSelf)" />
    public static NativeCULong PopCount(NativeCULong value) => Is32Bit ? FromUInt32(uint.PopCount(value.Value32)) : FromNUInt(nuint.PopCount(value._value.Value));

    /// <inheritdoc cref="IBinaryInteger{TSelf}.RotateLeft(TSelf, int)" />
    public static NativeCULong RotateLeft(NativeCULong value, int rotateAmount) => Is32Bit ? FromUInt32(uint.RotateLeft(value.Value32, rotateAmount)) : FromNUInt(nuint.RotateLeft(value._value.Value, rotateAmount));

    /// <inheritdoc cref="IBinaryInteger{TSelf}.RotateRight(TSelf, int)" />
    public static NativeCULong RotateRight(NativeCULong value, int rotateAmount) => Is32Bit ? FromUInt32(uint.RotateRight(value.Value32, rotateAmount)) : FromNUInt(nuint.RotateRight(value._value.Value, rotateAmount));

    /// <inheritdoc cref="IBinaryInteger{TSelf}.TrailingZeroCount(TSelf)" />
    public static NativeCULong TrailingZeroCount(NativeCULong value) => Is32Bit ? FromUInt32(uint.TrailingZeroCount(value.Value32)) : FromNUInt(nuint.TrailingZeroCount(value._value.Value));

    /// <inheritdoc cref="IBinaryInteger{TSelf}.GetShortestBitLength()" />
    int IBinaryInteger<NativeCULong>.GetShortestBitLength()
        => (Unsafe.SizeOf<CULong>() * 8) - (Is32Bit ? BitOperations.LeadingZeroCount(Value32) : BitOperations.LeadingZeroCount(_value.Value));

    /// <inheritdoc cref="IBinaryInteger{TSelf}.GetByteCount()" />
    int IBinaryInteger<NativeCULong>.GetByteCount() => Unsafe.SizeOf<CULong>();

    /// <inheritdoc cref="IBinaryInteger{TSelf}.TryWriteLittleEndian(Span{byte}, out int)" />
    bool IBinaryInteger<NativeCULong>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
    {
        if (destination.Length >= Unsafe.SizeOf<CULong>())
        {
            if (Is32Bit)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(destination, Value32);
            }
            else
            {
                BinaryPrimitives.WriteUIntPtrLittleEndian(destination, _value.Value);
            }

            bytesWritten = Unsafe.SizeOf<CULong>();
            return true;
        }
        else
        {
            bytesWritten = 0;
            return false;
        }
    }

    /// <inheritdoc cref="IBinaryInteger{TSelf}.TryWriteBigEndian(Span{byte}, out int)" />
    bool IBinaryInteger<NativeCULong>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
    {
        if (destination.Length >= Unsafe.SizeOf<CULong>())
        {
            if (Is32Bit)
            {
                BinaryPrimitives.WriteUInt32BigEndian(destination, Value32);
            }
            else
            {
                BinaryPrimitives.WriteUIntPtrBigEndian(destination, _value.Value);
            }

            bytesWritten = Unsafe.SizeOf<CULong>();
            return true;
        }
        else
        {
            bytesWritten = 0;
            return false;
        }
    }

    /// <inheritdoc cref="IBinaryInteger{TSelf}.TryReadLittleEndian(ReadOnlySpan{byte}, bool, out TSelf)" />
    static bool IBinaryInteger<NativeCULong>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out NativeCULong value)
    {
        bool succeeded;
        if (Is32Bit)
        {
            succeeded = ReadLittleEndianAs(source, isUnsigned, out uint value32);
            value = FromUInt32(value32);
        }
        else
        {
            succeeded = ReadLittleEndianAs(source, isUnsigned, out nuint valueN);
            value = FromNUInt(valueN);
        }
        return succeeded;
    }

    /// <inheritdoc cref="IBinaryInteger{TSelf}.TryReadBigEndian(ReadOnlySpan{byte}, bool, out TSelf)" />
    static bool IBinaryInteger<NativeCULong>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out NativeCULong value)
    {
        bool succeeded;
        if (Is32Bit)
        {
            succeeded = ReadBigEndianAs(source, isUnsigned, out uint value32);
            value = FromUInt32(value32);
        }
        else
        {
            succeeded = ReadBigEndianAs(source, isUnsigned, out nuint valueN);
            value = FromNUInt(valueN);
        }
        return succeeded;
    }

    // The storage type's TryRead*Endian carry the whole contract: a shorter source is zero-extended, a longer
    // one is accepted only when its extra high-order bytes are zero, and with isUnsigned false a set
    // sign bit is a negative value, which fails. They are explicit interface implementations, so they
    // are reachable only through a type parameter.
    private static bool ReadBigEndianAs<T>(ReadOnlySpan<byte> source, bool isUnsigned, out T value)
        where T : IBinaryInteger<T>
        => T.TryReadBigEndian(source, isUnsigned, out value);

    private static bool ReadLittleEndianAs<T>(ReadOnlySpan<byte> source, bool isUnsigned, out T value)
        where T : IBinaryInteger<T>
        => T.TryReadLittleEndian(source, isUnsigned, out value);

    //
    // IBinaryNumber
    //

    /// <inheritdoc cref="IBinaryNumber{TSelf}.IsPow2(TSelf)" />
    public static bool IsPow2(NativeCULong value) => Is32Bit ? uint.IsPow2(value.Value32) : nuint.IsPow2(value._value.Value);

    /// <inheritdoc cref="IBinaryNumber{TSelf}.Log2(TSelf)" />
    public static NativeCULong Log2(NativeCULong value) => Is32Bit ? FromUInt32(uint.Log2(value.Value32)) : FromNUInt(nuint.Log2(value._value.Value));

    //
    // IBitwiseOperators
    //

    /// <inheritdoc cref="IBitwiseOperators{TSelf, TOther, TResult}.op_BitwiseAnd(TSelf, TOther)" />
    public static NativeCULong operator &(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(left.Value32 & right.Value32) : FromNUInt(left._value.Value & right._value.Value);

    /// <inheritdoc cref="IBitwiseOperators{TSelf, TOther, TResult}.op_BitwiseOr(TSelf, TOther)" />
    public static NativeCULong operator |(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(left.Value32 | right.Value32) : FromNUInt(left._value.Value | right._value.Value);

    /// <inheritdoc cref="IBitwiseOperators{TSelf, TOther, TResult}.op_ExclusiveOr(TSelf, TOther)" />
    public static NativeCULong operator ^(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(left.Value32 ^ right.Value32) : FromNUInt(left._value.Value ^ right._value.Value);

    /// <inheritdoc cref="IBitwiseOperators{TSelf, TOther, TResult}.op_OnesComplement(TSelf)" />
    public static NativeCULong operator ~(NativeCULong value) => Is32Bit ? FromUInt32(~value.Value32) : FromNUInt(~value._value.Value);

    //
    // IComparable
    //

    /// <inheritdoc cref="IComparable.CompareTo(object?)" />
    public int CompareTo(object? obj)
    {
        if (obj is NativeCULong other)
        {
            return CompareTo(other);
        }
        return (obj is null) ? 1 : throw new ArgumentException("Object must be of type NativeCULong.", nameof(obj));
    }

    /// <inheritdoc cref="IComparable{T}.CompareTo(T)" />
    public int CompareTo(NativeCULong value) => _value.Value.CompareTo(value._value.Value);

    //
    // IComparisonOperators
    //

    /// <inheritdoc cref="IComparisonOperators{TSelf, TOther, TResult}.op_LessThan(TSelf, TOther)" />
    public static bool operator <(NativeCULong left, NativeCULong right) => left._value.Value < right._value.Value;

    /// <inheritdoc cref="IComparisonOperators{TSelf, TOther, TResult}.op_LessThanOrEqual(TSelf, TOther)" />
    public static bool operator <=(NativeCULong left, NativeCULong right) => left._value.Value <= right._value.Value;

    /// <inheritdoc cref="IComparisonOperators{TSelf, TOther, TResult}.op_GreaterThan(TSelf, TOther)" />
    public static bool operator >(NativeCULong left, NativeCULong right) => left._value.Value > right._value.Value;

    /// <inheritdoc cref="IComparisonOperators{TSelf, TOther, TResult}.op_GreaterThanOrEqual(TSelf, TOther)" />
    public static bool operator >=(NativeCULong left, NativeCULong right) => left._value.Value >= right._value.Value;

    //
    // IDecrementOperators
    //

    /// <inheritdoc cref="IDecrementOperators{TSelf}.op_Decrement(TSelf)" />
    public static NativeCULong operator --(NativeCULong value) => Is32Bit ? FromUInt32(unchecked(value.Value32 - 1)) : FromNUInt(unchecked(value._value.Value - 1));

    /// <inheritdoc cref="IDecrementOperators{TSelf}.op_Decrement(TSelf)" />
    public static NativeCULong operator checked --(NativeCULong value) => Is32Bit ? FromUInt32(checked(value.Value32 - 1)) : FromNUInt(checked(value._value.Value - 1));

    //
    // IDivisionOperators
    //

    /// <inheritdoc cref="IDivisionOperators{TSelf, TOther, TResult}.op_Division(TSelf, TOther)" />
    public static NativeCULong operator /(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(left.Value32 / right.Value32) : FromNUInt(left._value.Value / right._value.Value);

    /// <inheritdoc cref="IDivisionOperators{TSelf, TOther, TResult}.op_CheckedDivision(TSelf, TOther)" />
    static NativeCULong IDivisionOperators<NativeCULong, NativeCULong, NativeCULong>.operator checked /(NativeCULong left, NativeCULong right) => left / right;

    //
    // IEqualityOperators
    //

    /// <inheritdoc cref="IEqualityOperators{TSelf, TOther, TResult}.op_Equality(TSelf, TOther)" />
    public static bool operator ==(NativeCULong left, NativeCULong right) => left._value.Value == right._value.Value;

    /// <inheritdoc cref="IEqualityOperators{TSelf, TOther, TResult}.op_Inequality(TSelf, TOther)" />
    public static bool operator !=(NativeCULong left, NativeCULong right) => left._value.Value != right._value.Value;

    //
    // IIncrementOperators
    //

    /// <inheritdoc cref="IIncrementOperators{TSelf}.op_Increment(TSelf)" />
    public static NativeCULong operator ++(NativeCULong value) => Is32Bit ? FromUInt32(unchecked(value.Value32 + 1)) : FromNUInt(unchecked(value._value.Value + 1));

    /// <inheritdoc cref="IIncrementOperators{TSelf}.op_CheckedIncrement(TSelf)" />
    public static NativeCULong operator checked ++(NativeCULong value) => Is32Bit ? FromUInt32(checked(value.Value32 + 1)) : FromNUInt(checked(value._value.Value + 1));

    //
    // IMinMaxValue
    //

    /// <inheritdoc cref="IMinMaxValue{TSelf}.MinValue" />
    public static NativeCULong MinValue => FromUInt32(uint.MinValue);

    /// <inheritdoc cref="IMinMaxValue{TSelf}.MaxValue" />
    public static NativeCULong MaxValue => Is32Bit ? FromUInt32(uint.MaxValue) : FromNUInt(nuint.MaxValue);

    //
    // IModulusOperators
    //

    /// <inheritdoc cref="IModulusOperators{TSelf, TOther, TResult}.op_Modulus(TSelf, TOther)" />
    public static NativeCULong operator %(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(left.Value32 % right.Value32) : FromNUInt(left._value.Value % right._value.Value);

    //
    // IMultiplicativeIdentity
    //

    /// <inheritdoc cref="IMultiplicativeIdentity{TSelf, TResult}.MultiplicativeIdentity" />
    static NativeCULong IMultiplicativeIdentity<NativeCULong, NativeCULong>.MultiplicativeIdentity => FromUInt32(1);

    //
    // IMultiplyOperators
    //

    /// <inheritdoc cref="IMultiplyOperators{TSelf, TOther, TResult}.op_Multiply(TSelf, TOther)" />
    public static NativeCULong operator *(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(unchecked(left.Value32 * right.Value32)) : FromNUInt(unchecked(left._value.Value * right._value.Value));

    /// <inheritdoc cref="IMultiplyOperators{TSelf, TOther, TResult}.op_CheckedMultiply(TSelf, TOther)" />
    public static NativeCULong operator checked *(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(checked(left.Value32 * right.Value32)) : FromNUInt(checked(left._value.Value * right._value.Value));

    //
    // INumber
    //

    /// <summary>Returns the absolute value of <paramref name="value"/>. For the unsigned <see cref="NativeCULong"/> type this is the identity function.</summary>
    /// <param name="value">The value.</param>
    /// <returns><paramref name="value"/> unchanged.</returns>
    public static NativeCULong Abs(NativeCULong value) => value;

    /// <inheritdoc cref="INumber{TSelf}.Clamp(TSelf, TSelf, TSelf)" />
    public static NativeCULong Clamp(NativeCULong value, NativeCULong min, NativeCULong max) => Is32Bit ? FromUInt32(uint.Clamp(value.Value32, min.Value32, max.Value32)) : FromNUInt(nuint.Clamp(value._value.Value, min._value.Value, max._value.Value));

    /// <inheritdoc cref="INumber{TSelf}.CopySign(TSelf, TSelf)" />
    public static NativeCULong CopySign(NativeCULong value, NativeCULong sign) => value;

    /// <summary>Converts <paramref name="value"/> to a <see cref="NativeCULong"/>, throwing <see cref="OverflowException"/> if the value is outside the representable range.</summary>
    /// <typeparam name="TOther">The type of the source value.</typeparam>
    /// <param name="value">The value to convert.</param>
    /// <returns>The converted <see cref="NativeCULong"/>.</returns>
    /// <exception cref="NotSupportedException">No conversion path exists for <typeparamref name="TOther"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static NativeCULong CreateChecked<TOther>(TOther value)
        where TOther : INumberBase<TOther>
    {
        NativeCULong result;
        if (typeof(TOther) == typeof(NativeCULong))
        {
            result = (NativeCULong)(object)value;
        }
        else if (!TryConvertFromChecked(value, out result) && !TOther.TryConvertToChecked(value, out result))
        {
            throw new NotSupportedException();
        }
        return result;
    }

    /// <summary>Converts <paramref name="value"/> to a <see cref="NativeCULong"/>, saturating at <see cref="MinValue"/> or <see cref="MaxValue"/> if the value is outside the representable range.</summary>
    /// <typeparam name="TOther">The type of the source value.</typeparam>
    /// <param name="value">The value to convert.</param>
    /// <returns>The converted <see cref="NativeCULong"/>.</returns>
    /// <exception cref="NotSupportedException">No conversion path exists for <typeparamref name="TOther"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static NativeCULong CreateSaturating<TOther>(TOther value)
        where TOther : INumberBase<TOther>
    {
        NativeCULong result;
        if (typeof(TOther) == typeof(NativeCULong))
        {
            result = (NativeCULong)(object)value;
        }
        else if (!TryConvertFromSaturating(value, out result) && !TOther.TryConvertToSaturating(value, out result))
        {
            throw new NotSupportedException();
        }
        return result;
    }

    /// <summary>Converts <paramref name="value"/> to a <see cref="NativeCULong"/>, truncating any bits that do not fit in the representable range.</summary>
    /// <typeparam name="TOther">The type of the source value.</typeparam>
    /// <param name="value">The value to convert.</param>
    /// <returns>The converted <see cref="NativeCULong"/>.</returns>
    /// <exception cref="NotSupportedException">No conversion path exists for <typeparamref name="TOther"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static NativeCULong CreateTruncating<TOther>(TOther value)
        where TOther : INumberBase<TOther>
    {
        NativeCULong result;
        if (typeof(TOther) == typeof(NativeCULong))
        {
            result = (NativeCULong)(object)value;
        }
        else if (!TryConvertFromTruncating(value, out result) && !TOther.TryConvertToTruncating(value, out result))
        {
            throw new NotSupportedException();
        }
        return result;
    }

    /// <summary>Always returns <see langword="false"/>; <see cref="NativeCULong"/> is an unsigned type and can never be negative.</summary>
    /// <param name="value">The value (ignored).</param>
    /// <returns><see langword="false"/>.</returns>
    public static bool IsNegative(NativeCULong value) => false;

    /// <inheritdoc cref="INumber{TSelf}.Max(TSelf, TSelf)" />
    public static NativeCULong Max(NativeCULong x, NativeCULong y) => Is32Bit ? FromUInt32(uint.Max(x.Value32, y.Value32)) : FromNUInt(nuint.Max(x._value.Value, y._value.Value));

    /// <summary>Returns the value with the larger magnitude. For the unsigned <see cref="NativeCULong"/> type this is equivalent to <see cref="Max(NativeCULong, NativeCULong)"/>.</summary>
    /// <param name="x">The first value.</param>
    /// <param name="y">The second value.</param>
    /// <returns>The larger of <paramref name="x"/> and <paramref name="y"/>.</returns>
    public static NativeCULong MaxMagnitude(NativeCULong x, NativeCULong y) => Max(x, y);

    /// <inheritdoc cref="INumber{TSelf}.Min(TSelf, TSelf)" />
    public static NativeCULong Min(NativeCULong x, NativeCULong y) => Is32Bit ? FromUInt32(uint.Min(x.Value32, y.Value32)) : FromNUInt(nuint.Min(x._value.Value, y._value.Value));

    /// <summary>Returns the value with the smaller magnitude. For the unsigned <see cref="NativeCULong"/> type this is equivalent to <see cref="Min(NativeCULong, NativeCULong)"/>.</summary>
    /// <param name="x">The first value.</param>
    /// <param name="y">The second value.</param>
    /// <returns>The smaller of <paramref name="x"/> and <paramref name="y"/>.</returns>
    public static NativeCULong MinMagnitude(NativeCULong x, NativeCULong y) => Min(x, y);

    /// <summary>Parses a string representation of an integer into a <see cref="NativeCULong"/> using the specified <see cref="System.Globalization.NumberStyles"/> and format provider.</summary>
    /// <param name="s">The string to parse.</param>
    /// <param name="style">A bitwise combination of <see cref="System.Globalization.NumberStyles"/> values that indicates the permitted format of <paramref name="s"/>.</param>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    /// <returns>The parsed <see cref="NativeCULong"/>.</returns>
    public static NativeCULong Parse(string s, NumberStyles style, IFormatProvider? provider) => Is32Bit ? FromUInt32(uint.Parse(s, style, provider)) : FromNUInt(nuint.Parse(s, style, provider));

    /// <summary>Parses a span of characters representing an integer into a <see cref="NativeCULong"/> using the specified <see cref="System.Globalization.NumberStyles"/> and format provider.</summary>
    /// <param name="s">The span to parse.</param>
    /// <param name="style">A bitwise combination of <see cref="System.Globalization.NumberStyles"/> values that indicates the permitted format of <paramref name="s"/>.</param>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    /// <returns>The parsed <see cref="NativeCULong"/>.</returns>
    public static NativeCULong Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => Is32Bit ? FromUInt32(uint.Parse(s, style, provider)) : FromNUInt(nuint.Parse(s, style, provider));

    /// <summary>Parses a span of UTF-8 characters representing an integer into a <see cref="NativeCULong"/> using the specified <see cref="System.Globalization.NumberStyles"/> and format provider.</summary>
    /// <param name="utf8Text">The span of UTF-8 characters to parse.</param>
    /// <param name="style">A bitwise combination of <see cref="System.Globalization.NumberStyles"/> values that indicates the permitted format of <paramref name="utf8Text"/>.</param>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    /// <returns>The parsed <see cref="NativeCULong"/>.</returns>
    public static NativeCULong Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => Is32Bit ? FromUInt32(uint.Parse(utf8Text, style, provider)) : FromNUInt(nuint.Parse(utf8Text, style, provider));

    /// <inheritdoc cref="INumber{TSelf}.Sign(TSelf)" />
    public static int Sign(NativeCULong value) => nuint.Sign(value._value.Value);

    /// <summary>Attempts to parse a string as a <see cref="NativeCULong"/> using the specified <see cref="System.Globalization.NumberStyles"/> and format provider. Returns <see langword="true"/> and sets <paramref name="result"/> on success.</summary>
    /// <param name="s">The string to parse.</param>
    /// <param name="style">A bitwise combination of <see cref="System.Globalization.NumberStyles"/> values.</param>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    /// <param name="result">When this method returns, contains the parsed value on success, or <see langword="default"/> on failure.</param>
    /// <returns><see langword="true"/> if <paramref name="s"/> was parsed successfully; otherwise, <see langword="false"/>.</returns>
    public static bool TryParse([NotNullWhen(true)] string? s, NumberStyles style, IFormatProvider? provider, out NativeCULong result)
    {
        bool succeeded;
        if (Is32Bit)
        {
            succeeded = uint.TryParse(s, style, provider, out uint result32);
            result = FromUInt32(result32);
        }
        else
        {
            succeeded = nuint.TryParse(s, style, provider, out nuint resultN);
            result = FromNUInt(resultN);
        }
        return succeeded;
    }

    /// <summary>Attempts to parse a span of characters as a <see cref="NativeCULong"/> using the specified <see cref="System.Globalization.NumberStyles"/> and format provider. Returns <see langword="true"/> and sets <paramref name="result"/> on success.</summary>
    /// <param name="s">The span to parse.</param>
    /// <param name="style">A bitwise combination of <see cref="System.Globalization.NumberStyles"/> values.</param>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    /// <param name="result">When this method returns, contains the parsed value on success, or <see langword="default"/> on failure.</param>
    /// <returns><see langword="true"/> if <paramref name="s"/> was parsed successfully; otherwise, <see langword="false"/>.</returns>
    public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out NativeCULong result)
    {
        bool succeeded;
        if (Is32Bit)
        {
            succeeded = uint.TryParse(s, style, provider, out uint result32);
            result = FromUInt32(result32);
        }
        else
        {
            succeeded = nuint.TryParse(s, style, provider, out nuint resultN);
            result = FromNUInt(resultN);
        }
        return succeeded;
    }

    /// <summary>Attempts to parse a span of UTF-8 characters as a <see cref="NativeCULong"/> using the specified <see cref="System.Globalization.NumberStyles"/> and format provider. Returns <see langword="true"/> and sets <paramref name="result"/> on success.</summary>
    /// <param name="utf8Text">The span of UTF-8 characters to parse.</param>
    /// <param name="style">A bitwise combination of <see cref="System.Globalization.NumberStyles"/> values.</param>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    /// <param name="result">When this method returns, contains the parsed value on success, or <see langword="default"/> on failure.</param>
    /// <returns><see langword="true"/> if <paramref name="utf8Text"/> was parsed successfully; otherwise, <see langword="false"/>.</returns>
    public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out NativeCULong result)
    {
        bool succeeded;
        if (Is32Bit)
        {
            succeeded = uint.TryParse(utf8Text, style, provider, out uint result32);
            result = FromUInt32(result32);
        }
        else
        {
            succeeded = nuint.TryParse(utf8Text, style, provider, out nuint resultN);
            result = FromNUInt(resultN);
        }
        return succeeded;
    }

    //
    // INumberBase
    //

    /// <inheritdoc cref="INumberBase{TSelf}.One" />
    static NativeCULong INumberBase<NativeCULong>.One => FromUInt32(1);

    /// <inheritdoc cref="INumberBase{TSelf}.Zero" />
    static NativeCULong INumberBase<NativeCULong>.Zero => FromUInt32(0);

    /// <inheritdoc cref="INumberBase{TSelf}.Radix" />
    static int INumberBase<NativeCULong>.Radix => 2;

    /// <inheritdoc cref="INumberBase{TSelf}.IsCanonical(TSelf)" />
    static bool INumberBase<NativeCULong>.IsCanonical(NativeCULong value) => true;

    /// <inheritdoc cref="INumberBase{TSelf}.IsComplexNumber(TSelf)" />
    static bool INumberBase<NativeCULong>.IsComplexNumber(NativeCULong value) => false;

    /// <inheritdoc cref="INumberBase{TSelf}.IsEvenInteger(TSelf)" />
    static bool INumberBase<NativeCULong>.IsEvenInteger(NativeCULong value) => (value._value.Value & 1) == 0;

    /// <inheritdoc cref="INumberBase{TSelf}.IsFinite(TSelf)" />
    static bool INumberBase<NativeCULong>.IsFinite(NativeCULong value) => true;

    /// <inheritdoc cref="INumberBase{TSelf}.IsImaginaryNumber(TSelf)" />
    static bool INumberBase<NativeCULong>.IsImaginaryNumber(NativeCULong value) => false;

    /// <inheritdoc cref="INumberBase{TSelf}.IsInfinity(TSelf)" />
    static bool INumberBase<NativeCULong>.IsInfinity(NativeCULong value) => false;

    /// <inheritdoc cref="INumberBase{TSelf}.IsInteger(TSelf)" />
    static bool INumberBase<NativeCULong>.IsInteger(NativeCULong value) => true;

    /// <inheritdoc cref="INumberBase{TSelf}.IsNaN(TSelf)" />
    static bool INumberBase<NativeCULong>.IsNaN(NativeCULong value) => false;

    /// <inheritdoc cref="INumberBase{TSelf}.IsNegativeInfinity(TSelf)" />
    static bool INumberBase<NativeCULong>.IsNegativeInfinity(NativeCULong value) => false;

    /// <inheritdoc cref="INumberBase{TSelf}.IsNormal(TSelf)" />
    static bool INumberBase<NativeCULong>.IsNormal(NativeCULong value) => value._value.Value != 0;

    /// <inheritdoc cref="INumberBase{TSelf}.IsOddInteger(TSelf)" />
    static bool INumberBase<NativeCULong>.IsOddInteger(NativeCULong value) => (value._value.Value & 1) != 0;

    /// <inheritdoc cref="INumberBase{TSelf}.IsPositive(TSelf)" />
    static bool INumberBase<NativeCULong>.IsPositive(NativeCULong value) => true;

    /// <inheritdoc cref="INumberBase{TSelf}.IsPositiveInfinity(TSelf)" />
    static bool INumberBase<NativeCULong>.IsPositiveInfinity(NativeCULong value) => false;

    /// <inheritdoc cref="INumberBase{TSelf}.IsRealNumber(TSelf)" />
    static bool INumberBase<NativeCULong>.IsRealNumber(NativeCULong value) => true;

    /// <inheritdoc cref="INumberBase{TSelf}.IsSubnormal(TSelf)" />
    static bool INumberBase<NativeCULong>.IsSubnormal(NativeCULong value) => false;

    /// <inheritdoc cref="INumberBase{TSelf}.IsZero(TSelf)" />
    static bool INumberBase<NativeCULong>.IsZero(NativeCULong value) => value._value.Value == 0;

    /// <inheritdoc cref="INumberBase{TSelf}.MaxMagnitudeNumber(TSelf, TSelf)" />
    static NativeCULong INumberBase<NativeCULong>.MaxMagnitudeNumber(NativeCULong x, NativeCULong y) => Max(x, y);

    /// <inheritdoc cref="INumberBase{TSelf}.MinMagnitudeNumber(TSelf, TSelf)" />
    static NativeCULong INumberBase<NativeCULong>.MinMagnitudeNumber(NativeCULong x, NativeCULong y) => Min(x, y);

    // Conversion surface, following the BCL primitive pattern (see UInt128.cs and Int32.cs
    // in dotnet/runtime). The public CreateChecked/Saturating/Truncating above use the
    // standard BCL dispatch (typeof identity → TryConvertFromX → TOther.TryConvertToX),
    // so the inbound workers below are now reachable by name from CreateXxx, which lets
    // them be `private static`.
    //
    // The asymmetry between From and To follows UInt128: TryConvertFromX has a private
    // worker (called by both CreateXxx and the explicit-interface forwarder); TryConvertToX
    // is implemented inline in the explicit-interface impl with no separate worker, because
    // it is only ever reached through interface dispatch from other types' CreateXxx — no
    // same-type caller invokes it by name.
    //
    // The From workers enumerate every numeric source type explicitly (the 17-type typeof
    // OR-chain). Keep that list in sync with the Create_AllSupportedSources_RoundTripZero
    // smoke matrix in NativeCULongTests.ConversionsFrom.cs — if a type is added here, the
    // matrix needs a matching row across all three directions, and vice versa.
    //
    // Each worker delegates the actual conversion to the storage type's CreateXxx (uint
    // when Is32Bit, nuint otherwise), whose BCL table already encodes the full signed/unsigned/
    // float/decimal matrix. Source types not in the table fall through to
    // TOther.TryConvertToX (which always returns false for NativeCULong — BCL primitives
    // don't list our type in their To-tables) and ultimately to NotSupportedException —
    // matching the BCL contract.

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryConvertFromChecked<TOther>(TOther value, out NativeCULong result)
        where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(byte) || typeof(TOther) == typeof(sbyte) ||
            typeof(TOther) == typeof(short) || typeof(TOther) == typeof(ushort) ||
            typeof(TOther) == typeof(int) || typeof(TOther) == typeof(uint) ||
            typeof(TOther) == typeof(long) || typeof(TOther) == typeof(ulong) ||
            typeof(TOther) == typeof(nint) || typeof(TOther) == typeof(nuint) ||
            typeof(TOther) == typeof(Int128) || typeof(TOther) == typeof(UInt128) ||
            typeof(TOther) == typeof(char) || typeof(TOther) == typeof(decimal) ||
            typeof(TOther) == typeof(float) || typeof(TOther) == typeof(Half) ||
            typeof(TOther) == typeof(double))
        {
            result = Is32Bit ? FromUInt32(uint.CreateChecked(value)) : FromNUInt(nuint.CreateChecked(value));
            return true;
        }
        result = default;
        return false;
    }

    /// <inheritdoc cref="INumberBase{TSelf}.TryConvertFromChecked{TOther}(TOther, out TSelf)" />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool INumberBase<NativeCULong>.TryConvertFromChecked<TOther>(TOther value, out NativeCULong result)
        => TryConvertFromChecked(value, out result);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryConvertFromSaturating<TOther>(TOther value, out NativeCULong result)
        where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(byte) || typeof(TOther) == typeof(sbyte) ||
            typeof(TOther) == typeof(short) || typeof(TOther) == typeof(ushort) ||
            typeof(TOther) == typeof(int) || typeof(TOther) == typeof(uint) ||
            typeof(TOther) == typeof(long) || typeof(TOther) == typeof(ulong) ||
            typeof(TOther) == typeof(nint) || typeof(TOther) == typeof(nuint) ||
            typeof(TOther) == typeof(Int128) || typeof(TOther) == typeof(UInt128) ||
            typeof(TOther) == typeof(char) || typeof(TOther) == typeof(decimal) ||
            typeof(TOther) == typeof(float) || typeof(TOther) == typeof(Half) ||
            typeof(TOther) == typeof(double))
        {
            result = Is32Bit ? FromUInt32(uint.CreateSaturating(value)) : FromNUInt(nuint.CreateSaturating(value));
            return true;
        }
        result = default;
        return false;
    }

    /// <inheritdoc cref="INumberBase{TSelf}.TryConvertFromSaturating{TOther}(TOther, out TSelf)" />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool INumberBase<NativeCULong>.TryConvertFromSaturating<TOther>(TOther value, out NativeCULong result)
        => TryConvertFromSaturating(value, out result);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryConvertFromTruncating<TOther>(TOther value, out NativeCULong result)
        where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(byte) || typeof(TOther) == typeof(sbyte) ||
            typeof(TOther) == typeof(short) || typeof(TOther) == typeof(ushort) ||
            typeof(TOther) == typeof(int) || typeof(TOther) == typeof(uint) ||
            typeof(TOther) == typeof(long) || typeof(TOther) == typeof(ulong) ||
            typeof(TOther) == typeof(nint) || typeof(TOther) == typeof(nuint) ||
            typeof(TOther) == typeof(Int128) || typeof(TOther) == typeof(UInt128) ||
            typeof(TOther) == typeof(char) || typeof(TOther) == typeof(decimal) ||
            typeof(TOther) == typeof(float) || typeof(TOther) == typeof(Half) ||
            typeof(TOther) == typeof(double))
        {
            result = Is32Bit ? FromUInt32(uint.CreateTruncating(value)) : FromNUInt(nuint.CreateTruncating(value));
            return true;
        }
        result = default;
        return false;
    }

    /// <inheritdoc cref="INumberBase{TSelf}.TryConvertFromTruncating{TOther}(TOther, out TSelf)" />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool INumberBase<NativeCULong>.TryConvertFromTruncating<TOther>(TOther value, out NativeCULong result)
        => TryConvertFromTruncating(value, out result);

    // TryConvertToX dispatches through two paths:
    //   - Signed-integer targets (sbyte, short, int, long, nint, Int128) are narrowed
    //     directly with the appropriate semantics. Per the BCL same-sign-in-From-table
    //     convention, these types' From-tables don't list ulong as a source, so the
    //     fallback below would miss them.
    //   - All other targets (byte, ushort, uint, ulong, UInt128, nuint, char, decimal,
    //     Half, float, double) delegate to TOther.TryConvertFromChecked with a ulong
    //     source — the BCL primitives serve those from their own from-tables.

    /// <inheritdoc cref="INumberBase{TSelf}.TryConvertToChecked{TOther}(TSelf, out TOther)" />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool INumberBase<NativeCULong>.TryConvertToChecked<TOther>(NativeCULong value, [MaybeNullWhen(false)] out TOther result)
    {
        ulong v = value._value.Value;

        if (typeof(TOther) == typeof(sbyte)) { sbyte r = checked((sbyte)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(short)) { short r = checked((short)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(int)) { int r = checked((int)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(long)) { long r = checked((long)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(nint)) { nint r = checked((nint)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(Int128)) { Int128 r = v; result = (TOther)(object)r; return true; }

        return ConvertULongToChecked(v, out result);
    }

    /// <inheritdoc cref="INumberBase{TSelf}.TryConvertToSaturating{TOther}(TSelf, out TOther)" />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool INumberBase<NativeCULong>.TryConvertToSaturating<TOther>(NativeCULong value, [MaybeNullWhen(false)] out TOther result)
    {
        ulong v = value._value.Value;

        // Ulong is non-negative, so only the upper bound can saturate: the value is capped at the target's
        // maximum, and then always fits.
        if (typeof(TOther) == typeof(sbyte)) { sbyte r = (sbyte)Math.Min(v, (ulong)sbyte.MaxValue); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(short)) { short r = (short)Math.Min(v, (ulong)short.MaxValue); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(int)) { int r = (int)Math.Min(v, int.MaxValue); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(long)) { long r = (long)Math.Min(v, long.MaxValue); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(nint)) { nint r = (nint)Math.Min(v, (ulong)nint.MaxValue); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(Int128)) { Int128 r = v; result = (TOther)(object)r; return true; }

        return ConvertULongToSaturating(v, out result);
    }

    /// <inheritdoc cref="INumberBase{TSelf}.TryConvertToTruncating{TOther}(TSelf, out TOther)" />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool INumberBase<NativeCULong>.TryConvertToTruncating<TOther>(NativeCULong value, [MaybeNullWhen(false)] out TOther result)
    {
        ulong v = value._value.Value;

        if (typeof(TOther) == typeof(sbyte)) { sbyte r = unchecked((sbyte)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(short)) { short r = unchecked((short)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(int)) { int r = unchecked((int)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(long)) { long r = unchecked((long)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(nint)) { nint r = unchecked((nint)v); result = (TOther)(object)r; return true; }
        if (typeof(TOther) == typeof(Int128)) { Int128 r = v; result = (TOther)(object)r; return true; }

        return ConvertULongToTruncating(v, out result);
    }

    // The rest of each TryConvertToXxx above: v holds the value exactly at either storage width, so
    // this is ulong's own conversion, through the dispatch CreateXxx uses. Neither half alone covers
    // every target: ulong.TryConvertFromXxx never lists ulong itself (CreateXxx handles the identity
    // first), and the floating-point targets (Half, float, double) are converted on ulong's side, by
    // ulong.TryConvertToXxx.
    private static bool ConvertULongToChecked<TOther>(ulong value, [MaybeNullWhen(false)] out TOther result)
        where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(ulong)) { result = (TOther)(object)value; return true; }
        return TOther.TryConvertFromChecked(value, out result) || ConvertToChecked<ulong, TOther>(value, out result);
    }

    private static bool ConvertULongToSaturating<TOther>(ulong value, [MaybeNullWhen(false)] out TOther result)
        where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(ulong)) { result = (TOther)(object)value; return true; }
        return TOther.TryConvertFromSaturating(value, out result) || ConvertToSaturating<ulong, TOther>(value, out result);
    }

    private static bool ConvertULongToTruncating<TOther>(ulong value, [MaybeNullWhen(false)] out TOther result)
        where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(ulong)) { result = (TOther)(object)value; return true; }
        return TOther.TryConvertFromTruncating(value, out result) || ConvertToTruncating<ulong, TOther>(value, out result);
    }

    // TFrom.TryConvertToXxx are explicit interface implementations too, reachable only through a type parameter.
    private static bool ConvertToChecked<TFrom, TOther>(TFrom value, [MaybeNullWhen(false)] out TOther result)
        where TFrom : INumberBase<TFrom>
        where TOther : INumberBase<TOther>
        => TFrom.TryConvertToChecked(value, out result);

    private static bool ConvertToSaturating<TFrom, TOther>(TFrom value, [MaybeNullWhen(false)] out TOther result)
        where TFrom : INumberBase<TFrom>
        where TOther : INumberBase<TOther>
        => TFrom.TryConvertToSaturating(value, out result);

    private static bool ConvertToTruncating<TFrom, TOther>(TFrom value, [MaybeNullWhen(false)] out TOther result)
        where TFrom : INumberBase<TFrom>
        where TOther : INumberBase<TOther>
        => TFrom.TryConvertToTruncating(value, out result);

    //
    // IParsable
    //

    /// <inheritdoc cref="IParsable{TSelf}.Parse(string, IFormatProvider?)" />
    public static NativeCULong Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);

    /// <inheritdoc cref="IParsable{TSelf}.TryParse(string?, IFormatProvider?, out TSelf)" />
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out NativeCULong result) => TryParse(s, NumberStyles.Integer, provider, out result);

    //
    // IShiftOperators
    //

    /// <inheritdoc cref="IShiftOperators{TSelf, TOther, TResult}.op_LeftShift(TSelf, TOther)" />
    public static NativeCULong operator <<(NativeCULong value, int shiftAmount) => Is32Bit ? FromUInt32(value.Value32 << shiftAmount) : FromNUInt(value._value.Value << shiftAmount);

    /// <inheritdoc cref="IShiftOperators{TSelf, TOther, TResult}.op_RightShift(TSelf, TOther)" />
    public static NativeCULong operator >>(NativeCULong value, int shiftAmount) => Is32Bit ? FromUInt32(value.Value32 >> shiftAmount) : FromNUInt(value._value.Value >> shiftAmount);

    /// <inheritdoc cref="IShiftOperators{TSelf, TOther, TResult}.op_UnsignedRightShift(TSelf, TOther)" />
    public static NativeCULong operator >>>(NativeCULong value, int shiftAmount) => Is32Bit ? FromUInt32(value.Value32 >>> shiftAmount) : FromNUInt(value._value.Value >>> shiftAmount);

    //
    // ISpanFormattable
    //

    /// <inheritdoc cref="ISpanFormattable.TryFormat(Span{char}, out int, ReadOnlySpan{char}, IFormatProvider?)" />
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => Is32Bit ? Value32.TryFormat(destination, out charsWritten, format, provider) : _value.Value.TryFormat(destination, out charsWritten, format, provider);

    //
    // ISpanParsable
    //

    /// <inheritdoc cref="ISpanParsable{TSelf}.Parse(ReadOnlySpan{char}, IFormatProvider?)" />
    public static NativeCULong Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);

    /// <inheritdoc cref="ISpanParsable{TSelf}.TryParse(ReadOnlySpan{char}, IFormatProvider?, out TSelf)" />
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out NativeCULong result) => TryParse(s, NumberStyles.Integer, provider, out result);

    //
    // ISubtractionOperators
    //

    /// <inheritdoc cref="ISubtractionOperators{TSelf, TOther, TResult}.op_Subtraction(TSelf, TOther)" />
    public static NativeCULong operator -(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(unchecked(left.Value32 - right.Value32)) : FromNUInt(unchecked(left._value.Value - right._value.Value));

    /// <inheritdoc cref="ISubtractionOperators{TSelf, TOther, TResult}.op_CheckedSubtraction(TSelf, TOther)" />
    public static NativeCULong operator checked -(NativeCULong left, NativeCULong right) => Is32Bit ? FromUInt32(checked(left.Value32 - right.Value32)) : FromNUInt(checked(left._value.Value - right._value.Value));

    //
    // IUnaryNegationOperators
    //

    /// <inheritdoc cref="IUnaryNegationOperators{TSelf, TResult}.op_UnaryNegation(TSelf)" />
    static NativeCULong IUnaryNegationOperators<NativeCULong, NativeCULong>.operator -(NativeCULong value) => Is32Bit ? FromUInt32(unchecked(0 - value.Value32)) : FromNUInt(unchecked(0 - value._value.Value));

    /// <inheritdoc cref="IUnaryNegationOperators{TSelf, TResult}.op_CheckedUnaryNegation(TSelf)" />
    static NativeCULong IUnaryNegationOperators<NativeCULong, NativeCULong>.operator checked -(NativeCULong value) => Is32Bit ? FromUInt32(checked(0 - value.Value32)) : FromNUInt(checked(0 - value._value.Value));

    //
    // IUnaryPlusOperators
    //

    /// <inheritdoc cref="IUnaryPlusOperators{TSelf, TResult}.op_UnaryPlus(TSelf)" />
    public static NativeCULong operator +(NativeCULong value) => value;

    //
    // IUtf8SpanParsable
    //
    // Without these and the NumberStyles overloads of Parse and TryParse taking UTF-8 (with the other
    // NumberStyles overloads above), INumberBase's default implementations transcode the text to UTF-16
    // and parse that, which doesn't always agree with the storage type's own UTF-8 parser: for a
    // culture whose group separator is a narrow no-break space, such as fr-FR, the UTF-16 parser also
    // accepts an ordinary space and the UTF-8 one doesn't. Delegating keeps NativeCULong's answer the
    // storage type's.

    /// <inheritdoc cref="IUtf8SpanParsable{TSelf}.Parse(ReadOnlySpan{byte}, IFormatProvider?)" />
    public static NativeCULong Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => Parse(utf8Text, NumberStyles.Integer, provider);

    /// <inheritdoc cref="IUtf8SpanParsable{TSelf}.TryParse(ReadOnlySpan{byte}, IFormatProvider?, out TSelf)" />
    public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out NativeCULong result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
}
