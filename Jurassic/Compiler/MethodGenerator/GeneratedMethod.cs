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
            this.generatedDelegate = delegateToMethod;
            this.Dependencies = dependencies;
        }

        /// <summary>
        /// Creates a GeneratedMethod instance whose code is generated when it is first needed
        /// (when the function is first called).
        /// </summary>
        /// <param name="generator"> The method generator of the function. </param>
        public GeneratedMethod(FunctionMethodGenerator generator)
        {
            this.pendingGenerator = generator ?? throw new ArgumentNullException(nameof(generator));
        }

        // The delegate, or null if the code is not generated yet.
        private Delegate generatedDelegate;

        // The generator of a method whose code is not generated yet, or null.
        private FunctionMethodGenerator pendingGenerator;

        /// <summary>
        /// Gets a delegate which refers to the generated method.  Generates the code of the
        /// method if needed (once, even if several threads call it at the same time).
        /// </summary>
        public Delegate GeneratedDelegate
        {
            get { return System.Threading.Volatile.Read(ref this.generatedDelegate) ?? GenerateCode(); }
        }

        /// <summary>
        /// Gets a value that indicates whether the code of the method is not generated yet.
        /// </summary>
        internal bool IsPending
        {
            get { return System.Threading.Volatile.Read(ref this.generatedDelegate) == null; }
        }

        /// <summary>
        /// Generates the code of the method.
        /// </summary>
        /// <returns> A delegate which refers to the generated method. </returns>
        private Delegate GenerateCode()
        {
            lock (this)
            {
                if (this.generatedDelegate == null)
                {
                    // Code generation changes the syntax tree, so it is not attempted again
                    // after an error.
                    if (this.generationError == null)
                    {
                        try
                        {
                            // Fills in this instance (see SetGeneratedCode).
                            this.pendingGenerator.GenerateCode();
                            this.pendingGenerator = null;
                        }
                        catch (Exception ex)
                        {
                            this.generationError = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);
                        }
                    }
                    if (this.generationError != null)
                    {
                        // An error that is detected only when the code is generated.
                        if (this.generationError.SourceException is SyntaxErrorException syntaxError)
                            throw new JavaScriptException(Library.ErrorType.SyntaxError, syntaxError.Message, syntaxError.LineNumber, syntaxError.SourcePath, syntaxError.FunctionName);
                        this.generationError.Throw();
                    }
                }
                return this.generatedDelegate;
            }
        }

        // The error that occurred when the code was generated, or null.
        private System.Runtime.ExceptionServices.ExceptionDispatchInfo generationError;

        /// <summary>
        /// Sets the generated code of a method whose code was generated when first needed.
        /// </summary>
        /// <param name="delegateToMethod"> A delegate that refers to the generated method. </param>
        /// <param name="dependencies"> A list of dependent generated methods.  Can be <c>null</c>. </param>
        /// <param name="disassembledIL"> The disassembled IL code, or <c>null</c>. </param>
        internal void SetGeneratedCode(Delegate delegateToMethod, IList<GeneratedMethod> dependencies, string disassembledIL)
        {
            this.Dependencies = dependencies;
            this.disassembledIL = disassembledIL;
            System.Threading.Volatile.Write(ref this.generatedDelegate, delegateToMethod ?? throw new ArgumentNullException(nameof(delegateToMethod)));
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
        /// Gets or sets the disassembled IL code for the method (the code is generated first,
        /// if needed).
        /// </summary>
        public string DisassembledIL
        {
            get
            {
                if (IsPending)
                    GenerateCode();
                return this.disassembledIL;
            }
            set { this.disassembledIL = value; }
        }
        private string disassembledIL;
    }
}
