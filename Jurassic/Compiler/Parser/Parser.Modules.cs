using System;
using System.Collections.Generic;
using System.Linq;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The parts of the parser for module code: import and export declarations, import calls
    /// and import.meta.
    /// </summary>
    internal sealed partial class Parser
    {
        /// <summary>
        /// Determines whether the next token is the given contextual keyword (written without
        /// escape sequences), e.g. "as" or "from".
        /// </summary>
        /// <param name="name"> The keyword. </param>
        /// <returns> <c>true</c> if the next token is the keyword. </returns>
        private bool IsContextualKeyword(string name)
        {
            return this.nextToken is IdentifierToken identifier && identifier.Name == name && !identifier.IsEscaped;
        }

        /// <summary>
        /// Consumes the given contextual keyword, e.g. "as" or "from", or throws a SyntaxError.
        /// </summary>
        /// <param name="name"> The keyword. </param>
        private void ExpectContextualKeyword(string name)
        {
            if (!IsContextualKeyword(name))
                throw new SyntaxErrorException($"Expected '{name}' but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
            Consume();
        }

        /// <summary>
        /// Reads a ModuleExportName: an IdentifierName (which can be a reserved word) or a string
        /// literal.
        /// </summary>
        /// <param name="isString"> Set to <c>true</c> if the name is a string literal. </param>
        /// <param name="isReservedWord"> Set to <c>true</c> if the name is a reserved word (so it
        /// cannot be a binding). </param>
        /// <returns> The name. </returns>
        private string ReadModuleExportName(out bool isString, out bool isReservedWord)
        {
            isString = false;
            isReservedWord = false;
            string name;
            if (this.nextToken is StringLiteralToken stringToken)
            {
                // The string must be well-formed Unicode (no lone surrogates).
                name = stringToken.Value;
                for (int i = 0; i < name.Length; i++)
                {
                    if (char.IsHighSurrogate(name[i]) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1]))
                        i++;
                    else if (char.IsSurrogate(name[i]))
                        throw new SyntaxErrorException("A module export name cannot contain a lone surrogate.", this.LineNumber, this.SourcePath);
                }
                isString = true;
            }
            else if (this.nextToken is IdentifierToken identifier)
            {
                name = identifier.Name;
                isReservedWord = identifier.IsEscapedReservedWord;
            }
            else if (this.nextToken is KeywordToken keyword)
            {
                name = keyword.Text;
                isReservedWord = true;
            }
            else if (this.nextToken is LiteralToken literal && literal.IsKeyword)
            {
                name = literal.Text;
                isReservedWord = true;
            }
            else
                throw new SyntaxErrorException($"Expected a name but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
            Consume();
            return name;
        }

        /// <summary>
        /// Reads an ImportedBinding: a binding identifier.
        /// </summary>
        /// <returns> The name. </returns>
        private string ParseImportedBinding()
        {
            var name = ExpectIdentifier();
            ValidateVariableName(name);
            return name;
        }

        /// <summary>
        /// Reads a module specifier (a string literal) and an optional with clause (the import
        /// attributes).
        /// </summary>
        /// <returns> The module request. </returns>
        private ModuleRequest ParseModuleRequest()
        {
            if (!(this.nextToken is StringLiteralToken specifier))
                throw new SyntaxErrorException($"Expected a module specifier but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
            Consume();

            // with { type: "json" }
            Dictionary<string, string> attributes = null;
            if (this.nextToken == KeywordToken.With)
            {
                Consume();
                this.Expect(PunctuatorToken.LeftBrace);
                attributes = new Dictionary<string, string>();
                while (this.nextToken != PunctuatorToken.RightBrace)
                {
                    var key = ReadModuleExportName(out _, out _);
                    this.Expect(PunctuatorToken.Colon);
                    if (!(this.nextToken is StringLiteralToken value))
                        throw new SyntaxErrorException($"Expected a string but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
                    if (attributes.ContainsKey(key))
                        throw new SyntaxErrorException($"Duplicate import attribute '{key}'.", this.LineNumber, this.SourcePath);
                    attributes.Add(key, value.Value);
                    Consume();
                    if (this.nextToken == PunctuatorToken.Comma)
                        Consume();
                    else if (this.nextToken != PunctuatorToken.RightBrace)
                        throw new SyntaxErrorException($"Expected ',' or '}}' but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
                }
                Consume();
            }
            return this.moduleInfo.AddRequest(new ModuleRequest(specifier.Value, attributes));
        }

        /// <summary>
        /// Parses an import declaration, e.g. "import a, { b as c } from 'm';".
        /// </summary>
        /// <returns> An empty statement: the bindings are created when the module is linked. </returns>
        private Statement ParseImportDeclaration()
        {
            this.labelsForCurrentStatement.Clear();
            this.Expect(KeywordToken.Import);
            int lineNumber = this.LineNumber;

            // import "m";
            if (this.nextToken is StringLiteralToken)
            {
                ParseModuleRequest();
                ExpectEndOfStatement();
                return new EmptyStatement(this.labelsForCurrentStatement);
            }

            // The import clause.
            var entries = new List<ImportEntry>();
            bool more = true;
            if (this.nextToken is IdentifierToken)
            {
                // A default import: "import a from 'm'".
                entries.Add(new ImportEntry { ImportName = "default", LocalName = ParseImportedBinding() });
                if (this.nextToken == PunctuatorToken.Comma)
                    Consume();
                else
                    more = false;
            }
            if (more)
            {
                if (this.nextToken == PunctuatorToken.Multiply)
                {
                    // A namespace import: "import * as ns from 'm'".
                    Consume();
                    ExpectContextualKeyword("as");
                    entries.Add(new ImportEntry { ImportName = null, LocalName = ParseImportedBinding() });
                }
                else if (this.nextToken == PunctuatorToken.LeftBrace)
                {
                    // Named imports: "import { a, b as c, 'd' as e } from 'm'".
                    Consume();
                    while (this.nextToken != PunctuatorToken.RightBrace)
                    {
                        var nameToken = this.nextToken;
                        var importName = ReadModuleExportName(out bool isString, out bool isReservedWord);
                        string localName;
                        if (IsContextualKeyword("as"))
                        {
                            Consume();
                            localName = ParseImportedBinding();
                        }
                        else
                        {
                            // The name is also the binding: it must be an identifier.
                            if (isString || isReservedWord || !(nameToken is IdentifierToken))
                                throw new SyntaxErrorException($"Expected 'as' after '{importName}'.", this.LineNumber, this.SourcePath);
                            ValidateVariableName(importName);
                            localName = importName;
                        }
                        entries.Add(new ImportEntry { ImportName = importName, LocalName = localName });
                        if (this.nextToken == PunctuatorToken.Comma)
                            Consume();
                        else if (this.nextToken != PunctuatorToken.RightBrace)
                            throw new SyntaxErrorException($"Expected ',' or '}}' but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
                    }
                    Consume();
                }
                else
                    throw new SyntaxErrorException($"Unexpected token {Token.ToText(this.nextToken)} in import declaration.", this.LineNumber, this.SourcePath);
            }

            ExpectContextualKeyword("from");
            var request = ParseModuleRequest();
            ExpectEndOfStatement();

            // The imported names are lexical declarations of the module (immutable bindings).
            foreach (var entry in entries)
            {
                entry.ModuleRequest = request;
                if (!this.currentScope.TryDeclareLexicalName(entry.LocalName, Scope.LexicalDeclarationKind.Other, strictMode: true))
                    throw new SyntaxErrorException($"Identifier '{entry.LocalName}' has already been declared.", lineNumber, this.SourcePath);
                this.currentScope.DeclareVariable(KeywordToken.Const, entry.LocalName);
                this.moduleInfo.ImportEntries.Add(entry);
            }
            return new EmptyStatement(this.labelsForCurrentStatement);
        }

        /// <summary>
        /// Records an export entry; an exported name can only be exported once.
        /// </summary>
        /// <param name="entry"> The export entry. </param>
        private void AddExportEntry(ExportEntry entry)
        {
            if (entry.ExportName != null && this.moduleInfo.ParsedExportEntries.Any(e => e.ExportName == entry.ExportName))
                throw new SyntaxErrorException($"Duplicate export of '{entry.ExportName}'.", this.LineNumber, this.SourcePath);
            this.moduleInfo.ParsedExportEntries.Add(entry);
        }

        /// <summary>
        /// Records a local export: the module exports one of its bindings.
        /// </summary>
        /// <param name="exportName"> The exported name. </param>
        /// <param name="localName"> The name of the binding. </param>
        private void AddLocalExport(string exportName, string localName)
        {
            AddExportEntry(new ExportEntry { Kind = ExportEntryKind.Local, ExportName = exportName, LocalName = localName });
        }

        /// <summary>
        /// Parses an export declaration, e.g. "export let a = 1;" or "export { a as b };".
        /// </summary>
        /// <returns> The statement that the declaration contains, or an empty statement. </returns>
        private Statement ParseExportDeclaration()
        {
            this.labelsForCurrentStatement.Clear();
            this.Expect(KeywordToken.Export);

            // export * from 'm';  export * as ns from 'm';
            if (this.nextToken == PunctuatorToken.Multiply)
            {
                Consume();
                string exportName = null;
                if (IsContextualKeyword("as"))
                {
                    Consume();
                    exportName = ReadModuleExportName(out _, out _);
                }
                ExpectContextualKeyword("from");
                var request = ParseModuleRequest();
                ExpectEndOfStatement();
                if (exportName == null)
                    AddExportEntry(new ExportEntry { Kind = ExportEntryKind.Star, ModuleRequest = request });
                else
                    AddExportEntry(new ExportEntry { Kind = ExportEntryKind.IndirectNamespace, ExportName = exportName, ModuleRequest = request });
                return new EmptyStatement(this.labelsForCurrentStatement);
            }

            // export { a, b as c };  export { a, b as c } from 'm';
            if (this.nextToken == PunctuatorToken.LeftBrace)
            {
                Consume();
                var specifiers = new List<(string LocalName, bool IsBinding, string ExportName, int LineNumber)>();
                while (this.nextToken != PunctuatorToken.RightBrace)
                {
                    int lineNumber = this.LineNumber;
                    var nameToken = this.nextToken;
                    var localName = ReadModuleExportName(out bool isString, out bool isReservedWord);
                    var exportName = localName;
                    if (IsContextualKeyword("as"))
                    {
                        Consume();
                        exportName = ReadModuleExportName(out _, out _);
                    }
                    specifiers.Add((localName, !isString && !isReservedWord && nameToken is IdentifierToken, exportName, lineNumber));
                    if (this.nextToken == PunctuatorToken.Comma)
                        Consume();
                    else if (this.nextToken != PunctuatorToken.RightBrace)
                        throw new SyntaxErrorException($"Expected ',' or '}}' but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
                }
                Consume();

                if (IsContextualKeyword("from"))
                {
                    Consume();
                    var request = ParseModuleRequest();
                    ExpectEndOfStatement();
                    foreach (var specifier in specifiers)
                        AddExportEntry(new ExportEntry { Kind = ExportEntryKind.Indirect, ExportName = specifier.ExportName, ModuleRequest = request, ImportName = specifier.LocalName });
                }
                else
                {
                    ExpectEndOfStatement();
                    foreach (var specifier in specifiers)
                    {
                        // Without "from", the names refer to bindings of the module.
                        if (!specifier.IsBinding)
                            throw new SyntaxErrorException($"'{specifier.LocalName}' is not a valid binding to export.", specifier.LineNumber, this.SourcePath);
                        AddLocalExport(specifier.ExportName, specifier.LocalName);
                        this.moduleInfo.ExportedBindings.Add(new KeyValuePair<string, int>(specifier.LocalName, specifier.LineNumber));
                    }
                }
                return new EmptyStatement(this.labelsForCurrentStatement);
            }

            // export default ...
            if (this.nextToken == KeywordToken.Default)
            {
                Consume();
                if (this.nextToken == KeywordToken.Function ||
                    (this.nextToken == IdentifierToken.Async && GetAsyncFunctionAhead() == AsyncFunctionAhead.Function))
                {
                    var functionDeclaration = ParseFunctionDeclaration(isDefaultExport: true);
                    AddLocalExport("default", this.lastDeclaredName);
                    return functionDeclaration;
                }
                if (this.nextToken == KeywordToken.Class)
                {
                    var classDeclaration = ParseClassDeclaration(isDefaultExport: true);
                    AddLocalExport("default", this.lastDeclaredName);
                    return classDeclaration;
                }

                // export default expression;  The value is bound to "*default*", and an
                // anonymous function or class is named "default".
                var start = this.PositionAfterWhitespace;
                var expression = ParseExpression(PunctuatorToken.Semicolon, PunctuatorToken.Comma);
                ExpectEndOfStatement();
                FunctionExpression.InferName(expression, "default");
                CheckDeclaration(this.currentScope.TryDeclareLexicalName(ModuleInfo.DefaultBindingName, Scope.LexicalDeclarationKind.Other, strictMode: true), "default");
                this.currentScope.DeclareVariable(KeywordToken.Let, ModuleInfo.DefaultBindingName);
                AddLocalExport("default", ModuleInfo.DefaultBindingName);
                var result = new ExpressionStatement(this.labelsForCurrentStatement,
                    new AssignmentExpression(this.currentScope, ModuleInfo.DefaultBindingName, expression, isInitialization: true));
                result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);
                result.ContributesToEvalResult = false;
                return result;
            }

            // export var / let / const
            if (this.nextToken == KeywordToken.Var || this.nextToken == KeywordToken.Let || this.nextToken == KeywordToken.Const)
            {
                var declaration = ParseVarLetOrConst((KeywordToken)this.nextToken);
                foreach (var variable in declaration.Declarations)
                {
                    if (variable.Pattern != null)
                    {
                        foreach (var name in variable.Pattern.BoundNames)
                            AddLocalExport(name, name);
                    }
                    else
                        AddLocalExport(variable.VariableName, variable.VariableName);
                }
                return declaration;
            }

            // export function / async function / class
            if (this.nextToken == KeywordToken.Function ||
                (this.nextToken == IdentifierToken.Async && GetAsyncFunctionAhead() == AsyncFunctionAhead.Function))
            {
                var functionDeclaration = ParseFunctionDeclaration();
                AddLocalExport(this.lastDeclaredName, this.lastDeclaredName);
                return functionDeclaration;
            }
            if (this.nextToken == KeywordToken.Class)
            {
                var classDeclaration = ParseClassDeclaration();
                AddLocalExport(this.lastDeclaredName, this.lastDeclaredName);
                return classDeclaration;
            }

            throw new SyntaxErrorException($"Unexpected token {Token.ToText(this.nextToken)} after 'export'.", this.LineNumber, this.SourcePath);
        }

        /// <summary>
        /// Checks the early errors of a module that need the whole module, and sorts the export
        /// entries.
        /// </summary>
        private void FinishModule()
        {
            // An exported binding must be declared in the module.
            foreach (var binding in this.moduleInfo.ExportedBindings)
            {
                if (!this.initialScope.HasVarOrLexicalDeclaration(binding.Key))
                    throw new SyntaxErrorException($"Export '{binding.Key}' is not defined in the module.", binding.Value, this.SourcePath);
            }
            this.moduleInfo.ClassifyExportEntries();
        }

        /// <summary>
        /// Parses an import call ("import(specifier)" or "import(specifier, options)") or
        /// "import.meta".  The next token is "import".
        /// </summary>
        /// <param name="unboundOperator"> The operator that the expression is an operand of, if
        /// any. </param>
        /// <returns> The expression. </returns>
        private Expression ParseImportExpression(OperatorExpression unboundOperator)
        {
            this.Expect(KeywordToken.Import);

            // import.meta
            if (this.nextToken == PunctuatorToken.Dot)
            {
                Consume();
                if (!IsContextualKeyword("meta"))
                    throw new SyntaxErrorException($"Expected 'meta' but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
                if (!this.isModule)
                    throw new SyntaxErrorException("import.meta is only allowed in module code.", this.LineNumber, this.SourcePath);
                Consume(ParserExpressionState.Operator);
                return new ImportMetaExpression();
            }

            if (this.nextToken != PunctuatorToken.LeftParenthesis)
                throw new SyntaxErrorException("Unexpected token 'import' in expression.", this.LineNumber, this.SourcePath);
            if (unboundOperator != null && unboundOperator.OperatorType == OperatorType.New && unboundOperator.AcceptingOperands)
                throw new SyntaxErrorException("import() cannot be used with new.", this.LineNumber, this.SourcePath);
            Consume();
            if (this.nextToken == PunctuatorToken.RightParenthesis || this.nextToken == PunctuatorToken.Ellipsis)
                throw new SyntaxErrorException($"Unexpected token {Token.ToText(this.nextToken)} in import().", this.LineNumber, this.SourcePath);
            var specifier = ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightParenthesis);
            Expression options = null;
            if (this.nextToken == PunctuatorToken.Comma)
            {
                Consume();
                if (this.nextToken != PunctuatorToken.RightParenthesis)
                {
                    if (this.nextToken == PunctuatorToken.Ellipsis)
                        throw new SyntaxErrorException("Unexpected token '...' in import().", this.LineNumber, this.SourcePath);
                    options = ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightParenthesis);
                    if (this.nextToken == PunctuatorToken.Comma)
                        Consume();
                }
            }
            if (this.nextToken != PunctuatorToken.RightParenthesis)
                throw new SyntaxErrorException($"Expected ')' but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);
            Consume(ParserExpressionState.Operator);
            return new ImportCallExpression(specifier, options);
        }
    }
}
