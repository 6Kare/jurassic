using System;
using System.Collections.Generic;
using System.Globalization;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an iteration over a String.
    /// </summary>
    internal partial class StringIterator : ObjectInstance
    {
        private readonly string iteratedString;
        private int nextIndex;
        private string current;
        private bool done;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new string iterator.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="iteratedString"> The string to iterate over. </param>
        internal StringIterator(ObjectInstance prototype, string iteratedString)
            : base(prototype)
        {
            this.iteratedString = iteratedString;
        }

        /// <summary>
        /// Creates the array iterator prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine)
        {
            var result = ObjectInstance.CreateRawObject(engine.BaseIteratorPrototype);
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "String Iterator", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// The tag value that is used by the base implementation of toString().  The
        /// script-visible @@toStringTag is a data property of the prototype.
        /// </summary>
        public string ToStringTag
        {
            get { return "String Iterator"; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Moves the iterator to the next element in the array.
        /// </summary>
        /// <returns> An object containing two properies: value and done. </returns>
        [JSInternalFunction(Name = "next")]
        public ObjectInstance Next()
        {
            object value;

            if (!this.done && this.nextIndex < this.iteratedString.Length)
            {
                // Return the next code point (a surrogate pair or a single code unit).
                int length = char.IsSurrogatePair(this.iteratedString, this.nextIndex) ? 2 : 1;
                this.current = this.iteratedString.Substring(this.nextIndex, length);
                this.nextIndex += length;
                value = this.current;
            }
            else
            {
                // We've reached the end of the string.
                value = Undefined.Value;
                this.current = null;
                this.done = true;
            }

            // Return the result.
            var result = Engine.Object.Construct();
            result.InitializeProperties(new List<PropertyNameAndValue>(2)
                {
                    new PropertyNameAndValue("value", value, PropertyAttributes.FullAccess),
                    new PropertyNameAndValue("done", done, PropertyAttributes.FullAccess),
                });
            return result;
        }



        //     .NET PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets wheter the end is reached. Used by debugger decoration only.
        /// </summary>
        internal bool Done
        {
            get { return this.done; }
        }

        /// <summary>
        /// Gets current index. Used by debugger decoration only.
        /// </summary>
        internal int IteratorIndex
        {
            get { return this.current == null ? 0 : this.nextIndex - this.current.Length; }
        }

        /// <summary>
        /// Gets current character. Used by debugger decoration only.
        /// </summary>
        public string Current
        {
            get { return this.current; }
        }
    }
}
