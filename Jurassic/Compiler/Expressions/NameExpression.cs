using System;
using Jurassic.Library;

namespace Jurassic.Compiler
{

    /// <summary>
    /// Represents a variable or part of a member reference.
    /// </summary>
    internal sealed class NameExpression : Expression, IReferenceExpression
    {
        /// <summary>
        /// Creates a new NameExpression instance.
        /// </summary>
        /// <param name="scope"> The current scope. </param>
        /// <param name="name"> The name of the variable or member that is being referenced. </param>
        public NameExpression(Scope scope, string name)
        {
            if (scope == null)
                throw new ArgumentNullException(nameof(scope));
            if (name == null)
                throw new ArgumentNullException(nameof(name));
            this.Scope = scope;
            this.Name = name;
            scope.RecordReference(name);
        }

        /// <summary>
        /// Gets or sets the scope the name is contained within.
        /// </summary>
        public Scope Scope
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the name of the variable or member.
        /// </summary>
        public string Name
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets or sets a value that indicates whether setting the variable initializes it (the
        /// name in a let, const, class or catch declaration), rather than assigning to it.  An
        /// assignment to a let, const or class binding that is not initialized yet throws a
        /// ReferenceError, and an assignment to a const binding throws a TypeError.
        /// </summary>
        public bool IsInitialization { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the name refers to a binding that is
        /// known to be uninitialized when the name is evaluated (a parameter referenced by a
        /// default value of itself or of an earlier parameter).  Getting the value then throws a
        /// ReferenceError.
        /// </summary>
        public bool IsInTemporalDeadZone { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the name is "let" written with escape
        /// sequences, which never starts a let declaration.
        /// </summary>
        public bool IsEscapedLet { get; set; }

        /// <summary>
        /// The local variable that holds the scope the name was resolved to by
        /// <see cref="GenerateReference"/> (for names that are looked up at runtime), and the
        /// generator it belongs to.  GenerateGet and GenerateSet then use that binding, so that
        /// the right-hand side of an assignment cannot change which binding is assigned.
        /// </summary>
        private ILLocalVariable resolvedBinding;
        private ILGenerator resolvedBindingGenerator;

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get
            {
                var variableInfo = this.Scope.FindStaticVariable(this.Name);
                if (variableInfo != null)
                    return variableInfo.Type;
                return PrimitiveType.Any;
            }
        }

        /// <summary>
        /// Gets the static type of the reference.
        /// </summary>
        public PrimitiveType Type
        {
            get { return this.ResultType; }
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // NOTE: this is a get reference because assignment expressions do not call this method.
            GenerateGet(generator, optimizationInfo, true, useResolvedBinding: false);
        }

        /// <summary>
        /// Determines whether the name is looked up at runtime (it has no IL variable).
        /// </summary>
        private bool IsDynamic
        {
            get
            {
                if (this.IsInTemporalDeadZone || this.IsInitialization)
                    return false;
                var variableInfo = Scope.FindStaticVariable(Name);
                if (variableInfo != null && variableInfo.Store != null)
                    return false;
                return !Scope.TryGetSlotAccess(Name, out _, out _);
            }
        }

        /// <summary>
        /// Outputs the values needed to get or set this reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void GenerateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Names with an IL variable need nothing.  Other names are resolved now
            // (ResolveBinding), before the right-hand side of an assignment is evaluated.
            if (!IsDynamic)
                return;
            var site = GetGlobalSite();
            if (site != null)
            {
                EmitHelpers.LoadScriptEngine(generator);
                EmitHelpers.LoadConstant(generator, optimizationInfo, site, typeof(GlobalVariableReference));
                generator.Call(ReflectionHelpers.RuntimeScope_ResolveGlobalBinding);
            }
            else
            {
                Scope.GenerateReference(generator, optimizationInfo);
                generator.LoadString(Name);
                generator.Call(ReflectionHelpers.RuntimeScope_ResolveBinding);
            }
            this.resolvedBinding = generator.CreateTemporaryVariable(typeof(RuntimeScope));
            this.resolvedBindingGenerator = generator;
            generator.StoreVariable(this.resolvedBinding);
        }

        /// <summary>
        /// Determines whether the name is looked up at runtime in the global environment only:
        /// its binding is the global environment (or there is none), so a call of the form
        /// name() has no implicit 'this' value and the name need not be resolved first.
        /// </summary>
        internal bool IsGlobalLookup
        {
            get { return IsDynamic && GetGlobalSite() != null; }
        }

        // The cache of the accesses to a global variable, or null (see GetGlobalSite).
        private GlobalVariableReference globalSite;
        private bool globalSiteChecked;

        /// <summary>
        /// Returns the cache shared by the accesses of this expression, if the name always refers
        /// to the global environment (see <see cref="Scope.IsGlobalName"/>); <c>null</c>
        /// otherwise.
        /// </summary>
        private GlobalVariableReference GetGlobalSite()
        {
            if (!this.globalSiteChecked)
            {
                if (Scope.IsGlobalName(Name))
                    this.globalSite = new GlobalVariableReference(Name);
                this.globalSiteChecked = true;
            }
            return this.globalSite;
        }

        /// <summary>
        /// Pushes the 'this' value for a call of the form name() onto the stack: the object of
        /// the with() statement that holds the binding, otherwise undefined.  Must follow
        /// <see cref="GenerateReference"/> and <see cref="GenerateGet"/>, and releases the
        /// resolved binding.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <returns> <c>false</c> if the name has no resolved binding (nothing is pushed). </returns>
        internal bool GenerateImplicitThis(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            if (this.resolvedBinding == null || this.resolvedBindingGenerator != generator)
                return false;
            generator.LoadVariable(this.resolvedBinding);
            generator.Call(ReflectionHelpers.RuntimeScope_GetImplicitThis);
            ReleaseResolvedBinding(generator);
            return true;
        }

        /// <summary>
        /// Releases the local variable that holds the resolved binding.
        /// </summary>
        private void ReleaseResolvedBinding(ILGenerator generator)
        {
            generator.ReleaseTemporaryVariable(this.resolvedBinding);
            this.resolvedBinding = null;
            this.resolvedBindingGenerator = null;
        }

        /// <summary>
        /// Outputs the values needed to get or set this reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void DuplicateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Do nothing.
        }

