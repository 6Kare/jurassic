using System;

namespace Jurassic.Library
{
    /// <summary>
    /// A WeakRef object: holds a weak reference to an object or a non-registered symbol.
    /// </summary>
    public partial class WeakRefInstance : ObjectInstance
    {
        private readonly WeakReference<object> target;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new WeakRef instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="target"> The object or non-registered symbol to refer to. </param>
        internal WeakRefInstance(ObjectInstance prototype, object target)
            : base(prototype)
        {
            this.target = new WeakReference<object>(target);
        }

        /// <summary>
        /// Creates the WeakRef prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, WeakRefConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "WeakRef", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns the target, or undefined if it has been collected.  The target is kept alive
        /// until the current job queue is empty.
        /// </summary>
        /// <returns> The target, or undefined. </returns>
        [JSInternalFunction(Name = "deref")]
        public object Deref()
        {
            if (!this.target.TryGetTarget(out var value))
                return Undefined.Value;
            Engine.AddToKeptObjects(value);
            return value;
        }
    }
}
