using System;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a private name, e.g. the "#x" in "this.#x" or "#x in obj".  The private names
    /// declared in a class body are stored in hidden variables of the class scope, named after
    /// the private name, so this evaluates to the private name the class created.
    /// </summary>
    internal sealed class PrivateNameExpression : Expression
    {
        /// <summary>
        /// Creates a new PrivateNameExpression instance.
        /// </summary>
        /// <param name="scope"> The scope the private name is used in. </param>
        /// <param name="name"> The private name, including the '#'. </param>
        public PrivateNameExpression(Scope scope, string name)
        {
            this.Scope = scope ?? throw new ArgumentNullException(nameof(scope));
            this.Name = name ?? throw new ArgumentNullException(nameof(name));
            scope.RecordReference(name);
        }

        /// <summary>
        /// Gets the scope the private name is used in.
        /// </summary>
        public Scope Scope { get; }

        /// <summary>
        /// Gets the private name, including the '#'.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Generates CIL that loads the private name object.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            var variable = new NameExpression(this.Scope, this.Name);
            variable.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, variable.ResultType);
        }

        /// <summary>
        /// A private name can only be used after a '.' or before 'in'; those expressions do not
        /// check it.
        /// </summary>
        /// <param name="context"> Indicates where the code is located. </param>
        /// <param name="lineNumber"> The line number to use when throwing an exception. </param>
        /// <param name="sourcePath"> The source path to use when throwing an exception. </param>
        public override void CheckValidity(CodeContext context, int lineNumber, string sourcePath)
        {
            throw new SyntaxErrorException($"Unexpected private name {this.Name}.", lineNumber, sourcePath);
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            return this.Name;
        }
    }
}
