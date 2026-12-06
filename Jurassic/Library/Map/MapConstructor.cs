using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The Map object is a simple key/value map. Any value (both objects and primitive values) may
    /// be used as either a key or a value.
    /// </summary>
    public partial class MapConstructor : ClrStubFunction
    {

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new map constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal MapConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "Map", 0, MapInstance.CreatePrototype(Engine, this));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// A reference to the constructor function that is used to create derived objects.
        /// </summary>
        [JSProperty(Name = "@@species")]
        public FunctionInstance Species
        {
            get { return this; }
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the Map object is invoked like a function, e.g. var x = Map().
        /// Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor Map requires 'new'");
        }

        /// <summary>
        /// Creates a new Map.
        /// </summary>
        /// <param name="iterable"> iterable is an Array or other iterable object whose elements
        /// are key-value pairs (2-element Arrays). Each key-value pair is added to the new Map.
        /// <c>null</c> is treated as undefined. </param>
        /// <returns> A new Map object, either empty or initialised with the given values. </returns>
        [JSConstructorFunction]
        public MapInstance Construct(object iterable)
        {
            // Create a new set.
            var result = new MapInstance(this.InstancePrototype);

            // If iterable is not null or undefined, then iterate through the values and add them to the set.
            if (iterable != Undefined.Value && iterable != Null.Value)
            {
                var iterator = TypeUtilities.RequireIterator(Engine, iterable);

                // Get a reference to the set function.
                var setFunc = result["set"] as FunctionInstance;
                if (setFunc == null)
                    throw new JavaScriptException(ErrorType.TypeError, "Missing 'set' function");

                // Call the set function for each value.
                foreach (var value in TypeUtilities.Iterate(Engine, iterator))
                {
                    var obj = value as ObjectInstance;
                    if (obj == null)
                        throw new JavaScriptException(ErrorType.TypeError, $"Expected iterator return value to be an object, but was {value}");
                    setFunc.Call(result, obj[0], obj[1]);
                }
            }

            return result;
        }

        /// <summary>
        /// Groups the values of an iterable into a Map, using the keys returned by the callback
        /// function.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="items"> The values to group. </param>
        /// <param name="callbackFunction"> A function that returns the group key of a value.  It
        /// is called with two arguments: the value and its index. </param>
        /// <returns> A Map that maps each key to an array of values. </returns>
        [JSInternalFunction(Name = "groupBy", Flags = JSFunctionFlags.HasEngineParameter)]
        public static MapInstance GroupBy(ScriptEngine engine, object items, object callbackFunction)
        {
            var groups = ObjectConstructor.GroupByCore(engine, items, callbackFunction, isPropertyKey: false);
            var result = new MapInstance(engine.Map.InstancePrototype);
            foreach (var group in groups)
                result.Set(group.Key, engine.Array.New(group.Value.ToArray()));
            return result;
        }
    }
}
