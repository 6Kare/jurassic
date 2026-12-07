using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{

    /// <summary>
    /// Represents a try-catch-finally statement.
    /// </summary>
    internal class TryCatchFinallyStatement : Statement
    {
        /// <summary>
        /// Creates a new TryCatchFinallyStatement instance.
        /// </summary>
        public TryCatchFinallyStatement(IList<string> labels)
            : base(labels)
        {
        }

        /// <summary>
        /// Gets or sets the statement(s) inside the try block.
        /// </summary>
        public BlockStatement TryBlock
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the statement(s) inside the catch block.  Can be <c>null</c>.
        /// </summary>
        public BlockStatement CatchBlock
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the name of the variable to receive the exception.  Can be <c>null</c> if
        /// CatchStatement is also <c>null</c> or if the catch variable binding was omitted.
        /// </summary>
        public string CatchVariableName
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the destructuring pattern that receives the exception, e.g.
        /// "catch ({ message })".  Can be <c>null</c>.
        /// </summary>
        public PatternExpression CatchPattern
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the scope of the catch pattern, if it is not the scope of the catch
        /// block (because the pattern contains a closure or a direct eval).  Can be <c>null</c>.
        /// </summary>
        internal Scope CatchPatternScope
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the statement(s) inside the finally block.  Can be <c>null</c>.
        /// </summary>
        public BlockStatement FinallyBlock
        {
            get;
            set;
        }

        /// <summary>
        /// Generates CIL for the statement.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Generate code for the start of the statement.
            var statementLocals = new StatementLocals() { NonDefaultSourceSpanBehavior = true };
            GenerateStartOfStatement(generator, optimizationInfo, statementLocals);
            ResetCompletionValue(generator, optimizationInfo);

            // The finally block runs after the try/catch block, outside any exception handler:
            // a suspendable function cannot resume inside a finally block, and an exception
            // handler runs on top of the stack of the code that threw (so an exception thrown
            // from a handler, at each level of a deep recursion, would exhaust the stack).
            if (this.FinallyBlock != null)
            {
                GenerateCodeWithLoweredFinally(generator, optimizationInfo);
                GenerateEndOfStatement(generator, optimizationInfo, statementLocals);
                return;
            }

            // A try statement without a finally block:
            //   try { try-block } catch (ex) { if (!CanCatchException(ex)) rethrow; caught = ex; }
            //   if (caught != null) { catch-block }
            // The catch block runs after the try/catch block, outside the exception handler: a
            // suspendable function cannot resume inside a catch block, and an exception handler
            // runs on top of the stack of the code that threw (so an exception thrown from a
            // handler, at each level of a deep recursion, would exhaust the stack).
            var suspendable = optimizationInfo.Suspendable;
            var caughtException = generator.DeclareVariable(typeof(object), "caughtException");
            generator.LoadNull();
            generator.StoreVariable(caughtException);

            // Setting the InsideTryCatchOrFinally flag converts BR instructions into LEAVE
            // instructions, which are required to jump out of the try block.
            var previousInsideTryCatchOrFinally = optimizationInfo.InsideTryCatchOrFinally;
            optimizationInfo.InsideTryCatchOrFinally = true;

            // Generate code for the try block.
            generator.BeginExceptionBlock();
            suspendable?.BeginRegion(generator);
            this.TryBlock.GenerateCode(generator, optimizationInfo);
            suspendable?.EndRegion(generator);

            // Begin a catch block.  The exception is on the top of the stack.
            generator.BeginCatchBlock(typeof(object));
            suspendable?.EnterHandler();

            // Check the exception is catchable by calling CanCatchException(ex).
            // We need to handle the case where JS code calls into .NET code which then throws
            // a JavaScriptException from a different ScriptEngine.
            var catchable = generator.CreateLabel();
            generator.Duplicate();  // ex
            var exceptionTemporary = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(exceptionTemporary);
            EmitHelpers.LoadScriptEngine(generator);
            generator.LoadVariable(exceptionTemporary);
            generator.ReleaseTemporaryVariable(exceptionTemporary);
            generator.Call(ReflectionHelpers.ScriptEngine_CanCatchException);
            generator.BranchIfTrue(catchable);
            generator.Rethrow();
            generator.DefineLabelPosition(catchable);

            // Store the exception and end the try/catch block.
            generator.StoreVariable(caughtException);
            suspendable?.ExitHandler();
            generator.EndExceptionBlock();
            optimizationInfo.InsideTryCatchOrFinally = previousInsideTryCatchOrFinally;

            // If an exception was caught, run the catch block.
            var noExceptionLabel = generator.CreateLabel();
            generator.LoadVariable(caughtException);
            generator.BranchIfNull(noExceptionLabel);
            (this.CatchPatternScope ?? CatchBlock.Scope).GenerateScopeCreation(generator, optimizationInfo);
            if (this.CatchVariableName != null || this.CatchPattern != null)
            {
                // Store the error object in the variable provided.
                generator.LoadVariable(caughtException);
                generator.ReinterpretCast(typeof(JavaScriptException));
                EmitHelpers.LoadScriptEngine(generator);
                generator.Call(ReflectionHelpers.JavaScriptException_GetErrorObject);
                GenerateCatchBinding(generator, optimizationInfo);
            }
            this.CatchBlock.GenerateCode(generator, optimizationInfo);
            generator.DefineLabelPosition(noExceptionLabel);

            // Generate code for the end of the statement.
            GenerateEndOfStatement(generator, optimizationInfo, statementLocals);
        }

        /// <summary>
        /// Assigns the error object on the top of the stack to the catch variable or pattern.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateCatchBinding(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            if (this.CatchPattern != null)
                this.CatchPattern.GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
            else
                new NameExpression(CatchBlock.Scope, this.CatchVariableName) { IsInitialization = true }.GenerateSet(generator, optimizationInfo, PrimitiveType.Any);
        }

        /// <summary>
        /// Generates CIL for a try statement with a finally block.  The
        /// finally block runs after the try/catch block, outside any exception handler:
        /// <code>
        /// try {
        ///   try-and-catch-blocks       // a jump out records the target and leaves
        /// } catch (ex) {
        ///   completion = throw(ex)
        /// }
        /// finally-block
        /// if (completion is throw) rethrow; if (completion is jump) jump to the target
        /// </code>
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        private void GenerateCodeWithLoweredFinally(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            var suspendable = optimizationInfo.Suspendable;

            // The completion of the try/catch block: 0 = normal, 1 = throw, 2 = jump.
            var completionType = generator.DeclareVariable(typeof(int), "completionType");
            var completionException = generator.DeclareVariable(typeof(object), "completionException");
            var jumpIndex = generator.DeclareVariable(typeof(int), "jumpIndex");
            generator.LoadInt32(0);
            generator.StoreVariable(completionType);
            generator.LoadNull();
            generator.StoreVariable(completionException);
            generator.LoadInt32(0);
            generator.StoreVariable(jumpIndex);

            var previousInsideTryCatchOrFinally = optimizationInfo.InsideTryCatchOrFinally;
            optimizationInfo.InsideTryCatchOrFinally = true;
            var finallyStart = generator.CreateLabel();

            // Jumps (break, continue, return) out of the try or catch block run the finally block
            // first.
            var jumps = new List<ILLabel>();
            var previousStackSize = optimizationInfo.LongJumpStackSizeThreshold;
            var previousCallback = optimizationInfo.LongJumpCallback;
            optimizationInfo.LongJumpStackSizeThreshold = optimizationInfo.BreakOrContinueStackSize;
            optimizationInfo.LongJumpCallback = (generator2, label) =>
            {
                generator2.LoadInt32(2);
                generator2.StoreVariable(completionType);
                generator2.LoadInt32(jumps.Count);
                generator2.StoreVariable(jumpIndex);
                generator2.Leave(finallyStart);
                jumps.Add(label);
            };

            generator.BeginExceptionBlock();
            suspendable?.BeginRegion(generator);

            // The try and catch blocks.
            if (this.CatchBlock == null)
                this.TryBlock.GenerateCode(generator, optimizationInfo);
            else
            {
                var tryCatch = new TryCatchFinallyStatement(new string[0])
                {
                    TryBlock = this.TryBlock,
                    CatchBlock = this.CatchBlock,
                    CatchVariableName = this.CatchVariableName,
                    CatchPattern = this.CatchPattern,
                    CatchPatternScope = this.CatchPatternScope,
                };
                tryCatch.GenerateCode(generator, optimizationInfo);
            }
            suspendable?.EndRegion(generator);

            // An exception: record it, unless it cannot be caught (then the finally block does
            // not run either).
            generator.BeginCatchBlock(typeof(object));
            suspendable?.EnterHandler();
            var exception = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(exception);
            var catchable = generator.CreateLabel();
            EmitHelpers.LoadScriptEngine(generator);
            generator.LoadVariable(exception);
            generator.Call(ReflectionHelpers.ScriptEngine_CanCatchException);
            generator.BranchIfTrue(catchable);
            generator.Rethrow();
            generator.DefineLabelPosition(catchable);
            generator.LoadInt32(1);
            generator.StoreVariable(completionType);
            generator.LoadVariable(exception);
            generator.StoreVariable(completionException);
            generator.ReleaseTemporaryVariable(exception);
            suspendable?.ExitHandler();
            generator.EndExceptionBlock();

            optimizationInfo.LongJumpStackSizeThreshold = previousStackSize;
            optimizationInfo.LongJumpCallback = previousCallback;
            optimizationInfo.InsideTryCatchOrFinally = previousInsideTryCatchOrFinally;

            // The finally block.  Its completion value is ignored if it completes normally.  A
            // break or continue out of the finally block completes the try statement with the
            // value of the finally block, or undefined (UpdateEmpty(F, undefined)).
            generator.DefineLabelPosition(finallyStart);
            ILLocalVariable completionValue = null;
            if (optimizationInfo.EvalResult != null)
            {
                completionValue = generator.CreateTemporaryVariable(typeof(object));
                generator.LoadVariable(optimizationInfo.EvalResult);
                generator.StoreVariable(completionValue);
                ResetCompletionValue(generator, optimizationInfo);
            }
            this.FinallyBlock.GenerateCode(generator, optimizationInfo);
            if (completionValue != null)
            {
                generator.LoadVariable(completionValue);
                generator.StoreVariable(optimizationInfo.EvalResult);
                generator.ReleaseTemporaryVariable(completionValue);
            }

            // Complete the try statement: rethrow the exception, or make the jump.
            var notThrow = generator.CreateLabel();
            generator.LoadVariable(completionType);
            generator.LoadInt32(1);
            generator.BranchIfNotEqual(notThrow);
            generator.LoadVariable(completionException);
            generator.ReinterpretCast(typeof(Exception));
            generator.Throw();
            generator.DefineLabelPosition(notThrow);
            if (jumps.Count > 0)
            {
                var end = generator.CreateLabel();
                generator.LoadVariable(completionType);
                generator.LoadInt32(2);
                generator.BranchIfNotEqual(end);
                var switchLabels = new ILLabel[jumps.Count];
                for (int i = 0; i < jumps.Count; i++)
                    switchLabels[i] = generator.CreateLabel();
                generator.LoadVariable(jumpIndex);
                generator.Switch(switchLabels);
                generator.Branch(end);
                for (int i = 0; i < jumps.Count; i++)
                {
                    generator.DefineLabelPosition(switchLabels[i]);
                    optimizationInfo.EmitLongJump(generator, jumps[i]);
                }
                generator.DefineLabelPosition(end);
            }
        }

        /// <summary>
        /// Gets an enumerable list of child nodes in the abstract syntax tree.
        /// </summary>
        public override IEnumerable<AstNode> ChildNodes
        {
            get
            {
                yield return this.TryBlock;
                if (this.CatchPattern != null)
                    yield return this.CatchPattern;
                if (this.CatchBlock != null)
                    yield return this.CatchBlock;
                if (this.FinallyBlock != null)
                    yield return this.FinallyBlock;
            }
        }

        /// <summary>
        /// Converts the statement to a string.
        /// </summary>
        /// <param name="indentLevel"> The number of tabs to include before the statement. </param>
        /// <returns> A string representing this statement. </returns>
        public override string ToString(int indentLevel)
        {
            var result = new System.Text.StringBuilder();
            result.Append(new string('\t', indentLevel));
            result.AppendLine("try");
            result.AppendLine(this.TryBlock.ToString(indentLevel + 1));
            if (this.CatchBlock != null)
            {
                result.Append(new string('\t', indentLevel));
                result.Append("catch (");
                result.Append((object)this.CatchPattern ?? this.CatchVariableName);
                result.AppendLine(")");
                result.AppendLine(this.CatchBlock.ToString(indentLevel + 1));
            }
            if (this.FinallyBlock != null)
            {
                result.Append(new string('\t', indentLevel));
                result.AppendLine("finally");
                result.AppendLine(this.FinallyBlock.ToString(indentLevel + 1));
            }
            return result.ToString();
        }
    }

}