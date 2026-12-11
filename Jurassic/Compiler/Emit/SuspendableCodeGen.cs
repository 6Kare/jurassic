using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Generates the code that lets a function (e.g. a generator) suspend in the middle of its
    /// body and resume later, as a state machine within the single generated method.
    /// </summary>
    /// <remarks>
    /// <para>At a suspend point the values on the evaluation stack are moved into new local
    /// variables, the resume point index is stored in the frame, and the method jumps to a
    /// shared block (emitted at the end of the method) that saves all local variables into the
    /// frame and returns.  Finally blocks are skipped while the frame is suspending.</para>
    /// <para>When the method is called again with <see cref="SuspendableFrame.Resuming"/> set,
    /// it jumps to a shared block that restores the local variables and switches on the resume
    /// point index.  IL cannot jump into a protected (try) region, so the switch jumps to the
    /// start of the outermost region containing the resume point; each region starts with a
    /// check that jumps to its own switch, nested as deep as the regions.</para>
    /// </remarks>
    internal sealed class SuspendableCodeGen
    {
        private readonly VerifyingILGenerator verifier;

        // A protected region and the resume points within it.
        private sealed class Region
        {
            public ILLabel Start;
            public ILLabel Dispatch;
            public List<KeyValuePair<int, ILLabel>> Entries = new List<KeyValuePair<int, ILLabel>>();
        }

        private readonly Region root = new Region();
        private readonly Stack<Region> regions = new Stack<Region>();
        private int resumePointCount;
        private int handlerDepth;
        private readonly ILLabel suspendLabel;
        private readonly ILLabel dispatchLabel;

        /// <summary>
        /// Creates a new SuspendableCodeGen instance.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to.  Must be a
        /// <see cref="VerifyingILGenerator"/>, which tracks the types on the evaluation stack and
        /// the declared local variables. </param>
        public SuspendableCodeGen(ILGenerator generator)
        {
            this.verifier = generator as VerifyingILGenerator ??
                throw new InvalidOperationException("Suspendable functions require a VerifyingILGenerator.");
            this.suspendLabel = generator.CreateLabel();
            this.dispatchLabel = generator.CreateLabel();
        }

        /// <summary>
        /// Loads the frame of the executing function onto the stack.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        public static void LoadFrame(ILGenerator generator)
        {
            EmitHelpers.LoadExecutionContext(generator);
            generator.Call(ReflectionHelpers.ExecutionContext_GetFrame);
        }

        /// <summary>
        /// Emits the code at the start of the method: if the function is resuming, jump to the
        /// resume dispatch block.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        public void EmitMethodStart(ILGenerator generator)
        {
            LoadFrame(generator);
            generator.LoadField(ReflectionHelpers.SuspendableFrame_Resuming);
            generator.BranchIfTrue(this.dispatchLabel);
        }

        /// <summary>
        /// Called directly after BeginExceptionBlock(): emits a check that jumps to the dispatch
        /// block of the region if the function is resuming.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        public void BeginRegion(ILGenerator generator)
        {
            var region = new Region();
            region.Start = generator.DefineLabelPosition();
            region.Dispatch = generator.CreateLabel();
            LoadFrame(generator);
            generator.LoadField(ReflectionHelpers.SuspendableFrame_Resuming);
            generator.BranchIfTrue(region.Dispatch);
            this.regions.Push(region);
        }

        /// <summary>
        /// Called at the end of the protected code of a region (before the catch or finally
        /// block begins): emits the dispatch block of the region.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        public void EndRegion(ILGenerator generator)
        {
            var region = this.regions.Pop();

            // Normal execution skips the dispatch block.
            var end = generator.CreateLabel();
            generator.Branch(end);
            generator.DefineLabelPosition(region.Dispatch);
            EmitSwitch(generator, region.Entries);
            generator.DefineLabelPosition(end);

            // The parent region jumps to the start of this region for each resume point in it.
            var parent = this.regions.Count > 0 ? this.regions.Peek() : this.root;
            foreach (var entry in region.Entries)
                parent.Entries.Add(new KeyValuePair<int, ILLabel>(entry.Key, region.Start));
        }

        /// <summary>
        /// Called when code generation enters a catch or finally block.  The function cannot
        /// resume inside an exception handler.
        /// </summary>
        public void EnterHandler()
        {
            this.handlerDepth++;
        }

        /// <summary>
        /// Called when code generation leaves a catch or finally block.
        /// </summary>
        public void ExitHandler()
        {
            this.handlerDepth--;
        }

        /// <summary>
        /// Gets a value that indicates whether a suspend point can be emitted at the current
        /// position (the function cannot suspend inside an exception handler).
        /// </summary>
        public bool CanSuspend
        {
            get { return this.handlerDepth == 0; }
        }

        /// <summary>
        /// Emits a check, used at the start of finally blocks, that jumps to the given label if
        /// the function is suspending.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="label"> The label to jump to. </param>
        public static void EmitSkipIfSuspending(ILGenerator generator, ILLabel label)
        {
            LoadFrame(generator);
            generator.LoadField(ReflectionHelpers.SuspendableFrame_Suspending);
            generator.BranchIfTrue(label);
        }

        /// <summary>
        /// Emits a suspend point.  The value to pass out of the function (type object) must be on
        /// the top of the stack.  After the generated code resumes, the value passed into the
        /// function (type object) is on the top of the stack.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="isDelegate"> <c>true</c> for <c>yield*</c>: the value is an iterable to
        /// delegate to. </param>
        /// <param name="isInitial"> <c>true</c> for the implicit suspend point at the start of
        /// the function body, which can only be resumed normally and pushes no value. </param>
        /// <param name="isAwait"> <c>true</c> for <c>await</c>: the value is the awaited value. </param>
        public void EmitSuspendPoint(ILGenerator generator, OptimizationInfo optimizationInfo, bool isDelegate = false, bool isInitial = false, bool isAwait = false)
        {
            if (this.handlerDepth > 0)
                throw new SyntaxErrorException("yield and await are not supported inside a finally block.",
                    optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);

            // Store the value in the frame.
            var value = generator.DeclareVariable(typeof(object));
            generator.StoreVariable(value);
            LoadFrame(generator);
            generator.LoadVariable(value);
            generator.StoreField(ReflectionHelpers.SuspendableFrame_Value);
            LoadFrame(generator);
            generator.LoadBoolean(isDelegate);
            generator.StoreField(ReflectionHelpers.SuspendableFrame_Delegating);
            LoadFrame(generator);
            generator.LoadBoolean(isAwait);
            generator.StoreField(ReflectionHelpers.SuspendableFrame_Awaiting);

            // Move the values on the stack into local variables (top of the stack first).  In
            // unreachable code (e.g. after a throw) the stack is indeterminate; nothing is spilled.
            var spilled = new List<ILLocalVariable>();
            foreach (var type in this.verifier.IsStackIndeterminate ? new Type[0] : this.verifier.StackTypes)
            {
                var variable = generator.DeclareVariable(type);
                generator.StoreVariable(variable);
                spilled.Add(variable);
            }

            // Record the resume point and suspend.
            int resumePoint = this.resumePointCount++;
            LoadFrame(generator);
            generator.LoadInt32(resumePoint);
            generator.StoreField(ReflectionHelpers.SuspendableFrame_State);
            LoadFrame(generator);
            generator.LoadBoolean(true);
            generator.StoreField(ReflectionHelpers.SuspendableFrame_Suspending);
            if (this.regions.Count > 0)
                generator.Leave(this.suspendLabel);
            else
                generator.Branch(this.suspendLabel);

            // The resume point.  The stack is empty here.
            var resumeLabel = generator.CreateLabel();
            this.verifier.SetStackEmpty();
            generator.DefineLabelPosition(resumeLabel);
            var region = this.regions.Count > 0 ? this.regions.Peek() : this.root;
            region.Entries.Add(new KeyValuePair<int, ILLabel>(resumePoint, resumeLabel));
            LoadFrame(generator);
            generator.LoadBoolean(false);
            generator.StoreField(ReflectionHelpers.SuspendableFrame_Resuming);

            if (isInitial)
                return;

            // frame.CheckResumeMode() throws for a throw completion and returns true for a return
            // completion.
            var continueLabel = generator.CreateLabel();
            LoadFrame(generator);
            generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
            generator.LoadStringOrNull(optimizationInfo.Source.Path);
            generator.LoadStringOrNull(optimizationInfo.FunctionName);
            generator.Call(ReflectionHelpers.SuspendableFrame_CheckResumeMode);
            generator.BranchIfFalse(continueLabel);

            // Return completion: behave like a return statement.
            if (optimizationInfo.ReturnVariable == null)
                optimizationInfo.ReturnVariable = generator.DeclareVariable(typeof(object), "returnValue");
            if (optimizationInfo.ReturnTarget == null)
                optimizationInfo.ReturnTarget = generator.CreateLabel();
            LoadFrame(generator);
            generator.LoadField(ReflectionHelpers.SuspendableFrame_Value);
            generator.StoreVariable(optimizationInfo.ReturnVariable);
            optimizationInfo.EmitLongJump(generator, optimizationInfo.ReturnTarget);

            // Normal completion: restore the stack and push the value passed in.
            this.verifier.SetStackEmpty();
            generator.DefineLabelPosition(continueLabel);
            for (int i = spilled.Count - 1; i >= 0; i--)
                generator.LoadVariable(spilled[i]);
            LoadFrame(generator);
            generator.LoadField(ReflectionHelpers.SuspendableFrame_Value);
        }

        /// <summary>
        /// Emits the shared blocks at the end of the method, after the code that returns
        /// normally.  The stack must be empty or indeterminate.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        public void EmitMethodEnd(ILGenerator generator)
        {
            if (this.regions.Count != 0)
                throw new InvalidOperationException("Unbalanced protected regions.");

            // Snapshot the local variables; the blocks below declare none.
            var locals = new List<ILLocalVariable>(this.verifier.DeclaredVariables);

            // Suspend: save the local variables and return.
            this.verifier.SetStackEmpty();
            generator.DefineLabelPosition(this.suspendLabel);
            LoadFrame(generator);
            generator.LoadInt32(locals.Count);
            generator.NewArray(typeof(object));
            generator.StoreField(ReflectionHelpers.SuspendableFrame_Locals);
            for (int i = 0; i < locals.Count; i++)
            {
                LoadFrame(generator);
                generator.LoadField(ReflectionHelpers.SuspendableFrame_Locals);
                generator.LoadInt32(i);
                generator.LoadVariable(locals[i]);
                if (locals[i].Type.IsValueType)
                    generator.Box(locals[i].Type);
                generator.StoreArrayElement(typeof(object));
            }
            generator.LoadNull();
            generator.Return();

            // Resume: restore the local variables and jump to the resume point.
            this.verifier.SetStackEmpty();
            generator.DefineLabelPosition(this.dispatchLabel);
            for (int i = 0; i < locals.Count; i++)
            {
                LoadFrame(generator);
                generator.LoadField(ReflectionHelpers.SuspendableFrame_Locals);
                generator.LoadInt32(i);
                generator.LoadArrayElement(typeof(object));
                if (locals[i].Type.IsValueType)
                    generator.UnboxAny(locals[i].Type);
                else if (locals[i].Type != typeof(object))
                    generator.CastClass(locals[i].Type);
                generator.StoreVariable(locals[i]);
            }
            LoadFrame(generator);
            generator.LoadNull();
            generator.StoreField(ReflectionHelpers.SuspendableFrame_Locals);
            EmitSwitch(generator, this.root.Entries);

            // Not reached.
            generator.LoadNull();
        }

        /// <summary>
        /// Emits a switch on the resume point index.  Falls through if the index is not one of
        /// the given entries.
        /// </summary>
        private static void EmitSwitch(ILGenerator generator, List<KeyValuePair<int, ILLabel>> entries)
        {
            if (entries.Count == 0)
                return;
            int max = 0;
            foreach (var entry in entries)
                max = Math.Max(max, entry.Key);
            var fallThrough = generator.CreateLabel();
            var labels = new ILLabel[max + 1];
            for (int i = 0; i < labels.Length; i++)
                labels[i] = fallThrough;
            foreach (var entry in entries)
                labels[entry.Key] = entry.Value;
            LoadFrame(generator);
            generator.LoadField(ReflectionHelpers.SuspendableFrame_State);
            generator.Switch(labels);
            generator.DefineLabelPosition(fallThrough);
        }
    }
}
