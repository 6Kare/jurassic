using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents an import call: "import(specifier)" or "import(specifier, options)".
    /// </summary>
    internal sealed class ImportCallExpression : Expression
    {
        /// <summary>
        /// Creates a new ImportCallExpression instance.
        /// </summary>
        /// <param name="specifier"> The module specifier. </param>
        /// <param name="options"> The options (with the import attributes), or <c>null</c>. </param>
        public ImportCallExpression(Expression specifier, Expression options)
        {
            this.Specifier = specifier;
            this.Options = options;
        }

        /// <summary>
        /// The module specifier.
        /// </summary>
        public Expression Specifier { get; }

        /// <summary>
        /// The options, or <c>null</c>.
        /// </summary>
        public Expression Options { get; }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Object; }
        }

        /// <summary>
        /// Gets an enumerable list of child nodes in the abstract syntax tree.
        /// </summary>
        public override IEnumerable<AstNode> ChildNodes
        {
            get
            {
                yield return this.Specifier;
                if (this.Options != null)
                    yield return this.Options;
            }
        }

        /// <summary>
        /// Checks the expression for semantic errors.
        /// </summary>
        public override void CheckValidity(CodeContext context, int lineNumber, string sourcePath)
        {
            this.Specifier.CheckValidity(context, lineNumber, sourcePath);
            this.Options?.CheckValidity(context, lineNumber, sourcePath);
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // ModuleLinker.ImportCall(executionContext, specifier, options, sourcePath)
            EmitHelpers.LoadExecutionContext(generator);
            this.Specifier.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Specifier.ResultType);
            if (this.Options != null)
            {
                this.Options.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, this.Options.ResultType);
            }
            else
            {
                EmitHelpers.EmitUndefined(generator);
                generator.ReinterpretCast(typeof(object));
            }
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.Call(ReflectionHelpers.ModuleLinker_ImportCall);
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            return this.Options != null ? $"import({this.Specifier}, {this.Options})" : $"import({this.Specifier})";
        }
    }
}
