using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a mutable operator expression.  Once all the operands are determined, the
    /// expression is converted into a real operator expression.
    /// </summary>
    internal abstract class OperatorExpression : Expression
    {
        private Expression[] operands;

        /// <summary>
        /// Creates a new instance of OperatorExpression.
        /// </summary>
        /// <param name="operator"> The operator to base this expression on. </param>
        public OperatorExpression(Operator @operator)
        {
            if (@operator == null)
                throw new ArgumentNullException(nameof(@operator));
            this.Operator = @operator;
            this.operands = new Expression[@operator.Arity];
        }

        /// <summary>
        /// Creates a derived instance of OperatorExpression from the given operator.
        /// </summary>
        /// <param name="operator"> The operator to base this expression on. </param>
        /// <param name="scope"> The scope that was in effect at the time of the function call
        /// (used by eval() calls). </param>
        /// <returns> A derived OperatorExpression instance. </returns>
        public static OperatorExpression FromOperator(Operator @operator, Scope scope)
        {
            if (@operator == null)
                throw new ArgumentNullException(nameof(@operator));
            switch (@operator.Type)
            {
                case OperatorType.Grouping:
                    return new GroupingExpression(@operator);

                case OperatorType.FunctionCall:
                    return new FunctionCallExpression(@operator, scope);

                case OperatorType.MemberAccess:
                case OperatorType.Index:
                    return new MemberAccessExpression(@operator);

                case OperatorType.New:
                    return new NewExpression(@operator);

                case OperatorType.Await:
                    return new AwaitExpression(@operator);

                case OperatorType.Spread:
                    return new SpreadExpression(@operator);

                case OperatorType.PostIncrement:
                case OperatorType.PostDecrement:
                case OperatorType.PreIncrement:
                case OperatorType.PreDecrement:
                case OperatorType.Assignment:
                case OperatorType.CompoundAdd:
                case OperatorType.CompoundBitwiseAnd:
                case OperatorType.CompoundBitwiseOr:
                case OperatorType.CompoundBitwiseXor:
                case OperatorType.CompoundDivide:
                case OperatorType.CompoundLeftShift:
                case OperatorType.CompoundModulo:
                case OperatorType.CompoundMultiply:
                case OperatorType.CompoundSignedRightShift:
                case OperatorType.CompoundSubtract:
                case OperatorType.CompoundUnsignedRightShift:
                case OperatorType.CompoundExponentiation:
                case OperatorType.CompoundLogicalAnd:
                case OperatorType.CompoundLogicalOr:
                case OperatorType.CompoundNullishCoalescing:
                    return new AssignmentExpression(@operator);

                case OperatorType.Conditional:
                    return new TernaryExpression(@operator);

                case OperatorType.Comma:
                    return new ListExpression(@operator);
            }
            if (@operator.Arity == 1)
                return new UnaryExpression(@operator);
            if (@operator.Arity == 2)
                return new BinaryExpression(@operator);
            throw new NotImplementedException();
        }

        /// <summary>
        /// Gets or sets the operator this expression refers to.
        /// </summary>
        public Operator Operator
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets or sets the type of operator this expression refers to.
        /// </summary>
        public OperatorType OperatorType
        {
            get { return this.Operator.Type; }
        }

        /// <summary>
        /// Gets or sets a value that indicates whether this member access or function call is an
        /// optional chaining link ("a?.b", "a?.[b]" or "a?.()").
        /// </summary>
        public bool IsOptional { get; set; }



        //     OPTIONAL CHAINING
        //_________________________________________________________________________________________

        /// <summary>
        /// Determines whether an expression is an optional chain, i.e. a member access or
        /// function call with an optional link before any parentheses, e.g. "a?.b.c" or
        /// "a?.b()" (but not "(a?.b).c").
        /// </summary>
        /// <param name="expression"> The expression to check.  Parentheses around it are ignored. </param>
        /// <returns> <c>true</c> if the expression is an optional chain. </returns>
        internal static bool IsOptionalChain(Expression expression)
        {
            if (expression is GroupingExpression grouping)
                expression = grouping.Operand;
            while (expression is MemberAccessExpression || expression is FunctionCallExpression)
            {
                var link = (OperatorExpression)expression;
                if (link.IsOptional)
                    return true;
                if (link.OperandCount == 0)
                    return false;
                expression = link.GetRawOperand(0);
            }
            return false;
        }

        /// <summary>
        /// Starts generating a member access or function call that can be part of an optional
        /// chain.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="isChainRoot"> Set to <c>true</c> if this expression is the outermost
        /// link of an optional chain, which must call <see cref="EndOptionalChain"/>. </param>
        /// <returns> The label to branch to when the chain short-circuits, or <c>null</c> if
        /// this expression is not part of an optional chain. </returns>
        internal ILLabel BeginOptionalChain(ILGenerator generator, OptimizationInfo optimizationInfo, out bool isChainRoot)
        {
            isChainRoot = false;
            if (optimizationInfo.OptionalChainContinuation == this)
            {
                // This continues the chain of the enclosing expression.
                optimizationInfo.OptionalChainContinuation = null;
                return optimizationInfo.OptionalChainNullLabel;
            }
            if (!IsOptionalChain(this))
                return null;
            isChainRoot = true;
            return generator.CreateLabel();
        }

        /// <summary>
        /// Marks the first operand as continuing the optional chain of this expression, so a
        /// short-circuit in it skips the rest of the chain.  Parentheses end the chain.
        /// </summary>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="nullLabel"> The label returned by <see cref="BeginOptionalChain"/>. </param>
        internal void ContinueOptionalChain(OptimizationInfo optimizationInfo, ILLabel nullLabel)
        {
            if (nullLabel == null || GetRawOperand(0) is GroupingExpression)
                return;
            optimizationInfo.OptionalChainContinuation = GetRawOperand(0);
            optimizationInfo.OptionalChainNullLabel = nullLabel;
        }

        /// <summary>
        /// Emits the check of an optional link: if the value on the top of the stack is null or
        /// undefined, it is removed and the code branches to the short-circuit label.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="nullLabel"> The label to branch to. </param>
        internal static void EmitOptionalCheck(ILGenerator generator, ILLabel nullLabel)
        {
            generator.Duplicate();
            generator.Call(ReflectionHelpers.ReflectionHelpers_IsNullish);
            var notNullish = generator.CreateLabel();
            generator.BranchIfFalse(notNullish);
            generator.Pop();
            generator.Branch(nullLabel);
            generator.DefineLabelPosition(notNullish);
        }

        /// <summary>
        /// Ends an optional chain: when it short-circuits, the result is undefined (or, for
        /// delete, <c>true</c>).
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="nullLabel"> The label returned by <see cref="BeginOptionalChain"/>. </param>
        /// <param name="isChainRoot"> The value returned by <see cref="BeginOptionalChain"/>. </param>
        /// <param name="isDelete"> <c>true</c> if the chain is the operand of delete. </param>
        internal static void EndOptionalChain(ILGenerator generator, ILLabel nullLabel, bool isChainRoot, bool isDelete = false)
        {
            if (!isChainRoot)
                return;
            var end = generator.CreateLabel();
            generator.Branch(end);
            generator.DefineLabelPosition(nullLabel);
            if (isDelete)
                generator.LoadBoolean(true);
            else
            {
                EmitHelpers.EmitUndefined(generator);
                generator.ReinterpretCast(typeof(object));
            }
            generator.DefineLabelPosition(end);
        }

        /// <summary>
        /// Gets the operand with the given index.  No parameter validation and grouping operator
        /// elimination is performed.
        /// </summary>
        /// <param name="index"> The index of the operand to retrieve. </param>
        /// <returns> The operand with the given index. </returns>
        public Expression GetRawOperand(int index)
        {
            return this.operands[index];
        }

        /// <summary>
        /// Gets the operand with the given index.
        /// </summary>
        /// <param name="index"> The index of the operand to retrieve. </param>
        /// <returns> The operand with the given index. </returns>
        public Expression GetOperand(int index)
        {
            if (index < 0 || index >= this.OperandCount)
                throw new ArgumentOutOfRangeException("index");
            Expression result = this.operands[index];
            if (result is GroupingExpression)
                return ((GroupingExpression)result).Operand;
            return result;
        }

        /// <summary>
        /// Gets the number of operands that have been added.
        /// </summary>
        public int OperandCount
        {
            get;
            private set;
        }

        /// <summary>
        /// Adds an operand.
        /// </summary>
        /// <param name="operand"> The expression representing the operand to add. </param>
        public void Push(Expression operand)
        {
            if (this.OperandCount >= this.operands.Length)
                throw new InvalidOperationException("Too many operands.");
            this.operands[this.OperandCount] = operand;
            this.OperandCount ++;
        }

        /// <summary>
        /// Gets an operand, without removing the parentheses of a grouping expression.
        /// </summary>
        /// <param name="index"> The index of the operand. </param>
        /// <returns> The operand. </returns>
        internal Expression GetOperandWithParentheses(int index)
        {
            if (index < 0 || index >= this.OperandCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return this.operands[index];
        }

        /// <summary>
        /// Replaces an operand.
        /// </summary>
        /// <param name="index"> The index of the operand. </param>
        /// <param name="operand"> The new operand. </param>
        internal void SetOperand(int index, Expression operand)
        {
            if (index < 0 || index >= this.OperandCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            this.operands[index] = operand;
        }

        /// <summary>
        /// Removes and returns the most recently added operand.
        /// </summary>
        /// <returns> The most recently added operand. </returns>
        public Expression Pop()
        {
            if (this.OperandCount == 0)
                throw new InvalidOperationException("Not enough operands.");
            this.OperandCount --;
            return this.operands[this.OperandCount];
        }

        /// <summary>
        /// Gets or sets a value that indicates whether the second token in a ternary operator
        /// was encountered.
        /// </summary>
        public bool SecondTokenEncountered
        {
            get;
            set;
        }

        /// <summary>
        /// Gets a value that indicates whether a new operand is acceptable given the state of
        /// this operator.  For ternary operators only two operands are acceptable until the
        /// second token of the sequence is encountered.
        /// </summary>
        public bool AcceptingOperands
        {
            get
            {
                if (this.SecondTokenEncountered == true && this.Operator.HasSecondaryRHSOperand == false)
                    return false;
                return this.OperandCount <
                    (this.Operator.HasLHSOperand ? 1 : 0) + (this.Operator.HasRHSOperand ? 1 : 0) +
                    (this.Operator.HasSecondaryRHSOperand && this.SecondTokenEncountered ? 1 : 0);
            }
        }

        /// <summary>
        /// Gets the right-most operand as an unbound operator, or <c>null</c> if the operator
        /// has no operands or the right-most operand is not an operator.
        /// </summary>
        public OperatorExpression RightBranch
        {
            get { return this.OperandCount == 0 ? null : this.operands[this.OperandCount - 1] as OperatorExpression; }
        }

        /// <summary>
        /// Gets the precedence of the operator.  For ternary operators this is -MinValue if
        /// parsing is currently between the two tokens.
        /// </summary>
        public virtual int Precedence
        {
            get { return this.SecondTokenEncountered == false ? this.Operator.SecondaryPrecedence : this.Operator.TertiaryPrecedence; }
        }

        /// <summary>
        /// Gets an enumerable list of child nodes in the abstract syntax tree.
        /// </summary>
        public override IEnumerable<AstNode> ChildNodes
        {
            get
            {
                for (int i = 0; i < this.OperandCount; i++)
                    yield return this.operands[i];
            }
        }

        /// <summary>
        /// Checks the expression is valid and throws a SyntaxErrorException if not.
        /// Called after the expression tree is fully built out.
        /// </summary>
        /// <param name="context"> Indicates where the code is located e.g. inside a function, or a constructor, etc. </param>
        /// <param name="lineNumber"> The line number to use when throwing an exception. </param>
        /// <param name="sourcePath"> The source path to use when throwing an exception. </param>
        public override void CheckValidity(CodeContext context, int lineNumber, string sourcePath)
        {
            // Operator expressions can be nested arbitrarily deep.
            ScriptEngine.EnsureSufficientStack();

            // Check the operator expression has the right number of operands.
            if (Operator.IsValidNumberOfOperands(OperandCount) == false)
                throw new SyntaxErrorException("Wrong number of operands", lineNumber, sourcePath);

            // Check the operator expression is closed.
            if (Operator.SecondaryToken != null && SecondTokenEncountered == false)
                throw new SyntaxErrorException(string.Format("Missing closing token '{0}'", Operator.SecondaryToken.Text), lineNumber, sourcePath);

            // Check the child nodes.
            for (int i = 0; i < OperandCount; i++)
                GetRawOperand(i).CheckValidity(context, lineNumber, sourcePath);
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            var result = new System.Text.StringBuilder();

            // Append the first operand.
            int i = 0;
            if (this.Operator.HasLHSOperand)
            {
                result.Append(this.OperandCount > i ? this.operands[i].ToString() : string.Empty);
                i++;
                if (this.Operator.SecondaryToken == null || this.Operator == Operator.Conditional)
                    result.Append(' ');
            }

            // Append the operator.
            result.Append(this.Operator.Token.Text);

            // Append the second operand.
            if (this.Operator.HasRHSOperand)
            {
                if (this.Operator.SecondaryToken == null || this.Operator == Operator.Conditional)
                    result.Append(' ');
                result.Append(this.OperandCount > i ? this.operands[i].ToString() : string.Empty);
                i++;
                if (this.Operator == Operator.Conditional)
                    result.Append(' ');
            }

            // Append the secondary operator, if there is one.
            if (this.Operator.SecondaryToken != null)
                result.Append(this.Operator.SecondaryToken.Text);

            // Append the third operand.
            if (this.Operator.HasSecondaryRHSOperand)
            {
                if (this.Operator == Operator.Conditional)
                    result.Append(' ');
                result.Append(this.OperandCount > i ? this.operands[i].ToString() : string.Empty);
            }

            return result.ToString();
        }
    }

}