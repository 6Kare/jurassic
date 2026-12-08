using Jurassic.Library;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Jurassic.Compiler
{
    /// <summary>
    /// A place for storing captured variable values at runtime.
    /// 
    /// So this JS code:
    /// 
    /// function f() {
    ///   let a = 1;
    ///   {
    ///     let a = 2;
    ///     (function g() {
    ///       a = 3;
    ///     })();
    ///     console.log(a); // Logs 3.
    ///   }
    /// }
    /// 
    /// Translates to something like this (in C#):
    /// 
    /// object f(ExecutionContext executionContext, object[] arguments)
    /// {
    ///   var scope1 = executionContext.CreateRuntimeScope(null);
    ///   var scope2 = executionContext.CreateRuntimeScope(scope1);
    ///   var g = ReflectionHelpers.CreateFunction(..., scope2, ...)
    ///   scope1.SetValue("a", 1);
    ///   scope2.SetValue("a", 2);
    ///   g.Call()
    ///   ((FunctionInstance)TypeConverter.ToObject(scope2.GetValue("console"))["log"]).Call(scope2.GetValue("a"));
    /// }
    /// 
    /// object g(ExecutionContext executionContext, object[] arguments)
    /// {
    ///   executionContext.ParentScope.SetValue("a", 3);
    /// }
    /// 
    /// The with(...) statement is handled specially:
    /// 
    /// function f() {
    ///   with (Math) {
    ///     console.log(E); // Logs 2.718281828459045.
    ///   }
    /// }
    /// 
    /// C# translation:
    /// 
    /// object f(ExecutionContext executionContext, object[] arguments)
    /// {
    ///   var scope1 = executionContext.CreateRuntimeScope(null);
    ///   var scope2 = executionContext.CreateRuntimeScope(scope1);
    ///   scope2.BindTo(scope1.GetValue("Math"));
    ///   ((FunctionInstance)TypeConverter.ToObject(scope2.GetValue("console"))["log"]).Call(scope2.GetValue("E"));
    /// }
    /// </summary>
    public sealed class RuntimeScope
    {
        [Flags]
        internal enum LocalFlags
        {
            Deletable = 1,
            ReadOnly = 2,
            // The name of a function expression: assignments are ignored (TypeError in strict
            // mode).
            FunctionName = 4,
            // A let, const or class binding (or a function declared in a block): a var
            // declaration of the same name in eval code is a SyntaxError.
            Lexical = 8,
            // An import binding of a module (an indirect binding): the value is an
            // ImportBinding that refers to the binding of the exporting module.
            Import = 16,
        }

        /// <summary>
        /// The target of an import binding: a binding in the environment of another module.
        /// </summary>
        private sealed class ImportBinding
        {
            public ModuleRecord Module;
            public string BindingName;

            /// <summary>
            /// Gets the current value of the target binding (a ReferenceError if it is not
            /// initialized yet).
            /// </summary>
            public object GetValue(string variableName, int lineNumber, string sourcePath)
            {
                var environment = this.Module.Environment;
                if (environment != null && environment.values != null &&
                    environment.values.TryGetValue(this.BindingName, out var target) && target.Value != null)
                    return target.Value;
                throw new JavaScriptException(ErrorType.ReferenceError, $"Cannot access '{variableName}' before initialization.", lineNumber, sourcePath);
            }
        }

        internal struct LocalValue
        {
            public LocalFlags Flags;

            public object Value;

            public override string ToString()
            {
                return Value == null ? string.Empty : Value.ToString();
            }
        }

        /// <summary>
        /// The bindings declared by a function or block scope of compiled code: their names, in
        /// the order of the slots of the RuntimeScope instances created for the scope, and their
        /// initial state.  Created once, when the code is generated, and shared by every
        /// instance (and every engine).
        /// </summary>
        internal sealed class Layout
        {
            internal readonly ScopeType ScopeType;
            internal readonly string[] Names;
            internal readonly Dictionary<string, int> Indices;
            internal readonly LocalValue[] InitialValues;

            /// <summary>
            /// Creates a layout.
            /// </summary>
            /// <param name="scopeType"> The type of the scope. </param>
            /// <param name="varNames"> The var names, first in the slots. </param>
            /// <param name="letNames"> The let and class names, after the var names. </param>
            /// <param name="constNames"> The const names, last in the slots. </param>
            /// <param name="functionNames"> The name binding of a function expression (immutable), or <c>null</c>. </param>
            /// <param name="varRedeclarableNames"> The names a var declaration in eval code may
            /// redeclare (simple catch parameters, Annex B.3.4), or <c>null</c>. </param>
            internal Layout(ScopeType scopeType, string[] varNames, string[] letNames, string[] constNames,
                string[] functionNames, string[] varRedeclarableNames)
            {
                this.ScopeType = scopeType;
                var names = new List<string>();
                var initialValues = new List<LocalValue>();
                foreach (var name in varNames ?? Array.Empty<string>())
                {
                    names.Add(name);
                    initialValues.Add(new LocalValue { Value = Undefined.Value });
                }
                foreach (var name in letNames ?? Array.Empty<string>())
                {
                    names.Add(name);
                    initialValues.Add(new LocalValue { Flags = LocalFlags.Lexical });
                }
                foreach (var name in constNames ?? Array.Empty<string>())
                {
                    names.Add(name);
                    initialValues.Add(new LocalValue { Flags = LocalFlags.ReadOnly | LocalFlags.Lexical });
                }
                this.Names = names.ToArray();
                this.InitialValues = initialValues.ToArray();
                this.Indices = new Dictionary<string, int>(this.Names.Length);
                for (int i = 0; i < this.Names.Length; i++)
                    this.Indices[this.Names[i]] = i;
                foreach (var name in functionNames ?? Array.Empty<string>())
                    this.InitialValues[this.Indices[name]].Flags |= LocalFlags.FunctionName;
                foreach (var name in varRedeclarableNames ?? Array.Empty<string>())
                    this.InitialValues[this.Indices[name]].Flags &= ~LocalFlags.Lexical;
            }

            /// <summary>
            /// Gets the index of the slot of the given name, or -1.
            /// </summary>
            internal int IndexOf(string name)
            {
                return this.Indices.TryGetValue(name, out int index) ? index : -1;
            }
        }

        // The bindings declared by the code of the scope (see Layout), or null.
        private Layout layout;
        private LocalValue[] slots;

        // The other bindings (global, module and with scopes, and those created at runtime, such
        // as the var bindings of eval code), or null.
        private Dictionary<string, LocalValue> values;

        /// <summary>
        /// Indicates whether the scope may have bindings of its own.
        /// </summary>
        private bool HasLocals
        {
            get { return this.slots != null || this.values != null; }
        }

        /// <summary>
        /// Returns a reference to the binding of this scope with the given name, or a null
        /// reference (see <see cref="Unsafe.IsNullRef"/>).  The reference is valid until a
        /// binding is added to or removed from the scope.
        /// </summary>
        private ref LocalValue FindLocal(string name)
        {
            if (this.layout != null && this.layout.Indices.TryGetValue(name, out int index))
                return ref this.slots[index];
            if (this.values != null)
                return ref CollectionsMarshal.GetValueRefOrNullRef(this.values, name);
            return ref Unsafe.NullRef<LocalValue>();
        }

        // For the global scope: the names of the let, const and class bindings (and imports) in
        // values, as a set shared by engines (see GlobalLexicalNames).
        private GlobalLexicalNames lexicalNames = GlobalLexicalNames.Empty;

        /// <summary>
        /// Adds a binding to values, and updates lexicalNames for the global scope.
        /// </summary>
        private void SetLexicalValue(string name, LocalValue value)
        {
            if (this.values == null)
                this.values = new Dictionary<string, LocalValue>();
            if (this.ScopeType == ScopeType.Global && !this.values.ContainsKey(name))
                this.lexicalNames = this.lexicalNames.Add(name);
            this.values[name] = value;
        }

        /// <summary>
        /// Gets the global scope of the given engine (the global environment): the global object,
        /// plus the let, const and class bindings declared by the scripts the engine has run.
        /// Every call for the same engine returns the same instance.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <returns> The global RuntimeScope instance of the engine. </returns>
        public static RuntimeScope CreateGlobalScope(ScriptEngine engine)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            return engine.GlobalScope ??= new RuntimeScope(engine);
        }

        private RuntimeScope(ScriptEngine engine)
        {
            this.Engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.Parent = null;
            this.ScopeType = ScopeType.Global;
            this.ScopeObject = engine.Global;
        }

        /// <summary>
        /// Creates a new RuntimeScope instance.
        /// </summary>
        /// <param name="engine"> The script engine this scope is associated with. </param>
        /// <param name="parent"> The parent scope, or <c>null</c> if this is the root scope. </param>
        /// <param name="scopeType"></param>
        /// <param name="varNames"></param>
        /// <param name="letNames"></param>
        /// <param name="constNames"></param>
        /// <param name="functionNames"> The names in <paramref name="varNames"/> that are
        /// declared by function declarations, or <c>null</c>. </param>
        internal RuntimeScope(ScriptEngine engine, RuntimeScope parent, ScopeType scopeType,
            string[] varNames, string[] letNames, string[] constNames, string[] functionNames = null)
        {
            this.Engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.Parent = parent;
            this.ScopeType = scopeType;
            if (varNames != null && scopeType != ScopeType.TopLevelFunction && scopeType != ScopeType.EvalStrict)
            {
                // The var names of non-strict eval code go into the variable environment: the
                // nearest function, strict eval or global scope (with() scopes are skipped).
                var varEnv = parent;
                while (varEnv != null && varEnv.ScopeType != ScopeType.TopLevelFunction &&
                    varEnv.ScopeType != ScopeType.EvalStrict && varEnv.Parent != null)
                    varEnv = varEnv.Parent;
                if (varEnv != null)
                {
                    // EvalDeclarationInstantiation: a var name must not conflict with a lexical
                    // declaration between the eval code and the variable environment.
                    if (scopeType == ScopeType.Eval)
                    {
                        for (var scope = parent; scope != null; scope = scope.Parent)
                        {
                            if (scope.ScopeObject == null || scope.ScopeType == ScopeType.Global)
                            {
                                if (scope.HasLocals && !(scope.ScopeType == ScopeType.Global && Engine.AllowGlobalLexicalRedeclaration))
                                {
                                    foreach (var name in varNames)
                                    {
                                        ref var existing = ref scope.FindLocal(name);
                                        if (!Unsafe.IsNullRef(ref existing) &&
                                            (scope.ScopeType == ScopeType.Global || existing.Flags.HasFlag(LocalFlags.Lexical)))
                                            throw new JavaScriptException(ErrorType.SyntaxError, $"Identifier '{name}' has already been declared.");
                                    }
                                }
                            }
                            if (scope == varEnv)
                                break;
                        }
                    }

                    if (varEnv.ScopeObject == null)
                    {
                        if (varEnv.values == null)
                            varEnv.values = new Dictionary<string, LocalValue>();
                        foreach (var name in varNames)
                            if (Unsafe.IsNullRef(ref varEnv.FindLocal(name)))
                                varEnv.values[name] = new LocalValue { Value = Undefined.Value, Flags = LocalFlags.Deletable };
                    }
                    else
                        varEnv.DeclareGlobalVarBindings(varNames, functionNames, configurable: scopeType == ScopeType.Eval);
                    varNames = null;
                }
            }
            if (varNames != null || letNames != null || constNames != null)
            {
                values = new Dictionary<string, LocalValue>(
                    (varNames != null ? varNames.Length : 0) +
                    (letNames != null ? letNames.Length : 0) +
                    (constNames != null ? constNames.Length : 0));
            }
            if (varNames != null)
            {
                foreach (string variableName in varNames)
                    values[variableName] = new LocalValue { Value = Undefined.Value };
            }
            if (letNames != null)
            {
                foreach (string variableName in letNames)
                    values[variableName] = new LocalValue { Flags = LocalFlags.Lexical };
            }
            if (constNames != null)
            {
                foreach (string variableName in constNames)
                    values[variableName] = new LocalValue { Flags = LocalFlags.ReadOnly | LocalFlags.Lexical };
            }
        }

        /// <summary>
        /// Creates a new RuntimeScope instance for a function or block scope of compiled code.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="parent"> The parent scope. </param>
        /// <param name="layout"> The bindings declared by the code of the scope. </param>
        internal RuntimeScope(ScriptEngine engine, RuntimeScope parent, Layout layout)
        {
            this.Engine = engine;
            this.Parent = parent;
            this.ScopeType = layout.ScopeType;
            this.layout = layout;
            this.slots = (LocalValue[])layout.InitialValues.Clone();
        }

        /// <summary>
        /// Declares var and function names as properties of the global object (the var part of
        /// GlobalDeclarationInstantiation and EvalDeclarationInstantiation).  Throws a TypeError,
        /// before anything is declared, if one of the names cannot be declared.
        /// </summary>
        /// <param name="varNames"> The var and function names. </param>
        /// <param name="functionNames"> The names declared by function declarations, or
        /// <c>null</c>. </param>
        /// <param name="configurable"> <c>true</c> for eval code (the properties can be deleted). </param>
        private void DeclareGlobalVarBindings(string[] varNames, string[] functionNames, bool configurable)
        {
            var global = ScopeObject;
            if (functionNames != null)
            {
                // CanDeclareGlobalFunction.
                foreach (var name in functionNames)
                {
                    var existing = global.GetOwnPropertyDescriptor(name);
                    bool definable = existing.Exists ?
                        existing.IsConfigurable || (!existing.IsAccessor && existing.IsWritable && existing.IsEnumerable) :
                        global.IsExtensible;
                    if (!definable)
                        throw new JavaScriptException(ErrorType.TypeError, $"Cannot declare global function '{name}'.");
                }
            }
            foreach (var name in varNames)
            {
                // CanDeclareGlobalVar.
                if (functionNames != null && Array.IndexOf(functionNames, name) >= 0)
                    continue;
                if (!global.IsExtensible && !global.GetOwnPropertyDescriptor(name).Exists)
                    throw new JavaScriptException(ErrorType.TypeError, $"Cannot declare global variable '{name}'.");
            }

            var attributes = PropertyAttributes.Enumerable | PropertyAttributes.Writable;
            if (configurable)
                attributes |= PropertyAttributes.Configurable;
            if (functionNames != null)
            {
                // CreateGlobalFunctionBinding (the function is assigned later).
                foreach (var name in functionNames)
                {
                    var existing = global.GetOwnPropertyDescriptor(name);
                    if (!existing.Exists || existing.IsConfigurable)
                        global.DefineProperty(name, new PropertyDescriptor(Undefined.Value, attributes), throwOnError: true);
                }
            }
            foreach (var name in varNames)
                global.InitializeMissingProperty(name, attributes);
        }

        /// <summary>
        /// Declares the bindings of a script in this global scope (GlobalDeclarationInstantiation):
        /// var and function names become properties of the global object, let, const and class
        /// names become (uninitialized) bindings of this scope, so that later scripts see them.
        /// Nothing is declared if one of the names cannot be.
        /// </summary>
        /// <param name="varNames"> The var and function names, or <c>null</c>. </param>
        /// <param name="letNames"> The let and class names, or <c>null</c>. </param>
        /// <param name="constNames"> The const names, or <c>null</c>. </param>
        /// <param name="functionNames"> The names in <paramref name="varNames"/> that are
        /// declared by function declarations, or <c>null</c>. </param>
        /// <returns> This scope. </returns>
        internal RuntimeScope DeclareGlobalBindings(string[] varNames, string[] letNames, string[] constNames, string[] functionNames = null)
        {
            // Check every name first.
            bool allowRedeclaration = Engine.AllowGlobalLexicalRedeclaration;
            CheckGlobalLexicalNames(letNames, allowRedeclaration);
            CheckGlobalLexicalNames(constNames, allowRedeclaration);
            if (varNames != null && values != null && !allowRedeclaration)
            {
                foreach (var name in varNames)
                    if (values.ContainsKey(name))
                        throw new JavaScriptException(ErrorType.SyntaxError, $"Identifier '{name}' has already been declared.");
            }

            // Create the bindings.
            if (varNames != null)
            {
                // A var replaces a let, const or class binding of an earlier script if
                // AllowGlobalLexicalRedeclaration is set.
                foreach (var name in varNames)
                {
                    if (values != null && values.Remove(name))
                        lexicalNames = GlobalLexicalNames.CreateUnshared();
                }
                DeclareGlobalVarBindings(varNames, functionNames, configurable: false);
            }
            if (letNames != null || constNames != null)
            {
                if (letNames != null)
                {
                    foreach (var name in letNames)
                        SetLexicalValue(name, new LocalValue { Flags = LocalFlags.Lexical });
                }
                if (constNames != null)
                {
                    foreach (var name in constNames)
                        SetLexicalValue(name, new LocalValue { Flags = LocalFlags.ReadOnly | LocalFlags.Lexical });
                }
            }
            return this;
        }

        /// <summary>
        /// Throws a SyntaxError if a let, const or class name cannot be declared in this global
        /// scope: it is already a let, const or class binding, or a non-configurable property of
        /// the global object (such as a global var or <c>undefined</c>). If
        /// <paramref name="allowRedeclaration"/> is set, only a non-configurable, read-only
        /// property (<c>undefined</c>, <c>NaN</c>, <c>Infinity</c>) is an error.
        /// </summary>
        /// <param name="names"> The names to check, or <c>null</c>. </param>
        /// <param name="allowRedeclaration"> The value of
        /// <see cref="ScriptEngine.AllowGlobalLexicalRedeclaration"/>. </param>
        private void CheckGlobalLexicalNames(string[] names, bool allowRedeclaration)
        {
            if (names == null)
                return;
            foreach (var name in names)
            {
                if (values != null && values.ContainsKey(name) && !allowRedeclaration)
                    throw new JavaScriptException(ErrorType.SyntaxError, $"Identifier '{name}' has already been declared.");
                var descriptor = ScopeObject.GetOwnPropertyDescriptor(name);
                if (descriptor.Exists && !descriptor.IsConfigurable && (!allowRedeclaration || !descriptor.IsWritable))
                    throw new JavaScriptException(ErrorType.SyntaxError, $"Identifier '{name}' has already been declared.");
            }
        }

        /// <summary>
        /// The current execution context.
        /// </summary>
        public ScriptEngine Engine { get; private set; }

        /// <summary>
        /// A reference to the parent scope. If a variable cannot be found in this scope then the
        /// parent scope can be checked instead.
        /// </summary>
        public RuntimeScope Parent { get; private set; }

        /// <summary>
        /// Gets the type of scope, e.g. global, function, eval, with, etc.
        /// </summary>
        public ScopeType ScopeType { get; private set; }

        /// <summary>
        /// Gets the object that stores the values of the variables in the scope, if any. Can be <c>null</c>.
        /// </summary>
        public ObjectInstance ScopeObject { get; private set; }

        /// <summary>
        /// For the environment of a module: the module record.  <c>null</c> for every other
        /// scope.
        /// </summary>
        internal ModuleRecord Module { get; set; }

        /// <summary>
        /// Finds the module whose code created this scope or an enclosing one, or <c>null</c>
        /// if the scope is not inside a module.
        /// </summary>
        internal ModuleRecord FindModule()
        {
            for (var scope = this; scope != null; scope = scope.Parent)
                if (scope.Module != null)
                    return scope.Module;
            return null;
        }

        /// <summary>
        /// Creates an import binding (CreateImportBinding): reading the name reads the binding
        /// <paramref name="bindingName"/> of <paramref name="module"/>.  Assigning to it is a
        /// TypeError.
        /// </summary>
        internal void CreateImportBinding(string name, ModuleRecord module, string bindingName)
        {
            SetLexicalValue(name, new LocalValue
            {
                Value = new ImportBinding { Module = module, BindingName = bindingName },
                Flags = LocalFlags.Import | LocalFlags.ReadOnly | LocalFlags.Lexical,
            });
        }

        /// <summary>
        /// Creates an initialized immutable binding (e.g. the namespace object of
        /// "import * as ns").
        /// </summary>
        internal void CreateImmutableBinding(string name, object value)
        {
            SetLexicalValue(name, new LocalValue { Value = value, Flags = LocalFlags.ReadOnly | LocalFlags.Lexical });
        }

        /// <summary>
        /// Gets the value of a binding declared in this scope, following import bindings.
        /// </summary>
        /// <param name="name"> The name of the binding. </param>
        /// <param name="value"> The value, or <c>null</c> if the binding is not initialized. </param>
        /// <returns> <c>false</c> if the scope has no such binding. </returns>
        internal bool TryGetLocalBindingValue(string name, out object value)
        {
            value = null;
            ref var localValue = ref FindLocal(name);
            if (Unsafe.IsNullRef(ref localValue))
                return false;
            if ((localValue.Flags & LocalFlags.Import) != 0)
            {
                var binding = (ImportBinding)localValue.Value;
                var environment = binding.Module.Environment;
                if (environment != null)
                    environment.TryGetLocalBindingValue(binding.BindingName, out value);
                return true;
            }
            value = localValue.Value;
            return true;
        }

        /// <summary>
        /// Determines the 'this' value passed to a function when the function call is of the form
        /// simple_func(). This is normally 'undefined' but can be some other value inside a with()
        /// statement.
        /// </summary>
        public object ImplicitThis
        {
            get
            {
                var scope = this;
                while (scope.Parent != null)
                {
                    if (scope.ScopeObject != null)
                        return scope.ScopeObject;
                    scope = scope.Parent;
                }
                return Undefined.Value;
            }
        }

        /// <summary>
        /// Binds the scope to a scope object. This is used by the 'with' statement.
        /// </summary>
        /// <param name="scopeObject"> The object to use. </param>
        public void With(object scopeObject)
        {
            if (scopeObject == null)
                throw new ArgumentNullException(nameof(scopeObject));
            ScopeObject = TypeConverter.ToObject(Engine, scopeObject);
        }

        /// <summary>
        /// Returns the value of the given variable. An error is thrown if the variable doesn't
        /// exist.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was accessed. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <returns> The value of the given variable. </returns>
        public object GetValue(string variableName, int lineNumber, string sourcePath)
        {
            object result = GetValueCore(variableName, lineNumber, sourcePath);
            if (result == null)
                throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
            return result;
        }

        /// <summary>
        /// Returns the value of the given variable. Returns <see cref="Undefined.Value"/> if the
        /// variable doesn't exist.
        /// </summary>
        /// <param name="variableName"></param>
        /// <param name="lineNumber"> The line number in the source file the variable was accessed. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <returns> The value of the given variable, or <see cref="Undefined.Value"/> if the
        /// variable doesn't exist. </returns>
        public object GetValueNoThrow(string variableName, int lineNumber, string sourcePath)
        {
            return GetValueCore(variableName, lineNumber, sourcePath) ?? Undefined.Value;
        }

        /// <summary>
        /// Returns the value of the given variable, using strict mode behaviour: an error is
        /// thrown if the variable doesn't exist, or if the property of a with() object that held
        /// it was deleted after the name was resolved.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was accessed. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <returns> The value of the given variable. </returns>
        public object GetValueStrict(string variableName, int lineNumber, string sourcePath)
        {
            object result = GetValueCore(variableName, lineNumber, sourcePath, strictMode: true);
            if (result == null)
                throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
            return result;
        }

        /// <summary>
        /// Finds the scope that holds the binding of the given name (ResolveBinding), so that the
        /// value can later be read and written in that scope even if the code in between
        /// creates or deletes bindings.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <returns> The scope that holds the binding, or <c>null</c> if the name is
        /// unresolvable. </returns>
        // Not inlined: it is called from generated code (see GetGlobalValue).
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public RuntimeScope ResolveBinding(string variableName)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));
            var scope = this;
            do
            {
                if (scope.HasLocals && !Unsafe.IsNullRef(ref scope.FindLocal(variableName)))
                    return scope;
                if (scope.ScopeObject != null && scope.ScopeObject.HasProperty(variableName))
                {
                    if (scope.ScopeType != ScopeType.With)
                        return scope;

                    // The [Symbol.unscopables] value contains a list of properties that should be
                    // excluded from with() environment bindings.
                    var unscopables = scope.ScopeObject.GetPropertyValue(Symbol.Unscopables) as ObjectInstance;
                    if (unscopables == null || !TypeConverter.ToBoolean(unscopables[variableName]))
                        return scope;
                }
                scope = scope.Parent;
            } while (scope != null);
            return null;
        }

        /// <summary>
        /// Returns the value of a binding found by <see cref="ResolveBinding"/> (GetValue of a
        /// resolved reference).
        /// </summary>
        /// <param name="binding"> The scope that holds the binding, or <c>null</c> if the name is
        /// unresolvable. </param>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="strictMode"> Indicates whether the code is strict mode code. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was accessed. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <returns> The value of the variable. </returns>
        // Not inlined: it is called from generated code (see GetGlobalValue).
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static object GetBindingValue(RuntimeScope binding, string variableName, bool strictMode, int lineNumber, string sourcePath)
        {
            if (binding == null)
                throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
            ref var localValue = ref binding.FindLocal(variableName);
            if (!Unsafe.IsNullRef(ref localValue))
            {
                if (localValue.Value == null)
                    throw new JavaScriptException(ErrorType.ReferenceError, $"Cannot access '{variableName}' before initialization.", lineNumber, sourcePath);
                if ((localValue.Flags & LocalFlags.Import) != 0)
                    return ((ImportBinding)localValue.Value).GetValue(variableName, lineNumber, sourcePath);
                return localValue.Value;
            }
            // The binding may have been deleted after the name was resolved.  The object of a
            // with() statement is checked with HasProperty (observable with a proxy); for the
            // global object, a missing value is enough.
            object result = null;
            if (binding.ScopeObject != null && (binding.ScopeType != ScopeType.With || binding.ScopeObject.HasProperty(variableName)))
                result = binding.ScopeObject.GetPropertyValue(variableName);
            if (result == null)
            {
                if (strictMode)
                    throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
                return Undefined.Value;
            }
            return result;
        }

        /// <summary>
        /// Sets the value of a binding found by <see cref="ResolveBinding"/> (PutValue of a
        /// resolved reference).
        /// </summary>
        /// <param name="binding"> The scope that holds the binding, or <c>null</c> if the name is
        /// unresolvable. </param>
        /// <param name="scope"> The scope the name was resolved in. </param>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="value"> The new value of the variable. </param>
        /// <param name="strictMode"> Indicates whether the code is strict mode code. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was set. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        // Not inlined: it is called from generated code (see GetGlobalValue).
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void SetBindingValue(RuntimeScope binding, RuntimeScope scope, string variableName, object value, bool strictMode, int lineNumber, string sourcePath)
        {
            if (value == null)
                value = Undefined.Value;
            if (binding == null)
            {
                // An unresolvable name: strict mode code throws, otherwise a property of the
                // global object is created.
                if (strictMode)
                    throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
                while (scope.Parent != null)
                    scope = scope.Parent;
                scope.ScopeObject.SetPropertyValue(variableName, value, throwOnError: false);
                return;
            }
            if (!Unsafe.IsNullRef(ref binding.FindLocal(variableName)))
            {
                binding.SetValueCore(variableName, value, strictMode, lineNumber, sourcePath);
                return;
            }
            if (binding.ScopeObject == null)
            {
                // A deletable binding (declared by eval) was deleted: create it again.
                if (strictMode)
                    throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
                (binding.values ??= new Dictionary<string, LocalValue>())[variableName] = new LocalValue { Value = value, Flags = LocalFlags.Deletable };
                return;
            }
            // The object of a with() statement is checked again (the property may have been
            // deleted); the global object only in strict mode code.
            if (strictMode || binding.ScopeType == ScopeType.With)
            {
                bool stillExists = binding.ScopeObject.HasProperty(variableName);
                if (!stillExists && strictMode)
                    throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
            }
            binding.ScopeObject.SetPropertyValue(variableName, value, throwOnError: strictMode);
        }

        //     SLOTS
        //_________________________________________________________________________________________

        // The code generated for a name declared by an enclosing function or block scope of
        // compiled code (see Scope.TryGetSlotAccess) calls these methods with the number of
        // scopes between the current scope and the scope of the binding, and the index of the
        // binding in the layout of that scope.  If the scope found is not the expected one (the
        // name in its layout differs), the name is looked up as usual.

        /// <summary>
        /// Returns the scope <paramref name="hops"/> levels above the given scope, if it has the
        /// binding <paramref name="name"/> at <paramref name="index"/>; <c>null</c> otherwise.
        /// </summary>
        private static RuntimeScope FindSlotScope(RuntimeScope scope, int hops, int index, string name)
        {
            for (; hops > 0 && scope != null; hops--)
                scope = scope.Parent;
            if (scope != null && scope.layout != null && (uint)index < (uint)scope.slots.Length && scope.layout.Names[index] == name)
                return scope;
            return null;
        }

        /// <summary>
        /// Returns the value of a binding declared by compiled code.
        /// </summary>
        /// <param name="scope"> The current scope. </param>
        /// <param name="hops"> The number of scopes between the current scope and the scope of the binding. </param>
        /// <param name="index"> The index of the binding in the scope. </param>
        /// <param name="name"> The name of the binding. </param>
        /// <param name="strictMode"> Indicates whether the code is strict mode code. </param>
        /// <param name="lineNumber"> The line number in the source file. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <returns> The value of the binding. </returns>
        internal static object GetSlotValue(RuntimeScope scope, int hops, int index, string name, bool strictMode, int lineNumber, string sourcePath)
        {
            var binding = FindSlotScope(scope, hops, index, name);
            if (binding == null)
                return strictMode ? scope.GetValueStrict(name, lineNumber, sourcePath) : scope.GetValue(name, lineNumber, sourcePath);
            var value = binding.slots[index].Value;
            if (value == null)
                throw new JavaScriptException(ErrorType.ReferenceError, $"Cannot access '{name}' before initialization.", lineNumber, sourcePath);
            return value;
        }

        /// <summary>
        /// Sets the value of a binding declared by compiled code (an assignment).
        /// </summary>
        /// <param name="scope"> The current scope. </param>
        /// <param name="hops"> The number of scopes between the current scope and the scope of the binding. </param>
        /// <param name="index"> The index of the binding in the scope. </param>
        /// <param name="name"> The name of the binding. </param>
        /// <param name="value"> The new value. </param>
        /// <param name="strictMode"> Indicates whether the code is strict mode code. </param>
        /// <param name="lineNumber"> The line number in the source file. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        internal static void SetSlotValue(RuntimeScope scope, int hops, int index, string name, object value, bool strictMode, int lineNumber, string sourcePath)
        {
            var binding = FindSlotScope(scope, hops, index, name);
            if (binding == null)
            {
                scope.SetValueCore(name, value, strictMode, lineNumber, sourcePath);
                return;
            }
            ref var slot = ref binding.slots[index];
            if (slot.Flags != 0)
            {
                if (slot.Value == null)
                    throw new JavaScriptException(ErrorType.ReferenceError, $"Cannot access '{name}' before initialization.", lineNumber, sourcePath);
                if ((slot.Flags & LocalFlags.ReadOnly) != 0)
                    throw new JavaScriptException(ErrorType.TypeError, $"Illegal assignment to constant variable '{name}'.", lineNumber, sourcePath);
                if ((slot.Flags & LocalFlags.FunctionName) != 0)
                {
                    if (strictMode)
                        throw new JavaScriptException(ErrorType.TypeError, $"Illegal assignment to constant variable '{name}'.", lineNumber, sourcePath);
                    return;
                }
            }
            slot.Value = value ?? Undefined.Value;
        }

        /// <summary>
        /// Initializes a binding declared by compiled code (the declaration of a let, const or
        /// class binding, or the initialization of a var binding).
        /// </summary>
        /// <param name="scope"> The current scope. </param>
        /// <param name="hops"> The number of scopes between the current scope and the scope of the binding. </param>
        /// <param name="index"> The index of the binding in the scope. </param>
        /// <param name="name"> The name of the binding. </param>
        /// <param name="value"> The initial value. </param>
        /// <param name="lineNumber"> The line number in the source file. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        internal static void InitializeSlotValue(RuntimeScope scope, int hops, int index, string name, object value, int lineNumber, string sourcePath)
        {
            var binding = FindSlotScope(scope, hops, index, name);
            if (binding == null)
            {
                scope.InitializeValue(name, value, lineNumber, sourcePath);
                return;
            }
            binding.slots[index].Value = value ?? Undefined.Value;
        }

        //     GLOBAL VARIABLE SITES
        //_________________________________________________________________________________________

        // The code generated for a name that always refers to the global environment (see
        // Scope.IsGlobalName) calls these methods with the cache of its site.  The fast paths
        // apply when the name is not a global let, const or class binding (checked with the
        // set of those names) and the property of the global object is where it was the
        // last time; otherwise the general methods are used, and the cache is updated.

        /// <summary>
        /// Returns the value of a global variable (GetValue of an unresolved reference).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="site"> The cache of the site. </param>
        /// <param name="throwIfUnresolvable"> <c>true</c> to throw a ReferenceError if the name
        /// is unresolvable, <c>false</c> to return undefined. </param>
        /// <param name="lineNumber"> The line number in the source file. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <returns> The value of the variable. </returns>
        // Not inlined: generated code is often run once, and inlining the fast path into every
        // generated method makes compiling it much slower.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static object GetGlobalValue(ScriptEngine engine, GlobalVariableReference site, bool throwIfUnresolvable, int lineNumber, string sourcePath)
        {
            var global = engine.GlobalScope;
            if (global != null && site.IsNotLexical(global.lexicalNames) &&
                global.ScopeObject.TryGetCachedPropertyValue(site.Property, out object value))
                return value;
            return GetGlobalValueSlow(engine, site, throwIfUnresolvable, lineNumber, sourcePath);
        }

        private static object GetGlobalValueSlow(ScriptEngine engine, GlobalVariableReference site, bool throwIfUnresolvable, int lineNumber, string sourcePath)
        {
            var global = CreateGlobalScope(engine);
            if (global.values == null || !global.values.ContainsKey(site.Name))
            {
                site.SetNotLexical(global.lexicalNames);
                object value = global.ScopeObject.GetPropertyValueSlow(site.Property);
                if (value != null)
                    return value;
            }
            return throwIfUnresolvable ? global.GetValue(site.Name, lineNumber, sourcePath) : global.GetValueNoThrow(site.Name, lineNumber, sourcePath);
        }

        /// <summary>
        /// Finds the scope that holds the binding of a global variable (see
        /// <see cref="ResolveBinding"/>): the global scope, or <c>null</c> if the name is
        /// unresolvable.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="site"> The cache of the site. </param>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static RuntimeScope ResolveGlobalBinding(ScriptEngine engine, GlobalVariableReference site)
        {
            var global = engine.GlobalScope;
            if (global != null && site.IsNotLexical(global.lexicalNames) &&
                global.ScopeObject.HasCachedProperty(site.Property))
                return global;
            return CreateGlobalScope(engine).ResolveBinding(site.Name);
        }

        /// <summary>
        /// Returns the value of a global variable resolved by <see cref="ResolveGlobalBinding"/>
        /// (see <see cref="GetBindingValue"/>).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static object GetGlobalBindingValue(RuntimeScope binding, ScriptEngine engine, GlobalVariableReference site, bool strictMode, int lineNumber, string sourcePath)
        {
            var global = engine.GlobalScope;
            if (binding != null && binding == global)
            {
                var lexicalNames = global.lexicalNames;
                if (site.IsNotLexical(lexicalNames) && global.ScopeObject.TryGetCachedPropertyValue(site.Property, out object value))
                    return value;
                if (global.values == null || !global.values.ContainsKey(site.Name))
                {
                    site.SetNotLexical(lexicalNames);
                    value = global.ScopeObject.GetPropertyValueSlow(site.Property);
                    if (value != null)
                        return value;
                }
            }
            return GetBindingValue(binding, site.Name, strictMode, lineNumber, sourcePath);
        }

        /// <summary>
        /// Sets the value of a global variable resolved by <see cref="ResolveGlobalBinding"/>
        /// (see <see cref="SetBindingValue"/>).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void SetGlobalBindingValue(RuntimeScope binding, ScriptEngine engine, GlobalVariableReference site, object value, bool strictMode, int lineNumber, string sourcePath)
        {
            var global = engine.GlobalScope;
            if (binding != null && binding == global && site.IsNotLexical(global.lexicalNames) &&
                global.ScopeObject.TrySetCachedPropertyValue(site.Property, value))
                return;
            global = CreateGlobalScope(engine);
            SetBindingValue(binding, global, site.Name, value, strictMode, lineNumber, sourcePath);

            // Cache where the property is, for the next time.
            if (global.values == null || !global.values.ContainsKey(site.Name))
            {
                site.SetNotLexical(global.lexicalNames);
                global.ScopeObject.CacheWritableOwnProperty(site.Property);
            }
        }

        /// <summary>
        /// Returns the 'this' value of a call of the form simple_func(), given the scope that
        /// holds the binding of the function name: the object of a with() statement, otherwise
        /// undefined.
        /// </summary>
        /// <param name="binding"> The scope that holds the binding, or <c>null</c>. </param>
        /// <returns> The 'this' value. </returns>
        // Not inlined: it is called from generated code (see GetGlobalValue).
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static object GetImplicitThis(RuntimeScope binding)
        {
            if (binding != null && binding.ScopeType == ScopeType.With && binding.ScopeObject != null)
                return binding.ScopeObject;
            return Undefined.Value;
        }

        /// <summary>
        /// Determines whether a class body that encloses this scope declares the given private
        /// name (used to check the private names in direct eval code).
        /// </summary>
        /// <param name="name"> The private name, including the '#'. </param>
        /// <returns> <c>true</c> if the private name is declared. </returns>
        internal bool HasPrivateName(string name)
        {
            for (var scope = this; scope != null; scope = scope.Parent)
            {
                if (scope.HasLocals && !Unsafe.IsNullRef(ref scope.FindLocal(name)))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Returns the value of the given variable. Returns <c>null</c> if the variable doesn't
        /// exist.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was accessed. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <returns> The value of the given variable, or <c>null</c> if the variable doesn't exist
        /// in the scope. </returns>
        private object GetValueCore(string variableName, int lineNumber, string sourcePath, bool strictMode = false)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));
            var scope = this;
            do
            {
                ref var localValue = ref scope.FindLocal(variableName);
                if (!Unsafe.IsNullRef(ref localValue))
                {
                    if (localValue.Value == null)
                        throw new JavaScriptException(ErrorType.ReferenceError, $"Cannot access '{variableName}' before initialization.", lineNumber, sourcePath);
                    if ((localValue.Flags & LocalFlags.Import) != 0)
                        return ((ImportBinding)localValue.Value).GetValue(variableName, lineNumber, sourcePath);
                    return localValue.Value;
                }
                if (scope.ScopeObject != null)
                {
                    // Special case with() scopes.
                    if (scope.ScopeType == ScopeType.With)
                    {
                        // First, check the property exists.
                        if (scope.ScopeObject.HasProperty(variableName))
                        {
                            // The [Symbol.unscopables] value contains a list of properties that
                            // should be excluded from with() environment bindings.
                            var unscopables = scope.ScopeObject.GetPropertyValue(Symbol.Unscopables) as ObjectInstance;
                            if (unscopables == null || !TypeConverter.ToBoolean(unscopables[variableName]))
                            {
                                // The property may have been deleted by the unscopables getter.
                                if (!scope.ScopeObject.HasProperty(variableName))
                                {
                                    if (strictMode)
                                        throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
                                    return Undefined.Value;
                                }

                                // Return the property value, or undefined if the property doesn't exist.
                                return scope.ScopeObject.GetPropertyValue(variableName) ?? Undefined.Value;
                            }
                        }
                    }
                    else
                    {
                        // Global scope.
                        var result = scope.ScopeObject.GetPropertyValue(variableName);
                        if (result != null)
                            return result;
                    }
                }
                scope = scope.Parent;
            } while (scope != null);
            return null;
        }

        /// <summary>
        /// Sets the value of the given variable.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="value"> The new value of the variable. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was set. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        public void SetValue(string variableName, object value, int lineNumber, string sourcePath)
        {
            SetValueCore(variableName, value, strictMode: false, lineNumber, sourcePath);
        }

        /// <summary>
        /// Sets the value of the given variable, using strict mode behaviour.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="value"> The new value of the variable. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was set. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        public void SetValueStrict(string variableName, object value, int lineNumber, string sourcePath)
        {
            SetValueCore(variableName, value, strictMode: true, lineNumber, sourcePath);
        }

        /// <summary>
        /// Marks the given variable of this scope as the (immutable) name binding of a function
        /// expression.
        /// </summary>
        /// <param name="variableName"> The name of the function. </param>
        internal void MarkFunctionNameBinding(string variableName)
        {
            ref var localValue = ref FindLocal(variableName);
            if (!Unsafe.IsNullRef(ref localValue))
                localValue.Flags |= LocalFlags.FunctionName;
        }

        /// <summary>
        /// Indicates that a var declaration in eval code may redeclare the given binding (a
        /// simple catch parameter, Annex B.3.4).
        /// </summary>
        /// <param name="variableName"> The name of the binding. </param>
        internal void MarkVarRedeclarableBinding(string variableName)
        {
            ref var localValue = ref FindLocal(variableName);
            if (!Unsafe.IsNullRef(ref localValue))
                localValue.Flags &= ~LocalFlags.Lexical;
        }

        /// <summary>
        /// Creates a copy of this scope with the same variables and values, for the next
        /// iteration of a for loop that declares let variables (CreatePerIterationEnvironment).
        /// </summary>
        /// <returns> A new scope. </returns>
        internal RuntimeScope CreatePerIterationCopy()
        {
            var copy = (RuntimeScope)MemberwiseClone();
            if (this.slots != null)
                copy.slots = (LocalValue[])this.slots.Clone();
            if (this.values != null)
                copy.values = new Dictionary<string, LocalValue>(this.values);
            return copy;
        }

        /// <summary>
        /// Creates a copy of this scope in which the let and const bindings are not initialized,
        /// for the next iteration of a for-in or for-of loop (the bindings of the loop head).
        /// </summary>
        /// <returns> A new scope. </returns>
        internal RuntimeScope CreateUninitializedCopy()
        {
            var copy = (RuntimeScope)MemberwiseClone();
            if (this.slots != null)
            {
                copy.slots = (LocalValue[])this.slots.Clone();
                for (int i = 0; i < copy.slots.Length; i++)
                {
                    if ((copy.slots[i].Flags & LocalFlags.Lexical) != 0)
                        copy.slots[i].Value = null;
                }
            }
            if (this.values != null)
            {
                copy.values = new Dictionary<string, LocalValue>(this.values.Count);
                foreach (var nameAndValue in this.values)
                {
                    var value = nameAndValue.Value;
                    if (value.Flags.HasFlag(LocalFlags.Lexical))
                        value.Value = null;
                    copy.values[nameAndValue.Key] = value;
                }
            }
            return copy;
        }

        /// <summary>
        /// Initializes the given variable (the declaration of a let, const or class binding).
        /// Unlike <see cref="SetValue"/>, a binding that is not initialized yet or that is
        /// constant can be set.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="value"> The initial value of the variable. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was set. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        internal void InitializeValue(string variableName, object value, int lineNumber, string sourcePath)
        {
            SetValueCore(variableName, value, strictMode: false, lineNumber, sourcePath, initialize: true);
        }

        /// <summary>
        /// Sets the value of the given variable.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        /// <param name="value"> The new value of the variable. </param>
        /// <param name="strictMode"> Indicates whether to use strict mode behaviour when setting
        /// the variable. </param>
        /// <param name="lineNumber"> The line number in the source file the variable was set. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <param name="initialize"> <c>true</c> to initialize a let, const or class binding;
        /// <c>false</c> for an assignment, which throws if the binding is not initialized yet
        /// or is constant. </param>
        private void SetValueCore(string variableName, object value, bool strictMode, int lineNumber, string sourcePath, bool initialize = false)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));
            // Native functions can return null for undefined (e.g. getOwnPropertyDescriptor).  A
            // null value in the scope means the binding is uninitialized, so store undefined.
            if (value == null)
                value = Undefined.Value;
            var scope = this;
            do
            {
                ref var localValue = ref scope.FindLocal(variableName);
                if (!Unsafe.IsNullRef(ref localValue))
                {
                    if (!initialize)
                    {
                        if (localValue.Value == null)
                            throw new JavaScriptException(ErrorType.ReferenceError, $"Cannot access '{variableName}' before initialization.", lineNumber, sourcePath);
                        if (localValue.Flags.HasFlag(LocalFlags.ReadOnly))
                            throw new JavaScriptException(ErrorType.TypeError, $"Illegal assignment to constant variable '{variableName}'.", lineNumber, sourcePath);
                        if (localValue.Flags.HasFlag(LocalFlags.FunctionName))
                        {
                            if (strictMode)
                                throw new JavaScriptException(ErrorType.TypeError, $"Illegal assignment to constant variable '{variableName}'.", lineNumber, sourcePath);
                            return;
                        }
                    }
                    localValue.Value = value;
                    return;
                }
                if (scope.ScopeObject != null)
                {
                    // If there's no parent and the property doesn't exist, set it anyway.
                    if (!strictMode && scope.Parent == null)
                    {
                        scope.ScopeObject[variableName] = value;
                        return;
                    }

                    // If the scope was created by a with() statement.
                    if (scope.ScopeType == ScopeType.With)
                    {
                        // The [Symbol.unscopables] value contains a list of properties that
                        // should be excluded from with() environment bindings.
                        var unscopables = scope.ScopeObject.GetPropertyValue(Symbol.Unscopables) as ObjectInstance;
                        if (unscopables != null && TypeConverter.ToBoolean(unscopables[variableName]))
                        {
                            scope = scope.Parent;
                            continue;
                        }
                    }

                    // Only set the value if it exists.
                    scope.ScopeObject.SetPropertyValueIfExists(variableName, value, scope.ScopeObject, throwOnError: strictMode, out bool exists);
                    if (exists)
                        return;
                    
                    // Strict mode: throw an exception if the variable is undefined.
                    if (scope.Parent == null)
                        throw new JavaScriptException(ErrorType.ReferenceError, $"{variableName} is not defined.", lineNumber, sourcePath);
                }
                scope = scope.Parent;
            } while (scope != null);
            throw new InvalidOperationException("Expected scope with ScopeObject at root of chain.");
        }

        /// <summary>
        /// Deletes the variable from the scope.
        /// </summary>
        /// <param name="variableName"> The name of the variable. </param>
        public bool Delete(string variableName)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));

            // Deleting an unresolvable reference succeeds.  A with() object only has a binding
            // for the properties it has (that are not unscopable).
            var binding = ResolveBinding(variableName);
            if (binding == null)
                return true;
            ref var localValue = ref binding.FindLocal(variableName);
            if (!Unsafe.IsNullRef(ref localValue))
            {
                // Only the bindings created at runtime (in values) can be deletable.
                if (localValue.Flags.HasFlag(LocalFlags.Deletable))
                {
                    binding.values.Remove(variableName);
                    return true;
                }
                return false;
            }
            return binding.ScopeObject.Delete(variableName, false);
        }
    }
}