using System;
using System.Collections.Generic;
using System.Linq;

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
            // Generate the method when the function is first called, unless the function may
            // contain an error that is detected only when its code is generated.  The syntax
            // tree of the function is kept until then.
            if (this.context.GeneratedMethod == null)
            {
                if (this.context.MethodOptimizationHints.RequiresEagerCompilation)
                    this.context.GenerateCode();
                else
                    this.context.DeferCodeGeneration();
                this.context.GeneratedMethod.FunctionLength = this.context.ExpectedArgumentCount;
                this.context.GeneratedMethod.SourceText = this.context.SourceText;
                this.context.GeneratedMethod.ArgumentNames = Array.AsReadOnly(this.Arguments.Select(a => a.Name).ToArray());
            }

            // Add the generated method to the nested function list.
            if (optimizationInfo.NestedFunctions == null)
                optimizationInfo.NestedFunctions = new List<GeneratedMethod>();
            optimizationInfo.NestedFunctions.Add(this.context.GeneratedMethod);

            // Create a UserDefinedFunction with a single call to a template, which keeps the
            // generated IL small (the JIT spends a lot of time on function creation code).
            string prefix = null;
            if (Name.IsGetter)
                prefix = "get ";
            else if (Name.IsSetter)
                prefix = "set ";
            string staticName = null;
            if (this.IsAnonymous && this.InferredName != null)
                staticName = this.InferredName;
            else if (Name.HasStaticName)
                staticName = prefix + Name.StaticName;
            FunctionTemplateKind kind;
            if (this.context.Kind == FunctionKind.Arrow)
                kind = FunctionTemplateKind.Arrow;
            else if (this.context.Kind == FunctionKind.Generator && this.context.IsAsync)
                kind = FunctionTemplateKind.AsyncGenerator;
            else if (this.context.Kind == FunctionKind.Generator)
                kind = FunctionTemplateKind.Generator;
            else if (this.context.IsAsync)
                kind = FunctionTemplateKind.Async;
            else if (this.context.IsMethod)
                kind = FunctionTemplateKind.Method;
            else
                kind = FunctionTemplateKind.Function;
            var template = new FunctionTemplate(kind, staticName, this.BodyText, this.context.GeneratedMethod,
                this.context.StrictMode, this.context.HasExpressionBody, this.context.IsAsync);

            // template
            EmitHelpers.LoadConstant(generator, optimizationInfo, template, typeof(FunctionTemplate));

            // context (also the lexical context of arrow functions)
            EmitHelpers.LoadExecutionContext(generator);

            // computedName
            if (staticName != null)
                generator.LoadNull();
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

            // scope
            Scope.GenerateReference(generator, optimizationInfo);

            // container
            if (ContainerVariable != null && this.context.Kind != FunctionKind.Arrow)
                generator.LoadVariable(ContainerVariable);
            else
                generator.LoadNull();

            // template.Create(ExecutionContext context, string computedName, RuntimeScope scope, ObjectInstance container)
            generator.Call(ReflectionHelpers.FunctionTemplate_Create);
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