        /// <summary>
        /// Pushes the value of the reference onto the stack.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="throwIfUnresolvable"> <c>true</c> to throw a ReferenceError exception if
        /// the name is unresolvable; <c>false</c> to output <c>null</c> instead. </param>
        public void GenerateGet(ILGenerator generator, OptimizationInfo optimizationInfo, bool throwIfUnresolvable)
        {
            GenerateGet(generator, optimizationInfo, throwIfUnresolvable, useResolvedBinding: true);
        }

        /// <summary>
        /// Pushes the value of the reference onto the stack.
        /// </summary>
        private void GenerateGet(ILGenerator generator, OptimizationInfo optimizationInfo, bool throwIfUnresolvable, bool useResolvedBinding)
        {
            // A name resolved by GenerateReference: read the value from that binding.
            if (useResolvedBinding && this.resolvedBinding != null && this.resolvedBindingGenerator == generator)
            {
                var resolvedSite = GetGlobalSite();
                generator.LoadVariable(this.resolvedBinding);
                if (resolvedSite != null)
                {
                    EmitHelpers.LoadScriptEngine(generator);
                    EmitHelpers.LoadConstant(generator, optimizationInfo, resolvedSite, typeof(GlobalVariableReference));
                }
                else
                    generator.LoadString(Name);
                generator.LoadBoolean(optimizationInfo.StrictMode);
                generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
                generator.LoadStringOrNull(optimizationInfo.Source.Path);
                generator.Call(resolvedSite != null ? ReflectionHelpers.RuntimeScope_GetGlobalBindingValue : ReflectionHelpers.RuntimeScope_GetBindingValue);
                return;
            }

            if (this.IsInTemporalDeadZone)
            {
                // Throw a ReferenceError, keeping the stack consistent for the code that follows.
                var afterThrow = generator.CreateLabel();
                generator.LoadNull();
                generator.Duplicate();
                generator.BranchIfNotNull(afterThrow);
                EmitHelpers.EmitThrow(generator, ErrorType.ReferenceError, $"Cannot access '{Name}' before initialization.");
                generator.DefineLabelPosition(afterThrow);
                return;
            }

            // If we have allocated an IL variable, use it.
            var variableInfo = Scope.FindStaticVariable(Name);
            if (variableInfo != null && variableInfo.Store != null)
            {
                generator.LoadVariable(variableInfo.Store);
                if (variableInfo.Keyword != KeywordToken.Var)
                {
                    var afterIf = generator.CreateLabel();
                    generator.Duplicate();
                    generator.BranchIfNotNull(afterIf);
                    EmitHelpers.EmitThrow(generator, ErrorType.ReferenceError, $"Cannot access '{Name}' before initialization.");
                    generator.DefineLabelPosition(afterIf);

                }
                return;
            }

            // A binding of an enclosing scope with a known position: RuntimeScope.GetSlotValue().
            if (Scope.TryGetSlotAccess(Name, out int hops, out int index))
            {
                Scope.GenerateReference(generator, optimizationInfo);
                generator.LoadInt32(hops);
                generator.LoadInt32(index);
                generator.LoadString(Name);
                generator.LoadBoolean(optimizationInfo.StrictMode);
                generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
                generator.LoadStringOrNull(optimizationInfo.Source.Path);
                generator.Call(ReflectionHelpers.RuntimeScope_GetSlotValue);
                return;
            }

            // A global variable: RuntimeScope.GetGlobalValue() with the cache of this site.
            var site = GetGlobalSite();
            if (site != null)
            {
                EmitHelpers.LoadScriptEngine(generator);
                EmitHelpers.LoadConstant(generator, optimizationInfo, site, typeof(GlobalVariableReference));
                generator.LoadBoolean(throwIfUnresolvable);
                generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
                generator.LoadStringOrNull(optimizationInfo.Source.Path);
                generator.Call(ReflectionHelpers.RuntimeScope_GetGlobalValue);
                return;
            }

            // Fallback: call RuntimeScope.GetValue() or RuntimeScope.GetValueNoThrow().
            Scope.GenerateReference(generator, optimizationInfo);
            generator.LoadString(Name);
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.Call(!throwIfUnresolvable ? ReflectionHelpers.RuntimeScope_GetValueNoThrow :
                optimizationInfo.StrictMode ? ReflectionHelpers.RuntimeScope_GetValueStrict : ReflectionHelpers.RuntimeScope_GetValue);
        }

