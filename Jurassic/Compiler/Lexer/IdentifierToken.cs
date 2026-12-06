using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{

    /// <summary>
    /// Represents punctuation or an operator in the source code.
    /// </summary>
    internal class IdentifierToken : Token
    {
        /// <summary>
        /// Creates a new IdentifierToken instance.
        /// </summary>
        /// <param name="name"> The identifier name. </param>
        private IdentifierToken(string name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));
            this.Name = name;
        }

        /// <summary>
        /// Gets the name of the identifier.
        /// </summary>
        public string Name
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets a string that represents the token in a parseable form.
        /// </summary>
        public override string Text
        {
            get { return this.Name; }
        }

        // Contextual keywords.
        public readonly static IdentifierToken Of = new IdentifierToken("of");
        public readonly static IdentifierToken Let = new IdentifierToken("let");
        public readonly static IdentifierToken Async = new IdentifierToken("async");
        public readonly static IdentifierToken Await = new IdentifierToken("await");

        /// <summary>
        /// Creates a new identifier token.
        /// </summary>
        /// <param name="name"> The name of the identifer. </param>
        /// <returns> A new IdentifierToken instance. </returns>
        public static IdentifierToken Create(string name)
        {
            if (name == "of")
                return Of;
            if (name == "let")
                return Let;
            if (name == "async")
                return Async;
            if (name == "await")
                return Await;
            return new IdentifierToken(name);
        }

        /// <summary>
        /// Creates a new identifier token for an identifier that contains escape sequences: it is
        /// never a contextual keyword (e.g. "\u0061sync" is not the "async" keyword).
        /// </summary>
        /// <param name="name"> The name of the identifer. </param>
        /// <returns> A new IdentifierToken instance. </returns>
        public static IdentifierToken CreateEscaped(string name)
        {
            return new IdentifierToken(name) { IsEscaped = true };
        }

        /// <summary>
        /// Gets a value that indicates whether the identifier contains an escape sequence, so
        /// that it cannot be a contextual keyword, e.g. "g\u0065t".  Only set for contextual
        /// keywords.
        /// </summary>
        public bool IsEscaped
        {
            get;
            private set;
        }

        /// <summary>
        /// Creates a new identifier token for a reserved word that contains escape sequences,
        /// e.g. "f\u0061lse".  It can be used as a property name, but not as an identifier.
        /// </summary>
        /// <param name="name"> The name of the identifer. </param>
        /// <returns> A new IdentifierToken instance. </returns>
        public static IdentifierToken CreateEscapedReservedWord(string name)
        {
            return new IdentifierToken(name) { IsEscaped = true, IsEscapedReservedWord = true };
        }

        /// <summary>
        /// Gets a value that indicates whether the token is a reserved word written with escape
        /// sequences, which can only be used as a property name.
        /// </summary>
        public bool IsEscapedReservedWord
        {
            get;
            private set;
        }
    }

}