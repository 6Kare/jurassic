using System;
using System.Globalization;
using System.Text;

namespace Jurassic
{
    /// <summary>
    /// Represents a JavaScript BigInt primitive value, an integer of arbitrary size, e.g. 123n.
    /// </summary>
    /// <remarks>
    /// Instances are immutable and compared by value: two BigInt values with the same integer
    /// value are equal.
    /// </remarks>
    public sealed class BigIntValue : IEquatable<BigIntValue>, IComparable<BigIntValue>
    {
        /// <summary>
        /// The BigInt value 0n.
        /// </summary>
        public static readonly BigIntValue Zero = new BigIntValue(System.Numerics.BigInteger.Zero);

        /// <summary>
        /// The BigInt value 1n.
        /// </summary>
        public static readonly BigIntValue One = new BigIntValue(System.Numerics.BigInteger.One);

        /// <summary>
        /// Creates a new BigInt value.
        /// </summary>
        /// <param name="value"> The integer value. </param>
        public BigIntValue(System.Numerics.BigInteger value)
        {
            this.Value = value;
        }

        /// <summary>
        /// Creates a new BigInt value.
        /// </summary>
        /// <param name="value"> The integer value. </param>
        public BigIntValue(long value)
        {
            this.Value = value;
        }

        /// <summary>
        /// Gets the integer value.
        /// </summary>
        public System.Numerics.BigInteger Value { get; }

        /// <summary>
        /// Determines whether this BigInt has the same value as another.
        /// </summary>
        /// <param name="other"> The other BigInt value. </param>
        /// <returns> <c>true</c> if the values are equal. </returns>
        public bool Equals(BigIntValue other)
        {
            return other is object && this.Value.Equals(other.Value);
        }

        /// <summary>
        /// Determines whether the given object is a BigInt with the same value.
        /// </summary>
        /// <param name="obj"> The object to compare with. </param>
        /// <returns> <c>true</c> if the object is a BigInt with the same value. </returns>
        public override bool Equals(object obj)
        {
            return obj is BigIntValue other && this.Value.Equals(other.Value);
        }

        /// <summary>
        /// Gets a hash code for the value.
        /// </summary>
        /// <returns> A hash code. </returns>
        public override int GetHashCode()
        {
            return this.Value.GetHashCode();
        }

        /// <summary>
        /// Compares this BigInt with another.
        /// </summary>
        /// <param name="other"> The other BigInt value. </param>
        /// <returns> A negative number, zero or a positive number. </returns>
        public int CompareTo(BigIntValue other)
        {
            if (other is null)
                return 1;
            return this.Value.CompareTo(other.Value);
        }

        /// <summary>
        /// Converts the value to a decimal string, without the "n" suffix.
        /// </summary>
        /// <returns> The decimal representation of the value. </returns>
        public override string ToString()
        {
            return this.Value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Converts the value to a string in the given radix, as BigInt.prototype.toString does.
        /// </summary>
        /// <param name="radix"> The radix, between 2 and 36. </param>
        /// <returns> The representation of the value in the given radix. </returns>
        public string ToString(int radix)
        {
            if (radix < 2 || radix > 36)
                throw new ArgumentOutOfRangeException(nameof(radix));
            if (radix == 10)
                return ToString();
            var value = System.Numerics.BigInteger.Abs(this.Value);
            if (value.IsZero)
                return "0";
            var result = new StringBuilder();
            while (!value.IsZero)
            {
                int digit = (int)(value % radix);
                result.Insert(0, (char)(digit < 10 ? '0' + digit : 'a' + digit - 10));
                value /= radix;
            }
            if (this.Value.Sign < 0)
                result.Insert(0, '-');
            return result.ToString();
        }
    }
}
