using System;
using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a binary operator expression.
    /// </summary>
    internal class BinaryExpression : OperatorExpression
    {
        /// <summary>
        /// Creates a new instance of BinaryExpression.
        /// </summary>
        /// <param name="operator"> The binary operator to base this expression on. </param>
        public BinaryExpression(Operator @operator)
            : base(@operator)
        {
        }

        /// <summary>
        /// Creates a new instance of BinaryJSExpression.
        /// </summary>
        /// <param name="operator"> The binary operator to base this expression on. </param>
        /// <param name="left"> The operand on the left side of the operator. </param>
        /// <param name="right"> The operand on the right side of the operator. </param>
        public BinaryExpression(Operator @operator, Expression left, Expression right)
            : base(@operator)
        {
            this.Push(left);
            this.Push(right);
        }

        /// <summary>
        /// Gets the expression on the left side of the operator.
        /// </summary>
        public Expression Left
        {
            get { return this.GetOperand(0); }
        }

        /// <summary>
        /// Gets the expression on the right side of the operator.
        /// </summary>
        public Expression Right
        {
            get { return this.GetOperand(1); }
        }

        /// <summary>
        /// Evaluates the expression, if possible.
        /// </summary>
        /// <returns> The result of evaluating the expression, or <c>null</c> if the expression can
        /// not be evaluated. </returns>
        public override object Evaluate()
        {
            // Evaluate the operands.
            var left = this.Left.Evaluate();
            if (left == null)
                return null;
            var right = this.Right.Evaluate();
            if (right == null)
                return null;

            // BigInt operations are not folded.
            if (left is BigIntValue || right is BigIntValue)
                return null;

            // Apply the binary operator logic.
            switch (this.OperatorType)
            {
                case OperatorType.Add:
                    {
                        var leftPrimitive = TypeConverter.ToPrimitive(left, PrimitiveTypeHint.None);
                        var rightPrimitive = TypeConverter.ToPrimitive(right, PrimitiveTypeHint.None);
                        if (TypeUtilities.IsString(leftPrimitive) == true || TypeUtilities.IsString(rightPrimitive) == true)
                            return TypeConverter.ToString(leftPrimitive) + TypeConverter.ToString(rightPrimitive);
                        return TypeConverter.ToNumber(leftPrimitive) + TypeConverter.ToNumber(rightPrimitive);
                    }

                // Arithmetic operations.
                case OperatorType.Subtract:
                    return TypeConverter.ToNumber(left) - TypeConverter.ToNumber(right);
                case OperatorType.Multiply:
                    return TypeConverter.ToNumber(left) * TypeConverter.ToNumber(right);
                case OperatorType.Divide:
                    return TypeConverter.ToNumber(left) / TypeConverter.ToNumber(right);
                case OperatorType.Modulo:
                    return TypeConverter.ToNumber(left) % TypeConverter.ToNumber(right);
                case OperatorType.Exponentiation:
                    return Library.MathObject.Pow(TypeConverter.ToNumber(left), TypeConverter.ToNumber(right));

                // Bitwise operations.
                case OperatorType.BitwiseAnd:
                    return TypeConverter.ToInt32(left) & TypeConverter.ToInt32(right);
                case OperatorType.BitwiseOr:
                    return TypeConverter.ToInt32(left) | TypeConverter.ToInt32(right);
                case OperatorType.BitwiseXor:
                    return TypeConverter.ToInt32(left) ^ TypeConverter.ToInt32(right);
                case OperatorType.LeftShift:
                    return TypeConverter.ToInt32(left) << (int)(TypeConverter.ToUint32(right) & 0x1F);
                case OperatorType.SignedRightShift:
                    return TypeConverter.ToInt32(left) >> (int)(TypeConverter.ToUint32(right) & 0x1F);
                case OperatorType.UnsignedRightShift:
                    return (uint)TypeConverter.ToInt32(left) >> (int)(TypeConverter.ToUint32(right) & 0x1F);

                // Relational operations.
                case OperatorType.LessThan:
                case OperatorType.LessThanOrEqual:
                case OperatorType.GreaterThan:
                case OperatorType.GreaterThanOrEqual:
                    return PrimitiveType.Bool;

                // Equality operations.
                case OperatorType.Equal:
                    return TypeComparer.Equals(left, right) == true;
                case OperatorType.StrictlyEqual:
                    return TypeComparer.StrictEquals(left, right) == true;
                case OperatorType.NotEqual:
                    return TypeComparer.Equals(left, right) == false;
                case OperatorType.StrictlyNotEqual:
                    return TypeComparer.StrictEquals(left, right) == false;

                // Logical operations.
                case OperatorType.LogicalAnd:
                    if (TypeConverter.ToBoolean(left) == false)
                        return left;
                    return right;

                case OperatorType.LogicalOr:
                    if (TypeConverter.ToBoolean(left) == true)
                        return left;
                    return right;

                case OperatorType.NullishCoalescing:
                    if (left == Null.Value || left == Undefined.Value)
                        return right;
                    return left;

                // Misc
                case OperatorType.InstanceOf:
                case OperatorType.In:
                    return null;

                default:
                    throw new NotImplementedException(string.Format("Unsupported operator {0}", this.OperatorType));
            }
        }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get
            {
                var type = this.OperatorType;
                switch (this.OperatorType)
                {
                    // Add
                    case OperatorType.Add:
                        {
                            var lhs = this.Left.ResultType;
                            var rhs = this.Right.ResultType;
                            if (lhs == PrimitiveType.String || rhs == PrimitiveType.String)
                                return PrimitiveType.ConcatenatedString;
                            if (lhs == PrimitiveType.ConcatenatedString || rhs == PrimitiveType.ConcatenatedString)
                                return PrimitiveType.ConcatenatedString;
                            if (lhs == PrimitiveType.Any || lhs == PrimitiveType.Object ||
                                rhs == PrimitiveType.Any || rhs == PrimitiveType.Object)
                                return PrimitiveType.Any;
                            return PrimitiveType.Number;
                        }

                    // Arithmetic operations.
                    case OperatorType.Subtract:
                    case OperatorType.Multiply:
                    case OperatorType.Divide:
                    case OperatorType.Modulo:
                    case OperatorType.Exponentiation:
                        return MayBeBigIntOperation ? PrimitiveType.Any : PrimitiveType.Number;

                    // Bitwise operations.
                    case OperatorType.BitwiseAnd:
                    case OperatorType.BitwiseOr:
                    case OperatorType.BitwiseXor:
                    case OperatorType.LeftShift:
                    case OperatorType.SignedRightShift:
                        return MayBeBigIntOperation ? PrimitiveType.Any : PrimitiveType.Int32;
                    case OperatorType.UnsignedRightShift:
                        return MayBeBigIntOperation ? PrimitiveType.Any : PrimitiveType.Number;

                    // Relational operations.
                    case OperatorType.LessThan:
                    case OperatorType.LessThanOrEqual:
                    case OperatorType.GreaterThan:
                    case OperatorType.GreaterThanOrEqual:
                        return PrimitiveType.Bool;

                    // Equality operations.
                    case OperatorType.Equal:
                    case OperatorType.StrictlyEqual:
                    case OperatorType.NotEqual:
                    case OperatorType.StrictlyNotEqual:
                        return PrimitiveType.Bool;
                    
                    // Logical operations.
                    case OperatorType.LogicalAnd:
                    case OperatorType.LogicalOr:
                        {
                            // The result is either the left-hand side or the right-hand side.
                            var lhs = this.Left.ResultType;
                            var rhs = this.Right.ResultType;
                            if (lhs == rhs)
                                return lhs;
                            if (PrimitiveTypeUtilities.IsNumeric(lhs) == true && PrimitiveTypeUtilities.IsNumeric(rhs) == true)
                                return PrimitiveType.Number;
                            return PrimitiveType.Any;
                        }

                    // The result is the left-hand side if it can never be null or undefined.
                    case OperatorType.NullishCoalescing:
                        return IsNeverNullish(this.Left.ResultType) ? this.Left.ResultType : PrimitiveType.Any;

                    // Misc
                    case OperatorType.InstanceOf:
                    case OperatorType.In:
                        return PrimitiveType.Bool;
                }
                throw new NotImplementedException();
            }
        }

        /// <summary>
        /// Indicates whether this is an arithmetic, bitwise or shift operation with an operand
        /// that might be a BigInt (or an object that converts to one), so that the result might
        /// be a BigInt.
        /// </summary>
        private bool MayBeBigIntOperation
        {
            get
            {
                switch (this.OperatorType)
                {
                    case OperatorType.Subtract:
                    case OperatorType.Multiply:
                    case OperatorType.Divide:
                    case OperatorType.Modulo:
                    case OperatorType.Exponentiation:
                    case OperatorType.BitwiseAnd:
                    case OperatorType.BitwiseOr:
                    case OperatorType.BitwiseXor:
                    case OperatorType.LeftShift:
                    case OperatorType.SignedRightShift:
                    case OperatorType.UnsignedRightShift:
                        return MayBeBigInt(this.Left.ResultType) || MayBeBigInt(this.Right.ResultType);
                    default:
                        return false;
                }
            }
        }

        /// <summary>
        /// Determines whether a value of the given type might be a BigInt, or an object that
        /// converts to one.
        /// </summary>
        /// <param name="type"> The type of the value. </param>
        /// <returns> <c>true</c> if the value might be a BigInt. </returns>
        internal static bool MayBeBigInt(PrimitiveType type)
        {
            return type == PrimitiveType.Any || type == PrimitiveType.Object;
        }

        /// <summary>
        /// Generates CIL for an arithmetic, bitwise or shift operation whose operands can be
        /// numbers or BigInts.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateNumericOperation(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            NumericOperators.BinaryOperator op;
            switch (this.OperatorType)
            {
                case OperatorType.Subtract: op = NumericOperators.BinaryOperator.Subtract; break;
                case OperatorType.Multiply: op = NumericOperators.BinaryOperator.Multiply; break;
                case OperatorType.Divide: op = NumericOperators.BinaryOperator.Divide; break;
                case OperatorType.Modulo: op = NumericOperators.BinaryOperator.Modulo; break;
                case OperatorType.Exponentiation: op = NumericOperators.BinaryOperator.Exponentiation; break;
                case OperatorType.BitwiseAnd: op = NumericOperators.BinaryOperator.BitwiseAnd; break;
                case OperatorType.BitwiseOr: op = NumericOperators.BinaryOperator.BitwiseOr; break;
                case OperatorType.BitwiseXor: op = NumericOperators.BinaryOperator.BitwiseXor; break;
                case OperatorType.LeftShift: op = NumericOperators.BinaryOperator.LeftShift; break;
                case OperatorType.SignedRightShift: op = NumericOperators.BinaryOperator.SignedRightShift; break;
                case OperatorType.UnsignedRightShift: op = NumericOperators.BinaryOperator.UnsignedRightShift; break;
                default: throw new NotImplementedException(string.Format("Unsupported operator {0}", this.OperatorType));
            }
            this.Left.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Left.ResultType);
            this.Right.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Right.ResultType);
            generator.LoadInt32((int)op);
            generator.Call(ReflectionHelpers.NumericOperators_Binary);
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // If a return value is not expected, generate only the side-effects.
            /*if (optimizationInfo.SuppressReturnValue == true)
            {
                this.GenerateSideEffects(generator, optimizationInfo);
                return;
            }*/

            // Special case the addition operator.
            if (this.OperatorType == OperatorType.Add)
            {
                GenerateAdd(generator, optimizationInfo);
                return;
            }

            // Special case the instanceof operator.
            if (this.OperatorType == OperatorType.InstanceOf)
            {
                GenerateInstanceOf(generator, optimizationInfo);
                return;
            }

            // Special case the in operator.
            if (this.OperatorType == OperatorType.In)
            {
                GenerateIn(generator, optimizationInfo);
                return;
            }

            // Special case the relational operators.
            if (this.OperatorType == OperatorType.LessThan ||
                this.OperatorType == OperatorType.LessThanOrEqual ||
                this.OperatorType == OperatorType.GreaterThan ||
                this.OperatorType == OperatorType.GreaterThanOrEqual)
            {
                GenerateRelational(generator, optimizationInfo);
                return;
            }

            // Special case the logical operators.
            if (this.OperatorType == OperatorType.LogicalAnd ||
                this.OperatorType == OperatorType.LogicalOr)
            {
                GenerateLogical(generator, optimizationInfo);
                return;
            }
            if (this.OperatorType == OperatorType.NullishCoalescing)
            {
                GenerateNullishCoalescing(generator, optimizationInfo);
                return;
            }

            // An operand that can be a BigInt (or an object that converts to one) needs a runtime
            // check.
            if (MayBeBigIntOperation)
            {
                GenerateNumericOperation(generator, optimizationInfo);
                return;
            }

            // Load the left hand side onto the stack.
            this.Left.GenerateCode(generator, optimizationInfo);

            // Convert the left argument.
            switch (this.OperatorType)
            {
                // Arithmetic operations.
                case OperatorType.Subtract:
                case OperatorType.Multiply:
                case OperatorType.Divide:
                case OperatorType.Modulo:
                case OperatorType.Exponentiation:
                    EmitConversion.ToNumber(generator, this.Left.ResultType);
                    break;

                // Bitwise operations.
                case OperatorType.BitwiseAnd:
                case OperatorType.BitwiseOr:
                case OperatorType.BitwiseXor:
                case OperatorType.LeftShift:
                case OperatorType.SignedRightShift:
                case OperatorType.UnsignedRightShift:
                    EmitConversion.ToInt32(generator, this.Left.ResultType);
                    break;

                // Equality operations.
                case OperatorType.Equal:
                case OperatorType.StrictlyEqual:
                case OperatorType.NotEqual:
                case OperatorType.StrictlyNotEqual:
                    EmitConversion.ToAny(generator, this.Left.ResultType);
                    break;
            }

            // Load the right hand side onto the stack.
            this.Right.GenerateCode(generator, optimizationInfo);

            // Convert the right argument.
            switch (this.OperatorType)
            {
                // Arithmetic operations.
                case OperatorType.Subtract:
                case OperatorType.Multiply:
                case OperatorType.Divide:
                case OperatorType.Modulo:
                case OperatorType.Exponentiation:
                    EmitConversion.ToNumber(generator, this.Right.ResultType);
                    break;

                // Bitwise operations.
                case OperatorType.BitwiseAnd:
                case OperatorType.BitwiseOr:
                case OperatorType.BitwiseXor:
                    EmitConversion.ToInt32(generator, this.Right.ResultType);
                    break;
                case OperatorType.LeftShift:
                case OperatorType.SignedRightShift:
                case OperatorType.UnsignedRightShift:
                    EmitConversion.ToUInt32(generator, this.Right.ResultType);
                    generator.LoadInt32(0x1F);
                    generator.BitwiseAnd();
                    break;

                // Equality operations.
                case OperatorType.Equal:
                case OperatorType.StrictlyEqual:
                case OperatorType.NotEqual:
                case OperatorType.StrictlyNotEqual:
                    EmitConversion.ToAny(generator, this.Right.ResultType);
                    break;
            }

            // Apply the operator.
            switch (this.OperatorType)
            {
                // Arithmetic operations.
                case OperatorType.Subtract:
                    generator.Subtract();
                    break;
                case OperatorType.Multiply:
                    generator.Multiply();
                    break;
                case OperatorType.Divide:
                    generator.Divide();
                    break;
                case OperatorType.Modulo:
                    generator.Remainder();
                    break;
                case OperatorType.Exponentiation:
                    generator.CallStatic(ReflectionHelpers.Math_Pow);
                    break;

                // Bitwise operations.
                case OperatorType.BitwiseAnd:
                    generator.BitwiseAnd();
                    break;
                case OperatorType.BitwiseOr:
                    generator.BitwiseOr();
                    break;
                case OperatorType.BitwiseXor:
                    generator.BitwiseXor();
                    break;

                // Shift operations.
                case OperatorType.LeftShift:
                    generator.ShiftLeft();
                    break;
                case OperatorType.SignedRightShift:
                    generator.ShiftRight();
                    break;
                case OperatorType.UnsignedRightShift:
                    generator.ShiftRightUnsigned();
                    EmitConversion.ToNumber(generator, PrimitiveType.UInt32);
                    break;

                // Equality operations.
                case OperatorType.Equal:
                    generator.Call(ReflectionHelpers.TypeComparer_Equals);
                    break;
                case OperatorType.StrictlyEqual:
                    generator.Call(ReflectionHelpers.TypeComparer_StrictEquals);
                    break;
                case OperatorType.NotEqual:
                    generator.Call(ReflectionHelpers.TypeComparer_Equals);
                    generator.LoadBoolean(false);
                    generator.CompareEqual();
                    break;
                case OperatorType.StrictlyNotEqual:
                    generator.Call(ReflectionHelpers.TypeComparer_StrictEquals);
                    generator.LoadBoolean(false);
                    generator.CompareEqual();
                    break;

                default:
                    throw new NotImplementedException(string.Format("Unsupported operator {0}", this.OperatorType));
            }
        }

        /// <summary>
        /// Generates CIL for the addition operation.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateAdd(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Get the statically-determined types of the left and right operands.
            PrimitiveType leftType = this.Left.ResultType;
            PrimitiveType rightType = this.Right.ResultType;

            // The add operator adds two strings together if at least one of the operands
            // is a string, otherwise it adds two numbers.
            if (PrimitiveTypeUtilities.IsString(leftType) || PrimitiveTypeUtilities.IsString(rightType))
            {
                // If at least one of the operands is a string, then the add operator concatenates.

                // Load the left-hand side onto the stack.
                this.Left.GenerateCode(generator, optimizationInfo);

                // Convert the operand to a concatenated string.
                EmitConversion.ToPrimitive(generator, leftType, PrimitiveTypeHint.None);
                EmitConversion.ToConcatenatedString(generator, leftType);

                // Load the right-hand side onto the stack.
                this.Right.GenerateCode(generator, optimizationInfo);

                if (rightType == PrimitiveType.String)
                {
                    // Concatenate the two strings.
                    generator.Call(ReflectionHelpers.ConcatenatedString_Concatenate_String);
                }
                else if (rightType == PrimitiveType.ConcatenatedString)
                {
                    // Concatenate the two strings.
                    generator.Call(ReflectionHelpers.ConcatenatedString_Concatenate_ConcatenatedString);
                }
                else
                {
                    // Convert the operand to an object.
                    EmitConversion.ToPrimitive(generator, rightType, PrimitiveTypeHint.None);
                    EmitConversion.ToAny(generator, rightType);

                    // Concatenate the two strings.
                    generator.Call(ReflectionHelpers.ConcatenatedString_Concatenate_Object);
                }
            }
            else if (leftType != PrimitiveType.Any && leftType != PrimitiveType.Object &&
                rightType != PrimitiveType.Any && rightType != PrimitiveType.Object)
            {
                // Neither of the operands are strings.

                // Load the left hand side onto the stack.
                this.Left.GenerateCode(generator, optimizationInfo);

                // Convert the operand to a number.
                EmitConversion.ToNumber(generator, leftType);

                // Load the right hand side onto the stack.
                this.Right.GenerateCode(generator, optimizationInfo);

                // Convert the operand to a number.
                EmitConversion.ToNumber(generator, rightType);

                // Add the two numbers.
                generator.Add();
            }
            else
            {
                // It is unknown whether the operands are strings.

                // Load the left hand side onto the stack.
                this.Left.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, leftType);

                // Load the right hand side onto the stack.
                this.Right.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, rightType);

                // Add the two objects.
                generator.Call(ReflectionHelpers.TypeUtilities_Add);
            }
        }

        /// <summary>
        /// Generates CIL for the relational operators.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateRelational(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Get the statically-determined types of the left and right operands.
            PrimitiveType leftType = this.Left.ResultType;
            PrimitiveType rightType = this.Right.ResultType;

            // The relational operators compare strings if both of the operands are strings.
            if (leftType == PrimitiveType.String && rightType == PrimitiveType.String)
            {
                // Both of the operands are strings.

                // Load the left hand side operand onto the stack.
                this.Left.GenerateCode(generator, optimizationInfo);

                // Load the right hand side operand onto the stack.
                this.Right.GenerateCode(generator, optimizationInfo);

                // Compare the two strings.
                generator.Call(ReflectionHelpers.String_CompareOrdinal);
                switch (this.OperatorType)
                {
                    case OperatorType.LessThan:
                        generator.LoadInt32(0);
                        generator.CompareLessThan();
                        break;
                    case OperatorType.LessThanOrEqual:
                        generator.LoadInt32(1);
                        generator.CompareLessThan();
                        break;
                    case OperatorType.GreaterThan:
                        generator.LoadInt32(0);
                        generator.CompareGreaterThan();
                        break;
                    case OperatorType.GreaterThanOrEqual:
                        generator.LoadInt32(-1);
                        generator.CompareGreaterThan();
                        break;
                }
            }
            else if (leftType == PrimitiveType.Int32 && rightType == PrimitiveType.Int32)
            {
                // Both of the operands are integers.

                // Load the left hand side operand onto the stack.
                this.Left.GenerateCode(generator, optimizationInfo);

                // Load the right hand side operand onto the stack.
                this.Right.GenerateCode(generator, optimizationInfo);

                // Compare the two numbers.
                switch (this.OperatorType)
                {
                    case OperatorType.LessThan:
                        generator.CompareLessThan();
                        break;
                    case OperatorType.GreaterThan:
                        generator.CompareGreaterThan();
                        break;

                    case OperatorType.LessThanOrEqual:
                        // a <= b   <-->   (a > b) == false
                        generator.CompareGreaterThan();
                        generator.LoadBoolean(false);
                        generator.CompareEqual();
                        break;

                    case OperatorType.GreaterThanOrEqual:
                        // a >= b   <-->   (a < b) == false
                        generator.CompareLessThan();
                        generator.LoadBoolean(false);
                        generator.CompareEqual();
                        break;
                }
            }
            else if ((PrimitiveTypeUtilities.IsNumeric(leftType) || PrimitiveTypeUtilities.IsNumeric(rightType)) &&
                (MayBeBigInt(leftType) || MayBeBigInt(rightType)))
            {
                // One operand is a number and the other might be a BigInt.
                this.Left.GenerateCode(generator, optimizationInfo);
                if (MayBeBigInt(leftType))
                    EmitConversion.ToAny(generator, leftType);
                else
                    EmitConversion.ToNumber(generator, leftType);
                this.Right.GenerateCode(generator, optimizationInfo);
                if (MayBeBigInt(rightType))
                    EmitConversion.ToAny(generator, rightType);
                else
                    EmitConversion.ToNumber(generator, rightType);
                generator.LoadInt32(this.OperatorType == OperatorType.LessThan ? 0 :
                    this.OperatorType == OperatorType.LessThanOrEqual ? 1 :
                    this.OperatorType == OperatorType.GreaterThan ? 2 : 3);
                generator.Call(MayBeBigInt(leftType) ? ReflectionHelpers.NumericOperators_CompareObjectNumber : ReflectionHelpers.NumericOperators_CompareNumberObject);
            }
            else if (PrimitiveTypeUtilities.IsNumeric(leftType) || PrimitiveTypeUtilities.IsNumeric(rightType))
            {
                // At least one of the operands is a number.

                // Load the left hand side operand onto the stack.
                this.Left.GenerateCode(generator, optimizationInfo);

                // Convert the operand to a number.
                EmitConversion.ToNumber(generator, leftType);

                // Load the right hand side operand onto the stack.
                this.Right.GenerateCode(generator, optimizationInfo);

                // Convert the operand to a number.
                EmitConversion.ToNumber(generator, rightType);

                // Compare the two numbers.
                switch (this.OperatorType)
                {
                    case OperatorType.LessThan:
                        generator.CompareLessThan();
                        break;
                    case OperatorType.GreaterThan:
                        generator.CompareGreaterThan();
                        break;

                    case OperatorType.LessThanOrEqual:
                        // a <= b   <-->   (a > b) == false
                        generator.CompareGreaterThanUnsigned();
                        generator.LoadBoolean(false);
                        generator.CompareEqual();
                        break;

                    case OperatorType.GreaterThanOrEqual:
                        // a >= b   <-->   (a < b) == false
                        generator.CompareLessThanUnsigned();
                        generator.LoadBoolean(false);
                        generator.CompareEqual();
                        break;
                }
            }
            else
            {
                // It is unknown whether one of the operands is a string.

                // Load the left hand side operand onto the stack.
                this.Left.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, leftType);

                // Load the right hand side operand onto the stack.
                this.Right.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, rightType);

                switch (this.OperatorType)
                {
                    case OperatorType.LessThan:
                        generator.Call(ReflectionHelpers.TypeComparer_LessThan);
                        break;

                    case OperatorType.LessThanOrEqual:
                        generator.Call(ReflectionHelpers.TypeComparer_LessThanOrEqual);
                        break;

                    case OperatorType.GreaterThan:
                        generator.Call(ReflectionHelpers.TypeComparer_GreaterThan);
                        break;

                    case OperatorType.GreaterThanOrEqual:
                        generator.Call(ReflectionHelpers.TypeComparer_GreaterThanOrEqual);
                        break;
                }
            }
        }

        /// <summary>
        /// Generates CIL for the logical operators.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateLogical(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Get the statically-determined types of the left and right operands.
            PrimitiveType leftType = this.Left.ResultType;
            PrimitiveType rightType = this.Right.ResultType;

            // Load the left-hand side operand.
            this.Left.GenerateCode(generator, optimizationInfo);

            // Make sure the output type is consistant.
            if (leftType != rightType)
            {
                if (PrimitiveTypeUtilities.IsNumeric(leftType) == true && PrimitiveTypeUtilities.IsNumeric(rightType) == true)
                {
                    EmitConversion.ToNumber(generator, leftType);
                    leftType = PrimitiveType.Number;
                }
                else
                {
                    EmitConversion.ToAny(generator, leftType);
                    leftType = PrimitiveType.Any;
                }
            }

            // Duplicate and convert to a Boolean.
            generator.Duplicate();
            EmitConversion.ToBool(generator, leftType);

            // Stack contains "left, (bool)left"
            var endOfIf = generator.CreateLabel();
            if (this.OperatorType == OperatorType.LogicalAnd)
                generator.BranchIfFalse(endOfIf);
            else
                generator.BranchIfTrue(endOfIf);

            // Stack contains "left".  Load the right-hand side operand.
            generator.Pop();
            this.Right.GenerateCode(generator, optimizationInfo);

            // Make sure the output type is consistant.
            if (leftType != rightType)
            {
                if (PrimitiveTypeUtilities.IsNumeric(leftType) == true && PrimitiveTypeUtilities.IsNumeric(rightType) == true)
                    EmitConversion.ToNumber(generator, rightType);
                else
                    EmitConversion.ToAny(generator, rightType);
            }

            // Define the label used above.
            generator.DefineLabelPosition(endOfIf);
        }

        /// <summary>
        /// Determines whether a value of the given type can never be null or undefined.
        /// </summary>
        /// <param name="type"> The type to check. </param>
        /// <returns> <c>true</c> if a value of the type is never null or undefined. </returns>
        private static bool IsNeverNullish(PrimitiveType type)
        {
            return type == PrimitiveType.Bool || PrimitiveTypeUtilities.IsNumeric(type) || PrimitiveTypeUtilities.IsString(type);
        }

        /// <summary>
        /// Generates CIL for the nullish coalescing operator (??).
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateNullishCoalescing(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Load the left-hand side operand.
            var leftType = this.Left.ResultType;
            this.Left.GenerateCode(generator, optimizationInfo);

            // If it can never be null or undefined, it is the result.
            if (IsNeverNullish(leftType))
                return;

            // Stack contains "left".  If it is not null or undefined, it is the result.  (The
            // casts keep the stack types of both branches identical, as suspendable functions
            // require.)
            EmitConversion.ToAny(generator, leftType);
            generator.ReinterpretCast(typeof(object));
            generator.Duplicate();
            generator.Call(ReflectionHelpers.ReflectionHelpers_IsNullish);
            var end = generator.CreateLabel();
            generator.BranchIfFalse(end);

            // Otherwise the result is the right-hand side.
            generator.Pop();
            this.Right.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Right.ResultType);
            generator.ReinterpretCast(typeof(object));
            generator.DefineLabelPosition(end);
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
            // ?? cannot be mixed with && or || without parentheses, e.g. "a ?? b || c" or
            // "a && b ?? c".
            bool isNullish = this.OperatorType == OperatorType.NullishCoalescing;
            bool isLogical = this.OperatorType == OperatorType.LogicalAnd || this.OperatorType == OperatorType.LogicalOr;
            if (isNullish || isLogical)
            {
                for (int i = 0; i < this.OperandCount; i++)
                {
                    if (this.GetRawOperand(i) is BinaryExpression operand &&
                        (isNullish ? operand.OperatorType == OperatorType.LogicalAnd || operand.OperatorType == OperatorType.LogicalOr
                                   : operand.OperatorType == OperatorType.NullishCoalescing))
                        throw new SyntaxErrorException("The ?? operator cannot be mixed with && or || without parentheses.", lineNumber, sourcePath);
                }
            }

            // The base of ** cannot be a unary expression without parentheses, e.g. "-a ** b".
            if (this.OperatorType == OperatorType.Exponentiation && this.OperandCount == 2 &&
                this.GetRawOperand(0) is OperatorExpression baseOperand)
            {
                switch (baseOperand.OperatorType)
                {
                    case OperatorType.Plus:
                    case OperatorType.Minus:
                    case OperatorType.LogicalNot:
                    case OperatorType.BitwiseNot:
                    case OperatorType.Typeof:
                    case OperatorType.Void:
                    case OperatorType.Delete:
                    case OperatorType.Await:
                        throw new SyntaxErrorException("Unary operator used immediately before exponentiation expression. Parentheses must be used to disambiguate operator precedence.", lineNumber, sourcePath);
                }
            }

            // An arrow function cannot be the operand of a binary operator, e.g. "a in () => {}".
            for (int i = 0; i < this.OperandCount; i++)
            {
                if (this.GetRawOperand(i) is FunctionExpression function && function.IsArrowFunction)
                    throw new SyntaxErrorException("Unexpected arrow function.", lineNumber, sourcePath);
            }

            // A private name can be the left operand of 'in', e.g. "#x in obj".
            if (this.OperatorType == OperatorType.In && this.OperandCount == 2 && this.GetRawOperand(0) is PrivateNameExpression)
            {
                this.GetRawOperand(1).CheckValidity(context, lineNumber, sourcePath);
                return;
            }
            base.CheckValidity(context, lineNumber, sourcePath);
        }

        /// <summary>
        /// Generates CIL for the instanceof operator.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateInstanceOf(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            /*// Emit the left-hand side expression and convert it to an object.
            this.Left.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Left.ResultType);

            // Store the left-hand side expression in a temporary variable.
            var temp = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(temp);

            // Emit the right-hand side expression.
            this.Right.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Right.ResultType);

            // Check the right-hand side is a function - if not, throw an exception.
            generator.Duplicate();
            generator.IsInstance(typeof(Library.FunctionInstance));
            var endOfTypeCheck = generator.CreateLabel();
            generator.BranchIfTrue(endOfTypeCheck);

            // Throw an nicely formatted exception.
            var rightValue = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(rightValue);
            generator.LoadEnumValue(ErrorType.TypeError);
            generator.LoadString("The instanceof operator expected a function, but found '{0}' instead");
            generator.LoadInt32(1);
            generator.NewArray(typeof(object));
            generator.Duplicate();
            generator.LoadInt32(0);
            generator.LoadVariable(rightValue);
            generator.ReleaseTemporaryVariable(rightValue);
            generator.Call(ReflectionHelpers.TypeUtilities_TypeOf);
            generator.StoreArrayElement(typeof(object));
            generator.Call(ReflectionHelpers.String_Format);
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.LoadStringOrNull(optimizationInfo.FunctionName);
            generator.NewObject(ReflectionHelpers.JavaScriptException_Constructor_Error);
            generator.Throw();
            generator.DefineLabelPosition(endOfTypeCheck);
            generator.ReinterpretCast(typeof(FunctionInstance));

            // Load the left-hand side expression from the temporary variable.
            generator.LoadVariable(temp);

            // Call FunctionInstance.HasInstance(object)
            generator.Call(ReflectionHelpers.FunctionInstance_HasInstance);

            // Allow the temporary variable to be reused.
            generator.ReleaseTemporaryVariable(temp);*/

            this.Left.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Left.ResultType);

            // Emit the right-hand side expression.
            this.Right.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Right.ResultType);

            // Stack trace support.
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.LoadStringOrNull(optimizationInfo.FunctionName);

            // Call FunctionInstance.HasInstance(object)
            generator.Call(ReflectionHelpers.ReflectionHelpers_InstanceOf);
        }

        /// <summary>
        /// Generates CIL for the in operator.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateIn(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // "#x in obj" checks whether the object has the private element.
            if (this.Left is PrivateNameExpression)
            {
                this.Left.GenerateCode(generator, optimizationInfo);
                this.Right.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, this.Right.ResultType);
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_PrivateIn);
                return;
            }

            // Emit the left-hand side expression and convert it to a string.
            this.Left.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToPropertyKey(generator, this.Left.ResultType);

            // Store the left-hand side expression in a temporary variable.
            var temp = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(temp);

            // Emit the right-hand side expression.
            this.Right.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.Right.ResultType);

            // Check the right-hand side is a javascript object - if not, throw an exception.
            generator.Duplicate();
            generator.IsInstance(typeof(ObjectInstance));
            var endOfTypeCheck = generator.CreateLabel();
            generator.BranchIfTrue(endOfTypeCheck);

            // Throw an nicely formatted exception.
            var rightValue = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(rightValue);
            generator.LoadEnumValue(ErrorType.TypeError);
            generator.LoadString("The in operator expected an object, but found '{0}' instead");
            generator.LoadInt32(1);
            generator.NewArray(typeof(object));
            generator.Duplicate();
            generator.LoadInt32(0);
            generator.LoadVariable(rightValue);
            generator.Call(ReflectionHelpers.TypeUtilities_TypeOf);
            generator.StoreArrayElement(typeof(object));
            generator.Call(ReflectionHelpers.String_Format);
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.LoadStringOrNull(optimizationInfo.FunctionName);
            generator.NewObject(ReflectionHelpers.JavaScriptException_Constructor_Error);
            generator.Throw();
            generator.DefineLabelPosition(endOfTypeCheck);
            generator.ReleaseTemporaryVariable(rightValue);
            generator.ReinterpretCast(typeof(ObjectInstance));

            // Load the left-hand side expression from the temporary variable.
            generator.LoadVariable(temp);

            // Call ObjectInstance.HasProperty(object)
            generator.Call(ReflectionHelpers.ObjectInstance_HasProperty);

            // Allow the temporary variable to be reused.
            generator.ReleaseTemporaryVariable(temp);
        }
    }
}