using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a yield expression (<c>yield</c>, <c>yield value</c> or <c>yield* iterable</c>)
    /// in a generator function.
    /// </summary>
    internal sealed class YieldExpression : Expression
    {
        /// <summary>
        /// Creates a new YieldExpression instance.
        /// </summary>
        /// <param name="operand"> The value to yield; can be <c>null</c>. </param>
        /// <param name="isDelegate"> <c>true</c> for <c>yield*</c>. </param>
        public YieldExpression(Expression operand, bool isDelegate)
        {
            this.Operand = operand;
            this.IsDelegate = isDelegate;
        }

        /// <summary>
        /// Gets the value to yield, or the iterable to delegate to.  Can be <c>null</c>.
        /// </summary>
        public Expression Operand { get; }

        /// <summary>
        /// Indicates whether this is a <c>yield*</c> expression.
        /// </summary>
        public bool IsDelegate { get; }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Any; }
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            if (optimizationInfo.Suspendable == null)
                throw new SyntaxErrorException("yield is only valid in generator functions.",
                    optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);

            // The value to yield.
            if (this.Operand == null)
                EmitHelpers.EmitUndefined(generator);
            else
            {
                this.Operand.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, this.Operand.ResultType);
            }

            // Suspend; the value passed to next() is the result.
            optimizationInfo.Suspendable.EmitSuspendPoint(generator, optimizationInfo, isDelegate: this.IsDelegate);
        }

        /// <summary>
        /// Gets an enumerable list of child nodes in the abstract syntax tree.
        /// </summary>
        public override IEnumerable<AstNode> ChildNodes
        {
            get
            {
                if (this.Operand != null)
                    yield return this.Operand;
            }
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            var keyword = this.IsDelegate ? "yield*" : "yield";
            return this.Operand == null ? keyword : keyword + " " + this.Operand.ToString();
        }
    }
}
