using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the built-in AggregateError object, which wraps several errors.
    /// </summary>
    public partial class AggregateErrorConstructor : ClrStubFunction
    {

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates the AggregateError constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain (the Error constructor). </param>
        internal AggregateErrorConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            var instancePrototype = CreateRawObject(Engine.Error.InstancePrototype);
            instancePrototype.InitializeProperties(new List<PropertyNameAndValue>
            {
                new PropertyNameAndValue("constructor", this, PropertyAttributes.NonEnumerable),
                new PropertyNameAndValue("name", "AggregateError", PropertyAttributes.NonEnumerable),
                new PropertyNameAndValue("message", string.Empty, PropertyAttributes.NonEnumerable),
            });
            var properties = new List<PropertyNameAndValue>(3);
            InitializeConstructorProperties(properties, "AggregateError", 2, instancePrototype);
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the AggregateError object is invoked like a function.  Creates a new
        /// error.
        /// </summary>
        /// <param name="errors"> An iterable of errors. </param>
        /// <param name="message"> A description of the error. </param>
        /// <param name="options"> An object with an optional <c>cause</c> property. </param>
        [JSCallFunction]
        public ErrorInstance Call(object errors, object message = null, object options = null)
        {
            return Construct(errors, message, options);
        }

        /// <summary>
        /// Creates a new error.
        /// </summary>
        /// <param name="errors"> An iterable of errors. </param>
        /// <param name="message"> A description of the error. </param>
        /// <param name="options"> An object with an optional <c>cause</c> property. </param>
        [JSConstructorFunction]
        public ErrorInstance Construct(object errors, object message = null, object options = null)
        {
            var result = new ErrorInstance(this.InstancePrototype, null);
            if (message != null && message != Undefined.Value)
                result.DefineProperty("message", new PropertyDescriptor(TypeConverter.ToString(message), PropertyAttributes.NonEnumerable), throwOnError: true);
            ErrorConstructor.InstallErrorCause(result, options);
            var errorList = new List<object>(TypeUtilities.ForOf(Engine, errors));
            result.DefineProperty("errors", new PropertyDescriptor(Engine.Array.New(errorList.ToArray()), PropertyAttributes.NonEnumerable), throwOnError: true);
            return result;
        }

        /// <summary>
        /// Creates a new error from a list of errors.
        /// </summary>
        /// <param name="errors"> The errors. </param>
        /// <param name="message"> A description of the error. </param>
        /// <returns> A new AggregateError instance. </returns>
        internal ErrorInstance Create(IEnumerable<object> errors, string message)
        {
            var result = new ErrorInstance(this.InstancePrototype, message);
            result.DefineProperty("errors", new PropertyDescriptor(Engine.Array.New(new List<object>(errors).ToArray()), PropertyAttributes.NonEnumerable), throwOnError: true);
            return result;
        }
    }
}
