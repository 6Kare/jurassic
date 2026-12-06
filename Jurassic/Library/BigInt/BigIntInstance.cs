using System;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an instance of the BigInt object, a wrapper for a BigInt primitive.
    /// </summary>
    public partial class BigIntInstance : ObjectInstance
    {
        private readonly BigIntValue value;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new BigInt instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="value"> The BigInt primitive. </param>
        public BigIntInstance(ObjectInstance prototype, BigIntValue value)
            : base(prototype)
        {
            this.value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// Initializes the prototype properties.
        /// </summary>
        /// <param name="obj"> The object to set the properties on. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static void InitializePrototypeProperties(ObjectInstance obj, BigIntConstructor constructor)
        {
            var engine = obj.Engine;
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "BigInt", PropertyAttributes.Configurable));
            obj.InitializeProperties(properties);
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the BigInt primitive this object wraps.
        /// </summary>
        public BigIntValue Value
        {
            get { return this.value; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns a string representing the value in the given radix.
        /// </summary>
        /// <param name="radix"> The radix, between 2 and 36 (defaults to 10). </param>
        /// <returns> A string representing the value. </returns>
        [JSInternalFunction(Name = "toString", Length = 0)]
        public string ToString(object radix)
        {
            if (radix == Undefined.Value)
                return this.value.ToString();
            double number = TypeConverter.ToNumber(radix);
            double integer = double.IsNaN(number) ? 0 : Math.Truncate(number);
            if (integer < 2 || integer > 36)
                throw new JavaScriptException(ErrorType.RangeError, "The radix must be between 2 and 36.");
            return this.value.ToString((int)integer);
        }

        /// <summary>
        /// Returns a locale-specific string representing the value.
        /// </summary>
        /// <returns> A string representing the value. </returns>
        [JSInternalFunction(Name = "toLocaleString")]
        public string ToLocaleString()
        {
            return this.value.ToString();
        }

        /// <summary>
        /// Returns the BigInt primitive this object wraps.
        /// </summary>
        /// <returns> The BigInt primitive. </returns>
        [JSInternalFunction(Name = "valueOf")]
        public new BigIntValue ValueOf()
        {
            return this.value;
        }
    }
}
