using Jurassic.Library;

namespace Jurassic
{

    /// <summary>
    /// Implements the JavaScript equality and comparison rules.
    /// </summary>
    public static class TypeComparer
    {
        /// <summary>
        /// Compares two objects for equality.  Used by the equality operator (==).
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The first object to compare. </param>
        /// <returns> <c>true</c> if the objects are identical; <c>false</c> otherwise. </returns>
        public new static bool Equals(object x, object y)
        {
            x = x ?? Undefined.Value;
            y = y ?? Undefined.Value;
            if (x is int)
                x = (double)(int)x;
            if (x is uint)
                x = (double)(uint)x;
            if (y is int)
                y = (double)(int)y;
            if (y is uint)
                y = (double)(uint)y;
            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();
            if (x.GetType() == y.GetType())
            {
                if (x is double && double.IsNaN((double)x) == true)
                    return false;
                return object.Equals(x, y);
            }
            if ((x == Undefined.Value && y == Null.Value) || (x == Null.Value && y == Undefined.Value))
                return true;

            // 1n == 1, 1n == "1"
            if (x is BigIntValue || y is BigIntValue)
            {
                if (x is BigIntValue && TypeUtilities.IsString(y))
                    return object.Equals(x, TypeConverter.StringToBigInt(y.ToString()));
                if (TypeUtilities.IsString(x) && y is BigIntValue)
                    return object.Equals(TypeConverter.StringToBigInt(x.ToString()), y);
                if (x is BigIntValue && y is double)
                    return CompareBigIntToNumber(((BigIntValue)x).Value, (double)y) == 0;
                if (x is double && y is BigIntValue)
                    return CompareBigIntToNumber(((BigIntValue)y).Value, (double)x) == 0;
                if (x is BigIntValue && y is ObjectInstance)
                    return Equals(x, TypeConverter.ToPrimitive(y, PrimitiveTypeHint.None));
                if (x is ObjectInstance && y is BigIntValue)
                    return Equals(TypeConverter.ToPrimitive(x, PrimitiveTypeHint.None), y);
            }

            // 5.5 == "5.5"
            if (TypeUtilities.IsNumeric(x) && TypeUtilities.IsString(y))
                return TypeConverter.ToNumber(x) == TypeConverter.ToNumber(y);
            if (TypeUtilities.IsString(x) && TypeUtilities.IsNumeric(y))
                return TypeConverter.ToNumber(x) == TypeConverter.ToNumber(y);

            // false == 0, true == 1
            if (x is bool)
                return Equals(TypeConverter.ToNumber(x), y);
            if (y is bool)
                return Equals(x, TypeConverter.ToNumber(y));

            // false == new Boolean(false), 1.5 == new Number(1.5)
            if (TypeUtilities.IsNumeric(x) && y is ObjectInstance)
                return Equals(x, TypeConverter.ToPrimitive(y, PrimitiveTypeHint.None));
            if (TypeUtilities.IsString(x) && y is ObjectInstance)
                return Equals(x, TypeConverter.ToPrimitive(y, PrimitiveTypeHint.None));
            if (x is Symbol && y is ObjectInstance)
                return Equals(x, TypeConverter.ToPrimitive(y, PrimitiveTypeHint.None));
            if (x is ObjectInstance && TypeUtilities.IsNumeric(y))
                return Equals(TypeConverter.ToPrimitive(x, PrimitiveTypeHint.None), y);
            if (x is ObjectInstance && TypeUtilities.IsString(y))
                return Equals(TypeConverter.ToPrimitive(x, PrimitiveTypeHint.None), y);
            if (x is ObjectInstance && y is Symbol)
                return Equals(TypeConverter.ToPrimitive(x, PrimitiveTypeHint.None), y);

            return false;
        }

        /// <summary>
        /// Compares two objects for equality.  Used by the strict equality operator (===).
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The second object to compare. </param>
        /// <returns> <c>true</c> if the objects are identical; <c>false</c> otherwise. </returns>
        /// <remarks>
        /// With this algorithm:
        /// 1. NaN is not considered equal to NaN.
        /// 2. +0 and -0 are considered to be equal.
        /// </remarks>
        public static bool StrictEquals(object x, object y)
        {
            x = x ?? Undefined.Value;
            y = y ?? Undefined.Value;
            if (x is int)
                x = (double)(int)x;
            if (x is uint)
                x = (double)(uint)x;
            if (y is int)
                y = (double)(int)y;
            if (y is uint)
                y = (double)(uint)y;
            if (x is double && double.IsNaN((double)x) == true)
                return false;
            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();
            return object.Equals(x, y);
        }

