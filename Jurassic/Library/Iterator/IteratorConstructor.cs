using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The Iterator constructor: an abstract class whose prototype (%Iterator.prototype%) is
    /// the prototype of all built-in iterators, and the home of the iterator helper methods.
    /// </summary>
    public partial class IteratorConstructor : ClrStubFunction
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
        /// Creates a new Iterator constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal IteratorConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            var instancePrototype = Engine.BaseIteratorPrototype;
            InitializeConstructorProperties(properties, "Iterator", 0, instancePrototype);
            InitializeProperties(properties);

            // %Iterator.prototype%.constructor is an accessor (so that assigning to it on an
            // object that inherits from the prototype creates an own property).
            var constructor = this;
            instancePrototype.DefineProperty("constructor", new PropertyDescriptor(
                new ClrStubFunction(Engine, "get constructor", 0, (engine, thisObj, args) => constructor),
                new ClrStubFunction(Engine, "set constructor", 1, (engine, thisObj, args) =>
                {
                    IteratorPrototype.SetterThatIgnoresPrototypeProperties(thisObj, instancePrototype, "constructor", args.Length > 0 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                }),
                PropertyAttributes.Configurable), throwOnError: false);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the Iterator object is invoked like a function.  Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor Iterator requires 'new'");
        }

        /// <summary>
        /// Creates a new object that inherits from the prototype of new.target.  Iterator is
        /// abstract: it can only be constructed by a subclass.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <returns> The new object. </returns>
        [JSConstructorFunction]
        private ObjectInstance Construct(FunctionInstance newTarget)
        {
            if (newTarget == null || newTarget == this)
                throw new JavaScriptException(ErrorType.TypeError, "Abstract class Iterator not directly constructable");
            return ObjectInstance.CreateRawObject(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype);
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns an iterator for an iterable, an iterator or a string.  The result inherits
        /// from Iterator.prototype: an iterator that does not is wrapped.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="value"> An iterable, an iterator or a string. </param>
        /// <returns> An iterator. </returns>
        [JSInternalFunction(Name = "from", Flags = JSFunctionFlags.HasEngineParameter, Length = 1)]
        public static ObjectInstance From(ScriptEngine engine, object value)
        {
            var record = IteratorPrototype.GetIteratorFlattenable(engine, value, allowStrings: true);
            if (engine.Iterator.HasInstance(record.Iterator))
                return record.Iterator;
            return new IteratorWrapper(engine.WrapForValidIteratorPrototype, record);
        }
    }
}
