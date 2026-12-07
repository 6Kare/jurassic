using System;
using System.Collections.Generic;
using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a function call used as the target of a for-in or for-of loop in non-strict
    /// code, e.g. "for (f() in obj)": the call is evaluated, then a ReferenceError is thrown
    /// (Annex B, runtime errors for function call assignment targets).
    /// </summary>
    internal sealed class CallAssignmentTargetExpression : Expression, IReferenceExpression
    {
        /// <summary>
        /// Creates a new instance.
        /// </summary>
        /// <param name="call"> The function call expression. </param>
        public CallAssignmentTargetExpression(Expression call)
        {
            this.Call = call ?? throw new ArgumentNullException(nameof(call));
        }

        /// <summary>
        /// Gets the function call expression.
        /// </summary>
        public Expression Call { get; }

        /// <summary>
        /// Gets the static type of the reference.
        /// </summary>
        public PrimitiveType Type
        {
            get { return PrimitiveType.Any; }
        }

        /// <summary>
        /// Evaluates the function call, then throws a ReferenceError.
        /// </summary>
        public void GenerateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            this.Call.GenerateCode(generator, optimizationInfo);
            generator.Pop();
            EmitHelpers.EmitThrow(generator, ErrorType.ReferenceError, "Invalid left-hand side in assignment", optimizationInfo);
        }

        /// <summary>
        /// Does nothing: the reference is never created.
        /// </summary>
        public void DuplicateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
        }

        /// <summary>
        /// Pushes undefined (this code is never reached).
        /// </summary>
        public void GenerateGet(ILGenerator generator, OptimizationInfo optimizationInfo, bool throwIfUnresolvable)
        {
            EmitHelpers.EmitUndefined(generator);
        }

        /// <summary>
        /// Pops the value (this code is never reached).
        /// </summary>
        public void GenerateSet(ILGenerator generator, OptimizationInfo optimizationInfo, PrimitiveType valueType)
        {
            generator.Pop();
        }

        /// <summary>
        /// Pushes true (this code is never reached).
        /// </summary>
        public void GenerateDelete(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            generator.LoadBoolean(true);
        }

        /// <summary>
        /// Generates CIL for the expression: the call, then a ReferenceError.
        /// </summary>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            GenerateReference(generator, optimizationInfo);
            EmitHelpers.EmitUndefined(generator);
        }

        /// <summary>
        /// Gets an enumerable list of child nodes in the abstract syntax tree.
        /// </summary>
        public override IEnumerable<AstNode> ChildNodes
        {
            get { yield return this.Call; }
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        public override string ToString()
        {
            return this.Call.ToString();
        }
    }
}
