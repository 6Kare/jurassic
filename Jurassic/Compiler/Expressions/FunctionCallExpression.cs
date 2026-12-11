using Jurassic.Library;
using System;
using System.Collections.Generic;
using ErrorType = Jurassic.Library.ErrorType;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a function call expression.
    /// </summary>
    internal class FunctionCallExpression : OperatorExpression
    {
        /// <summary>
        /// Creates a new instance of FunctionCallExpression.
        /// </summary>
        /// <param name="operator"> The binary operator to base this expression on. </param>
        /// <param name="scope"> The scope that was in effect at the time of the function call
        /// (used by eval() calls). </param>
        public FunctionCallExpression(Operator @operator, Scope scope)
            : base(@operator)
        {
            this.Scope = scope ?? throw new ArgumentNullException(nameof(scope));
        }

        /// <summary>
        /// Gets an expression that evaluates to the function instance.
        /// </summary>
        public Expression Target
        {
            get { return this.GetOperand(0); }
        }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Any; }
        }

        /// <summary>
        /// The scope that was in effect at the time of the function call (used by eval() calls.)
        /// </summary>
        private Scope Scope { get; set; }

        /// <summary>
        /// Used to implement function calls without evaluating the left operand twice.
        /// </summary>
        private class TemporaryVariableExpression : Expression
        {
            private ILLocalVariable variable;

            public TemporaryVariableExpression(ILLocalVariable variable)
            {
                this.variable = variable;
            }

            public override PrimitiveType ResultType
            {
                get { return PrimitiveType.Any; }
            }

            public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
            {
                generator.LoadVariable(this.variable);
            }
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Check if this is a direct call to eval().  "eval?.()" is an indirect call.
            if (this.Target is NameExpression && ((NameExpression)this.Target).Name == "eval" && !this.IsOptional)
            {
                GenerateEval(generator, optimizationInfo);
                return;
            }

            // Check if this is a super() call.
            if (this.Target is SuperExpression)
            {
                // executionContext.CallSuperClass(arguments)
                EmitHelpers.LoadExecutionContext(generator);
                GenerateArgumentsArray(generator, optimizationInfo);
                generator.Call(ReflectionHelpers.ExecutionContext_CallSuperClass);
                return;
            }

            // The label to branch to if an optional chain ("a?.b()", "f?.()") short-circuits.
            var nullLabel = BeginOptionalChain(generator, optimizationInfo, out bool isChainRoot);

            // Emit the function instance first.
            ILLocalVariable targetBase = null;
            if (this.Target is MemberAccessExpression targetMember)
            {
                // The function is a member access expression (e.g. "Math.cos()").

                // A parenthesized optional chain, e.g. "(a?.b)()", is not part of this chain: if
                // it short-circuits, the function is undefined.
                var targetNullLabel = nullLabel;
                ILLabel parenthesizedNullLabel = null;
                if (GetRawOperand(0) is GroupingExpression)
                {
                    targetNullLabel = null;
                    if (IsOptionalChain(targetMember))
                        targetNullLabel = parenthesizedNullLabel = generator.CreateLabel();
                }

                // Evaluate the left part of the member access expression.
                var baseExpression = targetMember.Base;
                targetMember.ContinueOptionalChain(optimizationInfo, targetNullLabel);
                baseExpression.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, baseExpression.ResultType);
                if (targetMember.IsOptional && targetNullLabel != null)
                    EmitOptionalCheck(generator, targetNullLabel);
                targetBase = generator.CreateTemporaryVariable(typeof(object));
                generator.StoreVariable(targetBase);

                // Evaluate the right part of the member access expression.
                var memberAccessExpression = new MemberAccessExpression(targetMember.Operator);
                memberAccessExpression.Push(new TemporaryVariableExpression(targetBase));
                memberAccessExpression.Push(targetMember.GetOperand(1));
                memberAccessExpression.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, this.Target.ResultType);

                if (parenthesizedNullLabel != null)
                {
                    var afterTarget = generator.CreateLabel();
                    generator.Branch(afterTarget);
                    generator.DefineLabelPosition(parenthesizedNullLabel);
                    EmitHelpers.EmitUndefined(generator);
                    generator.ReinterpretCast(typeof(object));
                    generator.DefineLabelPosition(afterTarget);
                }
            }
            else
            {
                // Something else (e.g. "my_func()").  A name is resolved once, so that the
                // 'this' value comes from the same binding as the function.
                ContinueOptionalChain(optimizationInfo, nullLabel);
                if (this.Target is NameExpression targetName)
                {
                    // A global name needs no resolved binding: there is no implicit 'this'.
                    if (!targetName.IsGlobalLookup)
                        targetName.GenerateReference(generator, optimizationInfo);
                    targetName.GenerateGet(generator, optimizationInfo, true);
                }
                else
                    this.Target.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, this.Target.ResultType);
            }

            // "f?.()" short-circuits if f is null or undefined.
            if (this.IsOptional)
                EmitOptionalCheck(generator, nullLabel);

            // Generate code to produce the "this" value.  There are three cases.
            if (this.Target is NameExpression)
            {
                // 1. The function is a name expression (e.g. "parseInt()").
                //    If the binding is the object of a with() statement, then there is an
                //    implicit 'this' value, otherwise 'this' is undefined.  A name that was not
                //    resolved at runtime (a variable with a known position, or a global
                //    variable) has a declarative or global binding.
                if (!((NameExpression)this.Target).GenerateImplicitThis(generator, optimizationInfo))
                    EmitHelpers.EmitUndefined(generator);
            }
            else if (this.Target is MemberAccessExpression targetMemberAccessExpression)
            {
                // 2. The function is a member access expression (e.g. "Math.cos()").
                //    In this case this = Math.
                //    Unless it's a super call like super.blah().
                if (targetMemberAccessExpression.Base is SuperExpression)
                    EmitHelpers.LoadThis(generator);
                else
                    generator.LoadVariable(targetBase);
            }
            else
            {
                // 3. Neither of the above (e.g. "(function() { return 5 })()")
                //    In this case this = undefined.
                EmitHelpers.EmitUndefined(generator);
            }

            // Emit an array containing the function arguments.
            GenerateArgumentsArray(generator, optimizationInfo);

            // FunctionCallSite.Call(function, thisValue, argumentValues, site): checks that the
            // value is a function (after the arguments are evaluated) and calls it.
            var site = new FunctionCallSite(optimizationInfo.Source.Path, optimizationInfo.FunctionName,
                optimizationInfo.SourceSpan.StartLine, string.Format("'{0}' is not a function", this.Target.ToString()));
            EmitHelpers.LoadConstant(generator, optimizationInfo, site, typeof(FunctionCallSite));
            if (optimizationInfo.ImplicitAwait && optimizationInfo.Suspendable.CanSuspend)
            {
                // Top-level code of a script compiled with implicit await: the asynchronous
                // variant of a .NET method is called instead, and if its task has not completed
                // the code suspends until it has.
                //   result = FunctionCallSite.CallImplicitAwait(function, thisValue, argumentValues, site);
                //   if (result is PendingHostCall)
                //       result = FunctionCallSite.GetAwaitedResult(suspend(result), site);
                generator.CallStatic(ReflectionHelpers.FunctionCallSite_CallImplicitAwait);
                var completed = generator.CreateLabel();
                generator.Duplicate();
                generator.IsInstance(typeof(PendingHostCall));
                generator.BranchIfFalse(completed);
                optimizationInfo.Suspendable.EmitSuspendPoint(generator, optimizationInfo, isAwait: true);
                EmitHelpers.LoadConstant(generator, optimizationInfo, site, typeof(FunctionCallSite));
                generator.CallStatic(ReflectionHelpers.FunctionCallSite_GetAwaitedResult);
                generator.DefineLabelPosition(completed);
            }
            else
                generator.CallStatic(ReflectionHelpers.FunctionCallSite_Call);

            // Allow reuse of the temporary variable.
            if (targetBase != null)
                generator.ReleaseTemporaryVariable(targetBase);

            EndOptionalChain(generator, nullLabel, isChainRoot);
        }

        /// <summary>
        /// Generates an array containing the argument values.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        internal void GenerateArgumentsArray(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Emit the arguments.  The arguments operand can be non-existant, a single expression,
            // or a comma-delimited list.
            if (this.OperandCount < 2)
            {
                // No parameters passed: a shared empty array (an array of length zero cannot be
                // modified).
                generator.Call(ReflectionHelpers.Array_Empty_Object);
            }
            else
            {
                // One or more arguments.
                IList<Expression> arguments;
                var argumentsOperand = this.GetRawOperand(1);
                if (argumentsOperand is ListExpression)
                {
                    // Multiple parameters were passed to the function.
                    arguments = ((ListExpression)argumentsOperand).Items;
                }
                else if (argumentsOperand is TemplateLiteralExpression templateLiteral && templateLiteral.IsTagged)
                {
                    // Tagged template literal.
                    GenerateTemplateArgumentsArray(generator, optimizationInfo, templateLiteral);
                    return;
                }
                else
                {
                    // A single parameter was passed to the function.
                    arguments = new List<Expression>(1) { argumentsOperand };
                }

                // With spread elements, the number of arguments is known only at runtime.
                if (ContainsSpread(arguments))
                {
                    GenerateSpreadArray(generator, optimizationInfo, arguments);
                    return;
                }

                // Generate an array containing the value of each argument.
                generator.LoadInt32(arguments.Count);
                generator.NewArray(typeof(object));
                for (int i = 0; i < arguments.Count; i++)
                {
                    generator.Duplicate();
                    generator.LoadInt32(i);
                    arguments[i].GenerateCode(generator, optimizationInfo);
                    EmitConversion.ToAny(generator, arguments[i].ResultType);
                    generator.StoreArrayElement(typeof(object));
                }
            }
        }

        private static int templateCallSiteId = 0;

        /// <summary>
        /// Generates an array containing the argument values for a tagged template literal.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="templateLiteral"> The template literal expression containing the parameter
        /// values. </param>
        internal void GenerateTemplateArgumentsArray(ILGenerator generator, OptimizationInfo optimizationInfo, TemplateLiteralExpression templateLiteral)
        {
            // Generate an array containing the value of each argument.
            generator.LoadInt32(templateLiteral.Values.Count + 1);
            generator.NewArray(typeof(object));

            // Load the first parameter.
            generator.Duplicate();
            generator.LoadInt32(0);

            // Generate a unique integer that is used as the cache key.
            int callSiteId = System.Threading.Interlocked.Increment(ref templateCallSiteId);

            // Call GetCachedTemplateStringsArray(ScriptEngine engine, int callSiteId)
            EmitHelpers.LoadScriptEngine(generator);
            generator.LoadInt32(callSiteId);
            generator.CallStatic(ReflectionHelpers.ReflectionHelpers_GetCachedTemplateStringsArray);

            // If that's null, do it the long way.
            var afterCreateTemplateStringsArray = generator.CreateLabel();
            generator.Duplicate();
            generator.BranchIfNotNull(afterCreateTemplateStringsArray);
            generator.Pop();

            // Start emitting arguments for CreateTemplateStringsArray.
            EmitHelpers.LoadScriptEngine(generator);

            // int callSiteId
            generator.LoadInt32(callSiteId);

            // string[] strings
            generator.LoadInt32(templateLiteral.Strings.Count);
            generator.NewArray(typeof(string));
            for (int i = 0; i < templateLiteral.Strings.Count; i++)
            {
                // strings[i] = templateLiteral.Strings[i] (null for an invalid escape sequence)
                generator.Duplicate();
                generator.LoadInt32(i);
                if (templateLiteral.Strings[i] == null)
                    generator.LoadNull();
                else
                    generator.LoadString(templateLiteral.Strings[i]);
                generator.StoreArrayElement(typeof(string));
            }

            // string[] raw
            generator.LoadInt32(templateLiteral.RawStrings.Count);
            generator.NewArray(typeof(string));
            for (int i = 0; i < templateLiteral.RawStrings.Count; i++)
            {
                // raw[i] = templateLiteral.RawStrings[i]
                generator.Duplicate();
                generator.LoadInt32(i);
                generator.LoadString(templateLiteral.RawStrings[i]);
                generator.StoreArrayElement(typeof(string));
            }

            // CreateTemplateStringsArray(ScriptEngine engine, int callSiteId, object[] strings, object[] rawStrings)
            generator.CallStatic(ReflectionHelpers.ReflectionHelpers_CreateTemplateStringsArray);
            generator.DefineLabelPosition(afterCreateTemplateStringsArray);

            // Store in the array.
            generator.StoreArrayElement(typeof(object));

            // Values are passed as subsequent parameters.
            for (int i = 0; i < templateLiteral.Values.Count; i++)
            {
                generator.Duplicate();
                generator.LoadInt32(i + 1);
                templateLiteral.Values[i].GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, templateLiteral.Values[i].ResultType);
                generator.StoreArrayElement(typeof(object));
            }
        }

        /// <summary>
        /// Generates CIL for a call to eval().
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <summary>
        /// Gets or sets the parameter names of the function whose parameter list contains this
        /// direct eval call, or <c>null</c> if the call is not in a parameter list.
        /// </summary>
        internal string[] EnclosingParameterNames { get; set; }

        /// <summary>
        /// Gets a value that indicates whether the call can be the target of an assignment in
        /// non-strict code ("f() = 1"), which throws a ReferenceError after the call (Annex B).
        /// Tagged templates, super calls and optional chains cannot.
        /// </summary>
        internal bool IsWebCompatAssignmentTarget
        {
            get { return !IsTaggedTemplate && !(this.Target is SuperExpression) && !IsOptionalChain(this); }
        }

        /// <summary>
        /// Gets a value that indicates whether this is a tagged template, e.g. "tag`x`" (which
        /// is a member expression, so "new tag`x`" constructs the result of the tag function).
        /// </summary>
        internal bool IsTaggedTemplate
        {
            get { return this.OperandCount > 1 && GetRawOperand(1) is TemplateLiteralExpression templateLiteral && templateLiteral.IsTagged; }
        }

        private void GenerateEval(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // engine
            EmitHelpers.LoadScriptEngine(generator);

            // code
            if (this.OperandCount < 2)
            {
                // No arguments were supplied.
                generator.LoadNull();
            }
            else
            {
                // Take the first argument (there may be none if the arguments are spread).
                GenerateArgumentsArray(generator, optimizationInfo);
                var argumentsArray = generator.CreateTemporaryVariable(typeof(object[]));
                generator.StoreVariable(argumentsArray);
                var noArguments = generator.CreateLabel();
                var end = generator.CreateLabel();
                generator.LoadVariable(argumentsArray);
                generator.LoadArrayLength();
                generator.BranchIfZero(noArguments);
                generator.LoadVariable(argumentsArray);
                generator.LoadInt32(0);
                generator.LoadArrayElement(typeof(object));
                generator.Branch(end);
                generator.DefineLabelPosition(noArguments);
                generator.LoadNull();
                generator.ReinterpretCast(typeof(object));
                generator.DefineLabelPosition(end);
                generator.ReleaseTemporaryVariable(argumentsArray);
            }

            // scope
            Scope.GenerateReference(generator, optimizationInfo);

            // callerContext
            EmitHelpers.LoadExecutionContext(generator);

            // strictMode
            generator.LoadBoolean(optimizationInfo.StrictMode);

            if (this.EnclosingParameterNames != null && this.EnclosingParameterNames.Length > 0 && !optimizationInfo.StrictMode)
            {
                // parameterNames
                generator.LoadInt32(this.EnclosingParameterNames.Length);
                generator.NewArray(typeof(string));
                for (int i = 0; i < this.EnclosingParameterNames.Length; i++)
                {
                    generator.Duplicate();
                    generator.LoadInt32(i);
                    generator.LoadString(this.EnclosingParameterNames[i]);
                    generator.StoreArrayElement(typeof(string));
                }

                // Call Global.DirectEvalInParameters(engine, code, scope, callerContext, strictMode, parameterNames)
                generator.Call(ReflectionHelpers.Global_DirectEvalInParameters);
                return;
            }

            // Call Global.DirectEval(engine, code, scope, callerContext, strictMode)
            generator.Call(ReflectionHelpers.Global_DirectEval);
        }

        /// <summary>
        /// Gets the arguments, or <c>null</c> for a tagged template literal.
        /// </summary>
        private IList<Expression> GetArguments()
        {
            if (this.OperandCount < 2)
                return new Expression[0];
            var argumentsOperand = this.GetRawOperand(1);
            if (argumentsOperand is ListExpression list)
                return list.Items;
            if (argumentsOperand is TemplateLiteralExpression templateLiteral && templateLiteral.IsTagged)
                return null;
            return new Expression[] { argumentsOperand };
        }

        /// <summary>
        /// Determines whether a list of items contains a spread element.
        /// </summary>
        /// <param name="items"> The items (null items are holes in an array literal). </param>
        /// <returns> <c>true</c> if an item is a spread element. </returns>
        internal static bool ContainsSpread(IEnumerable<Expression> items)
        {
            foreach (var item in items)
                if (item is SpreadExpression)
                    return true;
            return false;
        }

        /// <summary>
        /// Generates an array containing the values of a list of items, some of which are spread
        /// elements: the values of each spread element's iterable are added in turn.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="items"> The items (a null item is a hole in an array literal, which
        /// becomes a null element). </param>
        internal static void GenerateSpreadArray(ILGenerator generator, OptimizationInfo optimizationInfo, IList<Expression> items)
        {
            // var list = new List<object>();
            generator.NewObject(ReflectionHelpers.List_Object_Constructor);
            foreach (var item in items)
            {
                generator.Duplicate();
                if (item is SpreadExpression spread)
                {
                    // ReflectionHelpers.AppendSpread(engine, list, iterable)
                    var list = generator.CreateTemporaryVariable(typeof(List<object>));
                    generator.StoreVariable(list);
                    EmitHelpers.LoadScriptEngine(generator);
                    generator.LoadVariable(list);
                    generator.ReleaseTemporaryVariable(list);
                    spread.Operand.GenerateCode(generator, optimizationInfo);
                    EmitConversion.ToAny(generator, spread.Operand.ResultType);
                    generator.Call(ReflectionHelpers.ReflectionHelpers_AppendSpread);
                }
                else
                {
                    // list.Add(value)
                    if (item == null)
                        generator.LoadNull();
                    else
                    {
                        item.GenerateCode(generator, optimizationInfo);
                        EmitConversion.ToAny(generator, item.ResultType);
                    }
                    generator.Call(ReflectionHelpers.List_Object_Add);
                }
            }

            // list.ToArray()
            generator.Call(ReflectionHelpers.List_Object_ToArray);
        }

        /// <summary>
        /// Checks the expression is valid and throws a SyntaxErrorException if not.
        /// Called after the expression tree is fully built out.
        /// </summary>
        /// <param name="context"> Indicates where the code is located e.g. inside a function, or a constructor, etc. </param>
        /// <param name="lineNumber"> The line number to use when throwing an exception. </param>
        /// <param name="sourcePath"> The source path to use when throwing an exception. </param>
        public override void CheckValidity(CodeContext context, int lineNumber, string sourcePath)
        {
            // "super?.()" and optional chains in tagged templates ("a?.b`x`") are not allowed.
            if (this.IsOptional && this.Target is SuperExpression)
                throw new SyntaxErrorException("Unexpected token '?.' after 'super'.", lineNumber, sourcePath);
            if (this.OperandCount > 1 && GetRawOperand(1) is TemplateLiteralExpression templateLiteral && templateLiteral.IsTagged && IsOptionalChain(GetRawOperand(0)) && !(GetRawOperand(0) is GroupingExpression))
                throw new SyntaxErrorException("Tagged template cannot be used in optional chain.", lineNumber, sourcePath);

            // Super calls are valid only in derived constructors.
            if (this.Target is SuperExpression superExpression)
            {
                if (context == CodeContext.DerivedConstructor)
                    superExpression.IsInValidContext = true;
                else
                    throw new SyntaxErrorException("'super' calls can only be made from a derived constructor.", lineNumber, sourcePath);
            }

            // Spread elements are allowed in the argument list.
            var arguments = GetArguments();
            if (arguments != null)
                foreach (var argument in arguments)
                    if (argument is SpreadExpression spread)
                        spread.IsInValidContext = true;
            base.CheckValidity(context, lineNumber, sourcePath);
        }
    }
}