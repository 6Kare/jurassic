using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The WeakRef constructor: a WeakRef holds a weak reference to an object or a
    /// non-registered symbol.
    /// </summary>
    public partial class WeakRefConstructor : ClrStubFunction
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
        /// Creates a new WeakRef constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal WeakRefConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = new List<PropertyNameAndValue>();
            InitializeConstructorProperties(properties, "WeakRef", 1, WeakRefInstance.CreatePrototype(Engine, this));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the WeakRef object is invoked like a function.  Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor WeakRef requires 'new'");
        }

        /// <summary>
        /// Creates a new WeakRef instance.
        /// </summary>
        /// <param name="target"> The object or non-registered symbol to refer to. </param>
        /// <returns> A new WeakRef instance. </returns>
        public WeakRefInstance Construct(object target)
        {
            return Construct(this, target);
        }

        /// <summary>
        /// Creates a new WeakRef, with the prototype of new.target.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="target"> The object or non-registered symbol to refer to. </param>
        /// <returns> The new WeakRef. </returns>
        [JSConstructorFunction]
        private WeakRefInstance Construct(FunctionInstance newTarget, object target)
        {
            if (!TypeUtilities.CanBeHeldWeakly(target))
                throw new JavaScriptException(ErrorType.TypeError, "The target of a WeakRef must be an object or a non-registered symbol.");
            var result = new WeakRefInstance(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype, target);
            Engine.AddToKeptObjects(target);
            return result;
        }
    }
}
