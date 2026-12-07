using System;
using System.Collections.Generic;

namespace Jurassic.Compiler
{

    /// <summary>
    /// Represents a function declaration in a block, in non-strict code: when it is evaluated,
    /// the function is copied from the binding of the block to the var binding of the same name
    /// (Annex B.3.3).
    /// </summary>
    internal class BlockFunctionDeclarationStatement : Statement
    {
        /// <summary>
        /// Creates a new BlockFunctionDeclarationStatement instance.
        /// </summary>
        /// <param name="labels"> The labels that are associated with this statement. </param>
        /// <param name="blockScope"> The block scope the function is declared in. </param>
        /// <param name="name"> The name of the function. </param>
        public BlockFunctionDeclarationStatement(IList<string> labels, Scope blockScope, string name)
            : base(labels)
        {
            this.BlockScope = blockScope ?? throw new ArgumentNullException(nameof(blockScope));
            this.Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        /// <summary>
        /// Gets the block scope the function is declared in.
        /// </summary>
        public Scope BlockScope { get; }

        /// <summary>
        /// Gets the name of the function.
        /// </summary>
        public string Name { get; }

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

            this.BlockScope.GenerateAnnexBFunctionBinding(this.Name, generator, optimizationInfo);

            // Generate code for the end of the statement.
            GenerateEndOfStatement(generator, optimizationInfo, statementLocals);
        }

        /// <summary>
        /// Converts the statement to a string.
        /// </summary>
        /// <param name="indentLevel"> The number of tabs to include before the statement. </param>
        /// <returns> A string representing this statement. </returns>
        public override string ToString(int indentLevel)
        {
            return new string('\t', indentLevel) + "function " + this.Name + "() { }";
        }
    }

}
