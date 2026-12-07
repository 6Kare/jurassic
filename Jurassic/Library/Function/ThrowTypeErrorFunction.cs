using System;
using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a JavaScript function that throws a type error.
    /// </summary>
    internal sealed class ThrowTypeErrorFunction : FunctionInstance
    {
        private string message;

        // Indicates whether this is the %ThrowTypeError% intrinsic.
        private bool isIntrinsic;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new ThrowTypeErrorFunction instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal ThrowTypeErrorFunction(ObjectInstance prototype)
            : this(prototype, "It is illegal to access the 'callee' or 'caller' property in strict mode")
        {
        }

        /// <summary>
        /// Creates a new ThrowTypeErrorFunction instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="message"> The TypeError message. </param>
        internal ThrowTypeErrorFunction(ObjectInstance prototype, string message)
            : base(prototype)
        {
            this.FastSetProperty("length", 0, PropertyAttributes.Configurable);
            this.FastSetProperty("name", "ThrowTypeError", PropertyAttributes.Configurable);
            this.PreventExtensions(throwOnError: false);    // Should never throw.
            this.message = message;
        }

        /// <summary>
        /// Creates the %ThrowTypeError% intrinsic.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain (Function.prototype). </param>
        /// <returns> A new ThrowTypeErrorFunction instance. </returns>
        internal static ThrowTypeErrorFunction CreateIntrinsic(ObjectInstance prototype)
        {
            var result = new ThrowTypeErrorFunction(prototype, "The 'caller', 'callee' and 'arguments' properties cannot be accessed on strict mode functions or the arguments objects for calls to them.");
            result.FastSetProperty("length", 0, PropertyAttributes.Sealed, overwriteAttributes: true);
            result.FastSetProperty("name", string.Empty, PropertyAttributes.Sealed, overwriteAttributes: true);
            result.isIntrinsic = true;
            return result;
        }


        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Calls this function, passing in the given "this" value and zero or more arguments.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="argumentValues"> An array of argument values to pass to the function. </param>
        /// <returns> The value that was returned from the function. </returns>
        public override object CallLateBound(object thisObject, params object[] argumentValues)
        {
            // Non-strict functions do not have their own "caller" and "arguments" properties, so
            // they inherit the accessors on Function.prototype.  For compatibility with existing
            // code these return undefined (but not for arrow functions, methods, generators and
            // async functions, which are not constructors).
            if (this.isIntrinsic && thisObject is UserDefinedFunction function && !function.StrictMode && function.IsConstructor)
                return Undefined.Value;
            throw new JavaScriptException(ErrorType.TypeError, this.message);
        }
    }
}
