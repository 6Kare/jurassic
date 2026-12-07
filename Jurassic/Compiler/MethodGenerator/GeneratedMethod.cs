using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a generated method and it's dependencies.
    /// </summary>
    internal class GeneratedMethod
    {
        /// <summary>
        /// Creates a new GeneratedMethod instance.
        /// </summary>
        /// <param name="delegateToMethod"> A delegate that refers to the generated method. </param>
        /// <param name="dependencies"> A list of dependent generated methods.  Can be <c>null</c>. </param>
        public GeneratedMethod(Delegate delegateToMethod, IList<GeneratedMethod> dependencies)
        {
            if (delegateToMethod == null)
                throw new ArgumentNullException(nameof(delegateToMethod));
            this.GeneratedDelegate = delegateToMethod;
            this.Dependencies = dependencies;
        }

        /// <summary>
        /// Gets a delegate which refers to the generated method.
        /// </summary>
        public Delegate GeneratedDelegate
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets a list of dependent generated methods.
        /// </summary>
        public IList<GeneratedMethod> Dependencies
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets or sets the value of the "length" property of a function with this body: the
        /// number of parameters before the first one with a default value.  -1 if unknown.
        /// </summary>
        public int FunctionLength
        {
            get;
            set;
        } = -1;

        /// <summary>
        /// Gets or sets the source text of the function with this body (returned by
        /// Function.prototype.toString), or <c>null</c> if it is not known.
        /// </summary>
        public string SourceText
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the names of the parameters of the function with this body (shared by
        /// all the function objects created from it, so it is read-only), or <c>null</c>.
        /// </summary>
        public IList<string> ArgumentNames
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the disassembled IL code for the method.
        /// </summary>
        public string DisassembledIL
        {
            get;
            set;
        }
    }
}
