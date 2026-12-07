using System;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents the information needed to compile global or eval script into a method.
    /// </summary>
    internal class GlobalOrEvalMethodGenerator : MethodGenerator
    {
        /// <summary>
        /// Creates a new EvalMethodGenerator instance.
        /// </summary>
        /// <param name="source"> The script code to execute. </param>
        /// <param name="options"> Options that influence the compiler. </param>
        /// <param name="context"></param>
        public GlobalOrEvalMethodGenerator(ScriptSource source, CompilerOptions options, GeneratorContext context)
            : base(source, options)
        {
            Context = context;
        }

        public enum GeneratorContext
        {
            Global,
            GlobalEval,
            Eval,
        }

        /// <summary>
        /// 
        /// </summary>
        public GeneratorContext Context { get; private set; }

        /// <summary>
        /// Gets or sets the scope of the code that calls a direct eval, which determines the
        /// private names the eval code can use.  Can be <c>null</c>.
        /// </summary>
        internal RuntimeScope EvalCallerScope { get; set; }

        /// <summary>
        /// For direct eval code: the execution context of the code that called eval(), which
        /// provides 'this', 'super' and 'new.target'.  Can be <c>null</c>.
        /// </summary>
        internal ExecutionContext EvalCallerContext { get; set; }

        /// <summary>
        /// Gets or sets the parameter names of the function, for a direct eval in a parameter
        /// expression (the eval code cannot declare a var with one of these names).
        /// </summary>
        internal string[] EvalParameterNames { get; set; }

        /// <summary>
        /// Gets a name for the generated method.
        /// </summary>
        /// <returns> A name for the generated method. </returns>
        protected override string GetMethodName()
        {
            return Context == GeneratorContext.Global ? "global" : "eval";
        }

        /// <summary>
        /// Represents a delegate that is used for global code.  For internal use only.
        /// </summary>
        /// <param name="context"> The script engine, scope and 'this' value. </param>
        /// <returns> The result of calling the method. </returns>
        protected delegate object GlobalCodeDelegate(ExecutionContext context);

        /// <summary>
        /// Retrieves a delegate for the generated method.
        /// </summary>
        /// <returns> The delegate type that matches the method parameters. </returns>
        protected override Type GetDelegate()
        {
            return typeof(GlobalCodeDelegate);
        }

        /// <summary>
        /// Parses the source text into an abstract syntax tree.
        /// </summary>
        public override void Parse()
        {
            using (var lexer = new Lexer(this.Source))
            {
                CodeContext parserContext;
                switch (Context)
                {
                    case GeneratorContext.Global:
                        parserContext = CodeContext.Global;
                        break;
                    case GeneratorContext.GlobalEval:
                        parserContext = CodeContext.GlobalEval;
                        break;
                    case GeneratorContext.Eval:
                        parserContext = CodeContext.Eval;
                        break;
                    default:
                        throw new NotImplementedException();
                }

                var parser = new Parser(lexer, this.Options, Scope.CreateGlobalOrEvalScope(parserContext), parserContext);
                if (this.EvalCallerScope != null)
                    parser.EvalPrivateNameResolver = this.EvalCallerScope.HasPrivateName;
                if (this.EvalCallerContext != null)
                {
                    // new.target, super and 'arguments' depend on the enclosing function.
                    var functionContext = this.EvalCallerContext.ThisContext;
                    var function = functionContext.ExecutingFunction;
                    if (function != null)
                    {
                        if (functionContext.IsDerivedConstructor)
                            parser.EvalEnclosingContext = CodeContext.DerivedConstructor;
                        else if (functionContext.FunctionContainer != null || functionContext.HomeObject != null)
                            parser.EvalEnclosingContext = CodeContext.ClassFunction;
                        else
                            parser.EvalEnclosingContext = CodeContext.Function;
                        parser.EvalArgumentsNotAllowed = function.IsClassElementInitializer;
                    }
                }
                
                this.AbstractSyntaxTree = parser.Parse();
                this.StrictMode = parser.StrictMode;

                // A var declared by a sloppy direct eval in a parameter expression cannot have
                // the name of a parameter.
                if (this.EvalParameterNames != null && !this.StrictMode)
                {
                    foreach (var variable in parser.BaseScope.DeclaredVariables)
                        if (variable.Keyword == KeywordToken.Var && Array.IndexOf(this.EvalParameterNames, variable.Name) >= 0)
                            throw new SyntaxErrorException($"Identifier '{variable.Name}' has already been declared.", 1, this.Source.Path);
                }
                this.MethodOptimizationHints = parser.MethodOptimizationHints;
                this.BaseScope = parser.BaseScope;
            }
        }

        /// <summary>
        /// Generates IL for the script.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        protected override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            if (Context != GeneratorContext.Global)
            {
                // Declare a variable to store the eval result.
                optimizationInfo.EvalResult = generator.DeclareVariable(typeof(object));
            }

            // Generate the main body of code.
            this.AbstractSyntaxTree.GenerateCode(generator, optimizationInfo);

            if (Context != GeneratorContext.Global)
            {
                // Make the return value from the method the eval result.
                generator.LoadVariable(optimizationInfo.EvalResult);
            }
            else
            {
                // Code in the global context always returns null.
                generator.LoadNull();
            }
        }

        /// <summary>
        /// Executes the script.
        /// </summary>
        /// <param name="engine"> The script engine to use to execute the script. </param>
        /// <param name="parentScope"> The scope of the calling code. </param>
        /// <param name="thisObject"> The value of the "this" keyword in the calling code. </param>
        /// <returns> The result of evaluating the script. </returns>
        public object Execute(ScriptEngine engine, RuntimeScope parentScope, object thisObject)
        {
            if (engine == null)
                throw new ArgumentNullException("engine");

            // Compile the code if it hasn't already been compiled.
            if (this.GeneratedMethod == null)
                GenerateCode();

            // Package up all the runtime state.
            var context = this.EvalCallerContext != null ?
                ExecutionContext.CreateDirectEvalContext(engine, parentScope, this.EvalCallerContext) :
                ExecutionContext.CreateGlobalOrEvalContext(engine, parentScope, thisObject);

            // Execute the compiled delegate and store the result.
            engine.OnScriptEntry();
            object result = ((GlobalCodeDelegate)this.GeneratedMethod.GeneratedDelegate)(context);
            if (result == null)
                result = Undefined.Value;

            // Ensure the abstract syntax tree is kept alive until the eval code finishes running.
            GC.KeepAlive(this);

            // Return the result.
            return result;
        }
    }

}