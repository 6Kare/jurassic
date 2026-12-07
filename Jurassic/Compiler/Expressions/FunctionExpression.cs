using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a function expression.
    /// </summary>
    internal sealed class FunctionExpression : Expression
    {
        private FunctionMethodGenerator context;

        /// <summary>
        /// Creates a new instance of FunctionExpression.
        /// </summary>
        /// <param name="functionContext"> The function context to base this expression on. </param>
        /// <param name="scope"> The scope that was in effect where the function was declared. </param>
        public FunctionExpression(FunctionMethodGenerator functionContext, Scope scope)
        {
            this.context = functionContext ?? throw new ArgumentNullException(nameof(functionContext));
            this.Scope = scope;
        }

        /// <summary>
        /// Indicates how the function was declared.
        /// </summary>
        public FunctionDeclarationType DeclarationType
        {
            get { return this.context.DeclarationType; }
        }

        /// <summary>
        /// Gets the name of the function. Can be <c>null</c>.
        /// </summary>
        public PropertyName Name
        {
            get { return this.context.Name; }
        }

        /// <summary>
        /// Gets a list of argument names and default values.
        /// </summary>
        public IList<FunctionArgument> Arguments
        {
            get { return this.context.Arguments; }
        }

        /// <summary>
        /// Gets the source code for the body of the function.
        /// </summary>
        public string BodyText
        {
            get { return this.context.BodyText; }
        }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Object; }
        }

        /// <summary>
        /// The scope that was in effect where the function was declared.
        /// </summary>
        public Scope Scope { get; set; }

        /// <summary>
        /// A variable that contains the declaring object.
        /// 1. In an object literal, the object literal instance.
        /// 2. In a class instance method, the class prototype.
        /// 3. In a class static method, the class itself.
        /// Used when generating code.
        /// </summary>
        public ILLocalVariable ContainerVariable { get; set; }

        /// <summary>
        /// A variable that contains the computed key of a method, which has already been
        /// evaluated, or <c>null</c> to evaluate the computed name here.  Used when generating
        /// code.
        /// </summary>
        public ILLocalVariable ComputedNameVariable { get; set; }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Generate a new method.
            this.context.GenerateCode();
            this.context.GeneratedMethod.FunctionLength = this.context.ExpectedArgumentCount;
            this.context.GeneratedMethod.SourceText = this.context.SourceText;

            // Add the generated method to the nested function list.
            if (optimizationInfo.NestedFunctions == null)
                optimizationInfo.NestedFunctions = new List<GeneratedMethod>();
            optimizationInfo.NestedFunctions.Add(this.context.GeneratedMethod);

            // Add all the nested methods to the parent list.
            if (this.context.GeneratedMethod.Dependencies != null)
            {
                foreach (var nestedFunctionExpression in this.context.GeneratedMethod.Dependencies)
                    optimizationInfo.NestedFunctions.Add(nestedFunctionExpression);
            }

            // Store the generated method in the cache.
            long generatedMethodID = GeneratedMethod.Save(this.context.GeneratedMethod);

            // Create a UserDefinedFunction.

            // prototype
            EmitHelpers.LoadScriptEngine(generator);
            generator.Call(ReflectionHelpers.ScriptEngine_Function);
            generator.Call(ReflectionHelpers.FunctionInstance_InstancePrototype);

            // name
            string prefix = null;
            if (Name.IsGetter)
                prefix = "get ";
            else if (Name.IsSetter)
                prefix = "set ";
            if (this.IsAnonymous && this.InferredName != null)
                generator.LoadString(this.InferredName);
            else if (Name.HasStaticName)
                generator.LoadString(prefix + Name.StaticName);
            else
            {
                // Compute the name at runtime.
                if (prefix != null)
                    generator.LoadString(prefix);
                if (ComputedNameVariable != null)
                    generator.LoadVariable(ComputedNameVariable);
                else
                {
                    Name.ComputedName.GenerateCode(generator, optimizationInfo);
                    EmitConversion.ToAny(generator, Name.ComputedName.ResultType);
                }
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_GetFunctionName);
                if (prefix != null)
                    generator.CallStatic(ReflectionHelpers.String_Concat_String_String);
            }

            // argumentNames
            generator.LoadInt32(this.Arguments.Count);
            generator.NewArray(typeof(string));
            for (int i = 0; i < this.Arguments.Count; i++)
            {
                generator.Duplicate();
                generator.LoadInt32(i);
                generator.LoadString(this.Arguments[i].Name);
                generator.StoreArrayElement(typeof(string));
            }

            // scope
            Scope.GenerateReference(generator, optimizationInfo);

            // bodyText
            generator.LoadString(this.BodyText);

            // body
            generator.LoadInt64(generatedMethodID);
            generator.Call(ReflectionHelpers.GeneratedMethod_Load);

            // strictMode
            generator.LoadBoolean(this.context.StrictMode);

            if (this.context.Kind == FunctionKind.Arrow)
            {
                // lexicalContext
                EmitHelpers.LoadExecutionContext(generator);

                // hasExpressionBody
                generator.LoadBoolean(this.context.HasExpressionBody);

                // isAsync
                generator.LoadBoolean(this.context.IsAsync);

                // CreateArrowFunction(ObjectInstance prototype, string name, IList<string> argumentNames,
                //   RuntimeScope scope, string bodyText, GeneratedMethod body, bool strictMode,
                //   ExecutionContext lexicalContext, bool hasExpressionBody, bool isAsync)
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreateArrowFunction);
                return;
            }

            // container
            if (ContainerVariable != null)
                generator.LoadVariable(ContainerVariable);
            else
                generator.LoadNull();

            // CreateFunction(ObjectInstance prototype, string name, IList<string> argumentNames,
            //   RuntimeScope scope, Func<Scope, object, object[], object> body,
            //   bool strictMode, FunctionInstance container)
            if (this.context.Kind == FunctionKind.Generator && this.context.IsAsync)
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreateAsyncGeneratorFunction);
            else if (this.context.Kind == FunctionKind.Generator)
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreateGeneratorFunction);
            else if (this.context.IsAsync)
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreateAsyncFunction);
            else if (this.context.IsMethod)
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreateMethod);
            else
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreateFunction);
        }

        /// <summary>
        /// Gets a value that indicates whether the function is an arrow function.
        /// </summary>
        public bool IsArrow
        {
            get { return this.context.Kind == FunctionKind.Arrow; }
        }

        /// <summary>
        /// Gets a value that indicates whether the function is a method, getter or setter.
        /// </summary>
        public bool IsMethod
        {
            get { return this.context.IsMethod; }
        }

        /// <summary>
        /// Gets a value that indicates whether the function has no name of its own (an anonymous
        /// function expression or an arrow function).
        /// </summary>
        public bool IsAnonymous
        {
            get { return this.Name.HasStaticName && this.Name.StaticName.Length == 0 && !this.Name.IsGetter && !this.Name.IsSetter; }
        }

        /// <summary>
        /// Gets a value that indicates whether this is an arrow function.
        /// </summary>
        public bool IsArrowFunction
        {
            get { return this.context.Kind == FunctionKind.Arrow; }
        }

        /// <summary>
        /// Gets or sets the value of the "name" property of an anonymous function, taken from the
        /// variable, parameter or property it is assigned to (SetFunctionName).  Can be <c>null</c>.
        /// </summary>
        public string InferredName { get; set; }

        /// <summary>
        /// Determines whether an expression is an anonymous function or class definition, which
        /// takes its name from what it is assigned to (IsAnonymousFunctionDefinition).
        /// </summary>
        /// <param name="value"> The expression. </param>
        /// <returns> <c>true</c> if the expression is an anonymous function or class. </returns>
        internal static bool IsAnonymousFunctionDefinition(Expression value)
        {
            while (value is GroupingExpression grouping)
                value = grouping.Operand;
            return (value is FunctionExpression function && function.IsAnonymous) ||
                (value is ClassExpression classExpression && classExpression.Name == null);
        }

        /// <summary>
        /// Names an anonymous function or class after the variable, parameter or property it is
        /// assigned to, e.g. "var f = function () {}" (SetFunctionName).  Does nothing for other
        /// expressions.
        /// </summary>
        /// <param name="value"> The value that is assigned. </param>
        /// <param name="name"> The name of the variable, parameter or property. </param>
        internal static void InferName(Expression value, string name)
        {
            while (value is GroupingExpression grouping)
                value = grouping.Operand;
            if (value is FunctionExpression function && function.IsAnonymous && function.InferredName == null)
                function.InferredName = name;
            else if (value is ClassExpression classExpression && classExpression.Name == null && classExpression.InferredName == null)
                classExpression.InferredName = name;
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            var prefix = this.context.Kind == FunctionKind.Generator ? "function* " : "function ";
            if (this.context.IsAsync)
                prefix = "async " + prefix;
            if (Name.IsGetter)
                prefix = "get ";
            else if (Name.IsSetter)
                prefix = "set ";

            return string.Format("{0} {1}({2}) {{\n{3}\n}}", prefix, this.Name,
                StringHelpers.Join(", ", this.Arguments), this.BodyText);
        }
    }

}