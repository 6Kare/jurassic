using System;
using Jurassic.Library;

namespace Jurassic
{
    /// <summary>
    /// Implements the arithmetic, bitwise and shift operators for operands that can be either
    /// numbers or BigInts.  The compiler uses these when it cannot tell from the operand types
    /// that neither operand can be a BigInt.
    /// </summary>
    internal static class NumericOperators
    {
        /// <summary>
        /// The binary operators implemented by <see cref="Binary"/>.
        /// </summary>
        internal enum BinaryOperator
        {
            Subtract,
            Multiply,
            Divide,
            Modulo,
            Exponentiation,
            BitwiseAnd,
            BitwiseOr,
            BitwiseXor,
            LeftShift,
            SignedRightShift,
            UnsignedRightShift,
        }

        /// <summary>
        /// The maximum number of bits in a BigInt (the same limit as V8), to avoid running out of
        /// memory.
        /// </summary>
        private const int MaxBigIntBits = 1 << 30;

        /// <summary>
        /// Boxed copies of the integers from -128 to 1023, so that operations that produce small
        /// integers do not allocate.
        /// </summary>
        private static readonly object[] smallIntegers = CreateSmallIntegers();

        private static object[] CreateSmallIntegers()
        {
            var result = new object[1152];
            for (int i = 0; i < result.Length; i++)
                result[i] = i - 128;
            return result;
        }

        /// <summary>
        /// Boxes an integer, reusing a cached box for small integers.
        /// </summary>
        /// <param name="value"> The integer. </param>
        /// <returns> The boxed integer. </returns>
        private static object Box(int value)
        {
            uint index = (uint)(value + 128);
            if (index < 1152)
                return smallIntegers[index];
            return value;
        }

        /// <summary>
        /// Applies a binary operator.
        /// </summary>
        /// <param name="left"> The left operand. </param>
        /// <param name="right"> The right operand. </param>
        /// <param name="op"> The operator, a <see cref="BinaryOperator"/> value. </param>
        /// <returns> A number (a double, or an int for the bitwise operators) or a BigInt. </returns>
        public static object Binary(object left, object right, int op)
        {
            // Fast paths for operands that are already numbers.
            if (left is int leftInt && right is int rightInt)
                return BinaryInt32(leftInt, rightInt, (BinaryOperator)op);
            if ((left is double || left is int) && (right is double || right is int))
                return BinaryNumber(left is double leftDouble ? leftDouble : (int)left, right is double rightDouble ? rightDouble : (int)right, (BinaryOperator)op);

            // ToNumeric(left), then ToNumeric(right).
            object leftPrimitive = TypeConverter.ToPrimitive(left, PrimitiveTypeHint.Number);
            double leftNumber = leftPrimitive is BigIntValue ? 0 : TypeConverter.ToNumber(leftPrimitive);
            object rightPrimitive = TypeConverter.ToPrimitive(right, PrimitiveTypeHint.Number);
            double rightNumber = rightPrimitive is BigIntValue ? 0 : TypeConverter.ToNumber(rightPrimitive);

            if (leftPrimitive is BigIntValue || rightPrimitive is BigIntValue)
            {
                if (!(leftPrimitive is BigIntValue leftBigInt) || !(rightPrimitive is BigIntValue rightBigInt))
                    throw MixedTypesError();
                return BigIntBinary(leftBigInt.Value, rightBigInt.Value, (BinaryOperator)op);
            }
            return BinaryNumber(leftNumber, rightNumber, (BinaryOperator)op);
        }

        /// <summary>
        /// Applies a binary operator to two integers.
        /// </summary>
        private static object BinaryInt32(int left, int right, BinaryOperator op)
        {
            switch (op)
            {
                case BinaryOperator.BitwiseAnd:
                    return Box(left & right);
                case BinaryOperator.BitwiseOr:
                    return Box(left | right);
                case BinaryOperator.BitwiseXor:
                    return Box(left ^ right);
                case BinaryOperator.LeftShift:
                    return Box(left << (right & 0x1F));
                case BinaryOperator.SignedRightShift:
                    return Box(left >> (right & 0x1F));
                case BinaryOperator.UnsignedRightShift:
                    return (double)((uint)left >> (right & 0x1F));
                default:
                    return BinaryNumber(left, right, op);
            }
        }

