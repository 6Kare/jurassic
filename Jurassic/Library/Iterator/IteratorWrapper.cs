using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The object returned by Iterator.from() for an iterator that does not inherit from
    /// Iterator.prototype (%WrapForValidIteratorPrototype%).
    /// </summary>
    internal partial class IteratorWrapper : ObjectInstance
    {
        private readonly IteratorRecord iterated;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new iterator wrapper.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="iterated"> The wrapped iterator. </param>
        internal IteratorWrapper(ObjectInstance prototype, IteratorRecord iterated)
            : base(prototype)
        {
            this.iterated = iterated;
        }

        /// <summary>
        /// Creates the %WrapForValidIteratorPrototype% object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine)
        {
            var result = ObjectInstance.CreateRawObject(engine.BaseIteratorPrototype);
            result.InitializeProperties(GetDeclarativeProperties(engine));
            return result;
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Calls the next() method of the wrapped iterator.
        /// </summary>
        /// <returns> The result of the wrapped iterator's next() method. </returns>
        [JSInternalFunction(Name = "next")]
        public object Next()
        {
            if (!(this.iterated.NextMethod is FunctionInstance next))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator's 'next' property is not a function.");
            return next.Call(this.iterated.Iterator);
        }

        /// <summary>
        /// Calls the return() method of the wrapped iterator, if it has one.
        /// </summary>
        /// <returns> The result of the wrapped iterator's return() method, or a completed
        /// iterator result. </returns>
        [JSInternalFunction(Name = "return")]
        public object Return()
        {
            var method = IteratorRecord.GetReturnMethod(this.iterated.Iterator);
            if (method == null)
                return IteratorPrototype.CreateIterResult(Engine, Undefined.Value, true);
            return method.Call(this.iterated.Iterator);
        }
    }
}
