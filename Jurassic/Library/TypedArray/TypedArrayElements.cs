using System;
using System.Buffers.Binary;

namespace Jurassic.Library
{
    /// <summary>
    /// Reads and writes the elements of typed arrays and DataViews (the NumericToRawBytes and
    /// RawBytesToNumeric operations).
    /// </summary>
    internal static class TypedArrayElements
    {
        /// <summary>
        /// Gets the size, in bytes, of an element of the given type.
        /// </summary>
        public static int ElementSize(TypedArrayType type)
        {
            switch (type)
            {
                case TypedArrayType.Int8Array:
                case TypedArrayType.Uint8Array:
                case TypedArrayType.Uint8ClampedArray:
                    return 1;
                case TypedArrayType.Int16Array:
                case TypedArrayType.Uint16Array:
                case TypedArrayType.Float16Array:
                    return 2;
                case TypedArrayType.Int32Array:
                case TypedArrayType.Uint32Array:
                case TypedArrayType.Float32Array:
                    return 4;
                case TypedArrayType.Float64Array:
                case TypedArrayType.BigInt64Array:
                case TypedArrayType.BigUint64Array:
                    return 8;
                default:
                    throw new NotSupportedException($"Unsupported TypedArray '{type}'.");
            }
        }

        /// <summary>
        /// Indicates whether the elements of the given type are BigInts.
        /// </summary>
        public static bool IsBigInt(TypedArrayType type)
        {
            return type == TypedArrayType.BigInt64Array || type == TypedArrayType.BigUint64Array;
        }

        /// <summary>
        /// Converts a value to the numeric type of the elements: ToBigInt for BigInt elements,
        /// otherwise ToNumber.
        /// </summary>
        /// <returns> A <see cref="BigIntValue"/> or a double. </returns>
        public static object ToNumeric(TypedArrayType type, object value)
        {
            if (IsBigInt(type))
                return TypeConverter.ToBigInt(value);
            return TypeConverter.ToNumber(value);
        }

        /// <summary>
        /// Reads an element.
        /// </summary>
        /// <param name="data"> The buffer data. </param>
        /// <param name="offset"> The byte offset of the element. </param>
        /// <param name="type"> The element type. </param>
        /// <param name="littleEndian"> The byte order. </param>
        /// <returns> A number or a BigInt. </returns>
        public static object Read(byte[] data, int offset, TypedArrayType type, bool littleEndian = true)
        {
            var span = new ReadOnlySpan<byte>(data, offset, ElementSize(type));
            switch (type)
            {
                case TypedArrayType.Int8Array:
                    return (int)(sbyte)span[0];
                case TypedArrayType.Uint8Array:
                case TypedArrayType.Uint8ClampedArray:
                    return (int)span[0];
                case TypedArrayType.Int16Array:
                    return (int)(littleEndian ? BinaryPrimitives.ReadInt16LittleEndian(span) : BinaryPrimitives.ReadInt16BigEndian(span));
                case TypedArrayType.Uint16Array:
                    return (int)(littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(span) : BinaryPrimitives.ReadUInt16BigEndian(span));
                case TypedArrayType.Int32Array:
                    return littleEndian ? BinaryPrimitives.ReadInt32LittleEndian(span) : BinaryPrimitives.ReadInt32BigEndian(span);
                case TypedArrayType.Uint32Array:
                    return (double)(littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(span) : BinaryPrimitives.ReadUInt32BigEndian(span));
                case TypedArrayType.Float16Array:
                    return (double)(littleEndian ? BinaryPrimitives.ReadHalfLittleEndian(span) : BinaryPrimitives.ReadHalfBigEndian(span));
                case TypedArrayType.Float32Array:
                    return (double)(littleEndian ? BinaryPrimitives.ReadSingleLittleEndian(span) : BinaryPrimitives.ReadSingleBigEndian(span));
                case TypedArrayType.Float64Array:
                    return littleEndian ? BinaryPrimitives.ReadDoubleLittleEndian(span) : BinaryPrimitives.ReadDoubleBigEndian(span);
                case TypedArrayType.BigInt64Array:
                    return new BigIntValue(littleEndian ? BinaryPrimitives.ReadInt64LittleEndian(span) : BinaryPrimitives.ReadInt64BigEndian(span));
                case TypedArrayType.BigUint64Array:
                    return new BigIntValue(new System.Numerics.BigInteger(littleEndian ? BinaryPrimitives.ReadUInt64LittleEndian(span) : BinaryPrimitives.ReadUInt64BigEndian(span)));
                default:
                    throw new NotSupportedException($"Unsupported TypedArray '{type}'.");
            }
        }

