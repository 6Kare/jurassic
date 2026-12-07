using System.Collections;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a general iterator.
    /// </summary>
    internal partial class Iterator : ObjectInstance
    {
        private IEnumerator enumerator;
        private readonly string toStringTag;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new iterator.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="enumerable"> The enumerable to iterate over. </param>
        internal Iterator(ScriptEngine engine, IEnumerable enumerable)
            : this(engine, enumerable, "Iterator")
        {
        }

        /// <summary>
        /// Creates a new iterator.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="enumerable"> The enumerable to iterate over. </param>
        /// <param name="toStringTag"> The value of the @@toStringTag property of the prototype,
        /// e.g. "RegExp String Iterator". </param>
        internal Iterator(ScriptEngine engine, IEnumerable enumerable, string toStringTag)
            : base(CreatePrototype(engine, toStringTag))
        {
            this.enumerator = enumerable.GetEnumerator();
            this.toStringTag = toStringTag;
        }

        /// <summary>
        /// Creates the iterator prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="toStringTag"> The value of the @@toStringTag property. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, string toStringTag)
        {
            var result = ObjectInstance.CreateRawObject(engine.BaseIteratorPrototype);
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, toStringTag, PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// The tag value that is used by the base implementation of toString().
        /// </summary>
        public string ToStringTag
        {
            get { return this.toStringTag; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns this iterator.
        /// </summary>
        /// <returns> An iterator. </returns>
        [JSInternalFunction(Name = "@@iterator")]
        public ObjectInstance GetIterator()
        {
            return this;
        }

        /// <summary>
        /// Moves the iterator to the next element in the array.
        /// </summary>
        /// <returns> An object containing two properies: value and done. </returns>
        [JSInternalFunction(Name = "next")]
        public ObjectInstance Next()
        {
            // Move to the next element.
            var done = !enumerator.MoveNext();
            var value = done == true ? Undefined.Value : enumerator.Current;

            // Return the result.
            var result = Engine.Object.Construct();
            result.InitializeProperties(new List<PropertyNameAndValue>(2)
                {
                    new PropertyNameAndValue("value", value, PropertyAttributes.FullAccess),
                    new PropertyNameAndValue("done", done, PropertyAttributes.FullAccess),
                });
            return result;
        }
    }
}