        /// <summary>
        /// Determines the ordering of two objects.  Used by the less than operator (&lt;).
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The second object to compare. </param>
        /// <returns> <c>true</c> if <paramref name="x"/> is less than <paramref name="y"/>;
        /// <c>false</c> otherwise. </returns>
        public static bool LessThan(object x, object y)
        {
            x = TypeConverter.ToPrimitive(x, PrimitiveTypeHint.Number);
            y = TypeConverter.ToPrimitive(y, PrimitiveTypeHint.Number);

            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();

            if (x is string && y is string)
            {
                return string.CompareOrdinal((string)x, (string)y) < 0;
            }
            else if (x is BigIntValue || y is BigIntValue)
            {
                int? result = CompareWithBigInt(x, y);
                return result.HasValue && result.Value < 0;
            }
            else
            {
                return TypeConverter.ToNumber(x) < TypeConverter.ToNumber(y);
            }
        }

        /// <summary>
        /// Determines the ordering of two objects.  Used by the less than or equal operator (&lt;=).
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The second object to compare. </param>
        /// <returns> <c>true</c> if <paramref name="x"/> is less than or equal to
        /// <paramref name="y"/>; <c>false</c> otherwise. </returns>
        public static bool LessThanOrEqual(object x, object y)
        {
            x = TypeConverter.ToPrimitive(x, PrimitiveTypeHint.Number);
            y = TypeConverter.ToPrimitive(y, PrimitiveTypeHint.Number);

            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();

            if (x is string && y is string)
            {
                return string.CompareOrdinal((string)x, (string)y) <= 0;
            }
            else if (x is BigIntValue || y is BigIntValue)
            {
                int? result = CompareWithBigInt(x, y);
                return result.HasValue && result.Value <= 0;
            }
            else
            {
                return TypeConverter.ToNumber(x) <= TypeConverter.ToNumber(y);
            }
        }

        /// <summary>
        /// Determines the ordering of two objects.  Used by the greater than operator (&gt;).
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The second object to compare. </param>
        /// <returns> <c>true</c> if <paramref name="x"/> is greater than <paramref name="y"/>;
        /// <c>false</c> otherwise. </returns>
        public static bool GreaterThan(object x, object y)
        {
            x = TypeConverter.ToPrimitive(x, PrimitiveTypeHint.Number);
            y = TypeConverter.ToPrimitive(y, PrimitiveTypeHint.Number);

            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();

            if (x is string && y is string)
            {
                return string.CompareOrdinal((string)x, (string)y) > 0;
            }
            else if (x is BigIntValue || y is BigIntValue)
            {
                int? result = CompareWithBigInt(x, y);
                return result.HasValue && result.Value > 0;
            }
            else
            {
                return TypeConverter.ToNumber(x) > TypeConverter.ToNumber(y);
            }
        }

        /// <summary>
        /// Determines the ordering of two objects.  Used by the greater than or equal operator (&gt;=).
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The second object to compare. </param>
        /// <returns> <c>true</c> if <paramref name="x"/> is greater than or equal to
        /// <paramref name="y"/>; <c>false</c> otherwise. </returns>
        public static bool GreaterThanOrEqual(object x, object y)
        {
            x = TypeConverter.ToPrimitive(x, PrimitiveTypeHint.Number);
            y = TypeConverter.ToPrimitive(y, PrimitiveTypeHint.Number);

            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();

            if (x is string && y is string)
            {
                return string.CompareOrdinal((string)x, (string)y) >= 0;
            }
            else if (x is BigIntValue || y is BigIntValue)
            {
                int? result = CompareWithBigInt(x, y);
                return result.HasValue && result.Value >= 0;
            }
            else
            {
                return TypeConverter.ToNumber(x) >= TypeConverter.ToNumber(y);
            }
        }

