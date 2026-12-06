namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a single property of an object literal or a member of a class body.
    /// </summary>
    internal sealed class PropertyDeclaration
    {
        /// <summary>
        /// Creates a new PropertyDeclaration instance.
        /// </summary>
        /// <param name="name"> The property name. </param>
        /// <param name="value"> The property value. </param>
        public PropertyDeclaration(PropertyName name, Expression value)
        {
            Name = name;
            Value = value;
        }

        /// <summary>
        /// The member name. Can be static or computed e.g. ['fu' + 'nc']() { }.
        /// </summary>
        public PropertyName Name { get; private set; }

        /// <summary>
        /// The value of the member.
        /// </summary>
        public Expression Value { get; private set; }

        /// <summary>
        /// Creates a spread property ("...value"), which copies the properties of the value.
        /// </summary>
        /// <param name="spreadValue"> The object whose properties are copied. </param>
        public PropertyDeclaration(Expression spreadValue)
        {
            Value = spreadValue;
            IsSpread = true;
        }

        /// <summary>
        /// Gets a value that indicates whether this is a spread property.  A spread property has
        /// no name.
        /// </summary>
        public bool IsSpread { get; private set; }

        /// <summary>
        /// Gets or sets a value that indicates whether this is a shorthand property with an
        /// initializer, e.g. "{ a = 1 }" (CoverInitializedName).  It is only valid if the object
        /// literal is converted to a destructuring pattern; the value is an assignment
        /// expression.
        /// </summary>
        public bool IsCoverInitializedName { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the property is "__proto__: value" (the
        /// name is not computed or shorthand), which sets the prototype of the object instead of
        /// defining a property (Annex B.3.1).
        /// </summary>
        public bool IsPrototypeSetter { get; set; }
    }
}