        /// <summary>
        /// Applies a binary operator to two numbers.
        /// </summary>
        private static object BinaryNumber(double leftNumber, double rightNumber, BinaryOperator op)
        {
            switch (op)
            {
                case BinaryOperator.Subtract:
                    return leftNumber - rightNumber;
                case BinaryOperator.Multiply:
                    return leftNumber * rightNumber;
                case BinaryOperator.Divide:
                    return leftNumber / rightNumber;
                case BinaryOperator.Modulo:
                    return leftNumber % rightNumber;
                case BinaryOperator.Exponentiation:
                    return MathObject.Pow(leftNumber, rightNumber);
                case BinaryOperator.BitwiseAnd:
                    return Box(DoubleToInt32(leftNumber) & DoubleToInt32(rightNumber));
                case BinaryOperator.BitwiseOr:
                    return Box(DoubleToInt32(leftNumber) | DoubleToInt32(rightNumber));
                case BinaryOperator.BitwiseXor:
                    return Box(DoubleToInt32(leftNumber) ^ DoubleToInt32(rightNumber));
                case BinaryOperator.LeftShift:
                    return Box(DoubleToInt32(leftNumber) << (DoubleToInt32(rightNumber) & 0x1F));
                case BinaryOperator.SignedRightShift:
                    return Box(DoubleToInt32(leftNumber) >> (DoubleToInt32(rightNumber) & 0x1F));
                case BinaryOperator.UnsignedRightShift:
                    return (double)((uint)DoubleToInt32(leftNumber) >> (DoubleToInt32(rightNumber) & 0x1F));
                default:
                    throw new ArgumentOutOfRangeException(nameof(op));
            }
        }

        /// <summary>
        /// Converts a number to a 32-bit integer (ToInt32), like
        /// <see cref="TypeConverter.ToInt32(object)"/> but without boxing.
        /// </summary>
        private static int DoubleToInt32(double number)
        {
            if (number < long.MinValue || number > long.MaxValue)
            {
                if (double.IsInfinity(number))
                    return 0;
                return (int)Math.IEEERemainder(number, 4294967296.0);
            }
            return (int)(long)number;
        }