        /// <summary>
        /// Stores the value on the top of the stack in the reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="valueType"> The primitive type of the value that is on the top of the stack. </param>
        public void GenerateSet(ILGenerator generator, OptimizationInfo optimizationInfo, PrimitiveType valueType)
        {
            // TODO: Optimize this.
            //
            // ++ or --
            // GenerateReference
            // DuplicateReference
            // GenerateGet
            // ToNumber
            // if (postfix) Dup/Store in variable
            // Increment/Decrement
            // if (prefix) Dup/Store in variable
            // GenerateSet
            // Load variable
            // 
            // +=
            // GenerateReference
            // DuplicateReference
            // GenerateGet
            // Dup/Store in variable
            // GenerateSet
            // Load variable
            // 
            // for (in/of)
            // GenerateReference
            // LoadVariable(enumerator)
            // GenerateGet
            // GenerateSet
            // 
            // =
            // GenerateReference
            // target.GenerateGet
            // Dup/Store in variable
            // GenerateSet
            // Load variable

            // If we have allocated an IL variable, use it.
            var variableInfo = Scope.FindStaticVariable(Name);

            // The name of a function expression is immutable within the function.
            if (variableInfo != null && variableInfo.IsFunctionName && !this.IsInitialization)
            {
                if (this.resolvedBinding != null && this.resolvedBindingGenerator == generator)
                    ReleaseResolvedBinding(generator);
                generator.Pop();
                if (optimizationInfo.StrictMode)
                    EmitHelpers.EmitThrow(generator, ErrorType.TypeError, $"Illegal assignment to constant variable '{Name}'.");
                return;
            }

            if (variableInfo != null && variableInfo.Store != null)
            {
                if (!this.IsInitialization && variableInfo.Keyword != KeywordToken.Var)
                {
                    // An assignment to a let, const or class binding: it must be initialized
                    // and not constant.
                    if (variableInfo.Type == PrimitiveType.Any)
                    {
                        var afterIf = generator.CreateLabel();
                        generator.LoadVariable(variableInfo.Store);
                        generator.BranchIfNotNull(afterIf);
                        EmitHelpers.EmitThrow(generator, ErrorType.ReferenceError, $"Cannot access '{Name}' before initialization.");
                        generator.DefineLabelPosition(afterIf);
                    }
                    if (variableInfo.Keyword == KeywordToken.Const)
                        EmitHelpers.EmitThrow(generator, ErrorType.TypeError, $"Illegal assignment to constant variable '{Name}'.");
                }
                EmitConversion.Convert(generator, valueType, variableInfo.Type);
                generator.StoreVariable(variableInfo.Store);
                return;
            }

            // A name resolved by GenerateReference: set the value in that binding.
            if (this.resolvedBinding != null && this.resolvedBindingGenerator == generator)
            {
                var value = generator.CreateTemporaryVariable(valueType);
                generator.StoreVariable(value);
                generator.LoadVariable(this.resolvedBinding);
                var site = GetGlobalSite();
                if (site != null)
                {
                    EmitHelpers.LoadScriptEngine(generator);
                    EmitHelpers.LoadConstant(generator, optimizationInfo, site, typeof(GlobalVariableReference));
                }
                else
                {
                    Scope.GenerateReference(generator, optimizationInfo);
                    generator.LoadString(Name);
                }
                generator.LoadVariable(value);
                EmitConversion.ToAny(generator, valueType);
                generator.LoadBoolean(optimizationInfo.StrictMode);
                generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
                generator.LoadStringOrNull(optimizationInfo.Source.Path);
                generator.Call(site != null ? ReflectionHelpers.RuntimeScope_SetGlobalBindingValue : ReflectionHelpers.RuntimeScope_SetBindingValue);
                generator.ReleaseTemporaryVariable(value);
                ReleaseResolvedBinding(generator);
                return;
            }

            // A binding of an enclosing scope with a known position: RuntimeScope.SetSlotValue()
            // or RuntimeScope.InitializeSlotValue().
            if (Scope.TryGetSlotAccess(Name, out int hops, out int index))
            {
                var slotValue = generator.CreateTemporaryVariable(valueType);
                generator.StoreVariable(slotValue);
                Scope.GenerateReference(generator, optimizationInfo);
                generator.LoadInt32(hops);
                generator.LoadInt32(index);
                generator.LoadString(Name);
                generator.LoadVariable(slotValue);
                EmitConversion.ToAny(generator, valueType);
                if (!this.IsInitialization)
                    generator.LoadBoolean(optimizationInfo.StrictMode);
                generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
                generator.LoadStringOrNull(optimizationInfo.Source.Path);
                generator.Call(this.IsInitialization ? ReflectionHelpers.RuntimeScope_InitializeSlotValue : ReflectionHelpers.RuntimeScope_SetSlotValue);
                generator.ReleaseTemporaryVariable(slotValue);
                return;
            }

            // Fallback: call RuntimeScope.SetValue() or RuntimeScope.SetValueStrict().
            var temp = generator.CreateTemporaryVariable(valueType);
            generator.StoreVariable(temp);
            Scope.GenerateReference(generator, optimizationInfo);
            generator.LoadString(Name);
            generator.LoadVariable(temp);
            EmitConversion.ToAny(generator, valueType);
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.Call(this.IsInitialization ? ReflectionHelpers.RuntimeScope_InitializeValue :
                optimizationInfo.StrictMode ? ReflectionHelpers.RuntimeScope_SetValueStrict : ReflectionHelpers.RuntimeScope_SetValue);
            generator.ReleaseTemporaryVariable(temp);
        }

