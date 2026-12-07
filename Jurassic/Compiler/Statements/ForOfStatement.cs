using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{

    /// <summary>
    /// Represents a javascript for-of statement.
    /// </summary>
    internal class ForOfStatement : Statement
    {
        /// <summary>
        /// Creates a new ForOfStatement instance.
        /// </summary>
        /// <param name="labels"> The labels that are associated with this statement. </param>
        public ForOfStatement(IList<string> labels)
            : base(labels)
        {
        }

        /// <summary>
        /// The scope that encompasses the entire loop statement.
        /// </summary>
        public Scope Scope { get; set; }


        /// <summary>
        /// Gets or sets a reference to mutate on each iteration of the loop.
        /// </summary>
        public IReferenceExpression Variable { get; set; }

        /// <summary>
        /// Gets or sets the portion of source code associated with the variable.
        /// </summary>
        public SourceCodeSpan VariableSourceSpan { get; set; }

        /// <summary>
        /// Gets or sets an expression that evaluates to the object to enumerate.
        /// </summary>
        public Expression TargetObject { get; set; }

        /// <summary>
        /// Gets or sets the portion of source code associated with the target object.
        /// </summary>
        public SourceCodeSpan TargetObjectSourceSpan { get; set; }

        /// <summary>
        /// Gets or sets the loop body.
        /// </summary>
        public Statement Body { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether this is a <c>for await</c> statement, which
        /// iterates over an async iterable in an async function.
        /// </summary>
        public bool IsAwait { get; set; }

        /// <summary>
        /// Generates CIL for the statement.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Generate code for the start of the statement.
            var statementLocals = new StatementLocals() { NonDefaultBreakStatementBehavior = true, NonDefaultSourceSpanBehavior = true };
            GenerateStartOfStatement(generator, optimizationInfo, statementLocals);
            ResetCompletionValue(generator, optimizationInfo);

            if (this.IsAwait && optimizationInfo.Suspendable == null)
                throw new SyntaxErrorException("for await is only valid in async functions.",
                    optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);
            var suspendable = optimizationInfo.Suspendable;

            // Construct a loop expression.  An abrupt completion of the body (or of the
            // assignment to the variable) closes the iterator; an exception thrown by next()
            // does not.
            // var iterator = IteratorRecord.ForOf(engine, obj);   // or AsyncIteration.GetAsyncIterator
            // while (true) {
            //   continue-target:
            //   if (!iterator.MoveNext()) goto end;            // or await AsyncIteration.Next(iterator)
            //   try {
            //     lhs = iterator.Current;
            //     <body statements>                           // a break leaves to close-target
            //   } catch (ex) {                                // a jump out of the loop records the
            //     completion = throw(ex)                      // target and leaves to close-target
            //   }
            //   close-target:
            //   close the iterator, then rethrow the exception or make the jump
            // }
            // end:
            // The expression is evaluated in a scope in which the loop variables are not
            // initialized yet (TDZ).
            this.Scope.GenerateScopeCreation(generator, optimizationInfo);
            optimizationInfo.MarkSequencePoint(generator, this.TargetObjectSourceSpan);
            EmitHelpers.LoadScriptEngine(generator);
            this.TargetObject.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, this.TargetObject.ResultType);
            ILLocalVariable iterator, result = null;
            if (this.IsAwait)
            {
                generator.Call(ReflectionHelpers.AsyncIteration_GetAsyncIterator);
                iterator = generator.DeclareVariable(typeof(Library.AsyncIteratorRecord));
                result = generator.DeclareVariable(typeof(object));
            }
            else
            {
                generator.Call(ReflectionHelpers.IteratorRecord_ForOf);
                iterator = generator.DeclareVariable(typeof(Library.IteratorRecord));
            }
            generator.StoreVariable(iterator);

            // The completion of the loop body: 0 = break, 1 = throw, 2 = jump out of the loop.
            var completionType = generator.DeclareVariable(typeof(int));
            var completionException = generator.DeclareVariable(typeof(object));
            var jumpIndex = generator.DeclareVariable(typeof(int));

            var endTarget = generator.CreateLabel();
            var closeTarget = generator.CreateLabel();
            var continueTarget = generator.DefineLabelPosition();

            // Allow a long-running loop to be cancelled.
            EmitHelpers.EmitInterruptCheck(generator);

            // A fresh binding of the loop variables for each iteration.
            this.Scope.GeneratePerIterationCopy(generator, uninitialized: true);

            if (this.IsAwait)
            {
                // var result = await AsyncIteration.Next(iterator);
                // if (AsyncIteration.IsDone(result)) goto end;
                generator.LoadVariable(iterator);
                generator.Call(ReflectionHelpers.AsyncIteration_Next);
                suspendable.EmitSuspendPoint(generator, optimizationInfo, isAwait: true);
                generator.StoreVariable(result);
                generator.LoadVariable(result);
                generator.Call(ReflectionHelpers.AsyncIteration_IsDone);
                generator.BranchIfTrue(endTarget);
            }
            else
            {
                // if (!iterator.MoveNext()) goto end;
                generator.LoadVariable(iterator);
                generator.Call(ReflectionHelpers.IteratorRecord_MoveNext);
                generator.BranchIfFalse(endTarget);
            }

            generator.LoadInt32(0);
            generator.StoreVariable(completionType);

            // Jumps out of the loop (continue or break to an outer label, return) close the
            // iterator first.
            var previousInsideTryCatchOrFinally = optimizationInfo.InsideTryCatchOrFinally;
            optimizationInfo.InsideTryCatchOrFinally = true;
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
                generator2.Leave(closeTarget);
                jumps.Add(label);
            };

            generator.BeginExceptionBlock();
            suspendable?.BeginRegion(generator);

            // lhs = iterator.Current;   (or AsyncIteration.GetValue(result))
            this.Variable.GenerateReference(generator, optimizationInfo);
            if (this.IsAwait)
            {
                generator.LoadVariable(result);
                generator.Call(ReflectionHelpers.AsyncIteration_GetValue);
            }
            else
            {
                generator.LoadVariable(iterator);
                generator.LoadField(ReflectionHelpers.IteratorRecord_Current);
            }
            this.Variable.GenerateSet(generator, optimizationInfo, PrimitiveType.Any);

            // Emit the body statement(s).
            optimizationInfo.PushBreakOrContinueInfo(this.Labels, closeTarget, continueTarget, labelledOnly: false);
            this.Body.GenerateCode(generator, optimizationInfo);
            optimizationInfo.PopBreakOrContinueInfo();
            generator.Leave(continueTarget);
            suspendable?.EndRegion(generator);

            // An exception: record it, unless it cannot be caught (then the iterator is not
            // closed either).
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

            // Close the iterator.
            generator.DefineLabelPosition(closeTarget);
            var notThrow = generator.CreateLabel();
            generator.LoadVariable(completionType);
            generator.LoadInt32(1);
            generator.BranchIfNotEqual(notThrow);

            // After an exception: close the iterator, ignoring errors, then rethrow.
            generator.LoadVariable(iterator);
            if (this.IsAwait)
            {
                var nothingToAwait = generator.CreateLabel();
                generator.Call(ReflectionHelpers.AsyncIteration_ReturnOnThrow);
                generator.Duplicate();
                generator.BranchIfNull(nothingToAwait);
                suspendable.EmitSuspendPoint(generator, optimizationInfo, isAwait: true);
                generator.DefineLabelPosition(nothingToAwait);
                generator.Pop();
            }
            else
                generator.Call(ReflectionHelpers.IteratorRecord_CloseOnThrow);
            generator.LoadVariable(completionException);
            generator.ReinterpretCast(typeof(Exception));
            generator.Throw();

            // After a break or jump: close the iterator (errors are thrown).
            generator.DefineLabelPosition(notThrow);
            generator.LoadVariable(iterator);
            if (this.IsAwait)
            {
                var noReturnMethod = generator.CreateLabel();
                generator.Call(ReflectionHelpers.AsyncIteration_Return);
                generator.Duplicate();
                generator.BranchIfNull(noReturnMethod);
                suspendable.EmitSuspendPoint(generator, optimizationInfo, isAwait: true);
                generator.Call(ReflectionHelpers.AsyncIteration_CheckReturnResult);
                var closed = generator.CreateLabel();
                generator.Branch(closed);
                generator.DefineLabelPosition(noReturnMethod);
                generator.Pop();
                generator.DefineLabelPosition(closed);
            }
            else
                generator.Call(ReflectionHelpers.IteratorRecord_Close);

            // Make the jump, if any.
            if (jumps.Count > 0)
            {
                generator.LoadVariable(completionType);
                generator.LoadInt32(2);
                generator.BranchIfNotEqual(endTarget);
                var switchLabels = new ILLabel[jumps.Count];
                for (int i = 0; i < jumps.Count; i++)
                    switchLabels[i] = generator.CreateLabel();
                generator.LoadVariable(jumpIndex);
                generator.Switch(switchLabels);
                generator.Branch(endTarget);
                for (int i = 0; i < jumps.Count; i++)
                {
                    generator.DefineLabelPosition(switchLabels[i]);
                    optimizationInfo.EmitLongJump(generator, jumps[i]);
                }
            }
            generator.DefineLabelPosition(endTarget);

            // Generate code for the end of the statement.
            GenerateEndOfStatement(generator, optimizationInfo, statementLocals);
        }

        /// <summary>
        /// Gets an enumerable list of child nodes in the abstract syntax tree.
        /// </summary>
        public override IEnumerable<AstNode> ChildNodes
        {
            get
            {
                yield return this.TargetObject;

                // Fake a string assignment to the target variable so it gets the correct type.
                var fakeAssignment = new AssignmentExpression(Operator.Assignment);
                fakeAssignment.Push((Expression)this.Variable);
                fakeAssignment.Push(new LiteralExpression(""));
                yield return fakeAssignment;

                yield return this.Body;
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
            result.AppendFormat(this.IsAwait ? "for await ({0} of {1})" : "for ({0} of {1})",
                this.Variable.ToString(),
                this.TargetObject.ToString());
            result.AppendLine();
            result.Append(this.Body.ToString(indentLevel + 1));
            return result.ToString();
        }
    }

}