        /// <summary>
        /// Applies a binary operator to two BigInts.
        /// </summary>
        private static BigIntValue BigIntBinary(System.Numerics.BigInteger left, System.Numerics.BigInteger right, BinaryOperator op)
        {
            switch (op)
            {
                case BinaryOperator.Subtract:
                    return new BigIntValue(left - right);
                case BinaryOperator.Multiply:
                    return CheckSize(left * right);
                case BinaryOperator.Divide:
                    if (right.IsZero)
                        throw new JavaScriptException(ErrorType.RangeError, "Division by zero.");
                    return new BigIntValue(System.Numerics.BigInteger.Divide(left, right));
                case BinaryOperator.Modulo:
                    if (right.IsZero)
                        throw new JavaScriptException(ErrorType.RangeError, "Division by zero.");
                    return new BigIntValue(System.Numerics.BigInteger.Remainder(left, right));
                case BinaryOperator.Exponentiation:
                    return Exponentiate(left, right);
                case BinaryOperator.BitwiseAnd:
                    return new BigIntValue(left & right);
                case BinaryOperator.BitwiseOr:
                    return new BigIntValue(left | right);
                case BinaryOperator.BitwiseXor:
                    return new BigIntValue(left ^ right);
                case BinaryOperator.LeftShift:
                    return ShiftLeft(left, right);
                case BinaryOperator.SignedRightShift:
                    return ShiftLeft(left, -right);
                case BinaryOperator.UnsignedRightShift:
                    throw new JavaScriptException(ErrorType.TypeError, "BigInts have no unsigned right shift, use >> instead.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(op));
            }
        }

        /// <summary>
        /// Adds two values that are known to be primitives and not strings.
        /// </summary>
        /// <param name="left"> The left primitive. </param>
        /// <param name="right"> The right primitive. </param>
        /// <returns> A number or a BigInt. </returns>
        internal static object AddPrimitives(object left, object right)
        {
            double leftNumber = left is BigIntValue ? 0 : TypeConverter.ToNumber(left);
            double rightNumber = right is BigIntValue ? 0 : TypeConverter.ToNumber(right);
            if (left is BigIntValue || right is BigIntValue)
            {
                if (!(left is BigIntValue leftBigInt) || !(right is BigIntValue rightBigInt))
                    throw MixedTypesError();
                return new BigIntValue(leftBigInt.Value + rightBigInt.Value);
            }
            return leftNumber + rightNumber;
        }

        /// <summary>
        /// Negates a value (the unary minus operator).
        /// </summary>
        /// <param name="value"> The operand. </param>
        /// <returns> A number or a BigInt. </returns>
        public static object Negate(object value)
        {
            var numeric = TypeConverter.ToNumeric(value);
            if (numeric is BigIntValue bigInt)
                return new BigIntValue(-bigInt.Value);
            return -(double)numeric;
        }

        /// <summary>
        /// Applies the bitwise not operator (~).
        /// </summary>
        /// <param name="value"> The operand. </param>
        /// <returns> An int or a BigInt. </returns>
        public static object BitwiseNot(object value)
        {
            var numeric = TypeConverter.ToNumeric(value);
            if (numeric is BigIntValue bigInt)
                return new BigIntValue(-bigInt.Value - 1);
            return Box(~DoubleToInt32((double)numeric));
        }

        /// <summary>
        /// Adds one to, or subtracts one from, a numeric value (a number or a BigInt, as returned
        /// by ToNumeric).
        /// </summary>
        /// <param name="numeric"> The numeric value. </param>
        /// <param name="increment"> <c>true</c> to add one, <c>false</c> to subtract one. </param>
        /// <returns> A number or a BigInt. </returns>
        public static object Increment(object numeric, bool increment)
        {
            if (numeric is BigIntValue bigInt)
                return new BigIntValue(increment ? bigInt.Value + 1 : bigInt.Value - 1);
            return TypeConverter.ToNumber(numeric) + (increment ? 1.0 : -1.0);
        }

        /// <summary>
        /// Converts a value with ToNumeric, then adds one to it or subtracts one from it.
        /// </summary>
        /// <param name="value"> The value. </param>
        /// <param name="increment"> <c>true</c> to add one, <c>false</c> to subtract one. </param>
        /// <returns> A number or a BigInt. </returns>
        public static object IncrementValue(object value, bool increment)
        {
            if (value is double number)
                return number + (increment ? 1.0 : -1.0);
            if (value is int integer)
            {
                // The result stays an integer unless it overflows.
                if (increment ? integer < int.MaxValue : integer > int.MinValue)
                    return Box(increment ? integer + 1 : integer - 1);
                return integer + (increment ? 1.0 : -1.0);
            }
            return Increment(TypeConverter.ToNumeric(value), increment);
        }

        /// <summary>
        /// Applies a relational operator to a value that might be a BigInt and a number.
        /// </summary>
        /// <param name="left"> The left operand. </param>
        /// <param name="right"> The right operand, a number. </param>
        /// <param name="op"> 0 for &lt;, 1 for &lt;=, 2 for &gt;, 3 for &gt;=. </param>
        /// <returns> The result of the comparison. </returns>
        public static bool Compare(object left, double right, int op)
        {
            var primitive = TypeConverter.ToPrimitive(left, PrimitiveTypeHint.Number);
            if (primitive is BigIntValue bigInt)
                return ApplyComparison(TypeComparer.CompareBigIntToNumber(bigInt.Value, right), op);
            return CompareNumbers(TypeConverter.ToNumber(primitive), right, op);
        }

        /// <summary>
        /// Applies a relational operator to a number and a value that might be a BigInt.
        /// </summary>
        /// <param name="left"> The left operand, a number. </param>
        /// <param name="right"> The right operand. </param>
        /// <param name="op"> 0 for &lt;, 1 for &lt;=, 2 for &gt;, 3 for &gt;=. </param>
        /// <returns> The result of the comparison. </returns>
        public static bool Compare(double left, object right, int op)
        {
            var primitive = TypeConverter.ToPrimitive(right, PrimitiveTypeHint.Number);
            if (primitive is BigIntValue bigInt)
                return ApplyComparison(-TypeComparer.CompareBigIntToNumber(bigInt.Value, left), op);
            return CompareNumbers(left, TypeConverter.ToNumber(primitive), op);
        }

        private static bool CompareNumbers(double left, double right, int op)
        {
            switch (op)
            {
                case 0: return left < right;
                case 1: return left <= right;
                case 2: return left > right;
                default: return left >= right;
            }
        }

        private static bool ApplyComparison(int? result, int op)
        {
            if (!result.HasValue)
                return false;
            switch (op)
            {
                case 0: return result.Value < 0;
                case 1: return result.Value <= 0;
                case 2: return result.Value > 0;
                default: return result.Value >= 0;
            }
        }

        /// <summary>
        /// Raises a BigInt to a power.
        /// </summary>
        private static BigIntValue Exponentiate(System.Numerics.BigInteger value, System.Numerics.BigInteger exponent)
        {
            if (exponent.Sign < 0)
                throw new JavaScriptException(ErrorType.RangeError, "Exponent must be non-negative.");
            if (exponent.IsZero)
                return BigIntValue.One;
            if (value.IsZero || value.IsOne)
                return new BigIntValue(value);
            if (value == System.Numerics.BigInteger.MinusOne)
                return new BigIntValue(exponent.IsEven ? System.Numerics.BigInteger.One : System.Numerics.BigInteger.MinusOne);
            if (exponent > MaxBigIntBits || (long)value.GetBitLength() * (long)exponent > MaxBigIntBits + 64L)
                throw MaximumSizeError();
            return CheckSize(System.Numerics.BigInteger.Pow(value, (int)exponent));
        }

        /// <summary>
        /// Shifts a BigInt left (or right, if the shift amount is negative).
        /// </summary>
        private static BigIntValue ShiftLeft(System.Numerics.BigInteger value, System.Numerics.BigInteger shift)
        {
            if (value.IsZero || shift.IsZero)
                return new BigIntValue(value);
            if (shift.Sign > 0)
            {
                if (shift > MaxBigIntBits)
                    throw MaximumSizeError();
                return CheckSize(value << (int)shift);
            }

            // A right shift rounds towards negative infinity.
            if (-shift > int.MaxValue)
                return new BigIntValue(value.Sign < 0 ? System.Numerics.BigInteger.MinusOne : System.Numerics.BigInteger.Zero);
            return new BigIntValue(value >> (int)(-shift));
        }

        /// <summary>
        /// Throws a RangeError if a BigInt is too large.
        /// </summary>
        private static BigIntValue CheckSize(System.Numerics.BigInteger value)
        {
            if (value.GetBitLength() > MaxBigIntBits)
                throw MaximumSizeError();
            return new BigIntValue(value);
        }

        private static JavaScriptException MaximumSizeError()
        {
            return new JavaScriptException(ErrorType.RangeError, "Maximum BigInt size exceeded.");
        }

        private static JavaScriptException MixedTypesError()
        {
            return new JavaScriptException(ErrorType.TypeError, "Cannot mix BigInt and other types, use explicit conversions.");
        }
    }
}
