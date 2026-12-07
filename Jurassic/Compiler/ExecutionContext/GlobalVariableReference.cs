using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The cache of a site in generated code that reads or writes a name that is known, when the
    /// code is generated, to refer to the global environment (a property of the global object,
    /// unless a script declares a global let, const or class with that name).  Like
    /// <see cref="PropertyReference"/>, its state is replaced with single reference writes, so
    /// that a site shared by engines on several threads stays consistent.
    /// </summary>
    internal sealed class GlobalVariableReference
    {
        /// <summary>
        /// A global scope, and the number of its let, const and class bindings when the name was
        /// found not to be one of them.  The bindings of a global scope are only ever added, so
        /// the same count means the name is still not a global lexical binding.
        /// </summary>
        private sealed class LexicalCheck
        {
            public LexicalCheck(RuntimeScope scope, int count)
            {
                this.Scope = scope;
                this.Count = count;
            }

            public readonly RuntimeScope Scope;
            public readonly int Count;
        }

        private LexicalCheck lexicalCheck;

        /// <summary>
        /// Creates the cache of a site.
        /// </summary>
        /// <param name="name"> The name of the variable. </param>
        public GlobalVariableReference(string name)
        {
            this.Property = new PropertyReference(name);
        }

        /// <summary>
        /// The name of the variable.
        /// </summary>
        public string Name
        {
            get { return this.Property.Name; }
        }

        /// <summary>
        /// The cache of the property of the global object.
        /// </summary>
        public PropertyReference Property { get; }

        /// <summary>
        /// Indicates whether the name is known not to be a let, const or class binding of the
        /// given global scope.
        /// </summary>
        /// <param name="globalScope"> The global scope. </param>
        /// <param name="lexicalCount"> The number of lexical bindings of the global scope. </param>
        public bool IsNotLexical(RuntimeScope globalScope, int lexicalCount)
        {
            var check = this.lexicalCheck;
            return check != null && check.Scope == globalScope && check.Count == lexicalCount;
        }

        /// <summary>
        /// Records that the name is not a let, const or class binding of the given global scope.
        /// </summary>
        /// <param name="globalScope"> The global scope. </param>
        /// <param name="lexicalCount"> The number of lexical bindings of the global scope. </param>
        public void SetNotLexical(RuntimeScope globalScope, int lexicalCount)
        {
            if (!IsNotLexical(globalScope, lexicalCount))
                this.lexicalCheck = new LexicalCheck(globalScope, lexicalCount);
        }

        /// <summary>
        /// Returns the name.
        /// </summary>
        public override string ToString()
        {
            return Name;
        }
    }
}
