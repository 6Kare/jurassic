using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{

    internal delegate void CodeGenDelegate(ILGenerator generator, OptimizationInfo optimizationInfo);

    /// <summary>
    /// Represents information about one or more code generation optimizations.
    /// </summary>
    internal class OptimizationInfo
    {
        /// <summary>
        /// Creates a new OptimizationInfo instance.
        /// </summary>
        public OptimizationInfo()
        {
        }

        /// <summary>
        /// Gets or sets the root of the abstract syntax tree that is being compiled.
        /// </summary>
        public AstNode AbstractSyntaxTree { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether strict mode is enabled.
        /// </summary>
        public bool StrictMode { get; set; }

        /// <summary>
        /// The objects the generated method can load with
        /// <see cref="EmitHelpers.LoadConstant"/>: the method receives them as an array in its
        /// first parameter (bound when its delegate is created).
        /// </summary>
        public List<object> Constants { get; } = new List<object>();

        // The index of each object in Constants.
        private Dictionary<object, int> constantIndices;

        /// <summary>
        /// Adds an object to the constants of the generated method, unless it is there already.
        /// </summary>
        /// <param name="value"> The object. </param>
        /// <returns> The index of the object in the constants array. </returns>
        public int AddConstant(object value)
        {
            this.constantIndices ??= new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
            if (!this.constantIndices.TryGetValue(value, out int index))
            {
                index = this.Constants.Count;
                this.Constants.Add(value);
                this.constantIndices.Add(value, index);
            }
            return index;
        }



        //     DEBUGGING
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets the source of javascript code.
        /// </summary>
        public ScriptSource Source { get; set; }

        /// <summary>
        /// Gets or sets the name of the function that is being generated.
        /// </summary>
        public string FunctionName { get; set; }

        /// <summary>
        /// Gets the portion of source code associated with the statement that code is
        /// being generated for.
        /// </summary>
        public SourceCodeSpan SourceSpan { get; private set; }

        /// <summary>
        /// Emits a sequence point, and sets the SourceSpan property.
        /// </summary>
        /// <param name="generator"> The IL generator used to emit the sequence point. </param>
        /// <param name="span"> The source code span. </param>
        public void MarkSequencePoint(ILGenerator generator, SourceCodeSpan span)
        {
            if (span == null)
                throw new ArgumentNullException(nameof(span));
            this.SourceSpan = span;
        }


        //     NESTED FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets a list of generated methods that correspond to nested functions.
        /// This list is maintained so that the garbage collector does not prematurely collect
        /// the generated code for the nested functions.
        /// </summary>
        public IList<GeneratedMethod> NestedFunctions { get; set; }



        //     FUNCTION OPTIMIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets function optimization information.
        /// </summary>
        public MethodOptimizationHints MethodOptimizationHints { get; set; }

        /// <summary>
        /// Gets a value that indicates whether the declarative scopes should be optimized away,
        /// so that the scope is not even created at runtime.
        /// </summary>
        public bool OptimizeDeclarativeScopes
        {
            get
            {
                return this.MethodOptimizationHints.HasArguments == false &&
                    this.MethodOptimizationHints.HasEval == false &&
                    this.MethodOptimizationHints.HasNestedFunction == false &&
                    this.MethodOptimizationHints.HasWith == false &&
                    this.Suspendable == null;
            }
        }

        /// <summary>
        /// Indicates whether the function being generated has an arguments object (whose
        /// properties may be mapped to the parameters by name), in which case its variables are
        /// all stored in the RuntimeScope.
        /// </summary>
        public bool UsesArgumentsObject { get; set; }

        /// <summary>
        /// Indicates that the given expression can choose to not generate a return value.
        /// </summary>
        public Expression IgnoreReturnValue { get; set; }

        /// <summary>
        /// Indicates that the IL evaluation stack is empty when the code for the given expression
        /// starts (it is an expression statement, or an item of one that is a comma list).
        /// </summary>
        public Expression EmptyStackExpression { get; set; }

        /// <summary>
        /// The expression that continues the optional chain being generated, e.g. "a?.b" in
        /// "a?.b.c": if a link of it is null or undefined, it branches to
        /// <see cref="OptionalChainNullLabel"/> instead of producing a value.
        /// </summary>
        public Expression OptionalChainContinuation { get; set; }

        /// <summary>
        /// The label the links of <see cref="OptionalChainContinuation"/> branch to (with the
        /// evaluation stack as it was before the chain) when the chain short-circuits.
        /// </summary>
        public ILLabel OptionalChainNullLabel { get; set; }

        /// <summary>
        /// For suspendable functions (generators), generates the code to suspend and resume;
        /// <c>null</c> otherwise.  JavaScript variables of suspendable functions are not stored
        /// in IL locals (see <see cref="OptimizeDeclarativeScopes"/>).
        /// </summary>
        public SuspendableCodeGen Suspendable { get; set; }

        /// <summary>
        /// Indicates whether calls (outside nested functions) go through
        /// <see cref="FunctionCallSite.CallImplicitAwait"/>, which calls the asynchronous variant
        /// of a .NET method and suspends until its task completes.  Only set for the top-level
        /// code of a script run with <see cref="ScriptEngine.EvaluateAsync(ScriptSource)"/> or
        /// <see cref="ScriptEngine.ExecuteAsync(ScriptSource)"/>; <see cref="Suspendable"/> is
        /// then not <c>null</c>.
        /// </summary>
        public bool ImplicitAwait { get; set; }

        /// <summary>
        /// Indicates whether the return value was generated.
        /// </summary>
        public bool ReturnValueWasNotGenerated { get; set; }



        //     VARIABLES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets the local variable to store the result of the eval() call.  Will be
        /// <c>null</c> if code is being generated outside an eval context.
        /// </summary>
        public ILLocalVariable EvalResult { get; set; }

        private Dictionary<string, ILLocalVariable> globalVariables;

        /// <summary>
        /// Retrieves a variable that can be used to store a property name referencing a
        /// global variable.
        /// </summary>
        /// <param name="generator"> The IL generator used to create the variable. </param>
        /// <param name="name"> The name of the global variable. </param>
        /// <returns> A variable. </returns>
        public ILLocalVariable GetGlobalPropertyReferenceVariable(ILGenerator generator, string name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));

            // Create a new Dictionary if it hasn't been created before.
            if (this.globalVariables == null)
                this.globalVariables = new Dictionary<string, ILLocalVariable>();

            // Check if the name already exists in the dictionary.
            ILLocalVariable variable;
            if (this.globalVariables.TryGetValue(name, out variable) == false)
            {
                // The literal does not exist - add it.
                variable = generator.DeclareVariable(typeof(Library.PropertyReference), name);
                this.globalVariables.Add(name, variable);
            }
            return variable;
        }

        private Dictionary<string, ILLocalVariable> propertyVariables;

        /// <summary>
        /// Retrieves a variable that can be used to store a property name referencing an
        /// object property.
        /// </summary>
        /// <param name="generator"> The IL generator used to create the variable. </param>
        /// <param name="name"> The name of the property. </param>
        /// <returns> A variable. </returns>
        public ILLocalVariable GetPropertyReferenceVariable(ILGenerator generator, string name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));

            // Create a new Dictionary if it hasn't been created before.
            if (this.propertyVariables == null)
                this.propertyVariables = new Dictionary<string, ILLocalVariable>();

            // Check if the name already exists in the dictionary.
            ILLocalVariable variable;
            if (this.propertyVariables.TryGetValue(name, out variable) == false)
            {
                // The literal does not exist - add it.
                variable = generator.DeclareVariable(typeof(Library.PropertyReference), name);
                this.propertyVariables.Add(name, variable);
            }
            return variable;
        }

        private Dictionary<RegularExpressionLiteral, ILLocalVariable> regularExpressionVariables;

        /// <summary>
        /// Retrieves a variable that can be used to store a shared instance of a regular
        /// expression.
        /// </summary>
        /// <param name="generator"> The IL generator used to create the variable. </param>
        /// <param name="literal"> The regular expression literal. </param>
        /// <returns> A varaible that can be used to store a shared instance of a regular
        /// expression. </returns>
        public ILLocalVariable GetRegExpVariable(ILGenerator generator, RegularExpressionLiteral literal)
        {
            if (literal == null)
                throw new ArgumentNullException(nameof(literal));

            // Create a new Dictionary if it hasn't been created before.
            if (this.regularExpressionVariables == null)
                this.regularExpressionVariables = new Dictionary<RegularExpressionLiteral, ILLocalVariable>();

            // Check if the literal already exists in the dictionary.
            ILLocalVariable variable;
            if (this.regularExpressionVariables.TryGetValue(literal, out variable) == false)
            {
                // The literal does not exist - add it.
                variable = generator.DeclareVariable(typeof(Library.RegExpInstance));
                this.regularExpressionVariables.Add(literal, variable);
            }
            return variable;
        }



        //     RETURN SUPPORT
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets the label the return statement should jump to (with the return value on
        /// top of the stack).  Will be <c>null</c> if code is being generated outside a function
        /// context.
        /// </summary>
        public ILLabel ReturnTarget { get; set; }

        /// <summary>
        /// Gets or sets the variable that holds the return value for the function.  Will be
        /// <c>null</c> if code is being generated outside a function context or if no return
        /// statements have been encountered.
        /// </summary>
        public ILLocalVariable ReturnVariable { get; set; }



        //     LOOP SUPPORT
        //_________________________________________________________________________________________

        private class BreakOrContinueInfo
        {
            public IList<string> LabelNames;
            public bool LabelledOnly;
            public ILLabel BreakTarget;
            public ILLabel ContinueTarget;
        }

        private Stack<BreakOrContinueInfo> breakOrContinueStack = new Stack<BreakOrContinueInfo>();

        /// <summary>
        /// Indicates whether we are generating code inside a loop.
        /// </summary>
        public bool InsideLoop
        {
            get { return breakOrContinueStack.Count > 0; }
        }

        /// <summary>
        /// Pushes information about break or continue targets to a stack.
        /// </summary>
        /// <param name="labelNames"> The label names associated with the break or continue target.
        /// Can be <c>null</c>. </param>
        /// <param name="breakTarget"> The IL label to jump to if a break statement is encountered. </param>
        /// <param name="continueTarget"> The IL label to jump to if a continue statement is
        /// encountered.  Can be <c>null</c>. </param>
        /// <param name="labelledOnly"> <c>true</c> if break or continue statements without a label
        /// should ignore this entry; <c>false</c> otherwise. </param>
        public void PushBreakOrContinueInfo(IList<string> labelNames, ILLabel breakTarget, ILLabel continueTarget, bool labelledOnly)
        {
            if (breakTarget == null)
                throw new ArgumentNullException(nameof(breakTarget));

            // Check the label doesn't already exist.
            if (labelNames != null)
            {
                foreach (var labelName in labelNames)
                    foreach (var info in this.breakOrContinueStack)
                        if (info.LabelNames != null && info.LabelNames.Contains(labelName) == true)
                            throw new SyntaxErrorException(string.Format("Label '{0}' has already been declared", labelName), this.SourceSpan.StartLine, this.Source.Path, this.FunctionName);
            }

            // Push the info to the stack.
            this.breakOrContinueStack.Push(new BreakOrContinueInfo()
            {
                LabelNames = labelNames,
                LabelledOnly = labelledOnly,
                BreakTarget = breakTarget,
                ContinueTarget = continueTarget
            });
        }

        /// <summary>
        /// Removes the top-most break or continue information from the stack.
        /// </summary>
        public void PopBreakOrContinueInfo()
        {
            this.breakOrContinueStack.Pop();
        }

        /// <summary>
        /// Returns the break target for the statement with the given label, if one is provided, or
        /// the top-most break target otherwise.
        /// </summary>
        /// <param name="labelName"> The label associated with the break target.  Can be
        /// <c>null</c>. </param>
        /// <returns> The break target for the statement with the given label. </returns>
        public ILLabel GetBreakTarget(string labelName = null)
        {
            if (labelName == null)
            {
                foreach (var info in this.breakOrContinueStack)
                {
                    if (info.LabelledOnly == false)
                        return info.BreakTarget;
                }
                throw new SyntaxErrorException("Illegal break statement", this.SourceSpan.StartLine, this.Source.Path, this.FunctionName);
            }
            else
            {
                foreach (var info in this.breakOrContinueStack)
                {
                    if (info.LabelNames != null && info.LabelNames.Contains(labelName) == true)
                        return info.BreakTarget;
                }
                throw new SyntaxErrorException(string.Format("Undefined label '{0}'", labelName), this.SourceSpan.StartLine, this.Source.Path, this.FunctionName);
            }
        }

        /// <summary>
        /// Returns the continue target for the statement with the given label, if one is provided, or
        /// the top-most continue target otherwise.
        /// </summary>
        /// <param name="labelName"> The label associated with the continue target.  Can be
        /// <c>null</c>. </param>
        /// <returns> The continue target for the statement with the given label. </returns>
        public ILLabel GetContinueTarget(string labelName = null)
        {
            if (labelName == null)
            {
                foreach (var info in this.breakOrContinueStack)
                {
                    if (info.ContinueTarget != null && info.LabelledOnly == false)
                        return info.ContinueTarget;
                }
                throw new SyntaxErrorException("Illegal continue statement", this.SourceSpan.StartLine, this.Source.Path, this.FunctionName);
            }
            else
            {
                foreach (var info in this.breakOrContinueStack)
                {
                    if (info.LabelNames != null && info.LabelNames.Contains(labelName) == true)
                    {
                        if (info.ContinueTarget == null)
                            throw new SyntaxErrorException(string.Format("The statement with label '{0}' is not a loop", labelName), this.SourceSpan.StartLine, this.Source.Path, this.FunctionName);
                        return info.ContinueTarget;
                    }
                }
                throw new SyntaxErrorException(string.Format("Undefined label '{0}'", labelName), this.SourceSpan.StartLine, this.Source.Path, this.FunctionName);
            }
        }

        /// <summary>
        /// Gets the number of available break or continue targets.  Used to support break or
        /// continue statements within finally blocks.
        /// </summary>
        public int BreakOrContinueStackSize
        {
            get { return this.breakOrContinueStack.Count; }
        }

        /// <summary>
        /// Searches for the given label in the break/continue stack.
        /// </summary>
        /// <param name="label"></param>
        /// <returns> The depth of the label in the stack.  Zero indicates the bottom of the stack.
        /// <c>-1</c> is returned if the label was not found. </returns>
        private int GetBreakOrContinueLabelDepth(ILLabel label)
        {
            if (label == null)
                throw new ArgumentNullException(nameof(label));

            int depth = this.breakOrContinueStack.Count - 1;
            foreach (var info in this.breakOrContinueStack)
            {
                if (info.BreakTarget == label)
                    return depth;
                if (info.ContinueTarget == label)
                    return depth;
                depth --;
            }
            return -1;
        }



        //     FINALLY SUPPORT
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets a value that indicates whether code generation is occurring within a
        /// try, catch or finally block.
        /// </summary>
        public bool InsideTryCatchOrFinally { get; set; }

        /// <summary>
        /// Gets or sets a delegate that is called when EmitLongJump() is called and the target
        /// label is outside the LongJumpStackSizeThreshold.
        /// </summary>
        public Action<ILGenerator, ILLabel> LongJumpCallback { get; set; }

        /// <summary>
        /// Gets or sets the depth of the break/continue stack at the start of the finally
        /// statement.
        /// </summary>
        public int LongJumpStackSizeThreshold { get; set; }

        /// <summary>
        /// Emits code to branch between statements, even if code generation is within a finally
        /// block (where unconditional branches are not allowed).
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="targetLabel"> The label to jump to. </param>
        public void EmitLongJump(ILGenerator generator, ILLabel targetLabel)
        {
            if (this.LongJumpCallback == null)
            {
                // Code generation is not inside a finally block.
                if (this.InsideTryCatchOrFinally == true)
                    generator.Leave(targetLabel);
                else
                    generator.Branch(targetLabel);
            }
            else
            {
                // The long jump is occurring within a finally block.
                // Check if the target is inside or outside the finally block.
                int depth = this.GetBreakOrContinueLabelDepth(targetLabel);
                if (depth < this.LongJumpStackSizeThreshold)
                {
                    // The target label is outside the finally block.  Call the callback to emit
                    // the jump.
                    this.LongJumpCallback(generator, targetLabel);
                }
                else
                {
                    // The target label is inside the finally block.
                    if (this.InsideTryCatchOrFinally == true)
                        generator.Leave(targetLabel);
                    else
                        generator.Branch(targetLabel);
                }
            }
        }
    }

}
