using System;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a spread element ("...value") in an argument list or an array literal.  The
    /// expression that contains it generates the code; a spread element anywhere else is a
    /// syntax error.
    /// </summary>
    internal sealed class SpreadExpression : OperatorExpression
    {
        /// <summary>
        /// Creates a new instance of SpreadExpression.
        /// </summary>
        /// <param name="operator"> The spread operator. </param>
        public SpreadExpression(Operator @operator)
            : base(@operator)
        {
        }

        /// <summary>
        /// Creates a new spread element with the given operand.
        /// </summary>
        /// <param name="operand"> The iterable to spread. </param>
        public SpreadExpression(Expression operand)
            : base(Operator.Spread)
        {
            Push(operand);
            this.IsInValidContext = true;
        }

        /// <summary>
        /// Gets the iterable to spread.
        /// </summary>
        public Expression Operand
        {
            get { return this.GetOperand(0); }
        }

        /// <summary>
        /// Gets or sets a value that indicates whether the spread element is in an argument list
        /// or an array literal.  Set by the containing expression.
        /// </summary>
        public bool IsInValidContext { get; set; }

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
            // The containing expression generates the code for a spread element.
            throw new InvalidOperationException("A spread element can only be compiled by the expression that contains it.");
        }

        /// <summary>
        /// Checks the expression is valid and throws a SyntaxErrorException if not.
        /// </summary>
        /// <param name="context"> Indicates where the code is located. </param>
        /// <param name="lineNumber"> The line number to use when throwing an exception. </param>
        /// <param name="sourcePath"> The source path to use when throwing an exception. </param>
        public override void CheckValidity(CodeContext context, int lineNumber, string sourcePath)
        {
            if (!this.IsInValidContext)
                throw new SyntaxErrorException("Unexpected token '...'.", lineNumber, sourcePath);
            base.CheckValidity(context, lineNumber, sourcePath);
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            return "..." + this.Operand;
        }
    }
}
