using System;
using System.Collections.Generic;
using System.Text;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents an element of a destructuring pattern.
    /// </summary>
    internal sealed class PatternElement
    {
        /// <summary>
        /// Gets or sets the target the value is assigned to: a variable name, a member access
        /// or a nested pattern.  <c>null</c> for an elision in an array pattern ("[, a]").
        /// </summary>
        public Expression Target { get; set; }

        /// <summary>
        /// Gets or sets the value used if the value is undefined.  Can be <c>null</c>.
        /// </summary>
        public Expression DefaultValue { get; set; }

        /// <summary>
        /// Gets or sets the property key, in an object pattern (not for a rest element).
        /// </summary>
        public PropertyName Key { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether this is a rest element ("...a"), which
        /// receives the remaining values.
        /// </summary>
        public bool IsRest { get; set; }
    }

    /// <summary>
    /// Represents a destructuring pattern, e.g. "[a, b]" or "{ a, b: c }".  The pattern is the
    /// target of an assignment: setting it assigns the parts of the value to the targets of its
    /// elements.
    /// </summary>
    internal abstract class PatternExpression : Expression, IReferenceExpression
    {
        /// <summary>
        /// Creates a new pattern.
        /// </summary>
        /// <param name="elements"> The elements of the pattern. </param>
        protected PatternExpression(IList<PatternElement> elements)
        {
            this.Elements = elements ?? throw new ArgumentNullException(nameof(elements));

            // An anonymous function in a default value is named after its variable, e.g.
            // "[f = function () {}]".
            foreach (var element in elements)
                if (element.Target is NameExpression name && element.DefaultValue != null)
                    FunctionExpression.InferName(element.DefaultValue, name.Name);
        }

        /// <summary>
        /// Gets the elements of the pattern.
        /// </summary>
        public IList<PatternElement> Elements { get; }

        /// <summary>
        /// Gets the names of the variables the pattern assigns to (BoundNames), in order.
        /// </summary>
        public IEnumerable<string> BoundNames
        {
            get
            {
                foreach (var element in this.Elements)
                {
                    if (element.Target is NameExpression name)
                        yield return name.Name;
                    else if (element.Target is PatternExpression pattern)
                        foreach (var boundName in pattern.BoundNames)
                            yield return boundName;
                }
            }
        }

        /// <summary>
        /// Makes the names of a var declaration pattern assign to their bindings: a var binding
        /// is set through ResolveBinding and PutValue (BindingInitialization with an undefined
        /// environment), so it is resolved before the value is read, e.g. inside a with
        /// statement.
        /// </summary>
        internal void MakeVarBindingTargets()
        {
            foreach (var element in this.Elements)
            {
                if (element.Target is NameExpression name)
                    name.IsInitialization = false;
                else if (element.Target is PatternExpression pattern)
                    pattern.MakeVarBindingTargets();
            }
        }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Any; }
        }

        /// <summary>
        /// Gets the static type of the reference.
        /// </summary>
        public PrimitiveType Type
        {
            get { return PrimitiveType.Any; }
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            throw new InvalidOperationException("A destructuring pattern can only be assigned to.");
        }

        /// <summary>
        /// Outputs the values needed to get or set this reference.  A pattern needs none.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void GenerateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
        }

        /// <summary>
        /// Duplicates the values necessary to get or set this reference.  A pattern needs none.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void DuplicateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
        }

        /// <summary>
        /// Pushes the value of the reference onto the stack.  Not supported for a pattern.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="throwIfUnresolvable"> Not used. </param>
        public void GenerateGet(ILGenerator generator, OptimizationInfo optimizationInfo, bool throwIfUnresolvable)
        {
            throw new InvalidOperationException("A destructuring pattern can only be assigned to.");
        }

        /// <summary>
        /// Destructures the value on the top of the stack.  The stack must contain nothing else,
        /// because an array pattern uses a protected region.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="valueType"> The primitive type of the value that is on the top of the stack. </param>
        public void GenerateSet(ILGenerator generator, OptimizationInfo optimizationInfo, PrimitiveType valueType)
        {
            GenerateSet(generator, optimizationInfo, valueType, stackMayBeNonEmpty: false);
        }

        /// <summary>
        /// Destructures the value on the top of the stack.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="valueType"> The primitive type of the value that is on the top of the stack. </param>
        /// <param name="stackMayBeNonEmpty"> <c>true</c> if the stack can contain other values
        /// (below the value).  A protected region cannot start then, so an array pattern does
        /// not close its iterator if an element throws. </param>
        public void GenerateSet(ILGenerator generator, OptimizationInfo optimizationInfo, PrimitiveType valueType, bool stackMayBeNonEmpty)
        {
            EmitConversion.ToAny(generator, valueType);
            var value = generator.CreateTemporaryVariable(typeof(object));
            generator.StoreVariable(value);
            GenerateDestructuring(generator, optimizationInfo, value, stackMayBeNonEmpty);
            generator.ReleaseTemporaryVariable(value);
        }

        /// <summary>
        /// Generates the code that assigns the parts of a value to the elements of the pattern.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="value"> The variable containing the value to destructure. </param>
        /// <param name="stackMayBeNonEmpty"> <c>true</c> if the stack can contain other values. </param>
        protected abstract void GenerateDestructuring(ILGenerator generator, OptimizationInfo optimizationInfo, ILLocalVariable value, bool stackMayBeNonEmpty);

        /// <summary>
        /// Generates the code that assigns the value on the top of the stack to the target of an
        /// element, or its default value if the value is undefined.  The reference to the
        /// target must already be on the stack, below the value.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="element"> The element. </param>
        /// <param name="stackMayBeNonEmpty"> <c>true</c> if the stack can contain other values. </param>
        protected static void GenerateElementSet(ILGenerator generator, OptimizationInfo optimizationInfo, PatternElement element, bool stackMayBeNonEmpty)
        {
            if (element.DefaultValue != null)
            {
                // if (value === undefined) value = defaultValue;
                var notUndefined = generator.CreateLabel();
                generator.Duplicate();
                EmitHelpers.EmitUndefined(generator);
                generator.ReinterpretCast(typeof(object));
                generator.BranchIfNotEqual(notUndefined);
                generator.Pop();
                element.DefaultValue.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToAny(generator, element.DefaultValue.ResultType);
                generator.DefineLabelPosition(notUndefined);
            }
            GenerateTargetSet(generator, optimizationInfo, element.Target, PrimitiveType.Any, stackMayBeNonEmpty);
        }

        /// <summary>
        /// Assigns the value on the top of the stack to the target of an element.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="target"> The target. </param>
        /// <param name="valueType"> The type of the value. </param>
        /// <param name="stackMayBeNonEmpty"> <c>true</c> if the stack can contain other values. </param>
        protected static void GenerateTargetSet(ILGenerator generator, OptimizationInfo optimizationInfo, Expression target, PrimitiveType valueType, bool stackMayBeNonEmpty)
        {
            // "eval" and "arguments" cannot be assigned to in strict mode.
            if (optimizationInfo.StrictMode && target is NameExpression name && (name.Name == "eval" || name.Name == "arguments"))
                throw new SyntaxErrorException($"The variable '{name.Name}' cannot be modified in strict mode.", optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);
            if (target is PatternExpression pattern)
                pattern.GenerateSet(generator, optimizationInfo, valueType, stackMayBeNonEmpty);
            else if (target is MemberAccessExpression memberAccess && memberAccess.UsesDeferredReference(optimizationInfo))
                memberAccess.GenerateDeferredSet(generator, optimizationInfo, valueType);
            else
                ((IReferenceExpression)target).GenerateSet(generator, optimizationInfo, valueType);
        }

        /// <summary>
        /// Outputs the reference to the target of an element, before its value is evaluated.  The
        /// object and key of a property reference are converted when the value is assigned.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="target"> The target. </param>
        protected static void GenerateTargetReference(ILGenerator generator, OptimizationInfo optimizationInfo, Expression target)
        {
            if (target is MemberAccessExpression memberAccess && memberAccess.UsesDeferredReference(optimizationInfo))
                memberAccess.GenerateDeferredReference(generator, optimizationInfo);
            else
                ((IReferenceExpression)target).GenerateReference(generator, optimizationInfo);
        }

        /// <summary>
        /// Converts an array or object literal on the left of an assignment, e.g. "[a, b] = c",
        /// to a destructuring assignment pattern.
        /// </summary>
        /// <param name="literal"> An array or object literal. </param>
        /// <param name="lineNumber"> The line number for errors. </param>
        /// <param name="sourcePath"> The source path for errors. </param>
        /// <returns> A pattern. </returns>
        internal static PatternExpression FromLiteral(Expression literal, int lineNumber, string sourcePath)
        {
            var elements = new List<PatternElement>();
            if (literal is ArrayLiteralExpression array)
            {
                for (int i = 0; i < array.Items.Count; i++)
                {
                    var item = array.Items[i];
                    var element = new PatternElement();
                    if (item is SpreadExpression spread)
                    {
                        if (i != array.Items.Count - 1 || array.HasTrailingComma)
                            throw new SyntaxErrorException("A rest element must be the last element.", lineNumber, sourcePath);
                        if (spread.Operand is AssignmentExpression)
                            throw new SyntaxErrorException("A rest element cannot have a default value.", lineNumber, sourcePath);
                        element.IsRest = true;
                        item = spread.Operand;
                    }
                    if (item != null)
                        SetTargetAndDefault(element, item, lineNumber, sourcePath);
                    elements.Add(element);
                }
                return new ArrayPatternExpression(elements);
            }

            var obj = (ObjectLiteralExpression)literal;
            for (int i = 0; i < obj.Properties.Count; i++)
            {
                var property = obj.Properties[i];
                var element = new PatternElement();
                if (property.IsSpread)
                {
                    // The target of a rest element cannot be a pattern.
                    if (i != obj.Properties.Count - 1 || obj.HasTrailingComma)
                        throw new SyntaxErrorException("A rest element must be the last element.", lineNumber, sourcePath);
                    if (property.Value is ArrayLiteralExpression || property.Value is ObjectLiteralExpression || property.Value is AssignmentExpression)
                        throw new SyntaxErrorException("Invalid rest element.", lineNumber, sourcePath);
                    element.IsRest = true;
                    element.Target = ToTarget(property.Value, lineNumber, sourcePath);
                }
                else
                {
                    if (property.Name.IsGetter || property.Name.IsSetter || property.Name.IsGenerator || property.Name.IsAsync)
                        throw new SyntaxErrorException("Invalid destructuring assignment target.", lineNumber, sourcePath);
                    element.Key = property.Name;
                    SetTargetAndDefault(element, property.Value, lineNumber, sourcePath);
                }
                elements.Add(element);
            }
            return new ObjectPatternExpression(elements);
        }

        /// <summary>
        /// Sets the target and default value of an element of an assignment pattern from an
        /// expression such as "a" or "a = 1".
        /// </summary>
        private static void SetTargetAndDefault(PatternElement element, Expression item, int lineNumber, string sourcePath)
        {
            if (item is AssignmentExpression assignment && assignment.OperatorType == OperatorType.Assignment && !element.IsRest)
            {
                element.DefaultValue = assignment.GetOperand(1);
                item = assignment.GetOperand(0);
            }
            element.Target = ToTarget(item, lineNumber, sourcePath);
        }

        /// <summary>
        /// Converts an expression to the target of an element of an assignment pattern.
        /// </summary>
        private static Expression ToTarget(Expression item, int lineNumber, string sourcePath)
        {
            if (OperatorExpression.IsOptionalChain(item))
                throw new SyntaxErrorException("Invalid destructuring assignment target.", lineNumber, sourcePath);
            if (item is ArrayLiteralExpression || item is ObjectLiteralExpression)
                return FromLiteral(item, lineNumber, sourcePath);
            if (item is GroupingExpression grouping && grouping.Operand is IReferenceExpression && !(grouping.Operand is PatternExpression))
                return grouping.Operand;
            if (item is IReferenceExpression)
                return item;
            throw new SyntaxErrorException("Invalid destructuring assignment target.", lineNumber, sourcePath);
        }

        /// <summary>
        /// Deletes the reference.  Not supported for a pattern.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void GenerateDelete(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            throw new InvalidOperationException("A destructuring pattern cannot be deleted.");
        }

        /// <summary>
        /// Gets an enumerable list of child nodes in the abstract syntax tree.
        /// </summary>
        public override IEnumerable<AstNode> ChildNodes
        {
            get
            {
                foreach (var element in this.Elements)
                {
                    if (!element.IsRest && !element.Key.HasStaticName && element.Key.ComputedName != null)
                        yield return element.Key.ComputedName;
                    if (element.Target != null)
                        yield return element.Target;
                    if (element.DefaultValue != null)
                        yield return element.DefaultValue;
                }
            }
        }

        /// <summary>
        /// Appends the target and default value of an element to a string.
        /// </summary>
        /// <param name="result"> The string to append to. </param>
        /// <param name="element"> The element. </param>
        protected static void AppendTarget(StringBuilder result, PatternElement element)
        {
            if (element.IsRest)
                result.Append("...");
            result.Append(element.Target);
            if (element.DefaultValue != null)
            {
                result.Append(" = ");
                result.Append(element.DefaultValue);
            }
        }
    }

    /// <summary>
    /// Represents an array destructuring pattern, e.g. "[a, , b = 1, ...c]".
    /// </summary>
    internal sealed class ArrayPatternExpression : PatternExpression
    {
        /// <summary>
        /// Creates a new array pattern.
        /// </summary>
        /// <param name="elements"> The elements of the pattern. </param>
        public ArrayPatternExpression(IList<PatternElement> elements)
            : base(elements)
        {
        }

        /// <summary>
        /// Generates the code that assigns the values of an iterable to the elements.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="value"> The variable containing the iterable. </param>
        protected override void GenerateDestructuring(ILGenerator generator, OptimizationInfo optimizationInfo, ILLocalVariable value, bool stackMayBeNonEmpty)
        {
            // var iterator = IteratorRecord.ForOf(engine, value);
            // try
            // {
            //   target1 = iterator.StepValue();  (or a default value)
            //   ...
            //   rest = iterator.RestToArray(engine);
            // }
            // catch (exception)
            // {
            //   iterator.CloseOnThrowIfNotDone();
            //   throw;
            // }
            // iterator.CloseIfNotDone();
            EmitHelpers.LoadScriptEngine(generator);
            generator.LoadVariable(value);
            generator.Call(ReflectionHelpers.IteratorRecord_ForOf);
            var iterator = generator.CreateTemporaryVariable(typeof(Library.IteratorRecord));
            generator.StoreVariable(iterator);

            // Without a protected region (when the stack is not empty), the iterator is not
            // closed if an element throws.
            if (stackMayBeNonEmpty)
            {
                GenerateElements(generator, optimizationInfo, iterator, stackMayBeNonEmpty: true);
                generator.LoadVariable(iterator);
                generator.Call(ReflectionHelpers.IteratorRecord_CloseIfNotDone);
                generator.ReleaseTemporaryVariable(iterator);
                return;
            }

            // Jumps out of the protected region must use leave.  In a suspendable function, a
            // default value can suspend and be resumed with a return completion
            // (generator.return()): the jump closes the iterator first.
            var suspendable = optimizationInfo.Suspendable;
            var previousInsideTryCatchOrFinally = optimizationInfo.InsideTryCatchOrFinally;
            var previousCallback = optimizationInfo.LongJumpCallback;
            var previousStackSize = optimizationInfo.LongJumpStackSizeThreshold;
            optimizationInfo.InsideTryCatchOrFinally = true;
            var jumps = new List<ILLabel>();
            var closeTarget = generator.CreateLabel();
            ILLocalVariable jumpIndex = null;
            if (suspendable != null)
            {
                jumpIndex = generator.DeclareVariable(typeof(int));
                generator.LoadInt32(-1);
                generator.StoreVariable(jumpIndex);
                optimizationInfo.LongJumpStackSizeThreshold = optimizationInfo.BreakOrContinueStackSize;
                optimizationInfo.LongJumpCallback = (generator2, label) =>
                {
                    generator2.LoadInt32(jumps.Count);
                    generator2.StoreVariable(jumpIndex);
                    generator2.Leave(closeTarget);
                    jumps.Add(label);
                };
            }
            generator.BeginExceptionBlock();
            suspendable?.BeginRegion(generator);
            GenerateElements(generator, optimizationInfo, iterator, stackMayBeNonEmpty: false);

            suspendable?.EndRegion(generator);

            // An exception: close the iterator, unless the exception cannot be caught.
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
            generator.LoadVariable(iterator);
            generator.Call(ReflectionHelpers.IteratorRecord_CloseOnThrowIfNotDone);
            generator.Rethrow();
            generator.ReleaseTemporaryVariable(exception);
            suspendable?.ExitHandler();
            generator.EndExceptionBlock();
            optimizationInfo.InsideTryCatchOrFinally = previousInsideTryCatchOrFinally;
            optimizationInfo.LongJumpCallback = previousCallback;
            optimizationInfo.LongJumpStackSizeThreshold = previousStackSize;

            // Close the iterator if there are values left.
            generator.DefineLabelPosition(closeTarget);
            generator.LoadVariable(iterator);
            generator.Call(ReflectionHelpers.IteratorRecord_CloseIfNotDone);
            generator.ReleaseTemporaryVariable(iterator);

            // Make the jump, if any.
            if (jumps.Count > 0)
            {
                var switchLabels = new ILLabel[jumps.Count];
                for (int i = 0; i < jumps.Count; i++)
                    switchLabels[i] = generator.CreateLabel();
                var noJump = generator.CreateLabel();
                generator.LoadVariable(jumpIndex);
                generator.Switch(switchLabels);
                generator.Branch(noJump);
                for (int i = 0; i < jumps.Count; i++)
                {
                    generator.DefineLabelPosition(switchLabels[i]);
                    optimizationInfo.EmitLongJump(generator, jumps[i]);
                }
                generator.DefineLabelPosition(noJump);
            }
        }

        /// <summary>
        /// Generates the code that assigns the values of the iterator to the elements.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="iterator"> The variable containing the iterator record. </param>
        /// <param name="stackMayBeNonEmpty"> <c>true</c> if the stack can contain other values. </param>
        private void GenerateElements(ILGenerator generator, OptimizationInfo optimizationInfo, ILLocalVariable iterator, bool stackMayBeNonEmpty)
        {
            foreach (var element in this.Elements)
            {
                // An elision skips a value.
                if (element.Target == null)
                {
                    generator.LoadVariable(iterator);
                    generator.Call(ReflectionHelpers.IteratorRecord_StepValue);
                    generator.Pop();
                    continue;
                }

                GenerateTargetReference(generator, optimizationInfo, element.Target);
                generator.LoadVariable(iterator);
                if (element.IsRest)
                {
                    EmitHelpers.LoadScriptEngine(generator);
                    generator.Call(ReflectionHelpers.IteratorRecord_RestToArray);
                }
                else
                    generator.Call(ReflectionHelpers.IteratorRecord_StepValue);
                GenerateElementSet(generator, optimizationInfo, element, stackMayBeNonEmpty);
            }
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            var result = new StringBuilder("[");
            for (int i = 0; i < this.Elements.Count; i++)
            {
                if (i > 0)
                    result.Append(", ");
                if (this.Elements[i].Target != null)
                    AppendTarget(result, this.Elements[i]);
            }
            if (this.Elements.Count > 0 && this.Elements[this.Elements.Count - 1].Target == null)
                result.Append(",");
            result.Append("]");
            return result.ToString();
        }
    }

    /// <summary>
    /// Represents an object destructuring pattern, e.g. "{ a, b: c = 1, [key]: d, ...e }".
    /// </summary>
    internal sealed class ObjectPatternExpression : PatternExpression
    {
        /// <summary>
        /// Creates a new object pattern.
        /// </summary>
        /// <param name="elements"> The elements of the pattern. </param>
        public ObjectPatternExpression(IList<PatternElement> elements)
            : base(elements)
        {
        }

        /// <summary>
        /// Generates the code that assigns the properties of a value to the elements.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="value"> The variable containing the value. </param>
        protected override void GenerateDestructuring(ILGenerator generator, OptimizationInfo optimizationInfo, ILLocalVariable value, bool stackMayBeNonEmpty)
        {
            // RequireObjectCoercible(value);
            generator.LoadVariable(value);
            generator.Call(ReflectionHelpers.ReflectionHelpers_RequireObjectCoercible);

            // A rest element needs the keys of the other elements.
            ILLocalVariable excludedKeys = null;
            if (this.Elements.Count > 0 && this.Elements[this.Elements.Count - 1].IsRest)
            {
                generator.NewObject(ReflectionHelpers.List_Object_Constructor);
                excludedKeys = generator.CreateTemporaryVariable(typeof(List<object>));
                generator.StoreVariable(excludedKeys);
            }

            var key = generator.CreateTemporaryVariable(typeof(object));
            foreach (var element in this.Elements)
            {
                if (element.IsRest)
                {
                    // target = CopyRestProperties(engine, value, excludedKeys);
                    GenerateTargetReference(generator, optimizationInfo, element.Target);
                    EmitHelpers.LoadScriptEngine(generator);
                    generator.LoadVariable(value);
                    generator.LoadVariable(excludedKeys);
                    generator.Call(ReflectionHelpers.ReflectionHelpers_CopyRestProperties);
                    GenerateTargetSet(generator, optimizationInfo, element.Target, PrimitiveType.Object, stackMayBeNonEmpty);
                    continue;
                }

                // Evaluate the key (before the target reference).
                if (element.Key.HasStaticName)
                    generator.LoadString(element.Key.StaticName);
                else
                {
                    element.Key.ComputedName.GenerateCode(generator, optimizationInfo);
                    EmitConversion.ToPropertyKey(generator, element.Key.ComputedName.ResultType);
                }
                generator.StoreVariable(key);
                if (excludedKeys != null)
                {
                    generator.LoadVariable(excludedKeys);
                    generator.LoadVariable(key);
                    generator.Call(ReflectionHelpers.List_Object_Add);
                }

                // target = GetPatternValue(engine, value, key);  (or a default value)
                GenerateTargetReference(generator, optimizationInfo, element.Target);
                EmitHelpers.LoadScriptEngine(generator);
                generator.LoadVariable(value);
                generator.LoadVariable(key);
                generator.Call(ReflectionHelpers.ReflectionHelpers_GetPatternValue);
                GenerateElementSet(generator, optimizationInfo, element, stackMayBeNonEmpty);
            }
            generator.ReleaseTemporaryVariable(key);
            if (excludedKeys != null)
                generator.ReleaseTemporaryVariable(excludedKeys);
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            var result = new StringBuilder("{");
            for (int i = 0; i < this.Elements.Count; i++)
            {
                result.Append(i > 0 ? ", " : " ");
                var element = this.Elements[i];
                if (!element.IsRest)
                {
                    // The shorthand form, e.g. "{ a = 1 }".
                    if (element.Key.HasStaticName && element.Target is NameExpression name && name.Name == element.Key.StaticName)
                    {
                        AppendTarget(result, element);
                        continue;
                    }
                    if (element.Key.HasStaticName)
                        result.Append(element.Key.StaticName);
                    else
                    {
                        result.Append("[");
                        result.Append(element.Key.ComputedName);
                        result.Append("]");
                    }
                    result.Append(": ");
                }
                AppendTarget(result, element);
            }
            result.Append(this.Elements.Count > 0 ? " }" : "}");
            return result.ToString();
        }
    }
}
