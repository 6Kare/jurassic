using System;
using System.Collections.Generic;
using System.Linq;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a JavaScript function implemented in javascript.
    /// </summary>
    public class UserDefinedFunction : FunctionInstance
    {
        private readonly GeneratedMethod generatedMethod;
        private readonly FunctionMethodGenerator.FunctionDelegate body;

        // For arrow functions: the execution context of the code that created the function
        // ("this", "super" and "new.target" come from it); null for other functions.
        private readonly ExecutionContext lexicalContext;

        // For arrow functions: indicates the body is an expression rather than a block.
        private readonly bool hasExpressionBody;

        // Indicates this is a generator function: calling it returns a generator object.
        private readonly bool isGenerator;
        private readonly bool isAsync;

        // Indicates this is a method, getter or setter: it is not a constructor.
        private readonly bool isMethod;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new instance of a user-defined function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentsText"> A comma-separated list of arguments. </param>
        /// <param name="bodyText"> The source code for the body of the function. </param>
        /// <param name="isGenerator"> <c>true</c> to create a generator function. </param>
        /// <param name="isAsync"> <c>true</c> to create an async function. </param>
        /// <remarks> This is used by <c>new Function()</c> and the GeneratorFunction,
        /// AsyncFunction and AsyncGeneratorFunction constructors. </remarks>
        internal UserDefinedFunction(ObjectInstance prototype, string name, string argumentsText, string bodyText, bool isGenerator = false, bool isAsync = false)
            : base(prototype)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));
            if (argumentsText == null)
                throw new ArgumentNullException(nameof(argumentsText));
            if (bodyText == null)
                throw new ArgumentNullException(nameof(bodyText));

            // Set up a new function scope.
            this.ParentScope = RuntimeScope.CreateGlobalScope(Engine);

            // Compile the code.
            var context = new FunctionMethodGenerator(name, argumentsText, bodyText, new CompilerOptions()
            {
               ForceStrictMode = this.Engine.ForceStrictMode,
               EnableILAnalysis = this.Engine.EnableILAnalysis,
               CompatibilityMode = this.Engine.CompatibilityMode
            });
            if (isGenerator)
                context.Kind = FunctionKind.Generator;
            context.IsAsync = isAsync;
            try
            {
                context.GenerateCode();
            }
            catch (SyntaxErrorException ex)
            {
                throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath);
            }

            this.ArgumentsText = argumentsText;
            this.ArgumentNames = context.Arguments.Select(a => a.Name).ToList();
            this.BodyText = bodyText;
            this.generatedMethod = context.GeneratedMethod;
            this.body = (FunctionMethodGenerator.FunctionDelegate)this.generatedMethod.GeneratedDelegate;
            this.StrictMode = context.StrictMode;

            // The source text of a dynamic function (CreateDynamicFunction).
            var prefix = isAsync ? (isGenerator ? "async function*" : "async function") : (isGenerator ? "function*" : "function");
            this.generatedMethod.SourceText = prefix + " " + name + "(" + argumentsText + "\n) {\n" + bodyText + "\n}";
            this.isGenerator = isGenerator;
            this.isAsync = isAsync;
            if (isGenerator || isAsync)
                InitializeProperties(GetGeneratorOrAsyncProperties(name, context.ExpectedArgumentCount));
            else
                InitProperties(name, context.ExpectedArgumentCount);
        }

        /// <summary>
        /// Creates a new instance of a user-defined function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="body"> A delegate which represents the body of the function. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <remarks> This is used by <c>arguments</c>. </remarks>
        internal UserDefinedFunction(ObjectInstance prototype, string name, IList<string> argumentNames, RuntimeScope parentScope, string bodyText, FunctionMethodGenerator.FunctionDelegate body, bool strictMode)
            : base(prototype)
        {
            this.ArgumentNames = argumentNames;
            this.BodyText = bodyText;
            this.generatedMethod = new GeneratedMethod(body, null);
            this.body = body;
            this.ParentScope = parentScope;
            this.StrictMode = strictMode;
            InitProperties(name, argumentNames.Count);
        }

        /// <summary>
        /// Creates a new instance of a user-defined function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="container"> A reference to the containing class prototype or object literal (or <c>null</c>). </param>
        /// <param name="isMethod"> <c>true</c> for a method, getter or setter, which is not a
        /// constructor and has no "prototype" property. </param>
        /// <remarks> This is used by functions declared in JavaScript code (including getters and setters). </remarks>
        internal UserDefinedFunction(ObjectInstance prototype, string name, IList<string> argumentNames, RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ObjectInstance container, bool isMethod = false)
            : base(prototype)
        {
            this.ArgumentNames = argumentNames = argumentNames ?? generatedMethod.ArgumentNames;
            this.BodyText = bodyText;
            this.generatedMethod = generatedMethod;
            this.body = (FunctionMethodGenerator.FunctionDelegate)this.generatedMethod.GeneratedDelegate;
            this.ParentScope = parentScope;
            this.StrictMode = strictMode;
            this.Container = container;
            this.isMethod = isMethod;
            if (isMethod)
            {
                InitializeProperties(new List<PropertyNameAndValue>()
                {
                    new PropertyNameAndValue("length", GetLength(generatedMethod, argumentNames), PropertyAttributes.Configurable),
                    new PropertyNameAndValue("name", name, PropertyAttributes.Configurable),
                });
            }
            else
                InitProperties(name, GetLength(generatedMethod, argumentNames));
        }

        /// <summary>
        /// Creates a new instance of an arrow function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function, plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="lexicalContext"> The execution context of the code that creates the function. </param>
        /// <param name="hasExpressionBody"> <c>true</c> if the body is an expression rather than a block. </param>
        /// <param name="isAsync"> <c>true</c> for an async arrow function. </param>
        internal UserDefinedFunction(ObjectInstance prototype, string name, IList<string> argumentNames, RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ExecutionContext lexicalContext, bool hasExpressionBody, bool isAsync = false)
            : base(prototype)
        {
            this.ArgumentNames = argumentNames = argumentNames ?? generatedMethod.ArgumentNames;
            this.BodyText = bodyText;
            this.generatedMethod = generatedMethod;
            this.body = (FunctionMethodGenerator.FunctionDelegate)this.generatedMethod.GeneratedDelegate;
            this.ParentScope = parentScope;
            this.StrictMode = strictMode;
            this.lexicalContext = lexicalContext ?? throw new ArgumentNullException(nameof(lexicalContext));
            this.hasExpressionBody = hasExpressionBody;
            this.isAsync = isAsync;

            // Arrow functions have no "prototype" property.
            InitializeProperties(new List<PropertyNameAndValue>()
            {
                new PropertyNameAndValue("length", GetLength(generatedMethod, argumentNames), PropertyAttributes.Configurable),
                new PropertyNameAndValue("name", name, PropertyAttributes.Configurable),
            });
        }

        /// <summary>
        /// Initializes the object properties.
        /// </summary>
        /// <param name="name"> The name of the function. </param>
        /// <param name="length"> The expected number of arguments. </param>
        internal UserDefinedFunction(ObjectInstance prototype, string name, IList<string> argumentNames, RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ObjectInstance container, bool isGenerator, bool isAsync)
            : base(prototype)
        {
            this.ArgumentNames = argumentNames = argumentNames ?? generatedMethod.ArgumentNames;
            this.BodyText = bodyText;
            this.generatedMethod = generatedMethod;
            this.body = (FunctionMethodGenerator.FunctionDelegate)this.generatedMethod.GeneratedDelegate;
            this.ParentScope = parentScope;
            this.StrictMode = strictMode;
            this.Container = container;
            this.isGenerator = isGenerator;
            this.isAsync = isAsync;

            InitializeProperties(GetGeneratorOrAsyncProperties(name, GetLength(generatedMethod, argumentNames)));
        }

        /// <summary>
        /// Gets the value of the "length" property of a function.
        /// </summary>
        /// <param name="generatedMethod"> The body of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <returns> The number of parameters before the first one with a default value. </returns>
        private static int GetLength(GeneratedMethod generatedMethod, IList<string> argumentNames)
        {
            return generatedMethod.FunctionLength >= 0 ? generatedMethod.FunctionLength : argumentNames.Count;
        }

        /// <summary>
        /// Gets the properties of a generator, async or async generator function.
        /// </summary>
        /// <param name="name"> The name of the function. </param>
        /// <param name="length"> The expected number of arguments. </param>
        /// <returns> The properties to initialize. </returns>
        private List<PropertyNameAndValue> GetGeneratorOrAsyncProperties(string name, int length)
        {
            // The "prototype" property of a generator function is the prototype of the
            // generator objects it returns; it has no "constructor" property (likewise for async
            // generator functions).  An async function has no "prototype" property.
            var properties = new List<PropertyNameAndValue>()
            {
                new PropertyNameAndValue("length", length, PropertyAttributes.Configurable),
                new PropertyNameAndValue("name", name, PropertyAttributes.Configurable),
            };
            if (this.isGenerator)
                properties.Add(new PropertyNameAndValue("prototype", ObjectInstance.CreateRawObject(this.isAsync ? Engine.AsyncGeneratorPrototype : Engine.GeneratorPrototype), PropertyAttributes.Writable));
            return properties;
        }

        private void InitProperties(string name, int length)
        {
            // Create an object to serve as the instance prototype.
            var instancePrototype = this.Engine.Object.Construct();
            instancePrototype.InitializeProperties(new List<PropertyNameAndValue>
            {
                new PropertyNameAndValue("constructor", this, PropertyAttributes.NonEnumerable)
            });

            // Now add properties to this object.
            InitializeProperties(new List<PropertyNameAndValue>()
            {
                new PropertyNameAndValue("length", length, PropertyAttributes.Configurable),
                new PropertyNameAndValue("name", name, PropertyAttributes.Configurable),
                new PropertyNameAndValue("prototype", instancePrototype, PropertyAttributes.Writable),
            });
        }



        //     PROPERTIES
        //_________________________________________________________________________________________


        /// <summary>
        /// A comma-separated list of arguments.
        /// </summary>
        public string ArgumentsText
        {
            // Computed when first needed (it is only used by toString).
            get => this.argumentsText ??= string.Join(", ", this.ArgumentNames);
            private set => this.argumentsText = value;
        }
        private string argumentsText;

        /// <summary>
        /// Gets a list containing the names of the function arguments, in order of definition.
        /// This list can contain duplicate names.
        /// </summary>
        public IList<string> ArgumentNames
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets a value that indicates whether the function was declared within strict mode code
        /// -or- the function contains a strict mode directive within the function body.
        /// </summary>
        public bool StrictMode
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the scope at the point the function was declared.
        /// </summary>
        internal RuntimeScope ParentScope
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
        /// Gets the body of the method in the form of disassembled IL code.  Will be <c>null</c>
        /// unless <see cref="CompilerOptions.EnableILAnalysis"/> was set to <c>true</c>.
        /// </summary>
        public string DisassembledIL
        {
            get { return this.generatedMethod.DisassembledIL; }
        }

        /// <summary>
        /// Gets a reference to the generated method. For internal use only.
        /// </summary>
        internal GeneratedMethod GeneratedMethod
        {
            get { return generatedMethod; }
        }

        /// <summary>
        /// Gets a reference to the generated method. For internal use only.
        /// </summary>
        internal FunctionMethodGenerator.FunctionDelegate Body
        {
            get { return body; }
        }

        /// <summary>
        /// A reference to the containing class prototype or object literal (or <c>null</c>). Used
        /// by the 'super' property accessor.
        /// </summary>
        internal ObjectInstance Container { get; private set; }

        /// <summary>
        /// Indicates whether this function is a class field initializer or static block, in
        /// which direct eval code cannot use 'arguments'.
        /// </summary>
        internal bool IsClassElementInitializer { get; set; }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Calls this function, passing in the given "this" value and zero or more arguments.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="argumentValues"> An array of argument values to pass to the function. </param>
        /// <returns> The value that was returned from the function. </returns>
        public override object CallLateBound(object thisObject, params object[] argumentValues)
        {
            if (this.lexicalContext != null)
            {
                // Arrow functions ignore the "this" value they are called with.
                var arrowContext = ExecutionContext.CreateArrowFunctionContext(
                    engine: this.Engine,
                    parentScope: this.ParentScope,
                    lexicalContext: this.lexicalContext,
                    executingFunction: this);
                if (this.isAsync)
                    return AsyncFunctionDriver.Start(arrowContext, this.body, argumentValues);
                return this.body(arrowContext, argumentValues) ?? Undefined.Value;
            }

            if (this.isGenerator)
                return this.isAsync ? CallAsyncGenerator(thisObject, argumentValues) : CallGenerator(thisObject, argumentValues);

            var context = ExecutionContext.CreateFunctionContext(
                engine: this.Engine,
                parentScope: this.ParentScope,
                thisValue: thisObject,
                executingFunction: this);
            if (this.isAsync)
                return AsyncFunctionDriver.Start(context, this.body, argumentValues);
            return this.body(context, argumentValues) ?? Undefined.Value;
        }

        /// <summary>
        /// Creates an object, using this function as the constructor.
        /// </summary>
        /// <param name="newTarget"> The value of 'new.target'. </param>
        /// <param name="argumentValues"> An array of argument values. </param>
        /// <returns> The object that was created. </returns>
        public override ObjectInstance ConstructLateBound(FunctionInstance newTarget, params object[] argumentValues)
        {
            // Arrow functions, generator functions and async functions cannot be used as
            // constructors.
            if (!IsConstructor)
                throw new JavaScriptException(ErrorType.TypeError, $"{this.Name} is not a constructor.");

            // Create a new object and set the prototype to the instance prototype of the function.
            var newObject = ObjectInstance.CreateRawObject(newTarget.InstancePrototype);

            // Run the function, with the new object as the "this" keyword.
            var context = ExecutionContext.CreateConstructContext(
                engine: this.Engine,
                parentScope: this.ParentScope,
                thisValue: newObject,
                executingFunction: this,
                newTarget: newTarget,
                functionContainer: null);
            var result = this.body(context, argumentValues);

            // Return the result of the function if it is an object.
            if (result is ObjectInstance)
                return (ObjectInstance)result;

            // Otherwise, return the new object.
            return newObject;
        }

        /// <summary>
        /// Returns a string representing this object.
        /// </summary>
        /// <returns> A string representing this object. </returns>
        /// <summary>
        /// Calls a generator function: binds the arguments, then returns a generator object
        /// that is suspended at the start of the function body.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="argumentValues"> An array of argument values to pass to the function. </param>
        /// <returns> The generator object. </returns>
        private GeneratorInstance CallGenerator(object thisObject, object[] argumentValues)
        {
            var context = ExecutionContext.CreateFunctionContext(
                engine: this.Engine,
                parentScope: this.ParentScope,
                thisValue: thisObject,
                executingFunction: this);
            context.Frame = new SuspendableFrame();

            // Run the function up to the start of the body.
            this.body(context, argumentValues);

            var prototype = this.GetPropertyValue("prototype") as ObjectInstance ?? this.Engine.GeneratorPrototype;
            return new GeneratorInstance(prototype, context, this.body, argumentValues);
        }

        /// <summary>
        /// Calls an async generator function: binds the arguments, then returns an async
        /// generator object that is suspended at the start of the function body.
        /// </summary>
        /// <param name="thisObject"> The value of the "this" keyword within the function. </param>
        /// <param name="argumentValues"> An array of argument values to pass to the function. </param>
        /// <returns> The async generator object. </returns>
        private AsyncGeneratorInstance CallAsyncGenerator(object thisObject, object[] argumentValues)
        {
            var context = ExecutionContext.CreateFunctionContext(
                engine: this.Engine,
                parentScope: this.ParentScope,
                thisValue: thisObject,
                executingFunction: this);
            context.Frame = new SuspendableFrame();

            // Run the function up to the start of the body.
            this.body(context, argumentValues);

            var prototype = this.GetPropertyValue("prototype") as ObjectInstance ?? this.Engine.AsyncGeneratorPrototype;
            return new AsyncGeneratorInstance(prototype, context, this.body, argumentValues);
        }

        public override string ToString()
        {
            // The source text of the function, if it is known.
            if (this.generatedMethod.SourceText != null)
                return this.generatedMethod.SourceText;

            var prefix = this.isAsync ? "async " : string.Empty;
            if (this.lexicalContext != null)
                return this.hasExpressionBody ?
                    string.Format("{0}({1}) => {2}", prefix, this.ArgumentsText, this.BodyText) :
                    string.Format("{0}({1}) => {{{2}}}", prefix, this.ArgumentsText, this.BodyText);
            return string.Format(this.isGenerator ? "{0}function* {1}({2}) {{\n{3}\n}}" : "{0}function {1}({2}) {{\n{3}\n}}", prefix, this.Name, this.ArgumentsText, this.BodyText);
        }

        /// <summary>
        /// Indicates whether the 'new' operator can be used on this function: <c>false</c> for
        /// arrow functions, generator functions and async functions.
        /// </summary>
        public override bool IsConstructor
        {
            get { return this.lexicalContext == null && !this.isGenerator && !this.isAsync && !this.isMethod; }
        }
    }
}
