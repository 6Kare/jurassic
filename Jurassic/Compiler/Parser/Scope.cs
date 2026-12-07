using System;
using System.Collections.Generic;
using System.Linq;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents an enclosing context where variables are uniquely defined.
    /// </summary>
    public sealed class Scope
    {
        private ScopeType Type { get; set; }

        // A dictionary containing the variables declared in this scope.
        private Dictionary<string, DeclaredVariable> variables;

        /// <summary>
        /// Represents a variable declared in a scope.
        /// </summary>
        internal class DeclaredVariable
        {
            // The scope the variable was declared in.
            public Scope Scope;

            // The index of the variable (in the order it was added).
            public int Index;

            // The index of the variable in the slots of the RuntimeScope of the scope (see
            // RuntimeScope.Layout), or -1.
            public int SlotIndex = -1;

            // The keyword that was used to declare the variable (var, let or const).
            public KeywordToken Keyword;

            // The name of the variable.
            public string Name;

            // The storage container for the variable.
            public ILLocalVariable Store;

            // The statically-determined storage type for the variable.
            public PrimitiveType Type = PrimitiveType.Any;

            // Indicates the variable is the name of a function expression, inside the function:
            // an immutable binding (assigning to it throws in strict mode code and is ignored
            // otherwise), unless a parameter or var declaration redeclares it.
            public bool IsFunctionName;

            // Indicates the variable is the implicit "arguments" binding of a function (not a
            // parameter or a declaration in the function body).
            public bool IsImplicitArguments;

            // Set by the capture analysis: the variable is used by a nested function (so it must
            // be stored in the RuntimeScope), or is used at all.
            public bool IsCaptured;
            public bool IsReferenced;
        }

        // The scopes whose parent (or, for a function scope, lexical parent) is this scope.
        private List<Scope> childScopes;

        // The names used in this scope (by name expressions created by the parser).
        private List<string> references;

        // For the root scope: whether the capture analysis was done.
        private bool captureAnalysisDone;

        // The functions declared in this scope, which are initialized when the scope is entered.
        private Dictionary<string, FunctionExpression> hoistedFunctions;

        // The var names declared only by functions declared in a block (Annex B.3.3).
        private HashSet<string> blockFunctionOnlyNames;

        // For a var scope: the block scopes that declare functions which may also have a var
        // binding in this scope (Annex B.3.3), by name.
        private Dictionary<string, List<Scope>> annexBFunctionBlocks;

        /// <summary>
        /// The kind of a lexical declaration, for the redeclaration checks of the parser.
        /// </summary>
        internal enum LexicalDeclarationKind
        {
            /// <summary> A let, const or class declaration, a generator or async function
            /// declaration in a block, or a catch parameter that is a pattern. </summary>
            Other,

            /// <summary> A plain function declaration in a block. </summary>
            PlainFunction,

            /// <summary> A catch parameter that is a name. </summary>
            SimpleCatchParameter,
        }

        // The names lexically declared in this scope, and the var names declared in this scope
        // or in a block inside it.  Only used by the parser, to detect conflicting declarations.
        private Dictionary<string, LexicalDeclarationKind> lexicalDeclarations;
        private HashSet<string> varDeclaredNames;

        // For the var scope of a function body that is separate from the scope of the
        // parameters (because there are parameter expressions): the
        // names bound by the parameters.  Null for every other scope.
        private HashSet<string> bodyParameterNames;

        // For the var scope of a function body: the names that a function declared in a block
        // does not bind in the var scope (Annex B.3.3): the parameter names and "arguments".
        private HashSet<string> annexBExcludedNames;

        // The names whose body var binding is initialized with the value of the parameter (or
        // arguments object) of the same name, when the body scope is entered.
        private List<string> parameterCopies;

        /// <summary>
        /// Records a lexical declaration (let, const, class, a function declaration in a block or
        /// a catch parameter) in this scope.
        /// </summary>
        /// <param name="name"> The declared name. </param>
        /// <param name="kind"> The kind of declaration. </param>
        /// <param name="strictMode"> <c>true</c> if the declaration is strict mode code. </param>
        /// <returns> <c>false</c> if the name conflicts with another declaration in the scope. </returns>
        internal bool TryDeclareLexicalName(string name, LexicalDeclarationKind kind, bool strictMode)
        {
            if (this.varDeclaredNames != null && this.varDeclaredNames.Contains(name))
                return false;
            if (this.lexicalDeclarations != null && this.lexicalDeclarations.TryGetValue(name, out var existingKind))
            {
                // Outside strict mode, a block can declare a plain function twice (Annex B.3.3.4).
                if (kind != LexicalDeclarationKind.PlainFunction || existingKind != LexicalDeclarationKind.PlainFunction || strictMode)
                    return false;
            }
            if (this.lexicalDeclarations == null)
                this.lexicalDeclarations = new Dictionary<string, LexicalDeclarationKind>();
            this.lexicalDeclarations[name] = kind;
            return true;
        }

        /// <summary>
        /// Records a var declaration (or a function declaration that is not in a block) in this
        /// scope and in the scopes it is hoisted through.
        /// </summary>
        /// <param name="name"> The declared name. </param>
        /// <returns> <c>false</c> if the name conflicts with a lexical declaration. </returns>
        internal bool TryDeclareVarName(string name)
        {
            for (var scope = this; scope != null; scope = scope.ParentScope)
            {
                // A var declaration can redeclare a catch parameter that is a name (Annex B.3.5).
                if (scope.lexicalDeclarations != null && scope.lexicalDeclarations.TryGetValue(name, out var kind) &&
                    kind != LexicalDeclarationKind.SimpleCatchParameter)
                    return false;
                if (scope.varDeclaredNames == null)
                    scope.varDeclaredNames = new HashSet<string>();
                scope.varDeclaredNames.Add(name);
                if ((scope.Type != ScopeType.Block || scope.bodyParameterNames != null) && scope.Type != ScopeType.With)
                    break;
            }
            return true;
        }

        /// <summary>
        /// Returns <c>true</c> if the given name is lexically declared (by let, const, class or a
        /// function declaration in a block) in this scope.
        /// </summary>
        /// <param name="name"> The name. </param>
        internal bool HasLexicalDeclaration(string name)
        {
            return this.lexicalDeclarations != null && this.lexicalDeclarations.ContainsKey(name);
        }

        /// <summary>
        /// Determines whether the name is declared in this scope by a var declaration (also in
        /// a nested block) or a lexical declaration.  Only used by the parser.
        /// </summary>
        /// <param name="name"> The name to check. </param>
        /// <returns> <c>true</c> if the name is declared. </returns>
        internal bool HasVarOrLexicalDeclaration(string name)
        {
            return HasLexicalDeclaration(name) || (this.varDeclaredNames != null && this.varDeclaredNames.Contains(name));
        }

        /// <summary>
        /// Set on the root scope of a compilation if its code may contain a direct eval call
        /// (the identifier "eval" is used): the names of the code may then be declared at
        /// runtime in any of its function scopes.
        /// </summary>
        internal bool MayHaveDirectEval { get; set; }

        /// <summary>
        /// Indicates whether the source code of this scope (including nested scopes and
        /// functions) may contain a direct eval call, which can use any of its variables.
        /// </summary>
        internal bool ContainsDirectEval { get; private set; }

        /// <summary>
        /// Records that the source code of this scope may contain a direct eval call: marks this
        /// scope and the scopes enclosing it.
        /// </summary>
        internal void MarkDirectEval()
        {
            for (var scope = this; scope != null && !scope.ContainsDirectEval; scope = scope.EnclosingScope)
                scope.ContainsDirectEval = true;
        }

        /// <summary>
        /// For the scope of a function (which has no parent scope: a function is compiled on its
        /// own), the scope in which the function is defined in the same source code, if it is
        /// known; <c>null</c> otherwise (e.g. for the Function constructor).
        /// </summary>
        internal Scope LexicalParentScope
        {
            get { return this.lexicalParentScope; }
            set
            {
                this.lexicalParentScope = value;
                value?.AddChildScope(this);
            }
        }
        private Scope lexicalParentScope;

        private void AddChildScope(Scope scope)
        {
            (this.childScopes ??= new List<Scope>()).Add(scope);
        }

        /// <summary>
        /// Records that the given name is used in this scope, for the capture analysis.  Called
        /// for the names in the source code (not for the names used by generated code, which are
        /// always in the same function as their declaration).
        /// </summary>
        /// <param name="name"> The name. </param>
        internal void RecordReference(string name)
        {
            (this.references ??= new List<string>()).Add(name);
        }

        /// <summary>
        /// Finds, for every name used in the source code this scope belongs to, the variable it
        /// refers to, and marks the variables used by nested functions as captured.  Done once,
        /// before any code is generated, when the whole source code has been parsed.
        /// </summary>
        private void EnsureCaptureAnalysis()
        {
            var root = GetRootScope();
            if (root.captureAnalysisDone)
                return;
            root.captureAnalysisDone = true;
            var pending = new Stack<Scope>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                var scope = pending.Pop();
                if (scope.references != null)
                {
                    foreach (var name in scope.references)
                    {
                        bool crossedFunction = false;
                        for (var declaring = scope; declaring != null; )
                        {
                            if (declaring.variables.TryGetValue(name, out var variable))
                            {
                                variable.IsReferenced = true;
                                if (crossedFunction)
                                    variable.IsCaptured = true;
                                break;
                            }
                            if (declaring.ParentScope != null)
                                declaring = declaring.ParentScope;
                            else
                            {
                                declaring = declaring.LexicalParentScope;
                                crossedFunction = true;
                            }
                        }
                    }
                }
                if (scope.childScopes != null)
                {
                    foreach (var child in scope.childScopes)
                        pending.Push(child);
                }
            }
        }

        /// <summary>
        /// Indicates whether the arguments object of the function of this scope (a function scope)
        /// may be used: its "arguments" var binding (or the copy of it in a separate body scope) is
        /// used by the function or a nested arrow function, or the function may contain a direct
        /// eval call.
        /// </summary>
        internal bool MayUseArgumentsObject
        {
            get
            {
                if (this.ContainsDirectEval)
                    return true;
                EnsureCaptureAnalysis();
                if (this.variables.TryGetValue("arguments", out var variable) && variable.Keyword == KeywordToken.Var && variable.IsReferenced)
                    return true;
                if (this.childScopes != null)
                {
                    foreach (var child in this.childScopes)
                    {
                        if (child.bodyParameterNames != null && child.variables.TryGetValue("arguments", out variable) &&
                            variable.Keyword == KeywordToken.Var && variable.IsReferenced)
                            return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Returns the enclosing scope in the source code: the parent scope or, for a function
        /// scope, the scope the function is defined in (<c>null</c> if there is none).
        /// </summary>
        private Scope EnclosingScope
        {
            get { return this.ParentScope ?? this.LexicalParentScope; }
        }

        /// <summary>
        /// Returns the outermost scope of the source code (the scope with no enclosing scope).
        /// </summary>
        internal Scope GetRootScope()
        {
            var scope = this;
            while (scope.EnclosingScope != null)
                scope = scope.EnclosingScope;
            return scope;
        }

        /// <summary>
        /// Determines whether a name used in this scope always refers to a property of the global
        /// object or a global lexical binding declared by another script: no enclosing scope
        /// declares it (except as a var or function of the global code itself), none is a with()
        /// scope, the code is global code (not eval or module code) and has no direct eval call.
        /// The enclosing scopes include those of the functions the code is nested in.
        /// </summary>
        /// <param name="name"> The name. </param>
        internal bool IsGlobalName(string name)
        {
            var scope = this;
            while (scope.EnclosingScope != null)
            {
                if (scope.Type == ScopeType.With || scope.HasDeclaredVariable(name))
                    return false;
                scope = scope.EnclosingScope;
            }
            if (scope.Type != ScopeType.Global || scope.IsModule || scope.MayHaveDirectEval)
                return false;
            return !scope.variables.TryGetValue(name, out var variable) || variable.Keyword == KeywordToken.Var;
        }

        /// <summary>
        /// Indicates whether this is the scope of a module: top-level function declarations
        /// are lexical declarations, and the names are bindings of the module environment.
        /// </summary>
        internal bool IsModule { get; private set; }

        /// <summary>
        /// Gets a value that indicates whether this is a block scope (a block, a switch, a loop
        /// head or a catch clause), rather than function, global or eval code.
        /// </summary>
        internal bool IsBlock
        {
            get { return this.Type == ScopeType.Block && this.bodyParameterNames == null; }
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="codeContext"></param>
        /// <returns></returns>
        internal static Scope CreateGlobalOrEvalScope(CodeContext codeContext)
        {
            return new Scope(null, 0) { Type = codeContext == CodeContext.Eval ? ScopeType.Eval : ScopeType.Global };
        }

        /// <summary>
        /// Creates a new declarative scope for use inside a function body (and within function
        /// argument default values).
        /// </summary>
        /// <param name="functionName"> The name of the function.  Can be empty for an anonymous function. </param>
        /// <param name="argumentNames"> The names of each of the function arguments.  Can be <c>null</c>. </param>
        /// <param name="declareArguments"> <c>false</c> for arrow functions, which use the
        /// arguments object of the enclosing function. </param>
        /// <returns> A new DeclarativeScope instance. </returns>
        internal static Scope CreateFunctionScope(string functionName, IEnumerable<string> argumentNames, bool declareArguments = true)
        {
            var result = new Scope(null, (argumentNames != null ? argumentNames.Count() : 0) + 3);
            result.Type = ScopeType.TopLevelFunction;
            if (functionName != null)
            {
                result.DeclareVariable(KeywordToken.Var, functionName);
                result.variables[functionName].IsFunctionName = true;
            }
            if (declareArguments)
            {
                result.DeclareVariable(KeywordToken.Var, "arguments");
                result.variables["arguments"].IsImplicitArguments = true;
            }
            if (argumentNames != null)
            {
                foreach (var argumentName in argumentNames)
                    result.DeclareVariable(KeywordToken.Var, argumentName);
            }
            return result;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="parentScope"></param>
        /// <returns></returns>
        /// <summary>
        /// Creates the scope of a module (the module environment).  Its parent is the global
        /// scope.
        /// </summary>
        /// <returns> A new scope. </returns>
        internal static Scope CreateModuleScope()
        {
            return new Scope(null, 0) { Type = ScopeType.TopLevelFunction, IsModule = true };
        }

        internal static Scope CreateBlockScope(Scope parentScope)
        {
            if (parentScope == null)
                throw new ArgumentException("Block scopes must have a parent scope.");
            return new Scope(parentScope, 0) { Type = ScopeType.Block };
        }

        /// <summary>
        /// Records the names that a function declared in a block of this function body scope does
        /// not bind in the var scope (Annex B.3.3): the parameter names and, if the function has
        /// an arguments object, "arguments" (FunctionDeclarationInstantiation step 22.f).
        /// </summary>
        /// <param name="parameterNames"> The names bound by the parameters. </param>
        /// <param name="excludeArguments"> <c>true</c> to exclude "arguments". </param>
        internal void SetAnnexBExcludedNames(IEnumerable<string> parameterNames, bool excludeArguments)
        {
            this.annexBExcludedNames = new HashSet<string>(parameterNames);
            if (excludeArguments)
                this.annexBExcludedNames.Add("arguments");
        }

        /// <summary>
        /// Creates the var scope of a function body that is separate from the scope of the
        /// parameters, for a function with parameter expressions (FunctionDeclarationInstantiation,
        /// step 28): closures in the parameters do not see the declarations of the body.
        /// </summary>
        /// <param name="functionScope"> The scope of the parameters. </param>
        /// <param name="parameterNames"> The names bound by the parameters. </param>
        /// <returns> A new scope. </returns>
        internal static Scope CreateFunctionBodyScope(Scope functionScope, IEnumerable<string> parameterNames)
        {
            if (functionScope == null)
                throw new ArgumentNullException(nameof(functionScope));
            return new Scope(functionScope, 0) { Type = ScopeType.Block, bodyParameterNames = new HashSet<string>(parameterNames) };
        }

        /// <summary>
        /// Creates a new object scope for use inside a with statement.
        /// </summary>
        /// <param name="parentScope"> A reference to the parent scope.  Can not be <c>null</c>. </param>
        /// <returns> A new ObjectScope instance. </returns>
        internal static Scope CreateWithScope(Scope parentScope)
        {
            if (parentScope == null)
                throw new ArgumentException("With scopes must have a parent scope.");
            return new Scope(parentScope, 0) { Type = ScopeType.With };
        }

        /// <summary>
        /// Creates a new Scope instance.
        /// </summary>
        /// <param name="parentScope"> A reference to the parent scope, or <c>null</c> if this is
        /// the global scope. </param>
        /// <param name="declaredVariableCount"> The number of variables declared in this scope. </param>
        private Scope(Scope parentScope, int declaredVariableCount)
        {
            this.ParentScope = parentScope;
            this.variables = new Dictionary<string, DeclaredVariable>(declaredVariableCount);
            parentScope?.AddChildScope(this);
        }

        /// <summary>
        /// 
        /// </summary>
        public void ConvertToStrictMode()
        {
            if (Type == ScopeType.Eval)
                Type = ScopeType.EvalStrict;
        }

        /// <summary>
        /// Gets a reference to the parent scope.  Can be <c>null</c> if this is the global scope.
        /// </summary>
        public Scope ParentScope { get; private set; }

        /// <summary>
        /// Gets the number of variables declared in this scope.
        /// </summary>
        private int DeclaredVariableCount
        {
            get { return this.variables.Count; }
        }

        /// <summary>
        /// After GenerateScopeCreation is called, gets a variable containing the RuntimeScope
        /// instance. Can be <c>null</c> if this scope contains no variables.
        /// </summary>
        private ILLocalVariable GeneratedRuntimeScope { get; set; }

        /// <summary>
        /// Indicates whether <see cref="GenerateScopeCreation(ILGenerator, OptimizationInfo)"/>
        /// was called.
        /// </summary>
        private bool GenerateScopeCreationWasCalled { get; set; }

        /// <summary>
        /// Gets an enumerable list of the declared variables, in no particular order.
        /// </summary>
        internal IEnumerable<DeclaredVariable> DeclaredVariables
        {
            get { return this.variables.Values; }
        }

        /// <summary>
        /// Gets a reference to the variable with the given name, in this scope or any parent
        /// scope.
        /// </summary>
        /// <param name="variableName"> The name of the variable to find. </param>
        /// <returns> The variable details, or <c>null</c> if the variable doesn't exist in the
        /// scope. </returns>
        internal DeclaredVariable FindStaticVariable(string variableName)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));
            Scope scope = this;
            while (scope != null && (scope.Type == ScopeType.Block || scope.Type == ScopeType.TopLevelFunction || scope.Type == ScopeType.EvalStrict))
            {
                if (scope.variables.TryGetValue(variableName, out var variable))
                    return variable;
                scope = scope.ParentScope;
            }
            return null;
        }

        /// <summary>
        /// Determines whether the given name, used in this scope, refers to a slot of the
        /// RuntimeScope of an enclosing scope (possibly of an enclosing function) that is known
        /// when the code is generated: no with statement or direct eval call can add a binding
        /// in between.  The code for the scopes in between must have been generated already.
        /// </summary>
        /// <param name="name"> The name. </param>
        /// <param name="hops"> The number of RuntimeScope instances between the one of this
        /// scope (see GenerateReference) and the one that holds the binding. </param>
        /// <param name="index"> The index of the binding in its RuntimeScope. </param>
        /// <returns> <c>true</c> if the name refers to a slot. </returns>
        internal bool TryGetSlotAccess(string name, out int hops, out int index)
        {
            hops = 0;
            index = -1;
            for (var scope = this; scope != null; scope = scope.EnclosingScope)
            {
                if (!scope.GenerateScopeCreationWasCalled || scope.Type == ScopeType.With)
                    return false;
                if (scope.variables.TryGetValue(name, out var variable))
                {
                    if (variable.Store != null || variable.SlotIndex < 0)
                        return false;
                    index = variable.SlotIndex;
                    return true;
                }
                if (scope.ContainsDirectEval)
                    return false;
                if (scope.GeneratedRuntimeScope != null)
                    hops++;
            }
            return false;
        }

        /// <summary>
        /// Returns <c>true</c> if the given variable has been declared in this scope.
        /// </summary>
        /// <param name="name"> The name of the variable. </param>
        /// <returns> <c>true</c> if the given variable has been declared in this scope;
        /// <c>false</c> otherwise. </returns>
        internal bool HasDeclaredVariable(string name)
        {
            return this.variables.ContainsKey(name) || (this.bodyParameterNames != null && this.bodyParameterNames.Contains(name));
        }

        /// <summary>
        /// Returns <c>true</c> if the given variable is the name of the function expression this
        /// scope belongs to (and has not been redeclared).
        /// </summary>
        /// <param name="name"> The name of the variable. </param>
        internal bool IsFunctionNameBinding(string name)
        {
            return this.variables.TryGetValue(name, out var variable) && variable.IsFunctionName;
        }

        /// <summary>
        /// Returns <c>true</c> if the given variable is the implicit "arguments" binding of the
        /// function this scope belongs to (not a parameter or a declaration in the body).
        /// </summary>
        /// <param name="name"> The name of the variable. </param>
        internal bool IsImplicitArgumentsBinding(string name)
        {
            return this.variables.TryGetValue(name, out var variable) && variable.IsImplicitArguments;
        }

        /// <summary>
        /// Returns <c>true</c> if "arguments" is declared by a let, const or class declaration
        /// in this scope, in which case the function has no arguments object.
        /// </summary>
        internal bool HasLexicalArgumentsDeclaration
        {
            get { return this.variables.TryGetValue("arguments", out var variable) && variable.Keyword != KeywordToken.Var; }
        }

        /// <summary>
        /// Declares a variable or function in this scope.  This will be initialized with the value
        /// of the given expression.
        /// </summary>
        /// <param name="keyword"> The keyword that was used to declare the variable (var, let or
        /// const). </param>
        /// <param name="name"> The name of the variable. </param>
        /// <param name="hoistedFunction"> The function value to hoist to the top of the scope.
        /// Should be <c>null</c> for everything except function declarations. </param>
        /// <returns> A reference to the variable that was declared. </returns>
        internal void DeclareVariable(KeywordToken keyword, string name, FunctionExpression hoistedFunction = null)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));

            // If variables cannot be declared in the scope, try the parent scope instead.
            var declarationScope = this;
            if (keyword == KeywordToken.Var)
            {
                while (declarationScope != null && ((declarationScope.Type == ScopeType.Block && declarationScope.bodyParameterNames == null) || declarationScope.Type == ScopeType.With))
                    declarationScope = declarationScope.ParentScope;
            }

            if (declarationScope != null && keyword == KeywordToken.Var)
                declarationScope.blockFunctionOnlyNames?.Remove(name);
            // A declaration with the name of the function replaces the function name binding.
            if (declarationScope != null && declarationScope.variables.TryGetValue(name, out var existingVariable))
            {
                // A let, const or class declaration named "arguments" in the function body
                // replaces the arguments object, and one with the name of the function replaces
                // the function name binding.
                if ((existingVariable.IsImplicitArguments || existingVariable.IsFunctionName) && keyword != KeywordToken.Var)
                    existingVariable.Keyword = keyword;
                existingVariable.IsFunctionName = false;
                existingVariable.IsImplicitArguments = false;
            }

            if (declarationScope != null && !declarationScope.variables.ContainsKey(name))
            {
                // This is a local variable that has not been declared before.
                var variable = new DeclaredVariable()
                {
                    Scope = declarationScope,
                    Index = declarationScope.variables.Count,
                    Keyword = keyword,
                    Name = name,
                };
                declarationScope.variables.Add(name, variable);
            }

            if (hoistedFunction != null)
            {
                if (declarationScope.hoistedFunctions == null)
                    declarationScope.hoistedFunctions = new Dictionary<string, FunctionExpression>();
                declarationScope.hoistedFunctions[name] = hoistedFunction;
            }
        }

        /// <summary>
        /// Declares a function in this block scope: a lexical binding of the block, which is
        /// initialized when the block is entered.
        /// </summary>
        /// <param name="name"> The name of the function. </param>
        /// <param name="function"> The function. </param>
        internal void DeclareBlockFunction(string name, FunctionExpression function)
        {
            if (!this.variables.ContainsKey(name))
            {
                this.variables.Add(name, new DeclaredVariable()
                {
                    Scope = this,
                    Index = this.variables.Count,
                    Keyword = KeywordToken.Let,
                    Name = name,
                });
            }
            if (this.hoistedFunctions == null)
                this.hoistedFunctions = new Dictionary<string, FunctionExpression>();
            this.hoistedFunctions[name] = function;
        }

        /// <summary>
        /// For a function declared in this block scope in non-strict code, declares a var binding
        /// in the enclosing var scope, unless that would conflict with a lexical declaration
        /// (Annex B.3.3).  Whether it conflicts is only known once all the code is parsed.
        /// </summary>
        /// <param name="name"> The name of the function. </param>
        internal void DeclareAnnexBFunctionVar(string name)
        {
            var varScope = GetVarScope();
            if (varScope.annexBExcludedNames != null && varScope.annexBExcludedNames.Contains(name))
                return;
            if (!varScope.variables.ContainsKey(name))
            {
                varScope.variables.Add(name, new DeclaredVariable()
                {
                    Scope = varScope,
                    Index = varScope.variables.Count,
                    Keyword = KeywordToken.Var,
                    Name = name,
                });
                if (varScope.blockFunctionOnlyNames == null)
                    varScope.blockFunctionOnlyNames = new HashSet<string>();
                varScope.blockFunctionOnlyNames.Add(name);
            }
            if (varScope.annexBFunctionBlocks == null)
                varScope.annexBFunctionBlocks = new Dictionary<string, List<Scope>>();
            if (!varScope.annexBFunctionBlocks.TryGetValue(name, out var blocks))
                varScope.annexBFunctionBlocks.Add(name, blocks = new List<Scope>());
            blocks.Add(this);
        }

        /// <summary>
        /// Gets the scope that var declarations in this scope belong to.
        /// </summary>
        private Scope GetVarScope()
        {
            var scope = this;
            while (scope.ParentScope != null && ((scope.Type == ScopeType.Block && scope.bodyParameterNames == null) || scope.Type == ScopeType.With))
                scope = scope.ParentScope;
            return scope;
        }

        /// <summary>
        /// Generates code that copies the value of a function declared in this block scope to
        /// the var binding of the same name, at the point of the declaration (Annex B.3.3).
        /// </summary>
        /// <param name="name"> The name of the function. </param>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        internal void GenerateAnnexBFunctionBinding(string name, ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            var varScope = GetVarScope();
            if ((varScope.annexBExcludedNames != null && varScope.annexBExcludedNames.Contains(name)) ||
                varScope.HoistingConflicts(name, this.ParentScope))
                return;
            var blockBinding = new NameExpression(this, name);
            blockBinding.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, blockBinding.ResultType);
            new NameExpression(varScope, name).GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
        }

        /// <summary>
        /// Generates code that creates a new scope.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        internal void GenerateScopeCreation(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Make sure we don't generate the scope twice.
            if (GenerateScopeCreationWasCalled)
                return;
            GenerateScopeCreationWasCalled = true;

            // The vars of a separate function body scope with the name of a parameter (or of
            // the arguments object) are initialized with its value (by GenerateHoistedDeclarations).
            if (this.bodyParameterNames != null)
            {
                foreach (var variable in this.variables.Values)
                {
                    if (variable.Keyword == KeywordToken.Var &&
                        (this.bodyParameterNames.Contains(variable.Name) || (variable.Name == "arguments" && this.ParentScope.IsImplicitArgumentsBinding("arguments"))) &&
                        (this.hoistedFunctions == null || !this.hoistedFunctions.ContainsKey(variable.Name)))
                        (this.parameterCopies ??= new List<string>()).Add(variable.Name);
                }
            }

            // A function declared in a block creates no var binding if hoisting it would conflict
            // with a let, const or class declaration (Annex B.3.3).
            if (this.blockFunctionOnlyNames != null && this.annexBFunctionBlocks != null)
            {
                foreach (var name in this.blockFunctionOnlyNames)
                {
                    if (this.annexBFunctionBlocks.TryGetValue(name, out var blocks) &&
                        blocks.All(block => HoistingConflicts(name, block.ParentScope)))
                        this.variables.Remove(name);
                }
            }

            // We can optimize this away if there are zero variables declared in the scope,
            // UNLESS it's a with scope (as then we need something to bind to) or the environment
            // of a module.
            if (this.variables.Count == 0 && Type != ScopeType.With && !IsModule)
                return;

            // If there is no eval(), no arguments usage and no nested functions, then we can use
            // IL variables instead of using RuntimeScope.  With nested functions, the variables
            // they do not use can still be IL variables (see CanStoreUncapturedVariablesInLocals).
            bool allInLocals = (Type == ScopeType.TopLevelFunction || Type == ScopeType.Block) &&
                optimizationInfo.OptimizeDeclarativeScopes;
            bool uncapturedInLocals = !allInLocals && CanStoreUncapturedVariablesInLocals(optimizationInfo);
            if (allInLocals || uncapturedInLocals)
            {
                foreach (var variable in this.variables.Values)
                {
                    if (!allInLocals && variable.IsCaptured)
                        continue;
                    variable.Store = generator.DeclareVariable(variable.Type, variable.Name);
                    if (variable.Type == PrimitiveType.Any)
                    {
                        if (variable.Keyword == KeywordToken.Var)
                        {
                            // Accessing an uninitialized variable results in "undefined". This initialization must be
                            // done here rather than where the variable is declared, as it is possible to access the
                            // variable before it is declared.
                            EmitHelpers.EmitUndefined(generator);
                        }
                        else
                        {
                            // We initialize let & const variables to null, which indicates that the variable has not
                            // been initialized. Attempting to access the variable results in an exception.
                            generator.LoadNull();
                        }
                        generator.StoreVariable(variable.Store);
                    }
                }
                if (allInLocals || !this.variables.Values.Any(v => v.IsCaptured))
                    return;
            }

            // The fallback: use RuntimeScope (for all the variables, or for the captured ones).
            EmitHelpers.LoadExecutionContext(generator);

            // parentScope
            if (ParentScope != null)
                ParentScope.GenerateReference(generator, optimizationInfo);
            else
                generator.LoadNull();

            var varList = new List<DeclaredVariable>();
            var letList = new List<DeclaredVariable>();
            var constList = new List<DeclaredVariable>();
            foreach (var variable in this.variables.Values)
            {
                if (uncapturedInLocals && !variable.IsCaptured)
                    continue;
                if (variable.Keyword == KeywordToken.Var)
                    varList.Add(variable);
                else if (variable.Keyword == KeywordToken.Const)
                    constList.Add(variable);
                else
                    letList.Add(variable);
            }
            varList.Sort((a, b) => a.Index - b.Index);
            letList.Sort((a, b) => a.Index - b.Index);
            constList.Sort((a, b) => a.Index - b.Index);

            // The scope type (a separate function body scope is the variable environment of the
            // function, like the function scope).
            var runtimeScopeType = this.bodyParameterNames != null ? ScopeType.TopLevelFunction : Type;

            // The bindings of a function or block scope are in slots: compiled code can then
            // access them by index (see TryGetSlotAccess).
            bool useLayout = (Type == ScopeType.TopLevelFunction || Type == ScopeType.Block) && !IsModule;
            if (useLayout)
            {
                var slotVariables = varList.Concat(letList).Concat(constList).ToList();
                for (int i = 0; i < slotVariables.Count; i++)
                    slotVariables[i].SlotIndex = i;
                var varRedeclarableNames = this.lexicalDeclarations?
                    .Where(nameAndKind => nameAndKind.Value == LexicalDeclarationKind.SimpleCatchParameter &&
                        this.variables.TryGetValue(nameAndKind.Key, out var variable) && variable.SlotIndex >= 0)
                    .Select(nameAndKind => nameAndKind.Key).ToArray();
                var layout = new RuntimeScope.Layout(runtimeScopeType,
                    varList.Select(v => v.Name).ToArray(), letList.Select(v => v.Name).ToArray(), constList.Select(v => v.Name).ToArray(),
                    varList.Where(v => v.IsFunctionName).Select(v => v.Name).ToArray(), varRedeclarableNames);

                // executionContext.CreateRuntimeScope(parentScope, layout)
                EmitHelpers.LoadConstant(generator, optimizationInfo, layout, typeof(RuntimeScope.Layout));
                generator.Call(ReflectionHelpers.ExecutionContext_CreateRuntimeScopeWithLayout);
                GeneratedRuntimeScope = generator.DeclareVariable(typeof(RuntimeScope), "scope");
                generator.StoreVariable(GeneratedRuntimeScope);
                return;
            }

            // scopeType
            generator.LoadEnumValue(runtimeScopeType);

            // varNames
            LoadNames(generator, optimizationInfo, varList);

            // letNames
            LoadNames(generator, optimizationInfo, letList);

            // constNames
            LoadNames(generator, optimizationInfo, constList);

            // functionNames: the var names of global and eval code that are declared by function
            // declarations (which are checked and defined differently).
            var functionNames = (Type == ScopeType.Global || Type == ScopeType.Eval) && this.hoistedFunctions != null ?
                varList.Where(v => this.hoistedFunctions.ContainsKey(v.Name)).ToList() : null;
            LoadNames(generator, optimizationInfo, functionNames);

            // The name arrays are created once, when the code is generated (RuntimeScope does not
            // modify them).
            static void LoadNames(ILGenerator generator, OptimizationInfo optimizationInfo, List<DeclaredVariable> variables)
            {
                if (variables == null || variables.Count == 0)
                    generator.LoadNull();
                else
                    EmitHelpers.LoadConstant(generator, optimizationInfo, variables.Select(v => v.Name).ToArray(), typeof(string[]));
            }

            // executionContext.CreateRuntimeScope(parentScope, scopeType, varNames, letNames, constNames, functionNames)
            generator.Call(ReflectionHelpers.ExecutionContext_CreateRuntimeScope);

            // Store the RuntimeScope instance in a variable.
            GeneratedRuntimeScope = generator.DeclareVariable(typeof(RuntimeScope), "scope");
            generator.StoreVariable(GeneratedRuntimeScope);

            // The name of a function expression is immutable (assignments from nested functions
            // and eval code go through the RuntimeScope).
            foreach (var variable in varList)
            {
                if (variable.IsFunctionName)
                {
                    generator.LoadVariable(GeneratedRuntimeScope);
                    generator.LoadString(variable.Name);
                    generator.Call(ReflectionHelpers.RuntimeScope_MarkFunctionNameBinding);
                }
            }

            // A var declaration in eval code may redeclare a simple catch parameter (Annex B.3.4).
            if (this.lexicalDeclarations != null)
            {
                foreach (var nameAndKind in this.lexicalDeclarations)
                {
                    if (nameAndKind.Value == LexicalDeclarationKind.SimpleCatchParameter && this.variables.ContainsKey(nameAndKind.Key))
                    {
                        generator.LoadVariable(GeneratedRuntimeScope);
                        generator.LoadString(nameAndKind.Key);
                        generator.Call(ReflectionHelpers.RuntimeScope_MarkVarRedeclarableBinding);
                    }
                }
            }
        }

        /// <summary>
        /// Indicates whether the variables of this scope that no nested function uses can be
        /// stored in IL variables, the others being stored in the RuntimeScope: the scope is a
        /// function or block scope of a function (or of global code) that is not suspendable, has
        /// no with statement and no arguments object, and the scope contains no direct eval call.
        /// </summary>
        private bool CanStoreUncapturedVariablesInLocals(OptimizationInfo optimizationInfo)
        {
            if ((Type != ScopeType.TopLevelFunction && Type != ScopeType.Block) || IsModule)
                return false;
            if (optimizationInfo.Suspendable != null || optimizationInfo.MethodOptimizationHints.HasWith || optimizationInfo.UsesArgumentsObject)
                return false;
            if (this.ContainsDirectEval)
                return false;
            EnsureCaptureAnalysis();
            return true;
        }

        /// <summary>
        /// Generates code that replaces the RuntimeScope instance of this scope with a copy, if
        /// it has one and declares let variables (CreatePerIterationEnvironment, for the head of a
        /// for loop): closures created so far keep the previous copy.  Variables stored in IL
        /// locals need no copy, as no closure can refer to them.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        internal void GeneratePerIterationCopy(ILGenerator generator)
        {
            GeneratePerIterationCopy(generator, uninitialized: false);
        }

        /// <summary>
        /// Generates code that replaces the RuntimeScope instance of this scope with a copy, if
        /// it has one and declares let or const variables.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="uninitialized"> <c>true</c> to leave the let and const variables of the
        /// copy uninitialized (a fresh binding for each iteration of a for-in or for-of loop). </param>
        internal void GeneratePerIterationCopy(ILGenerator generator, bool uninitialized)
        {
            if (uninitialized)
            {
                if (this.GeneratedRuntimeScope == null || !this.variables.Values.Any(v => v.Keyword != KeywordToken.Var))
                    return;
                generator.LoadVariable(this.GeneratedRuntimeScope);
                generator.Call(ReflectionHelpers.RuntimeScope_CreateUninitializedCopy);
                generator.StoreVariable(this.GeneratedRuntimeScope);
                return;
            }
            if (this.GeneratedRuntimeScope == null || !this.variables.Values.Any(v => v.Keyword == KeywordToken.Let))
                return;
            generator.LoadVariable(this.GeneratedRuntimeScope);
            generator.Call(ReflectionHelpers.RuntimeScope_CreatePerIterationCopy);
            generator.StoreVariable(this.GeneratedRuntimeScope);
        }

        /// <summary>
        /// Generates code that pushes a RuntimeScope instance to the top of the stack.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        internal void GenerateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            if (!GenerateScopeCreationWasCalled)
                GenerateScopeCreation(generator, optimizationInfo);
            if (GeneratedRuntimeScope != null)
                generator.LoadVariable(GeneratedRuntimeScope);
            else if (ParentScope != null)
                ParentScope.GenerateReference(generator, optimizationInfo);
            else
            {
                EmitHelpers.LoadExecutionContext(generator);
                generator.CallVirtual(ReflectionHelpers.ExecutionContext_ParentScope);
            }
        }

        /// <summary>
        /// Determines whether hoisting a function to this scope conflicts with a let, const or
        /// class declaration in the scope the function was declared in, or between that scope
        /// and this one.
        /// </summary>
        /// <param name="name"> The name of the function. </param>
        /// <param name="declaringScope"> The scope the function was declared in. </param>
        /// <returns> <c>true</c> if the function must not be hoisted. </returns>
        private bool HoistingConflicts(string name, Scope declaringScope)
        {
            for (var scope = declaringScope; scope != null; scope = scope.ParentScope)
            {
                if (scope.variables.TryGetValue(name, out var variable) && variable.Keyword != KeywordToken.Var &&
                    (scope.lexicalDeclarations == null || !scope.lexicalDeclarations.TryGetValue(name, out var kind) || kind != LexicalDeclarationKind.SimpleCatchParameter))
                    return true;
                if (scope == this)
                    break;
            }
            return false;
        }

        /// <summary>
        /// Generates code that initializes the variable and function declarations.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        internal void GenerateHoistedDeclarations(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // A var of a separate function body scope with the name of a parameter (or of the
            // arguments object) starts with its value.
            if (this.parameterCopies != null)
            {
                foreach (var name in this.parameterCopies)
                {
                    var parameter = new NameExpression(this.ParentScope, name);
                    parameter.GenerateCode(generator, optimizationInfo);
                    EmitConversion.ToAny(generator, parameter.ResultType);
                    new NameExpression(this, name).GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
                }
                this.parameterCopies = null;
            }

            if (this.hoistedFunctions != null)
            {
                foreach (var nameAndValue in this.hoistedFunctions)
                {
                    // Make sure the scope is valid.
                    nameAndValue.Value.Scope.GenerateScopeCreation(generator, optimizationInfo);

                    // Create the function.
                    nameAndValue.Value.GenerateCode(generator, optimizationInfo);

                    // Assign it to the variable (which, for a function declared in a block, is a
                    // lexical binding of the block).
                    var name = new NameExpression(this, nameAndValue.Key) { IsInitialization = this.IsBlock };
                    name.GenerateSet(generator, optimizationInfo, nameAndValue.Value.ResultType);
                }

                // In case GenerateHoistedDeclarations() is called twice.
                this.hoistedFunctions = null;
            }
        }
    }

}