        /// <summary>
        /// Deletes the reference and pushes <c>true</c> if the delete succeeded, or <c>false</c>
        /// if the delete failed.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void GenerateDelete(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Deleting a variable is not allowed in strict mode.
            if (optimizationInfo.StrictMode == true)
                throw new SyntaxErrorException($"Cannot delete {Name} because deleting a variable or argument is not allowed in strict mode", optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);

            // If we have allocated an IL variable, then always return false, as we don't support
            // optimizing deletable variables.
            var variableInfo = Scope.FindStaticVariable(Name);
            if (variableInfo != null && variableInfo.Store != null)
            {
                generator.LoadBoolean(false);
                return;
            }

            Scope.GenerateReference(generator, optimizationInfo);
            generator.LoadString(Name);
            generator.Call(ReflectionHelpers.RuntimeScope_Delete);
        }

        /// <summary>
        /// Calculates the hash code for this object.
        /// </summary>
        /// <returns> The hash code for this object. </returns>
        public override int GetHashCode()
        {
            return this.Name.GetHashCode() ^ this.Scope.GetHashCode();
        }

        /// <summary>
        /// Determines if the given object is equal to this one.
        /// </summary>
        /// <param name="obj"> The object to compare. </param>
        /// <returns> <c>true</c> if the given object is equal to this one; <c>false</c> otherwise. </returns>
        public override bool Equals(object obj)
        {
            if ((obj is NameExpression) == false)
                return false;
            return this.Name == ((NameExpression)obj).Name && this.Scope == ((NameExpression)obj).Scope;
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            return this.Name;
        }
    }
}