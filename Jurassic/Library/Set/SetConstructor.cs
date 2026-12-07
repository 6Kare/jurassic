using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The Set object lets you store unique values of any type, whether primitive values or object references.
    /// </summary>
    public partial class SetConstructor : ClrStubFunction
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
        /// Creates a new set constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal SetConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = new List<PropertyNameAndValue>();
            InitializeConstructorProperties(properties, "Set", 0, SetInstance.CreatePrototype(Engine, this));
            properties.Add(CreateSpeciesProperty(Engine));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// A reference to the constructor function that is used to create derived objects.
        /// The script-visible get [Symbol.species] accessor returns the this value, whatever it is.
        /// </summary>
        public FunctionInstance Species
        {
            get { return this; }
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the typed array object is invoked like a function, e.g. Int8Array().
        /// Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, $"Constructor Set requires 'new'");
        }

        /// <summary>
        /// Creates a new set instance.
        /// </summary>
        /// <param name="iterable"> If an iterable object is passed, all of its elements will be
        /// added to the new Set. <c>null</c> is treated as undefined. </param>
        /// <returns> A new set instance. </returns>
        public SetInstance Construct(object iterable)
        {
            return Construct(this, iterable);
        }

        /// <summary>
        /// Creates a new Set, with the prototype of new.target, and adds the values of the
        /// iterable by calling its add() method.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="iterable"> The values to add (undefined or null for none). </param>
        /// <returns> The new Set. </returns>
        [JSConstructorFunction]
        private SetInstance Construct(FunctionInstance newTarget, object iterable)
        {
            var result = new SetInstance(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype);
            IteratorRecord.AddEntriesFromIterable(Engine, result, iterable, "add", keyValuePairs: false);
            return result;
        }
    }
}
