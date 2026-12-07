using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The cache of a site in generated code that reads or writes a name that is known, when the
    /// code is generated, to refer to the global environment (a property of the global object,
    /// unless a script declares a global let, const or class with that name).  Like
    /// <see cref="PropertyReference"/>, its state is replaced with single reference writes, so
    /// that a site shared by engines on several threads stays consistent, and it refers to no
    /// object of an engine.
    /// </summary>
    internal sealed class GlobalVariableReference
    {
        // The let, const and class names of the global scope in which the name was last found
        // not to be one of them (or null).
        private GlobalLexicalNames notLexicalIn;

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
        /// Indicates whether the name is known not to be one of the given let, const and class
        /// names of a global scope.
        /// </summary>
        /// <param name="lexicalNames"> The let, const and class names of the global scope. </param>
        public bool IsNotLexical(GlobalLexicalNames lexicalNames)
        {
            return this.notLexicalIn == lexicalNames;
        }

        /// <summary>
        /// Records that the name is not one of the given let, const and class names of a global
        /// scope.
        /// </summary>
        /// <param name="lexicalNames"> The let, const and class names of the global scope. </param>
        public void SetNotLexical(GlobalLexicalNames lexicalNames)
        {
            if (this.notLexicalIn != lexicalNames)
                this.notLexicalIn = lexicalNames;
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

namespace Jurassic.Compiler
{
    /// <summary>
    /// The set of let, const and class names of a global scope, as an immutable object that is
    /// shared, like the schemas of objects, by the global scopes of all the engines that declared
    /// the same names in the same order.  A global variable site records the set in which its
    /// name was not found; the set of a global scope is replaced whenever a name is added or
    /// removed.
    /// </summary>
    internal sealed class GlobalLexicalNames
    {
        /// <summary>
        /// No names.
        /// </summary>
        public static readonly GlobalLexicalNames Empty = new GlobalLexicalNames(isShared: true);

        private readonly bool isShared;

        // The sets with one more name, replaced as a whole under a lock on this object.
        private System.Collections.Generic.Dictionary<string, System.WeakReference<GlobalLexicalNames>> transitions;

        private GlobalLexicalNames(bool isShared)
        {
            this.isShared = isShared;
        }

        /// <summary>
        /// Returns the set with one more name.
        /// </summary>
        /// <param name="name"> The name, which must not be in this set. </param>
        public GlobalLexicalNames Add(string name)
        {
            if (!this.isShared)
                return new GlobalLexicalNames(isShared: false);
            var result = Find(name);
            if (result != null)
                return result;
            lock (this)
            {
                result = Find(name);
                if (result == null)
                {
                    result = new GlobalLexicalNames(isShared: true);
                    var current = this.transitions;
                    var copy = new System.Collections.Generic.Dictionary<string, System.WeakReference<GlobalLexicalNames>>(current == null ? 1 : current.Count + 1);
                    if (current != null)
                    {
                        foreach (var pair in current)
                            if (pair.Value.TryGetTarget(out _))
                                copy.Add(pair.Key, pair.Value);
                    }
                    copy[name] = new System.WeakReference<GlobalLexicalNames>(result);
                    this.transitions = copy;
                }
                return result;
            }
        }

        /// <summary>
        /// Returns a set that is not shared, for a set from which a name was removed.
        /// </summary>
        public static GlobalLexicalNames CreateUnshared()
        {
            return new GlobalLexicalNames(isShared: false);
        }

        private GlobalLexicalNames Find(string name)
        {
            var transitions = this.transitions;
            if (transitions != null && transitions.TryGetValue(name, out var reference) && reference.TryGetTarget(out var result))
                return result;
            return null;
        }
    }
}
