using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The FinalizationRegistry constructor: a FinalizationRegistry calls a cleanup callback
    /// after a registered target has been garbage collected.
    /// </summary>
    public partial class FinalizationRegistryConstructor : ClrStubFunction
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
        /// Creates a new FinalizationRegistry constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal FinalizationRegistryConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = new List<PropertyNameAndValue>();
            InitializeConstructorProperties(properties, "FinalizationRegistry", 1, FinalizationRegistryInstance.CreatePrototype(Engine, this));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the FinalizationRegistry object is invoked like a function.  Throws an
        /// error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor FinalizationRegistry requires 'new'");
        }

        /// <summary>
        /// Creates a new FinalizationRegistry instance.
        /// </summary>
        /// <param name="cleanupCallback"> The function to call with the held value of each
        /// collected target. </param>
        /// <returns> A new FinalizationRegistry instance. </returns>
        public FinalizationRegistryInstance Construct(object cleanupCallback)
        {
            return Construct(this, cleanupCallback);
        }

        /// <summary>
        /// Creates a new FinalizationRegistry, with the prototype of new.target.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="cleanupCallback"> The function to call with the held value of each
        /// collected target. </param>
        /// <returns> The new FinalizationRegistry. </returns>
        [JSConstructorFunction]
        private FinalizationRegistryInstance Construct(FunctionInstance newTarget, object cleanupCallback)
        {
            if (!(cleanupCallback is FunctionInstance callback))
                throw new JavaScriptException(ErrorType.TypeError, "The cleanup callback of a FinalizationRegistry must be a function.");
            return new FinalizationRegistryInstance(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype, callback);
        }
    }
}
