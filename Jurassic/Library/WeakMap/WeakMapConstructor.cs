using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The WeakMap object is a collection of key/value pairs in which the keys are weakly
    /// referenced.  The keys must be objects and the values can be arbitrary values.
    /// </summary>
    public partial class WeakMapConstructor : ClrStubFunction
    {
        /// <summary>
        /// The constructor takes the prototype of the new object from new.target itself.
        /// </summary>
        internal override bool ConstructorUsesNewTarget
        {
            get { return true; }
        }


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new map constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal WeakMapConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = new List<PropertyNameAndValue>();
            InitializeConstructorProperties(properties, "WeakMap", 0, WeakMapInstance.CreatePrototype(Engine, this));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the WeakMap object is invoked like a function, e.g. var x = WeakMap().
        /// Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor WeakMap requires 'new'");
        }

        /// <summary>
        /// Creates a new WeakMap.
        /// </summary>
        /// <param name="iterable"> An Array or other iterable object whose elements are key-value
        /// pairs (2-element Arrays). Each key-value pair is added to the new WeakMap. <c>null</c>
        /// is treated as undefined. </param>
        /// <returns> A new WeakMap object, either empty or initialised with the given values. </returns>
        public WeakMapInstance Construct(object iterable)
        {
            return Construct(this, iterable);
        }

        /// <summary>
        /// Creates a new WeakMap, with the prototype of new.target, and adds the values of the
        /// iterable by calling its set() method.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="iterable"> The values to add (undefined or null for none). </param>
        /// <returns> The new WeakMap. </returns>
        [JSConstructorFunction]
        private WeakMapInstance Construct(FunctionInstance newTarget, object iterable)
        {
            var result = new WeakMapInstance(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype);
            IteratorRecord.AddEntriesFromIterable(Engine, result, iterable, "set", keyValuePairs: true);
            return result;
        }

    }
}
