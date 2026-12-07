using Jurassic.Library;
using ErrorType = Jurassic.Library.ErrorType;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a "new" expression.
    /// </summary>
    internal sealed class NewExpression : OperatorExpression
    {
        /// <summary>
        /// Creates a new instance of NewExpression.
        /// </summary>
        /// <param name="operator"> The operator to base this expression on. </param>
        public NewExpression(Operator @operator)
            : base(@operator)
        {
        }

        /// <summary>
        /// Gets the precedence of the operator.
        /// </summary>
        public override int Precedence
        {
            get
            {
                // The expression "new String('').toString()" is parsed as
                // "new (String('').toString())" rather than "(new String('')).toString()".
                // There is no way to express this constraint properly using the standard operator
                // rules so we artificially boost the precedence of the operator if a function
                // call is encountered.  Note: GetRawOperand() is used instead of GetOperand(0)
                // because parentheses around the function call affect the result.
                return this.OperandCount == 1 && this.GetRawOperand(0) is FunctionCallExpression call && !call.IsTaggedTemplate ?
                    int.MaxValue : Operator.New.Precedence;
            }
        }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Object; }
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Note: we use GetRawOperand() so that grouping operators are not ignored.
            var operand = this.GetRawOperand(0);

            // There is only one operand, and it can be either a reference or a function call.
            // We need to split the operand into a function and some arguments.
            // If the operand is a reference, it is equivalent to a function call with no arguments.
            if (operand is FunctionCallExpression call && !call.IsTaggedTemplate)
            {
                // Emit the function instance first.
                var function = ((FunctionCallExpression)operand).Target;
                function.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, function.ResultType);
            }
            else
            {
                // Emit the function instance first.
                operand.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, operand.ResultType);
            }

            // The arguments are evaluated before the constructor is checked.
            var constructorValue = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(constructorValue);
            var argumentsArray = generator.CreateTemporaryVariable(typeof(object[]));
            if (operand is FunctionCallExpression argumentsCall && !argumentsCall.IsTaggedTemplate)
            {
                // Emit an array containing the function arguments.
                ((FunctionCallExpression)operand).GenerateArgumentsArray(generator, optimizationInfo);
            }
            else
            {
                // A shared empty array (an array of length zero cannot be modified).
                generator.Call(ReflectionHelpers.Array_Empty_Object);
            }
            generator.StoreVariable(argumentsArray);
            generator.LoadVariable(constructorValue);
            generator.ReleaseTemporaryVariable(constructorValue);

            // Check the object really is a function - if not, throw an exception.
            generator.Duplicate();
            generator.IsInstance(typeof(FunctionInstance));
            var endOfTypeCheck = generator.CreateLabel();
            generator.BranchIfTrue(endOfTypeCheck);

            // Throw an nicely formatted exception.
            var targetValue = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(targetValue);
            generator.LoadEnumValue(ErrorType.TypeError);
            generator.LoadString("The new operator requires a function, found a '{0}' instead");
            generator.LoadInt32(1);
            generator.NewArray(typeof(object));
            generator.Duplicate();
            generator.LoadInt32(0);
            generator.LoadVariable(targetValue);
            generator.Call(ReflectionHelpers.TypeUtilities_TypeOf);
            generator.StoreArrayElement(typeof(object));
            generator.Call(ReflectionHelpers.String_Format);
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.LoadStringOrNull(optimizationInfo.FunctionName);
            generator.NewObject(ReflectionHelpers.JavaScriptException_Constructor_Error);
            generator.Throw();
            generator.DefineLabelPosition(endOfTypeCheck);
            generator.ReleaseTemporaryVariable(targetValue);

            // Store the function reference.
            generator.ReinterpretCast(typeof(FunctionInstance));
            var functionReference = generator.CreateTemporaryVariable(typeof(FunctionInstance));
            generator.Duplicate();
            generator.StoreVariable(functionReference);

            // Pass in the path, function name and line.
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.LoadStringOrNull(optimizationInfo.FunctionName);
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);

            // Pass in the value of 'new.target'.
            generator.LoadVariable(functionReference);
            generator.ReleaseTemporaryVariable(functionReference);

            // Pass in the arguments.
            generator.LoadVariable(argumentsArray);
            generator.ReleaseTemporaryVariable(argumentsArray);

            // FunctionInstance.ConstructLateBound(string path, string function, int line, FunctionInstance newTarget, object[] argumentValues)
            generator.Call(ReflectionHelpers.FunctionInstance_ConstructWithStackTrace);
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
            // "new a?.b()" is not allowed (but "new (a?.b)()" is).
            if (OperandCount > 0 && !(GetRawOperand(0) is GroupingExpression) && IsOptionalChain(GetRawOperand(0)))
                throw new SyntaxErrorException("Invalid optional chain from new expression.", lineNumber, sourcePath);
            base.CheckValidity(context, lineNumber, sourcePath);
        }
    }

}