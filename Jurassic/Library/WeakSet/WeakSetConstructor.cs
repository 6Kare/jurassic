using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The WeakSet object lets you store weakly held objects in a collection.
    /// </summary>
    public partial class WeakSetConstructor : ClrStubFunction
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
        /// Creates a new WeakSet constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal WeakSetConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = new List<PropertyNameAndValue>();
            InitializeConstructorProperties(properties, "WeakSet", 0, WeakSetInstance.CreatePrototype(Engine, this));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the WeakSet object is invoked like a function, e.g. var x = WeakSet().
        /// Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor WeakSet requires 'new'");
        }

        /// <summary>
        /// Creates a new WeakSet instance.
        /// </summary>
        /// <param name="iterable"> If an iterable object is passed, all of its elements will be
        /// added to the new WeakSet. <c>null</c> is treated as undefined. </param>
        /// <returns> A new WeakSet instance. </returns>
        public WeakSetInstance Construct(object iterable)
        {
            return Construct(this, iterable);
        }

        /// <summary>
        /// Creates a new WeakSet, with the prototype of new.target, and adds the values of the
        /// iterable by calling its add() method.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="iterable"> The values to add (undefined or null for none). </param>
        /// <returns> The new WeakSet. </returns>
        [JSConstructorFunction]
        private WeakSetInstance Construct(FunctionInstance newTarget, object iterable)
        {
            var result = new WeakSetInstance(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype);
            IteratorRecord.AddEntriesFromIterable(Engine, result, iterable, "add", keyValuePairs: false);
            return result;
        }

    }
}
