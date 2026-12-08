using System.Runtime.CompilerServices;
using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The kind of function a <see cref="FunctionTemplate"/> creates.
    /// </summary>
    internal enum FunctionTemplateKind
    {
        Function,
        Method,
        Generator,
        Async,
        AsyncGenerator,
        Arrow,
    }

    /// <summary>
    /// Everything that is needed to create the function objects of a function expression or
    /// declaration, except the values known at runtime only.  Generated code creates a function
    /// object with a single call, which keeps the generated IL (and the time the JIT spends on
    /// it) small.
    /// </summary>
    internal sealed class FunctionTemplate
    {
        private readonly FunctionTemplateKind kind;
        private readonly string name;
        private readonly string bodyText;
        private readonly GeneratedMethod generatedMethod;
        private readonly bool strictMode;
        private readonly bool hasExpressionBody;
        private readonly bool isAsync;

        /// <summary>
        /// Creates a new FunctionTemplate instance.
        /// </summary>
        /// <param name="kind"> The kind of function. </param>
        /// <param name="name"> The name of the function, or <c>null</c> if it is computed at
        /// runtime. </param>
        /// <param name="bodyText"> The source code of the function. </param>
        /// <param name="generatedMethod"> The body of the function plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function is strict mode code. </param>
        /// <param name="hasExpressionBody"> <c>true</c> for an arrow function whose body is an
        /// expression. </param>
        /// <param name="isAsync"> <c>true</c> for an async arrow function. </param>
        public FunctionTemplate(FunctionTemplateKind kind, string name, string bodyText, GeneratedMethod generatedMethod,
            bool strictMode, bool hasExpressionBody, bool isAsync)
        {
            this.kind = kind;
            this.name = name;
            this.bodyText = bodyText;
            this.generatedMethod = generatedMethod;
            this.strictMode = strictMode;
            this.hasExpressionBody = hasExpressionBody;
            this.isAsync = isAsync;
        }

        /// <summary>
        /// Creates a function object.  Not inlined: it is called from generated code, which is
        /// compiled by the JIT once for each script.
        /// </summary>
        /// <param name="context"> The execution context of the code that creates the function
        /// (it also provides "this", "super" and "new.target" to arrow functions). </param>
        /// <param name="computedName"> The name of the function, if it is computed at runtime;
        /// <c>null</c> otherwise. </param>
        /// <param name="scope"> The scope at the point the function is declared. </param>
        /// <param name="container"> The object containing the function (for methods), or
        /// <c>null</c>. </param>
        /// <returns> A new function object. </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public UserDefinedFunction Create(ExecutionContext context, string computedName, RuntimeScope scope, ObjectInstance container)
        {
            var prototype = context.Engine.Function.InstancePrototype;
            var functionName = computedName ?? this.name;
            switch (this.kind)
            {
                case FunctionTemplateKind.Arrow:
                    return ReflectionHelpers.CreateArrowFunction(prototype, functionName, null, scope, this.bodyText, this.generatedMethod, this.strictMode, context, this.hasExpressionBody, this.isAsync);
                case FunctionTemplateKind.AsyncGenerator:
                    return ReflectionHelpers.CreateAsyncGeneratorFunction(prototype, functionName, null, scope, this.bodyText, this.generatedMethod, this.strictMode, container);
                case FunctionTemplateKind.Generator:
                    return ReflectionHelpers.CreateGeneratorFunction(prototype, functionName, null, scope, this.bodyText, this.generatedMethod, this.strictMode, container);
                case FunctionTemplateKind.Async:
                    return ReflectionHelpers.CreateAsyncFunction(prototype, functionName, null, scope, this.bodyText, this.generatedMethod, this.strictMode, container);
                case FunctionTemplateKind.Method:
                    return ReflectionHelpers.CreateMethod(prototype, functionName, null, scope, this.bodyText, this.generatedMethod, this.strictMode, container);
                default:
                    return ReflectionHelpers.CreateFunction(prototype, functionName, null, scope, this.bodyText, this.generatedMethod, this.strictMode, container);
            }
        }
    }
}