        /// <summary>
        /// Writes an element.
        /// </summary>
        /// <param name="data"> The buffer data. </param>
        /// <param name="offset"> The byte offset of the element. </param>
        /// <param name="type"> The element type. </param>
        /// <param name="numericValue"> The value, already converted by <see cref="ToNumeric"/>. </param>
        /// <param name="littleEndian"> The byte order. </param>
        public static void Write(byte[] data, int offset, TypedArrayType type, object numericValue, bool littleEndian = true)
        {
            var span = new Span<byte>(data, offset, ElementSize(type));
            switch (type)
            {
                case TypedArrayType.Int8Array:
                    span[0] = (byte)TypeConverter.ToInt8(numericValue);
                    break;
                case TypedArrayType.Uint8Array:
                    span[0] = TypeConverter.ToUint8(numericValue);
                    break;
                case TypedArrayType.Uint8ClampedArray:
                    span[0] = ToUint8Clamp(TypeConverter.ToNumber(numericValue));
                    break;
                case TypedArrayType.Int16Array:
                    if (littleEndian) BinaryPrimitives.WriteInt16LittleEndian(span, TypeConverter.ToInt16(numericValue));
                    else BinaryPrimitives.WriteInt16BigEndian(span, TypeConverter.ToInt16(numericValue));
                    break;
                case TypedArrayType.Uint16Array:
                    if (littleEndian) BinaryPrimitives.WriteUInt16LittleEndian(span, TypeConverter.ToUint16(numericValue));
                    else BinaryPrimitives.WriteUInt16BigEndian(span, TypeConverter.ToUint16(numericValue));
                    break;
                case TypedArrayType.Int32Array:
                    if (littleEndian) BinaryPrimitives.WriteInt32LittleEndian(span, TypeConverter.ToInt32(numericValue));
                    else BinaryPrimitives.WriteInt32BigEndian(span, TypeConverter.ToInt32(numericValue));
                    break;
                case TypedArrayType.Uint32Array:
                    if (littleEndian) BinaryPrimitives.WriteUInt32LittleEndian(span, TypeConverter.ToUint32(numericValue));
                    else BinaryPrimitives.WriteUInt32BigEndian(span, TypeConverter.ToUint32(numericValue));
                    break;
                case TypedArrayType.Float16Array:
                    if (littleEndian) BinaryPrimitives.WriteHalfLittleEndian(span, (Half)TypeConverter.ToNumber(numericValue));
                    else BinaryPrimitives.WriteHalfBigEndian(span, (Half)TypeConverter.ToNumber(numericValue));
                    break;
                case TypedArrayType.Float32Array:
                    if (littleEndian) BinaryPrimitives.WriteSingleLittleEndian(span, (float)TypeConverter.ToNumber(numericValue));
                    else BinaryPrimitives.WriteSingleBigEndian(span, (float)TypeConverter.ToNumber(numericValue));
                    break;
                case TypedArrayType.Float64Array:
                    if (littleEndian) BinaryPrimitives.WriteDoubleLittleEndian(span, TypeConverter.ToNumber(numericValue));
                    else BinaryPrimitives.WriteDoubleBigEndian(span, TypeConverter.ToNumber(numericValue));
                    break;
                case TypedArrayType.BigInt64Array:
                    if (littleEndian) BinaryPrimitives.WriteInt64LittleEndian(span, TypeConverter.ToBigInt64(numericValue));
                    else BinaryPrimitives.WriteInt64BigEndian(span, TypeConverter.ToBigInt64(numericValue));
                    break;
                case TypedArrayType.BigUint64Array:
                    if (littleEndian) BinaryPrimitives.WriteUInt64LittleEndian(span, TypeConverter.ToBigUint64(numericValue));
                    else BinaryPrimitives.WriteUInt64BigEndian(span, TypeConverter.ToBigUint64(numericValue));
                    break;
                default:
                    throw new NotSupportedException($"Unsupported TypedArray '{type}'.");
            }
        }

        /// <summary>
        /// Implements the ToUint8Clamp abstract operation (round half to even).
        /// </summary>
        private static byte ToUint8Clamp(double number)
        {
            if (double.IsNaN(number) || number <= 0)
                return 0;
            if (number >= 255)
                return 255;
            return (byte)Math.Round(number, MidpointRounding.ToEven);
        }
    }
}
