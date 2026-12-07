using Jurassic.Library;
using System;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents the runtime state needed to run JS code.
    /// </summary>
    internal class ExecutionContext
    {
        object thisValue;

        /// <summary>
        /// Creates an execution context for code running in an eval() scope.
        /// </summary>
        /// <param name="engine"> A script engine. </param>
        /// <param name="parentScope"> The scope that was active when eval() was called. </param>
        /// <param name="thisValue"> The value of the 'this' keyword. </param>
        /// <returns> A new execution context instance. </returns>
        internal static ExecutionContext CreateGlobalOrEvalContext(ScriptEngine engine, RuntimeScope parentScope, object thisValue)
        {
            if (thisValue == null)
                throw new ArgumentNullException(nameof(thisValue));
            return new ExecutionContext(engine, parentScope, BindingStatus.Initialized, thisValue, null, null, null);
        }

        /// <summary>
        /// Creates an execution context for code running as a result of a function call.
        /// </summary>
        /// <param name="engine"> A script engine. </param>
        /// <param name="parentScope"> The scope that was active when the function was declared
        /// (NOT when it was called). </param>
        /// <param name="thisValue"> The value of the 'this' keyword. </param>
        /// <param name="executingFunction"> The function that is being called. </param>
        /// <returns> A new execution context instance. </returns>
        internal static ExecutionContext CreateFunctionContext(ScriptEngine engine, RuntimeScope parentScope, object thisValue, UserDefinedFunction executingFunction)
        {
            if (thisValue == null)
                throw new ArgumentNullException(nameof(thisValue));
            if (executingFunction == null)
                throw new ArgumentNullException(nameof(executingFunction));
            return new ExecutionContext(engine, parentScope, BindingStatus.Initialized, thisValue, executingFunction, null, executingFunction.Container);
        }

        /// <summary>
        /// Creates an execution context for code running as a result of the new operator.
        /// </summary>
        /// <param name="engine"> A script engine. </param>
        /// <param name="parentScope"> The scope that was active when the class was declared. </param>
        /// <param name="thisValue"> The value of the 'this' keyword. </param>
        /// <param name="executingFunction"> A reference to the function that is being executed. </param>
        /// <param name="newTarget"> The target of the new operator. </param>
        /// <param name="functionContainer"> A reference to the object literal or class prototype
        /// the executing function was defined within. Used by the 'super' keyword. </param>
        /// <returns> A new execution context instance. </returns>
        internal static ExecutionContext CreateConstructContext(ScriptEngine engine, RuntimeScope parentScope, object thisValue, UserDefinedFunction executingFunction, FunctionInstance newTarget, ObjectInstance functionContainer)
        {
            return new ExecutionContext(engine, parentScope, BindingStatus.Initialized, thisValue, executingFunction, newTarget, functionContainer);
        }

        /// <summary>
        /// Creates an execution context for code running as a result of the new operator. The
        /// 'this' value is unavailable.
        /// </summary>
        /// <param name="engine"> A script engine. </param>
        /// <param name="parentScope"> The scope that was active when the class was declared. </param>
        /// <param name="executingFunction"> A reference to the function that is being executed. </param>
        /// <param name="newTarget"> The target of the new operator. </param>
        /// <param name="functionContainer"> A reference to the object literal or class prototype
        /// the executing function was defined within. Used by the 'super' keyword. </param>
        /// <returns> A new execution context instance. </returns>
        internal static ExecutionContext CreateDerivedContext(ScriptEngine engine, RuntimeScope parentScope, UserDefinedFunction executingFunction, FunctionInstance newTarget, ObjectInstance functionContainer)
        {
            return new ExecutionContext(engine, parentScope, BindingStatus.Uninitialized, null, executingFunction, newTarget, functionContainer)
            {
                IsDerivedConstructor = true
            };
        }

        /// <summary>
        /// Creates an execution context for direct eval code. The 'this' value, 'super' and
        /// 'new.target' come from the code that called eval().
        /// </summary>
        /// <param name="engine"> A script engine. </param>
        /// <param name="parentScope"> The scope that was active when eval() was called. </param>
        /// <param name="callerContext"> The execution context of the code that called eval(). </param>
        /// <returns> A new execution context instance. </returns>
        internal static ExecutionContext CreateDirectEvalContext(ScriptEngine engine, RuntimeScope parentScope, ExecutionContext callerContext)
        {
            if (callerContext == null)
                throw new ArgumentNullException(nameof(callerContext));
            return new ExecutionContext(engine, parentScope, BindingStatus.Lexical, null, null, callerContext.NewTarget, callerContext.FunctionContainer)
            {
                lexicalContext = callerContext
            };
        }

        /// <summary>
        /// Gets the execution context that provides the 'this' value: the context of the
        /// enclosing non-arrow function (or the global code), for arrow functions and direct
        /// eval code.
        /// </summary>
        internal ExecutionContext ThisContext
        {
            get
            {
                var context = this;
                while (context.ThisBindingStatus == BindingStatus.Lexical)
                    context = context.lexicalContext;
                return context;
            }
        }

        /// <summary>
        /// Indicates whether this is the context of a derived class constructor.
        /// </summary>
        internal bool IsDerivedConstructor { get; private set; }

        /// <summary>
        /// Creates an execution context for a call to an arrow function. The 'this' value,
        /// 'super' and 'new.target' come from the code that created the function.
        /// </summary>
        /// <param name="engine"> A script engine. </param>
        /// <param name="parentScope"> The scope that was active when the function was declared. </param>
        /// <param name="lexicalContext"> The execution context of the code that created the function. </param>
        /// <param name="executingFunction"> A reference to the function that is being executed. </param>
        /// <returns> A new execution context instance. </returns>
        internal static ExecutionContext CreateArrowFunctionContext(ScriptEngine engine, RuntimeScope parentScope, ExecutionContext lexicalContext, UserDefinedFunction executingFunction)
        {
            if (lexicalContext == null)
                throw new ArgumentNullException(nameof(lexicalContext));
            return new ExecutionContext(engine, parentScope, BindingStatus.Lexical, null, executingFunction, lexicalContext.NewTarget, lexicalContext.FunctionContainer)
            {
                lexicalContext = lexicalContext
            };
        }

        // For arrow functions: the execution context that provides the 'this' value.
        private ExecutionContext lexicalContext;

        private ExecutionContext(ScriptEngine engine, RuntimeScope parentScope,
            BindingStatus thisBindingStatus, object thisValue,
            UserDefinedFunction executingFunction, FunctionInstance newTarget,
            ObjectInstance functionContainer)
        {
            this.Engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.ParentScope = parentScope;
            this.ThisBindingStatus = thisBindingStatus;
            this.thisValue = thisValue;
            this.ExecutingFunction = executingFunction;
            this.NewTarget = newTarget;
            this.FunctionContainer = functionContainer;
        }

        /// <summary>
        /// A reference to the script engine.
        /// </summary>
        public ScriptEngine Engine { get; private set; }

        /// <summary>
        /// The scope that was active when this execution context was declared. Can be <c>null</c>.
        /// </summary>
        public RuntimeScope ParentScope { get; private set; }

        /// <summary>
        /// Represents the state of the 'this' value.
        /// </summary>
        public enum BindingStatus
        {
            /// <summary>
            /// A 'this' value is available, although it may be null or undefined.
            /// </summary>
            Initialized,

            /// <summary>
            /// 'this' is unavailable because execution is in a derived class constructor and
            /// super() has not yet been called.
            /// </summary>
            Uninitialized,

            /// <summary>
            /// This is an ArrowFunction and does not have a local this value.
            /// </summary>
            Lexical,
        }

        /// <summary>
        /// Indicates the status of the 'this' value.
        /// </summary>
        public BindingStatus ThisBindingStatus { get; private set; }

        /// <summary>
        /// The value of the 'this' keyword.
        /// </summary>
        public object ThisValue
        {
            get
            {
                if (ThisBindingStatus == BindingStatus.Lexical)
                    return lexicalContext.ThisValue;
                if (ThisBindingStatus == BindingStatus.Uninitialized)
                    throw new JavaScriptException(ErrorType.ReferenceError, "Must call super constructor in derived class before accessing 'this'.");
                return thisValue;
            }
        }

        /// <summary>
        /// Converts <see cref="ThisValue"/> to an object. If <c>this</c> is null or undefined,
        /// then it will be set to the global object.
        /// </summary>
        public void ConvertThisToObject()
        {
            if (ThisBindingStatus == BindingStatus.Lexical)
                return;
            if (thisValue is ObjectInstance)
                return;
            if (thisValue == Null.Value || thisValue == Undefined.Value)
                thisValue = Engine.Global;
            else
                thisValue = TypeConverter.ToObject(Engine, thisValue);
        }

        /// <summary>
        /// The value of the 'super' keyword, or <c>null</c> if it is not available.
        /// </summary>
        public ObjectInstance SuperValue
        {
            get
            {
                // An arrow function uses the home object of the enclosing function.
                if (ThisBindingStatus == BindingStatus.Lexical)
                    return lexicalContext.SuperValue;

                // A super property reference gets the 'this' value first, which throws in a
                // derived constructor before super() is called.
                if (ThisBindingStatus == BindingStatus.Uninitialized)
                    throw new JavaScriptException(ErrorType.ReferenceError, "Must call super constructor in derived class before accessing 'this'.");
                return (HomeObject ?? FunctionContainer)?.Prototype;
            }
        }

        /// <summary>
        /// The base of a super property reference: <see cref="SuperValue"/>, or null if the
        /// home object has no prototype (accessing a property of it throws a TypeError).
        /// </summary>
        internal object SuperBase
        {
            get { return (object)SuperValue ?? Null.Value; }
        }

        /// <summary>
        /// Gets or sets the object whose prototype "super.x" refers to, if it is not the function
        /// container: the prototype object of a class, for its constructor.
        /// </summary>
        internal ObjectInstance HomeObject { get; set; }

        /// <summary>
        /// Corresponds to a super(...argumentValues) call.
        /// </summary>
        /// <param name="argumentValues"> The parameter values to pass to the base class. </param>
        /// <returns> The initialised object instance. </returns>
        public ObjectInstance CallSuperClass(object[] argumentValues)
        {
            // In an arrow function, super() initializes the 'this' value of the enclosing constructor.
            if (ThisBindingStatus == BindingStatus.Lexical)
                return lexicalContext.CallSuperClass(argumentValues);

            if (FunctionContainer.Prototype is FunctionInstance super)
            {
                // Call the base class constructor.  Calling super() twice calls it twice, then
                // throws.
                var result = super.ConstructLateBound(NewTarget, argumentValues);
                if (ThisBindingStatus != BindingStatus.Uninitialized)
                    throw new JavaScriptException(ErrorType.ReferenceError, "Super constructor may only be called once.");
                ThisBindingStatus = BindingStatus.Initialized;
                thisValue = result;

                // The fields of the derived class are defined once the base class has created
                // the object.
                if (FunctionContainer is ClassFunction classFunction)
                    classFunction.InitializeInstanceElements(result);
                return result;
            }
            else
                throw new JavaScriptException(ErrorType.TypeError, $"Super constructor {FunctionContainer.Prototype} of {ExecutingFunction.Name} is not a constructor.");
        }

        /// <summary>
        /// A reference to the executing function. Will be <c>null</c> if running in a global or
        /// eval context.
        /// </summary>
        public UserDefinedFunction ExecutingFunction { get; private set; }

        /// <summary>
        /// If this context was created by the 'new' operator, contains the target of the new
        /// operator. This value can be accessed by JS using the 'new.target' expression.
        /// </summary>
        public FunctionInstance NewTarget { get; private set; }

        /// <summary>
        /// For suspendable functions (generators), the state that is kept between calls to the
        /// generated method; <c>null</c> otherwise.
        /// </summary>
        public SuspendableFrame Frame { get; internal set; }

        /// <summary>
        /// For the body of a module: the module record.  <c>null</c> for every other context.
        /// </summary>
        internal ModuleRecord Module { get; set; }

        /// <summary>
        /// Contains a reference to the object literal or class prototype the executing function
        /// was defined within. Used by the 'super' keyword.
        /// </summary>
        public ObjectInstance FunctionContainer { get; private set; }

        /// <summary>
        /// The same as <see cref="NewTarget"/> except that it returns <see cref="Undefined.Value"/>
        /// instead of <c>null</c> if no new.target value is available.
        /// </summary>
        public object NewTargetObject
        {
            get { return (object)NewTarget ?? Undefined.Value; }
        }

        /// <summary>
        /// Creates a new instance of the 'arguments' object.
        /// </summary>
        /// <param name="functionScope"> The top-level scope for the function. </param>
        /// <param name="arguments"> The argument values that were passed to the function. </param>
        /// <returns> A new instance of the 'arguments' object. </returns>
        public ArgumentsInstance CreateArgumentsInstance(RuntimeScope functionScope, object[] arguments)
        {
            return new ArgumentsInstance(Engine.Object.InstancePrototype, ExecutingFunction, functionScope, arguments);
        }

        /// <summary>
        /// Creates a new instance of the 'arguments' object for a function whose parameter list
        /// is not simple (it has default values, a rest parameter or a destructuring pattern):
        /// the items are not connected to the parameter variables.
        /// </summary>
        /// <param name="functionScope"> The top-level scope for the function. </param>
        /// <param name="arguments"> The argument values that were passed to the function. </param>
        /// <returns> A new instance of the 'arguments' object. </returns>
        internal ArgumentsInstance CreateUnmappedArgumentsInstance(RuntimeScope functionScope, object[] arguments)
        {
            return new ArgumentsInstance(Engine.Object.InstancePrototype, ExecutingFunction, functionScope, arguments, mapped: false);
        }

        /// <summary>
        /// Creates a new RuntimeScope instance, which is used for passing captured variables
        /// between methods.
        /// </summary>
        /// <param name="parent"> The parent scope, or <c>null</c> to use the ParentScope from this
        /// execution context. </param>
        /// <param name="scopeType"></param>
        /// <param name="varNames"></param>
        /// <param name="letNames"></param>
        /// <param name="constNames"></param>
        /// <returns> A new RuntimeScope instance. </returns>
        public RuntimeScope CreateRuntimeScope(RuntimeScope parent, ScopeType scopeType, string[] varNames, string[] letNames, string[] constNames)
        {
            return CreateRuntimeScope(parent, scopeType, varNames, letNames, constNames, null);
        }

        /// <summary>
        /// Creates a new RuntimeScope instance, which is used for passing captured variables
        /// between methods.
        /// </summary>
        /// <param name="parent"> The parent scope, or <c>null</c> to use the ParentScope from this
        /// execution context. </param>
        /// <param name="scopeType"></param>
        /// <param name="varNames"></param>
        /// <param name="letNames"></param>
        /// <param name="constNames"></param>
        /// <param name="functionNames"> The names in <paramref name="varNames"/> that are
        /// declared by function declarations (global and eval code only), or <c>null</c>. </param>
        /// <returns> A new RuntimeScope instance. </returns>
        internal RuntimeScope CreateRuntimeScope(RuntimeScope parent, ScopeType scopeType, string[] varNames, string[] letNames, string[] constNames, string[] functionNames)
        {
            parent = parent ?? ParentScope;

            // The declarations of a script go into the global scope, which is shared by all the
            // scripts run by the engine.
            if (scopeType == ScopeType.Global && parent != null && parent == Engine.GlobalScope)
                return parent.DeclareGlobalBindings(varNames, letNames, constNames, functionNames);
            return new RuntimeScope(Engine, parent, scopeType, varNames, letNames, constNames, functionNames);
        }

        /// <summary>
        /// Creates a new RuntimeScope instance for a function or block scope of compiled code,
        /// with the bindings of the given layout.
        /// </summary>
        /// <param name="parent"> The parent scope, or <c>null</c> to use the ParentScope from this
        /// execution context. </param>
        /// <param name="layout"> The bindings declared by the code of the scope. </param>
        /// <returns> A new RuntimeScope instance. </returns>
        internal RuntimeScope CreateRuntimeScope(RuntimeScope parent, RuntimeScope.Layout layout)
        {
            return new RuntimeScope(Engine, parent ?? ParentScope, layout);
        }
    }
}
