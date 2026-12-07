using System;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents the information needed to compile the body of a module.
    /// </summary>
    /// <remarks>
    /// The body is compiled like the body of a generator: the first run creates the module
    /// environment (the import bindings, then the declarations) and suspends; resuming it runs
    /// the statements.  So the environment can be created when the module is linked, and the
    /// body run when the module is evaluated.  A module with top-level await suspends at each
    /// await expression, like an async function.
    /// </remarks>
    internal sealed class ModuleMethodGenerator : MethodGenerator
    {
        /// <summary>
        /// Creates a new ModuleMethodGenerator instance.
        /// </summary>
        /// <param name="source"> The source code of the module. </param>
        /// <param name="options"> Options that influence the compiler. </param>
        public ModuleMethodGenerator(ScriptSource source, CompilerOptions options)
            : base(source, options)
        {
            this.StrictMode = true;
        }

        /// <summary>
        /// The import and export declarations of the module (Parse() must be called first).
        /// </summary>
        public ModuleInfo ModuleInfo { get; private set; }

        /// <summary>
        /// Gets a name for the generated method.
        /// </summary>
        /// <returns> A name for the generated method. </returns>
        protected override string GetMethodName()
        {
            return "module";
        }

        /// <summary>
        /// Represents the delegate of the generated method.
        /// </summary>
        /// <param name="context"> The execution context of the module. </param>
        /// <returns> <c>null</c>. </returns>
        internal delegate object ModuleBodyDelegate(ExecutionContext context);

        /// <summary>
        /// Retrieves a delegate for the generated method.
        /// </summary>
        /// <returns> The delegate type that matches the method parameters. </returns>
        protected override Type GetDelegate()
        {
            return typeof(ModuleBodyDelegate);
        }

        /// <summary>
        /// The body can suspend (after the declarations, and at await expressions).
        /// </summary>
        protected override bool IsSuspendable
        {
            get { return true; }
        }

        /// <summary>
        /// Parses the source text into an abstract syntax tree.
        /// </summary>
        public override void Parse()
        {
            using (var lexer = new Lexer(this.Source))
            {
                var parser = new Parser(lexer, this.Options, Scope.CreateModuleScope(), CodeContext.Module);
                this.AbstractSyntaxTree = parser.Parse();
                this.StrictMode = true;
                this.MethodOptimizationHints = parser.MethodOptimizationHints;
                this.BaseScope = parser.BaseScope;
                this.ModuleInfo = parser.ModuleInfo;
            }
        }

        /// <summary>
        /// Generates IL for the module body.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        protected override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            optimizationInfo.Suspendable = new SuspendableCodeGen(generator);
            optimizationInfo.Suspendable.EmitMethodStart(generator);

            // Create the module environment, and the import bindings in it.
            this.BaseScope.GenerateScopeCreation(generator, optimizationInfo);
            EmitHelpers.LoadExecutionContext(generator);
            this.BaseScope.GenerateReference(generator, optimizationInfo);
            generator.Call(ReflectionHelpers.ModuleLinker_InitializeEnvironment);

            // Instantiate the declarations (functions are initialized).
            this.BaseScope.GenerateHoistedDeclarations(generator, optimizationInfo);

            // Suspend until the module is evaluated.
            EmitHelpers.EmitUndefined(generator);
            generator.ReinterpretCast(typeof(object));
            optimizationInfo.Suspendable.EmitSuspendPoint(generator, optimizationInfo, isInitial: true);

            // The statements.
            this.AbstractSyntaxTree.GenerateCode(generator, optimizationInfo);

            if (optimizationInfo.ReturnTarget != null)
                generator.DefineLabelPosition(optimizationInfo.ReturnTarget);
            generator.LoadNull();
            generator.Return();
            optimizationInfo.Suspendable.EmitMethodEnd(generator);
        }

        /// <summary>
        /// Gets the compiled body (compiling it if necessary).
        /// </summary>
        internal ModuleBodyDelegate GetBody()
        {
            if (this.GeneratedMethod == null)
                GenerateCode();
            return (ModuleBodyDelegate)this.GeneratedMethod.GeneratedDelegate;
        }
    }
}
