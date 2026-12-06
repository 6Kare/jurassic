using System;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the built-in BigInt function.
    /// </summary>
    public partial class BigIntConstructor : ClrStubFunction
    {

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new BigInt function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="instancePrototype"> The prototype for instances created by this function. </param>
        internal BigIntConstructor(ObjectInstance prototype, ObjectInstance instancePrototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "BigInt", 1, instancePrototype);
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the BigInt function is invoked like a function, e.g. BigInt("10").
        /// </summary>
        /// <param name="value"> The value to convert to a BigInt. </param>
        /// <returns> The BigInt value. </returns>
        [JSCallFunction]
        public object Call(object value)
        {
            var primitive = TypeConverter.ToPrimitive(value, PrimitiveTypeHint.Number);
            if (TypeUtilities.IsNumeric(primitive))
            {
                // NumberToBigInt.
                double number = TypeConverter.ToNumber(primitive);
                if (double.IsNaN(number) || double.IsInfinity(number) || Math.Floor(number) != number)
                    throw new JavaScriptException(ErrorType.RangeError, $"The number {TypeConverter.ToString(number)} cannot be converted to a BigInt because it is not an integer.");
                return new BigIntValue(new System.Numerics.BigInteger(number));
            }
            return TypeConverter.ToBigInt(primitive);
        }

        /// <summary>
        /// Called when the BigInt function is called using new, e.g. new BigInt(1).
        /// </summary>
        [JSConstructorFunction]
        public BigIntInstance Construct()
        {
            throw new JavaScriptException(ErrorType.TypeError, "BigInt is not a constructor.");
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Wraps a BigInt value to a signed integer of the given number of bits.
        /// </summary>
        /// <param name="bits"> The number of bits. </param>
        /// <param name="bigint"> The BigInt value. </param>
        /// <returns> The value modulo 2^bits, as a signed integer. </returns>
        [JSInternalFunction(Name = "asIntN")]
        public static BigIntValue AsIntN(object bits, object bigint)
        {
            long bitCount = ToIndex(bits);
            var value = TypeConverter.ToBigInt(bigint).Value;
            if (bitCount == 0)
                return BigIntValue.Zero;

            // The value is unchanged if it fits.
            if (bitCount > (long)value.GetBitLength())
                return new BigIntValue(value);
            var modulus = System.Numerics.BigInteger.One << (int)bitCount;
            var result = value & (modulus - 1);
            if (result >= (modulus >> 1))
                result -= modulus;
            return new BigIntValue(result);
        }

        /// <summary>
        /// Wraps a BigInt value to an unsigned integer of the given number of bits.
        /// </summary>
        /// <param name="bits"> The number of bits. </param>
        /// <param name="bigint"> The BigInt value. </param>
        /// <returns> The value modulo 2^bits. </returns>
        [JSInternalFunction(Name = "asUintN")]
        public static BigIntValue AsUintN(object bits, object bigint)
        {
            long bitCount = ToIndex(bits);
            var value = TypeConverter.ToBigInt(bigint).Value;
            if (bitCount == 0)
                return BigIntValue.Zero;

            // A non-negative value is unchanged if it fits.
            if (value.Sign >= 0 && bitCount >= (long)value.GetBitLength())
                return new BigIntValue(value);
            if (bitCount > 1 << 30)
                throw new JavaScriptException(ErrorType.RangeError, "Maximum BigInt size exceeded.");
            var modulus = System.Numerics.BigInteger.One << (int)bitCount;
            return new BigIntValue(value & (modulus - 1));
        }

        /// <summary>
        /// Converts a value to an integer index (ToIndex).
        /// </summary>
        /// <param name="value"> The value to convert. </param>
        /// <returns> An integer between 0 and 2^53 - 1. </returns>
        private static long ToIndex(object value)
        {
            if (value == Undefined.Value)
                return 0;
            double number = TypeConverter.ToNumber(value);
            double integer = double.IsNaN(number) ? 0 : Math.Truncate(number);
            if (integer < 0 || integer > 9007199254740991)
                throw new JavaScriptException(ErrorType.RangeError, "Invalid index.");
            return (long)integer;
        }
    }
}
