namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents an await expression (<c>await value</c>) in an async function.
    /// </summary>
    internal sealed class AwaitExpression : OperatorExpression
    {
        /// <summary>
        /// Creates a new AwaitExpression instance.
        /// </summary>
        /// <param name="operator"> The operator to base this expression on. </param>
        public AwaitExpression(Operator @operator)
            : base(@operator)
        {
        }

        /// <summary>
        /// Gets the expression whose value is awaited.
        /// </summary>
        public Expression Operand
        {
            get { return this.GetOperand(0); }
        }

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
                throw new SyntaxErrorException("await is only valid in async functions.",
                    optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);

            // The value to await.
            this.Operand.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Operand.ResultType);

            // Suspend; the function resumes when the awaited value settles, with the fulfilled
            // value as the result (or the rejection reason thrown).
            optimizationInfo.Suspendable.EmitSuspendPoint(generator, optimizationInfo, isAwait: true);
        }
    }
}
