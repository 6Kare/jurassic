using System;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the GeneratorFunction, AsyncFunction and AsyncGeneratorFunction constructors,
    /// which create functions from source text like the Function constructor.  They are not
    /// global properties; scripts reach them through the "constructor" property of their
    /// prototypes, e.g. <c>Object.getPrototypeOf(function* () {}).constructor</c>.
    /// </summary>
    internal sealed class DynamicFunctionConstructor : ClrStubFunction
    {
        /// <summary>
        /// Creates a new constructor.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="name"> The name of the constructor. </param>
        /// <param name="instancePrototype"> The prototype of the functions it creates. </param>
        /// <param name="isGenerator"> <c>true</c> to create generator functions. </param>
        /// <param name="isAsync"> <c>true</c> to create async functions. </param>
        internal DynamicFunctionConstructor(ScriptEngine engine, string name, ObjectInstance instancePrototype, bool isGenerator, bool isAsync)
            : base(engine.Function, name, 1, instancePrototype,
                  (e, constructor, newTarget, args) => CreateFunction(e, newTarget, instancePrototype, args, isGenerator, isAsync),
                  (e, thisObj, args) => CreateFunction(e, null, instancePrototype, args, isGenerator, isAsync))
        {
            // The "constructor" property of the prototype refers back to this constructor.
            instancePrototype.DefineProperty("constructor", new PropertyDescriptor(this, PropertyAttributes.Configurable), throwOnError: false);
        }

        /// <summary>
        /// Creates a function from source text (CreateDynamicFunction).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="newTarget"> The constructor that was invoked with <c>new</c>, or
        /// <c>null</c> if the constructor was called as a function. </param>
        /// <param name="defaultPrototype"> The prototype to use if the "prototype" property of
        /// <paramref name="newTarget"/> is not an object. </param>
        /// <param name="args"> The parameter names, followed by the function body. </param>
        /// <param name="isGenerator"> <c>true</c> to create a generator function. </param>
        /// <param name="isAsync"> <c>true</c> to create an async function. </param>
        /// <returns> A new function. </returns>
        private static FunctionInstance CreateFunction(ScriptEngine engine, FunctionInstance newTarget, ObjectInstance defaultPrototype, object[] args, bool isGenerator, bool isAsync)
        {
            // Convert the arguments to strings, in order.
            var parameters = new string[Math.Max(args.Length - 1, 0)];
            for (int i = 0; i < parameters.Length; i++)
                parameters[i] = TypeConverter.ToString(args[i]);
            var body = args.Length > 0 ? TypeConverter.ToString(args[args.Length - 1]) : string.Empty;

            // The prototype comes from the "prototype" property of new.target (for subclasses).
            var prototype = newTarget?.GetPropertyValue("prototype") as ObjectInstance ?? defaultPrototype;
            return new UserDefinedFunction(prototype, "anonymous", string.Join(",", parameters), body, isGenerator, isAsync);
        }
    }
}