        /// <summary>
        /// Compares two primitives, at least one of which is a BigInt.
        /// </summary>
        /// <param name="x"> The first primitive. </param>
        /// <param name="y"> The second primitive. </param>
        /// <returns> A negative number, zero or a positive number, or <c>null</c> if the values
        /// cannot be compared (one is NaN or a string that is not an integer). </returns>
        private static int? CompareWithBigInt(object x, object y)
        {
            if (TypeUtilities.IsString(x))
            {
                var bigInt = TypeConverter.StringToBigInt(x.ToString());
                if (bigInt == null)
                    return null;
                x = bigInt;
            }
            if (TypeUtilities.IsString(y))
            {
                var bigInt = TypeConverter.StringToBigInt(y.ToString());
                if (bigInt == null)
                    return null;
                y = bigInt;
            }
            object xNumeric = x is BigIntValue ? x : TypeConverter.ToNumber(x);
            object yNumeric = y is BigIntValue ? y : TypeConverter.ToNumber(y);
            if (xNumeric is BigIntValue xBigInt)
            {
                if (yNumeric is BigIntValue yBigInt)
                    return xBigInt.Value.CompareTo(yBigInt.Value);
                return CompareBigIntToNumber(xBigInt.Value, (double)yNumeric);
            }
            var reversed = CompareBigIntToNumber(((BigIntValue)yNumeric).Value, (double)xNumeric);
            return -reversed;
        }

        /// <summary>
        /// Compares a BigInt with a number.
        /// </summary>
        /// <param name="x"> The BigInt. </param>
        /// <param name="y"> The number. </param>
        /// <returns> A negative number, zero or a positive number, or <c>null</c> if the number is
        /// NaN. </returns>
        internal static int? CompareBigIntToNumber(System.Numerics.BigInteger x, double y)
        {
            if (double.IsNaN(y))
                return null;
            if (double.IsPositiveInfinity(y))
                return -1;
            if (double.IsNegativeInfinity(y))
                return 1;
            double floor = System.Math.Floor(y);
            int result = x.CompareTo(new System.Numerics.BigInteger(floor));
            if (result != 0)
                return result;
            return floor < y ? -1 : 0;
        }

        /// <summary>
        /// Implements the SameValue algorithm.
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The second object to compare. </param>
        /// <returns> <c>true</c> if the objects are the same value according to the SameValue
        /// algorithm. </returns>
        /// <remarks>
        /// With this algorithm:
        /// 1. NaN is considered equal to NaN.
        /// 2. +0 and -0 are considered to be different.
        /// </remarks>
        public static bool SameValue(object x, object y)
        {
            if (x == null)
                x = Undefined.Value;
            if (y == null)
                y = Undefined.Value;
            if (x is int)
                x = (double)(int)x;
            if (x is uint)
                x = (double)(uint)x;
            if (y is int)
                y = (double)(int)y;
            if (y is uint)
                y = (double)(uint)y;
            if (x is double && (double) x == 0.0 && y is double && (double)y == 0.0)
                if ((1 / (double)x) != (1 / (double)y))
                    return false;
            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();
            return object.Equals(x, y);
        }

        /// <summary>
        /// Implements the SameValueZero algorithm.
        /// </summary>
        /// <param name="x"> The first object to compare. </param>
        /// <param name="y"> The second object to compare. </param>
        /// <returns> <c>true</c> if the objects are the same value according to the SameValueZero
        /// algorithm. </returns>
        /// <remarks>
        /// With this algorithm:
        /// 1. NaN is considered equal to NaN.
        /// 2. +0 and -0 are considered to be equal.
        /// </remarks>
        public static bool SameValueZero(object x, object y)
        {
            if (x == null)
                x = Undefined.Value;
            if (y == null)
                y = Undefined.Value;
            if (x is int)
                x = (double)(int)x;
            if (x is uint)
                x = (double)(uint)x;
            if (y is int)
                y = (double)(int)y;
            if (y is uint)
                y = (double)(uint)y;
            if (x is ConcatenatedString)
                x = x.ToString();
            if (y is ConcatenatedString)
                y = y.ToString();
            return object.Equals(x, y);
        }
    }
}
