using System;
using System.Collections.Generic;
using System.Linq;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents how the function was defined.
    /// </summary>
    internal enum FunctionDeclarationType
    {
        /// <summary>
        /// The function was declared as a statement.
        /// </summary>
        Declaration,

        /// <summary>
        /// The function was declared as an expression.
        /// </summary>
        Expression,
    }

    /// <summary>
    /// The kind of function, which determines its runtime semantics.
    /// </summary>
    internal enum FunctionKind
    {
        /// <summary>
        /// A normal function, method, getter or setter.
        /// </summary>
        Normal,

        /// <summary>
        /// An arrow function: "this", "arguments", "super" and "new.target" come from the
        /// enclosing code, and it cannot be used as a constructor.
        /// </summary>
        Arrow,

        /// <summary>
        /// A generator function or method: calling it returns a generator object, and the body
        /// can suspend at yield expressions.
        /// </summary>
        Generator,
    }

    /// <summary>
    /// Represents the declaration of a function parameter.
    /// </summary>
    internal struct FunctionArgument
    {
        /// <summary>
        /// The name of the parameter.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// The value of the parameter, if no value was passed to the function (can be null).
        /// </summary>
        public Expression DefaultValue { get; set; }

        /// <summary>
        /// Indicates whether this is a rest parameter ("...name"), which receives an array of
        /// the remaining arguments.
        /// </summary>
        public bool IsRest { get; set; }

        /// <summary>
        /// The destructuring pattern of the parameter, e.g. "[a, b]", or <c>null</c>.  The name
        /// of such a parameter is the text of the pattern.
        /// </summary>
        public PatternExpression Pattern { get; set; }

        /// <summary>
        /// Indicates whether the parameter is simple: no default value, not a rest parameter,
        /// not a destructuring pattern.
        /// </summary>
        public bool IsSimple
        {
            get { return this.DefaultValue == null && !this.IsRest && this.Pattern == null; }
        }

        /// <summary>
        /// Gets the names of the variables the parameter declares.
        /// </summary>
        public IEnumerable<string> BoundNames
        {
            get { return this.Pattern != null ? this.Pattern.BoundNames : new[] { this.Name }; }
        }

        /// <summary>
        /// Returns the textual representation of this object.
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            if (IsRest)
                return "..." + Name;
            if (DefaultValue == null)
                return Name;
            return $"{Name} = {DefaultValue}";
        }
    }

    /// <summary>
    /// Represents the information needed to compile a function.
    /// </summary>
    internal class FunctionMethodGenerator : MethodGenerator
    {
        /// <summary>
        /// Prepares to generate the code of the function when the function is first called:
        /// sets <see cref="MethodGenerator.GeneratedMethod"/> to an instance whose code is not
        /// generated yet.
        /// </summary>
        internal void DeferCodeGeneration()
        {
            this.GeneratedMethod = new GeneratedMethod(this);
        }

        /// <summary>
        /// Creates a new FunctionMethodGenerator instance.
        /// </summary>
        /// <param name="name"> The name of the function (can be computed at runtime). </param>
        /// <param name="declarationType"> Indicates how the function was declared. </param>
        /// <param name="arguments"> The names and default values of the arguments. </param>
        /// <param name="bodyText"> The source code of the function. </param>
        /// <param name="body"> The root of the abstract syntax tree for the body of the function. </param>
        /// <param name="baseScope"> The scope that contains the function name and arguments. </param>
        /// <param name="scriptPath"> The URL or file system path that the script was sourced from. </param>
        /// <param name="span"> The extent of the function in the source code. </param>
        /// <param name="options"> Options that influence the compiler. </param>
        /// <param name="isMethod"> <c>true</c> for a method, getter or setter (see <see cref="IsMethod"/>). </param>
        public FunctionMethodGenerator(PropertyName name, FunctionDeclarationType declarationType,
            IList<FunctionArgument> arguments, string bodyText, Statement body, Scope baseScope,
            string scriptPath, SourceCodeSpan span, CompilerOptions options, bool isMethod = false)
            : base(new DummyScriptSource(scriptPath), options)
        {
            this.IsMethod = isMethod;
            this.Name = name;
            this.DeclarationType = declarationType;
            this.Arguments = arguments;
            this.BodyRoot = body;
            this.BodyText = bodyText;
            this.BaseScope = baseScope;
            Validate(span.StartLine, scriptPath);
        }

        /// <summary>
        /// Dummy implementation of ScriptSource.
        /// </summary>
        private class DummyScriptSource : ScriptSource
        {
            private string path;

            public DummyScriptSource(string path)
            {
                this.path = path;
            }

            public override string Path
            {
                get { return this.path; }
            }

            public override System.IO.TextReader GetReader()
            {
                throw new NotImplementedException();
            }
        }

        /// <summary>
        /// Creates a new FunctionContext instance.
        /// </summary>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentsText"> A comma-separated list of arguments. </param>
        /// <param name="body"> The source code for the body of the function. </param>
        /// <param name="options"> Options that influence the compiler. </param>
        public FunctionMethodGenerator(string name, string argumentsText, string body, CompilerOptions options)
            : base(new StringScriptSource(body), options)
        {
            this.Name = new PropertyName(name);
            this.ArgumentsText = argumentsText;
            this.BodyText = body;
        }

        /// <summary>
        /// An expression that evaluates to the name of the function.  For getters and setters,
        /// this does not include the "get" or "set".
        /// </summary>
        public PropertyName Name
        {
            get;
            private set;
        }

        /// <summary>
        /// Indicates how the function was declared.
        /// </summary>
        public FunctionDeclarationType DeclarationType
        {
            get;
            private set;
        }

        /*/// <summary>
        /// Gets or sets the display name for the function.  This is statically inferred from the
        /// context if the function is the target of an assignment or if the function is within an
        /// object literal.  Only set if the function name is empty.
        /// </summary>
        public string DisplayName
        {
            get;
            set;
        }*/

        /// <summary>
        /// Gets or sets the kind of function.
        /// </summary>
        public FunctionKind Kind { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the body of an arrow function is an
        /// expression rather than a block.
        /// </summary>
        public bool HasExpressionBody { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the function is an async function (or
        /// async arrow function or async method): calling it returns a promise, and the body can
        /// suspend at await expressions.
        /// </summary>
        public bool IsAsync { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the function is a method, getter or setter
        /// of an object literal or class (but not a class constructor): it is not a constructor
        /// and has no "prototype" property.
        /// </summary>
        public bool IsMethod { get; set; }

        /// <summary>
        /// Gets a comma-separated list of arguments.
        /// </summary>
        public string ArgumentsText
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets a list of argument names and default values.
        /// </summary>
        public IList<FunctionArgument> Arguments
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the expected number of arguments (the value of the "length" property): the
        /// number of parameters before the first one with a default value.
        /// </summary>
        public int ExpectedArgumentCount
        {
            get
            {
                int count = 0;
                while (count < this.Arguments.Count && this.Arguments[count].DefaultValue == null && !this.Arguments[count].IsRest)
                    count++;
                return count;
            }
        }

        /// <summary>
        /// Gets the root of the abstract syntax tree for the body of the function.
        /// </summary>
        public Statement BodyRoot
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the source code for the body of the function.
        /// </summary>
        public string BodyText
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets or sets the source text of the whole function (from the first token to the
        /// closing brace or the end of the expression body), or <c>null</c> if it is not known.
        /// </summary>
        internal string SourceText
        {
            get;
            set;
        }

        /// <summary>
        /// Gets a name for the generated method.
        /// </summary>
        /// <returns> A name for the generated method. </returns>
        protected override string GetMethodName()
        {
            if (Name.HasStaticName && !string.IsNullOrEmpty(Name.StaticName))
                return Name.StaticName;
            else
                return "anonymous";
        }

        /// <summary>
        /// Gets a name for the function, as it appears in the stack trace.
        /// </summary>
        /// <returns> A name for the function, as it appears in the stack trace, or <c>null</c> if
        /// this generator is generating code in the global scope. </returns>
        protected override string GetStackName()
        {
            return GetMethodName();
        }

        /// <summary>
        /// Gets an array of types - one for each parameter accepted by the method generated by
        /// this context.
        /// </summary>
        /// <returns> An array of parameter types. </returns>
        protected override Type[] GetParameterTypes()
        {
            return new Type[] {
                typeof(ExecutionContext),   // The script engine, this value, etc.
                typeof(object[])            // The argument values.
            };
        }

        /// <summary>
        /// Gets an array of names - one for each parameter accepted by the method being generated.
        /// </summary>
        /// <returns> An array of parameter names. </returns>
        protected override string[] GetParameterNames()
        {
            return new string[] { "executionContext", "arguments" };
        }

        /// <summary>
        /// Checks whether the function is valid (in strict mode the function cannot be named
        /// 'arguments' or 'eval' and the argument names cannot be duplicated).
        /// </summary>
        /// <param name="lineNumber"> The line number in the source file. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        private void Validate(int lineNumber, string sourcePath)
        {
            if (this.StrictMode == true)
            {
                // If the function body is strict mode, then the function name cannot be 'eval' or
                // 'arguments' (a method name is not a binding).
                if (!IsMethod && Name.HasStaticName && (Name.StaticName == "arguments" || Name.StaticName == "eval"))
                    throw new SyntaxErrorException(string.Format("Functions cannot be named '{0}' in strict mode.", Name.StaticName), lineNumber, sourcePath);

                // If the function body is strict mode, then the argument names cannot be 'eval' or 'arguments'.
                foreach (var name in this.Arguments.SelectMany(a => a.BoundNames))
                    if (name == "arguments" || name == "eval")
                        throw new SyntaxErrorException(string.Format("Arguments cannot be named '{0}' in strict mode.", name), lineNumber, sourcePath);

                // If the function body is strict mode, then the argument names cannot be duplicates.
                var duplicateCheck = new HashSet<string>();
                foreach (var name in this.Arguments.SelectMany(a => a.BoundNames))
                {
                    if (duplicateCheck.Contains(name) == true)
                        throw new SyntaxErrorException(string.Format("Duplicate argument name '{0}' is not allowed in strict mode.", name), lineNumber, sourcePath);
                    duplicateCheck.Add(name);
                }
            }
        }

        /// <summary>
        /// Parses the source text into an abstract syntax tree.
        /// </summary>
        /// <returns> The root node of the abstract syntax tree. </returns>
        public override void Parse()
        {
            if (this.BodyRoot != null)
            {
                this.AbstractSyntaxTree = this.BodyRoot;
            }
            else
            {
                // The parameters are declared in the function scope, so that default values and
                // destructuring patterns refer to it.
                this.BaseScope = Scope.CreateFunctionScope(GetMethodName(), null);
                Parser argumentsParser;
                using (var argumentsLexer = new Lexer(new StringScriptSource(this.ArgumentsText)) { AllowHashbang = false, StartsAtLineStart = false })
                {
                    argumentsParser = new Parser(argumentsLexer, this.Options, this.BaseScope, CodeContext.Function);
                    this.Arguments = argumentsParser.ParseFunctionArguments(endToken: null);
                }
                bool isGenerator = this.Kind == FunctionKind.Generator;
                Parser.CheckGeneratorOrAsyncParameters(this.Arguments, isGenerator, this.IsAsync, 1, this.Source.Path);
                using (var lexer = new Lexer(this.Source) { AllowHashbang = false })
                {
                    var parser = new Parser(lexer, this.Options, this.BaseScope, CodeContext.Function, argumentsParser.MethodOptimizationHints);
                    parser.SetFunctionKind(isGenerator, this.IsAsync);
                    this.AbstractSyntaxTree = parser.Parse();
                    this.StrictMode = parser.StrictMode;
                    this.MethodOptimizationHints = parser.MethodOptimizationHints;
                }
                Validate(1, this.Source.Path);
            }
        }

        /// <summary>
        /// Represents a delegate that is used for user-defined functions.  For internal use only.
        /// </summary>
        /// <param name="context"> The script engine, this value and other state needed to run the
        /// function. </param>
        /// <param name="arguments"> The arguments that were passed to the function. </param>
        /// <returns> The result of calling the method. </returns>
        internal delegate object FunctionDelegate(ExecutionContext context, object[] arguments);

        /// <summary>
        /// Retrieves a delegate for the generated method.
        /// </summary>
        /// <returns> The delegate type that matches the method parameters. </returns>
        protected override Type GetDelegate()
        {
            return typeof(FunctionDelegate);
        }

        /// <summary>
        /// Stores the value on the top of the stack in a parameter variable, or destructures it
        /// with the parameter's pattern.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="argument"> The parameter. </param>
        private void GenerateArgumentSet(ILGenerator generator, OptimizationInfo optimizationInfo, FunctionArgument argument)
        {
            if (argument.Pattern != null)
                argument.Pattern.GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
            else
                new NameExpression(this.BaseScope, argument.Name).GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
        }

        /// <summary>
        /// Marks the names in the given expression that refer to uninitialized parameters (not
        /// inside nested functions or classes, whose child nodes are not visited).
        /// </summary>
        /// <param name="node"> The expression to search.  Can be <c>null</c>. </param>
        /// <param name="uninitialized"> The names of the uninitialized parameters. </param>
        private void MarkTemporalDeadZone(AstNode node, HashSet<string> uninitialized)
        {
            if (node == null || uninitialized.Count == 0)
                return;
            if (node is NameExpression name && uninitialized.Contains(name.Name) &&
                name.Scope.FindStaticVariable(name.Name)?.Scope == this.BaseScope)
                name.IsInTemporalDeadZone = true;
            foreach (var child in node.ChildNodes)
                MarkTemporalDeadZone(child, uninitialized);
        }

        /// <summary>
        /// Generates IL for the script.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        protected override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Method signature: object FunctionDelegate(Compiler.Scope scope, object thisObject, Library.FunctionInstance functionObject, object[] arguments)

            // Check the stack space and cancellation (also when a generator or async function
            // resumes).
            EmitHelpers.LoadScriptEngine(generator);
            generator.Call(ReflectionHelpers.ScriptEngine_OnFunctionEntry);

            // A generator or async function jumps to the point where it was suspended.
            if (IsSuspendable)
            {
                optimizationInfo.Suspendable = new SuspendableCodeGen(generator);
                optimizationInfo.Suspendable.EmitMethodStart(generator);
            }

            // The arguments object is created only if it may be used.  Its properties can be
            // mapped to the parameters, so the variables are then all stored in the RuntimeScope.
            // Arrow functions use the arguments object of the enclosing function.
            optimizationInfo.UsesArgumentsObject = this.Kind != FunctionKind.Arrow &&
                this.Arguments.SelectMany(a => a.BoundNames).Contains("arguments") == false &&
                !this.BaseScope.HasLexicalArgumentsDeclaration && this.BaseScope.MayUseArgumentsObject;

            // Initialize the scope (note: the initial scope for a function is always declarative).
            this.BaseScope.GenerateScopeCreation(generator, optimizationInfo);

            // Arrow functions use the "this" value of the enclosing code.
            // In ES3 the "this" value must be an object.  See 10.4.3 in the spec.
            if (this.StrictMode == false && this.Kind != FunctionKind.Arrow && this.MethodOptimizationHints.HasThis == true)
            {
                // context.ConvertThisToObject();
                EmitHelpers.LoadExecutionContext(generator);
                generator.Call(ReflectionHelpers.ExecutionContext_ConvertThisToObject);
            }

            // Transfer the function name into the scope.
            if (this.Kind != FunctionKind.Arrow && Name.HasStaticName && !Name.IsGetter && !Name.IsSetter &&
                this.BaseScope.IsFunctionNameBinding(Name.StaticName) &&
                this.Arguments.SelectMany(a => a.BoundNames).Contains(Name.StaticName) == false &&
                optimizationInfo.MethodOptimizationHints.HasVariable(Name.StaticName))
            {
                EmitHelpers.LoadFunction(generator);
                var functionName = new NameExpression(this.BaseScope, Name.StaticName) { IsInitialization = true };
                functionName.GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
            }

            // Transfer the arguments object into the scope.
            if (optimizationInfo.UsesArgumentsObject)
            {
                // executionContext.CreateArgumentsInstance(object[] arguments)
                // The arguments object is not mapped to the parameters if the parameter list is
                // not simple.
                EmitHelpers.LoadExecutionContext(generator);
                this.BaseScope.GenerateReference(generator, optimizationInfo);
                EmitHelpers.LoadArgumentsArray(generator);
                generator.Call(this.Arguments.All(a => a.IsSimple) ?
                    ReflectionHelpers.ExecutionContext_CreateArgumentsInstance :
                    ReflectionHelpers.ExecutionContext_CreateUnmappedArgumentsInstance);
                var arguments = new NameExpression(this.BaseScope, "arguments");
                arguments.GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
            }

            // Parameters are initialized in order, so a default value that refers to its own
            // parameter or a later one (not inside a nested function) throws a ReferenceError.
            if (this.Arguments.Any(a => a.DefaultValue != null || a.Pattern != null))
            {
                for (int i = 0; i < this.Arguments.Count; i++)
                {
                    var uninitialized = new HashSet<string>(this.Arguments.Skip(i + 1).SelectMany(a => a.BoundNames));
                    if (this.Arguments[i].Pattern == null)
                        uninitialized.Add(this.Arguments[i].Name);
                    MarkTemporalDeadZone(this.Arguments[i].DefaultValue, uninitialized);
                    MarkTemporalDeadZone(this.Arguments[i].Pattern, uninitialized);
                }
            }

            // Transfer the argument values into the scope.
            // Note: the arguments array can be smaller than expected.
            if (this.Arguments.Count > 0)
            {
                for (int i = 0; i < this.Arguments.Count; i++)
                {
                    // Check if a duplicate argument name exists.
                    bool duplicate = false;
                    for (int j = i + 1; j < this.Arguments.Count; j++)
                        if (this.Arguments[i].Name == this.Arguments[j].Name)
                        {
                            duplicate = true;
                            break;
                        }
                    if (duplicate == true)
                        continue;

                    // A rest parameter receives an array of the remaining arguments.
                    if (this.Arguments[i].IsRest)
                    {
                        EmitHelpers.LoadScriptEngine(generator);
                        EmitHelpers.LoadArgumentsArray(generator);
                        generator.LoadInt32(i);
                        generator.Call(ReflectionHelpers.ReflectionHelpers_CreateRestArray);
                        GenerateArgumentSet(generator, optimizationInfo, this.Arguments[i]);
                        continue;
                    }

                    var loadDefaultValue = generator.CreateLabel();
                    var storeValue = generator.CreateLabel();

                    // Check if an array element exists.
                    EmitHelpers.LoadArgumentsArray(generator);
                    generator.LoadArrayLength();
                    generator.LoadInt32(i);
                    generator.BranchIfLessThanOrEqual(loadDefaultValue);

                    // Load the parameter value from the parameters array.
                    EmitHelpers.LoadArgumentsArray(generator);
                    generator.LoadInt32(i);
                    generator.LoadArrayElement(typeof(object));

                    if (this.Arguments[i].DefaultValue == null)
                    {
                        // Branch to the part where it stores the value.
                        generator.Branch(storeValue);

                        // Load undefined.
                        generator.DefineLabelPosition(loadDefaultValue);
                        EmitHelpers.EmitUndefined(generator);
                        generator.ReinterpretCast(typeof(object));
                    }
                    else
                    {
                        // Check if it's undefined.
                        generator.Duplicate();
                        EmitHelpers.EmitUndefined(generator);
                        generator.ReinterpretCast(typeof(object));
                        generator.BranchIfNotEqual(storeValue);
                        generator.Pop();

                        // Load the default value.
                        generator.DefineLabelPosition(loadDefaultValue);
                        this.Arguments[i].DefaultValue.GenerateCode(generator, optimizationInfo);
                        EmitConversion.ToAny(generator, this.Arguments[i].DefaultValue.ResultType);
                    }

                    // Store the value in the scope.
                    generator.DefineLabelPosition(storeValue);
                    GenerateArgumentSet(generator, optimizationInfo, this.Arguments[i]);
                }
            }

            // Initialize any declarations.
            this.BaseScope.GenerateHoistedDeclarations(generator, optimizationInfo);

            // A generator suspends before running the body; calling the function returns the
            // generator object at this point.
            if (this.Kind == FunctionKind.Generator)
            {
                EmitHelpers.EmitUndefined(generator);
                generator.ReinterpretCast(typeof(object));
                optimizationInfo.Suspendable.EmitSuspendPoint(generator, optimizationInfo, isInitial: true);
            }

            // Generate code for the body of the function.
            this.AbstractSyntaxTree.GenerateCode(generator, optimizationInfo);

            // Define the return target - this is where the return statement jumps to.
            // ReturnTarget can be null if there were no return statements.
            if (optimizationInfo.ReturnTarget != null)
                generator.DefineLabelPosition(optimizationInfo.ReturnTarget);

            // Load the return value.  If the variable is null, there were no return statements.
            if (optimizationInfo.ReturnVariable != null)
            {
                // Return the value stored in the variable.  Will be null if execution hits the end
                // of the function without encountering any return statements.
                generator.LoadVariable(optimizationInfo.ReturnVariable);
            }
            else
            {
                // There were no return statements - return null.
                generator.LoadNull();
            }

            // A generator or async function has blocks to suspend and resume after the end of
            // the body.
            if (optimizationInfo.Suspendable != null)
            {
                generator.Return();
                optimizationInfo.Suspendable.EmitMethodEnd(generator);
            }
        }

        /// <summary>
        /// Indicates whether the generated method can suspend and resume (a generator or an
        /// async function).
        /// </summary>
        protected override bool IsSuspendable
        {
            get { return this.Kind == FunctionKind.Generator || this.IsAsync; }
        }

        /// <summary>
        /// Converts this object to a string.
        /// </summary>
        /// <returns> A string representing this object. </returns>
        public override string ToString()
        {
            var name = Name.HasStaticName ? Name.StaticName : null;
            if (this.BodyRoot != null)
                return string.Format("function {0}({1}) {2}", name, StringHelpers.Join(", ", this.Arguments), this.BodyRoot);
            return string.Format("function {0}({1}) {{\n{2}\n}}", name, StringHelpers.Join(", ", this.Arguments), this.BodyText);
        }
    }

}