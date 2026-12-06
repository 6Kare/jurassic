using System;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a private name in a class body, e.g. "#x".
    /// </summary>
    internal sealed class PrivateNameToken : Token
    {
        /// <summary>
        /// Creates a new PrivateNameToken instance.
        /// </summary>
        /// <param name="name"> The private name, including the leading '#'. </param>
        public PrivateNameToken(string name)
        {
            this.Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        /// <summary>
        /// Gets the private name, including the leading '#'.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets a string that represents the token in a parseable form.
        /// </summary>
        public override string Text
        {
            get { return this.Name; }
        }
    }
}
