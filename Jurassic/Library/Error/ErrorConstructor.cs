using System;
using System.Collections.Generic;
using System.Text;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a constructor for one of the error types: Error, RangeError, SyntaxError, etc.
    /// </summary>
    public partial class ErrorConstructor : ClrStubFunction
    {

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new derived error function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="type"> The type of error, e.g. Error, RangeError, etc. </param>
        internal ErrorConstructor(ObjectInstance prototype, ErrorType type)
            : base(prototype, __STUB__ConstructJS, __STUB__CallJS)
        {
            // Initialize the constructor properties.
            var properties = new List<PropertyNameAndValue>(3);
            InitializeConstructorProperties(properties, type.ToString(), 1, ErrorInstance.CreatePrototype(Engine, this, type));
            if (type == ErrorType.Error)
                properties.Add(new PropertyNameAndValue("isError", new ClrStubFunction(Engine, "isError", 1,
                    (engine, thisObj, args) => args.Length > 0 && args[0] is ErrorInstance), PropertyAttributes.NonEnumerable));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the Error object is invoked like a function, e.g. var x = Error("oh no").
        /// Creates a new derived error instance with the given message.
        /// </summary>
        /// <param name="message"> A description of the error. </param>
        /// <param name="options"> An object with an optional <c>cause</c> property. </param>
        public ErrorInstance Call(string message = "", object options = null)
        {
            return Construct(message, options);
        }

        /// <summary>
        /// Called when the Error object is invoked like a function from JavaScript: an
        /// undefined message creates no "message" property.
        /// </summary>
        /// <param name="message"> A description of the error, or <c>null</c> for undefined. </param>
        /// <param name="options"> An object with an optional <c>cause</c> property. </param>
        [JSCallFunction]
        private ErrorInstance CallJS(object message = null, object options = null)
        {
            return ConstructJS(message, options);
        }

        /// <summary>
        /// Creates a new derived error instance with the given message.
        /// </summary>
        /// <param name="message"> A description of the error. </param>
        /// <param name="options"> An object with an optional <c>cause</c> property. </param>
        [JSConstructorFunction]
        private ErrorInstance ConstructJS(object message = null, object options = null)
        {
            var result = new ErrorInstance(this.InstancePrototype, message == null ? null : TypeConverter.ToString(message));
            InstallErrorCause(result, options);
            return result;
        }

        /// <summary>
        /// Creates a new derived error instance with the given message.
        /// </summary>
        /// <param name="message"> A description of the error. </param>
        /// <param name="options"> An object with an optional <c>cause</c> property. </param>
        public ErrorInstance Construct(string message = "", object options = null)
        {
            var result = new ErrorInstance(this.InstancePrototype, message);
            InstallErrorCause(result, options);
            return result;
        }

        /// <summary>
        /// Implements the InstallErrorCause abstract operation.
        /// </summary>
        /// <param name="error"> The new error object. </param>
        /// <param name="options"> The options argument of the constructor. </param>
        internal static void InstallErrorCause(ObjectInstance error, object options)
        {
            if (options is ObjectInstance optionsObject && optionsObject.HasProperty("cause"))
            {
                var cause = optionsObject["cause"];
                error.DefineProperty("cause", new PropertyDescriptor(cause, PropertyAttributes.NonEnumerable), throwOnError: true);
            }
        }

    }
}
