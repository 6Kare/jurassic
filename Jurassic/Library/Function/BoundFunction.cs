using System;
using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a function that has bound arguments.
    /// </summary>
    internal class BoundFunction : FunctionInstance
    {

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new instance of a user-defined function.
        /// </summary>
        /// <param name="targetFunction"> The function that was bound. </param>
        /// <param name="boundThis"> The value of the "this" parameter when the target function is called. </param>
        /// <param name="boundArguments"> Zero or more bound argument values. </param>
        internal BoundFunction(FunctionInstance targetFunction, object boundThis, object[] boundArguments)
            : base(targetFunction.Engine, targetFunction.Prototype)
        {
            if (targetFunction == null)
                throw new ArgumentNullException(nameof(targetFunction));
            if (boundArguments == null)
                boundArguments = new object[0];
            this.TargetFunction = targetFunction;
            this.BoundThis = boundThis;
            this.BoundArguments = boundArguments;

            // Add function properties.
            this.FastSetProperty("length", GetBoundLength(targetFunction, boundArguments.Length), PropertyAttributes.Configurable);
            var targetName = targetFunction["name"];
            this.FastSetProperty("name", "bound " + (targetName is string || targetName is ConcatenatedString ? targetName.ToString() : ""), PropertyAttributes.Configurable);
        }



        /// <summary>
        /// Computes the length of a bound function: the length of the target (if it is a
        /// number) minus the number of bound arguments, or zero.
        /// </summary>
        private static object GetBoundLength(FunctionInstance targetFunction, int boundArgumentCount)
        {
            if (!targetFunction.GetOwnPropertyDescriptor("length").Exists)
                return 0;
            var targetLength = targetFunction["length"];
            if (!TypeUtilities.IsNumeric(targetLength))
                return 0;
            double length = TypeConverter.ToNumber(targetLength);
            if (double.IsPositiveInfinity(length))
                return double.PositiveInfinity;
            if (double.IsNegativeInfinity(length) || double.IsNaN(length))
                return 0;
            length = Math.Max(Math.Truncate(length) - boundArgumentCount, 0);
            if (length <= int.MaxValue)
                return (int)length;
            return length;
        }



        //     PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the function that is being bound.
        /// </summary>
        public FunctionInstance TargetFunction
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the value of the "this" parameter when the target function is called.
        /// </summary>
        public object BoundThis
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets an array of zero or more bound argument values.
        /// </summary>
        public object[] BoundArguments
        {
            get;
            private set;
        }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Indicates whether the 'new' operator can be used on this function: a bound function
        /// is a constructor if its target is one.
        /// </summary>
        public override bool IsConstructor
        {
            get { return this.TargetFunction.IsConstructor; }
        }

        /// <summary>
        /// Determines whether the given object inherits from this function.  More precisely, it
        /// checks whether the prototype chain of the object contains the prototype property of
        /// this function.  Used by the "instanceof" operator.
        /// </summary>
        /// <param name="instance"> The instance to check. </param>
        /// <returns> <c>true</c> if the object inherits from this function; <c>false</c>
        /// otherwise. </returns>
        public override bool HasInstance(object instance)
        {
            return this.TargetFunction.HasInstance(instance);
        }

        /// <summary>
        /// Calls this function, passing in the given "this" value and zero or more arguments.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="argumentValues"> An array of argument values to pass to the function. </param>
        /// <returns> The value that was returned from the function. </returns>
        public override object CallLateBound(object thisObject, params object[] argumentValues)
        {
            // Built-in code can call itself (for example nested arrays converted to strings).
            ScriptEngine.EnsureSufficientStack();
            // Append the provided argument values to the end of the existing bound argument values.
            var resultingArgumentValues = argumentValues;
            if (this.BoundArguments.Length > 0)
            {
                if (argumentValues == null || argumentValues.Length == 0)
                    resultingArgumentValues = this.BoundArguments;
                else
                {
                    resultingArgumentValues = new object[this.BoundArguments.Length + argumentValues.Length];
                    Array.Copy(this.BoundArguments, resultingArgumentValues, this.BoundArguments.Length);
                    Array.Copy(argumentValues, 0, resultingArgumentValues, this.BoundArguments.Length, argumentValues.Length);
                }
            }

            // Call the target function.
            return this.TargetFunction.CallLateBound(this.BoundThis, resultingArgumentValues);
        }

        /// <summary>
        /// Creates an object, using this function as the constructor.
        /// </summary>
        /// <param name="newTarget"> The value of 'new.target'. </param>
        /// <param name="argumentValues"> An array of argument values to pass to the function. </param>
        /// <returns> The object that was created. </returns>
        public override ObjectInstance ConstructLateBound(FunctionInstance newTarget, params object[] argumentValues)
        {
            // Built-in code can call itself (for example nested arrays converted to strings).
            ScriptEngine.EnsureSufficientStack();
            // Append the provided argument values to the end of the existing bound argument values.
            var resultingArgumentValues = argumentValues;
            if (this.BoundArguments.Length > 0)
            {
                if (argumentValues == null || argumentValues.Length == 0)
                    resultingArgumentValues = this.BoundArguments;
                else
                {
                    resultingArgumentValues = new object[this.BoundArguments.Length + argumentValues.Length];
                    Array.Copy(this.BoundArguments, resultingArgumentValues, this.BoundArguments.Length);
                    Array.Copy(argumentValues, 0, resultingArgumentValues, this.BoundArguments.Length, argumentValues.Length);
                }
            }

            // Call the target function.  If new.target is the bound function, it is replaced by
            // the target function.
            if (newTarget == this)
                newTarget = this.TargetFunction;
            return this.TargetFunction.ConstructLateBound(newTarget, resultingArgumentValues);
        }

        /// <summary>
        /// Returns a string representing this object.
        /// </summary>
        /// <returns> A string representing this object. </returns>
        public override string ToString()
        {
            return "function () { [native code] }";
        }
    }
}
