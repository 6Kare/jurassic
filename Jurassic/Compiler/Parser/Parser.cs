using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Converts a series of tokens into an abstract syntax tree.
    /// </summary>
    internal sealed partial class Parser
    {
        private Lexer lexer;
        private SourceCodePosition positionBeforeWhitespace, positionAfterWhitespace;
        private Token nextToken;
        private bool consumedLineTerminator;
        private ParserExpressionState expressionState;
        private Scope initialScope;
        private Scope currentScope;
        private MethodOptimizationHints methodOptimizationHints;
        private List<string> labelsForCurrentStatement = new List<string>();
        private JumpTarget jumpTargets;
        private Token endToken;
        private CompilerOptions options;
        private CodeContext context;
        private bool strictMode;
        private bool newTargetNotAllowed;
        private bool hasNonSimpleParameters;
        private bool isGenerator;
        private bool isAsync;
        private bool generatorDeclarationNotAllowed;

        // Indicates whether the statement being parsed is in a single-statement context (e.g.
        // the body of an if statement or a loop).
        private bool isSingleStatementContext;
        private bool functionDeclarationIsIfStatementBody;
        private bool argumentsNotAllowed;
        private bool isStaticBlock;
        private PrivateNameScope privateNameScope;

        // Module code: "await" is a reserved word everywhere, and import.meta is allowed.
        private bool isModule;

        // The top level of a module, where import and export declarations are allowed (and
        // await expressions are top-level await).
        private bool isModuleTopLevel;

        // The import and export declarations of a module.
        private ModuleInfo moduleInfo;

        // The name bound by the last function or class declaration that was parsed.
        private string lastDeclaredName;

        /// <summary>
        /// The private names declared in a class body, and those used in it, which must be
        /// declared in the class body or in an enclosing one.
        /// </summary>
        private sealed class PrivateNameScope
        {
            public PrivateNameScope(PrivateNameScope outer)
            {
                this.Outer = outer;
            }

            /// <summary>
            /// The private names of the enclosing class body, or <c>null</c>.
            /// </summary>
            public PrivateNameScope Outer { get; }

            /// <summary>
            /// The declared names, in order, with what they are: a combination of
            /// <see cref="PropertyNameFlags.Get"/>, <see cref="PropertyNameFlags.Set"/> and
            /// <see cref="PropertyNameFlags.Static"/>, or <see cref="PropertyNameFlags.None"/>
            /// for a field or method.
            /// </summary>
            public readonly Dictionary<string, PropertyNameFlags> Declared = new Dictionary<string, PropertyNameFlags>();
            public readonly List<string> DeclaredNames = new List<string>();

            /// <summary>
            /// The names used, with the line number of the first use.
            /// </summary>
            public readonly List<KeyValuePair<string, int>> References = new List<KeyValuePair<string, int>>();
        }



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a Parser instance with the given lexer supplying the tokens.
        /// </summary>
        /// <param name="lexer"> The lexical analyser that provides the tokens. </param>
        /// <param name="options"> Options that influence the compiler. </param>
        /// <param name="scope"> The initial scope. </param>
        /// <param name="context"> The context of the code (global, function or eval). </param>
        /// <param name="methodOptimizationHints"> Hints about whether optimization is possible. </param>
        public Parser(Lexer lexer, CompilerOptions options, Scope scope, CodeContext context, MethodOptimizationHints methodOptimizationHints = null)
        {
            this.lexer = lexer ?? throw new ArgumentNullException(nameof(lexer));
            this.lexer.ParserExpressionState = ParserExpressionState.Literal;
            this.lexer.CompatibilityMode = options.CompatibilityMode;
            SetInitialScope(scope);
            this.methodOptimizationHints = methodOptimizationHints ?? new MethodOptimizationHints();
            this.options = options;
            this.context = context;
            this.StrictMode = options.ForceStrictMode;
            if (context == CodeContext.Module)
            {
                // Module code is strict mode code, and an await expression can appear at the
                // top level.
                this.StrictMode = true;
                this.isModule = true;
                this.isModuleTopLevel = true;
                this.isAsync = true;
                this.moduleInfo = new ModuleInfo();
                lexer.IsModule = true;
            }
            this.Consume();
        }

        /// <summary>
        /// Creates a parser that can read the body of a function.
        /// </summary>
        /// <param name="parser"> The parser for the parent context. </param>
        /// <param name="scope"> The function scope. </param>
        /// <param name="optimizationHints"> Hints about whether optimization is possible. </param>
        /// <param name="codeContext"> Indicates the parsing context. </param>
        /// <returns> A new parser. </returns>
        private static Parser CreateFunctionBodyParser(Parser parser, Scope scope, MethodOptimizationHints optimizationHints, CodeContext codeContext)
        {
            var result = (Parser)parser.MemberwiseClone();
            result.SetInitialScope(scope);
            result.methodOptimizationHints = optimizationHints;
            result.context = codeContext;
            result.endToken = PunctuatorToken.RightBrace;
            result.newTargetNotAllowed = false;
            result.hasNonSimpleParameters = false;
            result.isGenerator = false;
            result.isAsync = false;
            result.argumentsNotAllowed = false;
            result.isStaticBlock = false;
            result.isModuleTopLevel = false;
            result.jumpTargets = null;
            return result;
        }



        //     PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the line number of the next token.
        /// </summary>
        public int LineNumber
        {
            get { return this.positionAfterWhitespace.Line; }
        }

        /// <summary>
        /// Gets the source text between the given positions (for Function.prototype.toString),
        /// or <c>null</c> if it is not known.
        /// </summary>
        /// <param name="start"> The position of the first character. </param>
        /// <param name="end"> The position after the last character. </param>
        /// <returns> The source text. </returns>
        private string GetSourceText(SourceCodePosition start, SourceCodePosition end)
        {
            if (start.Offset < 0 || end.Offset < 0)
                return null;
            return this.lexer.GetSourceText(start.Offset, end.Offset);
        }

        /// <summary>
        /// Gets the position just after the last character of the previously consumed token.
        /// </summary>
        public SourceCodePosition PositionBeforeWhitespace
        {
            get { return this.positionBeforeWhitespace; }
        }

        /// <summary>
        /// Gets the position of the first character of the next token.
        /// </summary>
        public SourceCodePosition PositionAfterWhitespace
        {
            get { return this.positionAfterWhitespace; }
        }

        /// <summary>
        /// Gets the path or URL of the source file.  Can be <c>null</c>.
        /// </summary>
        public string SourcePath
        {
            get { return this.lexer.Source.Path; }
        }

        /// <summary>
        /// Gets or sets a value that indicates whether the parser is operating in strict mode.
        /// </summary>
        public bool StrictMode
        {
            get { return this.strictMode; }
            set
            {
                this.strictMode = value;
                this.lexer.StrictMode = value;
            }
        }

        /// <summary>
        /// Gets or sets a function that determines whether the code that calls a direct eval is
        /// in a class body that declares a given private name, for parsing the eval code.  Can
        /// be <c>null</c>.
        /// </summary>
        internal Func<string, bool> EvalPrivateNameResolver { get; set; }

        /// <summary>
        /// For direct eval code called from a function: the context of the enclosing (non-arrow)
        /// function, which determines whether new.target, super properties and super calls are
        /// allowed.  <c>null</c> if the eval is not inside a function.
        /// </summary>
        internal CodeContext? EvalEnclosingContext { get; set; }

        /// <summary>
        /// For direct eval code called from a class field initializer or static block: the
        /// identifier 'arguments' is not allowed.
        /// </summary>
        internal bool EvalArgumentsNotAllowed
        {
            set { this.argumentsNotAllowed = value; }
        }

        /// <summary>
        /// Gets the context that determines whether new.target and super are allowed: the
        /// context of the enclosing function, for direct eval code.
        /// </summary>
        private CodeContext? SuperAndNewTargetContext
        {
            get
            {
                if (IsInFunctionContext)
                    return this.context;
                if (this.context == CodeContext.Eval)
                    return this.EvalEnclosingContext;
                return null;
            }
        }

        /// <summary>
        /// For module code: the import and export declarations (Parse() must be called first).
        /// </summary>
        internal ModuleInfo ModuleInfo
        {
            get { return this.moduleInfo; }
        }

        /// <summary>
        /// The top-level scope.
        /// </summary>
        public Scope BaseScope
        {
            get { return this.initialScope; }
        }

        /// <summary>
        /// Gets optimization information about the code that was parsed (Parse() must be called
        /// first).
        /// </summary>
        public MethodOptimizationHints MethodOptimizationHints
        {
            get { return this.methodOptimizationHints; }
        }

        /// <summary>
        /// Indicates whether we are parsing in a function context (including constructors and class functions).
        /// </summary>
        public bool IsInFunctionContext
        {
            get {  return this.context == CodeContext.Function ||
                    this.context == CodeContext.ObjectLiteralFunction ||
                    this.context == CodeContext.ClassFunction ||
                    this.context == CodeContext.Constructor ||
                    this.context == CodeContext.DerivedConstructor;  }
        }



        //     VARIABLES
        //_________________________________________________________________________________________
     
        /// <summary>
        /// Throws an exception if the variable name is invalid.
        /// </summary>
        /// <param name="name"> The name of the variable to check. </param>
        private void ValidateVariableName(string name)
        {
            // In strict mode, the variable name cannot be "eval" or "arguments".
            if (this.StrictMode == true && (name == "eval" || name == "arguments"))
                throw new SyntaxErrorException(string.Format("The variable name cannot be '{0}' in strict mode.", name), this.LineNumber, this.SourcePath);

            // In a generator, "yield" is a keyword.
            if (this.isGenerator && name == "yield")
                throw new SyntaxErrorException("The variable name cannot be 'yield' in a generator.", this.LineNumber, this.SourcePath);

            // In an async function, "await" is a keyword.
            if (this.isAsync && name == "await")
                throw new SyntaxErrorException("The variable name cannot be 'await' in an async function.", this.LineNumber, this.SourcePath);

            // In module code, "await" is a reserved word.
            if (this.isModule && name == "await")
                throw new SyntaxErrorException("The variable name cannot be 'await' in module code.", this.LineNumber, this.SourcePath);

            // In a class static block, "await" is reserved.
            if (this.isStaticBlock && name == "await")
                throw new SyntaxErrorException("The variable name cannot be 'await' in a class static block.", this.LineNumber, this.SourcePath);

            // Record each occurance of a variable name.
            this.methodOptimizationHints.EncounteredVariable(name);
        }

        /// <summary>
        /// Makes the parser read the body of a generator or async function (used for functions
        /// created from source text, e.g. by the GeneratorFunction constructor).
        /// </summary>
        /// <param name="isGenerator"> <c>true</c> if the body is a generator body. </param>
        /// <param name="isAsync"> <c>true</c> if the body is an async body. </param>
        internal void SetFunctionKind(bool isGenerator, bool isAsync)
        {
            this.isGenerator = isGenerator;
            this.isAsync = isAsync;
        }

        /// <summary>
        /// Throws a syntax error if the parameters of a generator contain "yield", or the
        /// parameters of an async function contain "await".
        /// </summary>
        /// <param name="arguments"> The parameters. </param>
        /// <param name="isGenerator"> <c>true</c> for a generator. </param>
        /// <param name="isAsync"> <c>true</c> for an async function. </param>
        /// <param name="lineNumber"> The line number for the error. </param>
        /// <param name="sourcePath"> The source path for the error. </param>
        internal static void CheckGeneratorOrAsyncParameters(IList<FunctionArgument> arguments, bool isGenerator, bool isAsync, int lineNumber, string sourcePath)
        {
            if (isGenerator && arguments.Any(a => a.BoundNames.Contains("yield") ||
                    (a.DefaultValue != null && ContainsYield(a.DefaultValue)) || (a.Pattern != null && ContainsYield(a.Pattern))))
                throw new SyntaxErrorException("Generator parameters cannot contain 'yield'.", lineNumber, sourcePath);
            if (isAsync)
                CheckAsyncParameters(arguments, lineNumber, sourcePath);
        }

        /// <summary>
        /// Throws a syntax error if the parameters of an async function contain "await".
        /// </summary>
        /// <param name="arguments"> The parameters. </param>
        /// <param name="lineNumber"> The line number for the error. </param>
        /// <param name="sourcePath"> The source path for the error. </param>
        private static void CheckAsyncParameters(IList<FunctionArgument> arguments, int lineNumber, string sourcePath)
        {
            if (arguments.Any(a => a.BoundNames.Contains("await") ||
                    (a.DefaultValue != null && ContainsAwait(a.DefaultValue)) || (a.Pattern != null && ContainsAwait(a.Pattern))))
                throw new SyntaxErrorException("Async function parameters cannot contain 'await'.", lineNumber, sourcePath);
        }

        /// <summary>
        /// Determines whether the parameters of the given node, if it is an arrow function,
        /// contain a name matching the predicate (arrow parameters inherit the [Yield] and
        /// [Await] parameters of the enclosing context; arrow bodies do not).
        /// </summary>
        private static bool ArrowParametersContain(AstNode node, Func<AstNode, bool> contains, string name)
        {
            if (!(node is FunctionExpression function) || !function.IsArrowFunction)
                return false;
            return function.Arguments.Any(a => a.BoundNames.Contains(name) ||
                (a.DefaultValue != null && contains(a.DefaultValue)) || (a.Pattern != null && contains(a.Pattern)));
        }

        /// <summary>
        /// Determines whether the given node contains a yield expression or a reference to
        /// "yield" (not looking inside nested functions, except arrow function parameters).
        /// </summary>
        /// <param name="node"> The node to check. </param>
        /// <returns> <c>true</c> if the node contains "yield". </returns>
        private static bool ContainsYield(AstNode node)
        {
            if (node is YieldExpression || (node is NameExpression name && name.Name == "yield"))
                return true;
            if (ArrowParametersContain(node, ContainsYield, "yield"))
                return true;
            foreach (var child in node.ChildNodes)
                if (ContainsYield(child))
                    return true;
            return false;
        }

        /// <summary>
        /// Determines whether the given node contains a yield or await expression (not looking
        /// inside nested functions).
        /// </summary>
        /// <param name="node"> The node to check. </param>
        /// <returns> <c>true</c> if the node contains a yield or await expression. </returns>
        private static bool ContainsYieldOrAwaitExpression(AstNode node)
        {
            if (node is YieldExpression || node is AwaitExpression)
                return true;
            foreach (var child in node.ChildNodes)
                if (ContainsYieldOrAwaitExpression(child))
                    return true;
            return false;
        }

        /// <summary>
        /// Determines whether the given node contains an await expression or a reference to
        /// "await" (not looking inside nested functions, except arrow function parameters).
        /// </summary>
        /// <param name="node"> The node to check. </param>
        /// <returns> <c>true</c> if the node contains "await". </returns>
        private static bool ContainsAwait(AstNode node)
        {
            if (node is AwaitExpression || (node is NameExpression name && name.Name == "await"))
                return true;
            if (ArrowParametersContain(node, ContainsAwait, "await"))
                return true;
            foreach (var child in node.ChildNodes)
                if (ContainsAwait(child))
                    return true;
            return false;
        }



        //     TOKEN HELPERS
        //_________________________________________________________________________________________

        /// <summary>
        /// Discards the current token and reads the next one.
        /// </summary>
        /// <param name="expressionState"> Indicates whether the next token can be a literal or an
        /// operator. </param>
        private void Consume(ParserExpressionState expressionState = ParserExpressionState.Literal)
        {
            this.expressionState = expressionState;
            this.lexer.ParserExpressionState = expressionState;
            this.consumedLineTerminator = false;
            this.positionBeforeWhitespace = new SourceCodePosition(this.lexer.LineNumber, this.lexer.ColumnNumber, this.lexer.Offset);
            this.positionAfterWhitespace = this.positionBeforeWhitespace;
            while (true)
            {
                if (expressionState == ParserExpressionState.TemplateContinuation)
                    this.nextToken = this.lexer.ReadTemplateContinuation();
                else
                    this.nextToken = this.lexer.NextToken();
                if ((this.nextToken is WhiteSpaceToken) == false)
                    break;
                if (((WhiteSpaceToken)this.nextToken).LineTerminatorCount > 0)
                    this.consumedLineTerminator = true;
                this.positionAfterWhitespace = new SourceCodePosition(this.lexer.LineNumber, this.lexer.ColumnNumber, this.lexer.Offset);
            }
        }

        /// <summary>
        /// Indicates that the next token is identical to the given one.  Throws an exception if
        /// this is not the case.  Consumes the token.
        /// </summary>
        /// <param name="token"> The expected token. </param>
        private void Expect(Token token)
        {
            if (this.nextToken == token)
                Consume();
            else
                throw new SyntaxErrorException(string.Format("Expected '{0}' but found {1}", token.Text, Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);
        }

        /// <summary>
        /// Indicates that the next token should be an identifier.  Throws an exception if this is
        /// not the case.  Consumes the token.
        /// </summary>
        /// <returns> The identifier name. </returns>
        private string ExpectIdentifier()
        {
            var token = this.nextToken;
            if (token is IdentifierToken)
            {
                if (((IdentifierToken)token).IsEscapedReservedWord)
                    throw new SyntaxErrorException($"Keyword '{((IdentifierToken)token).Name}' must not contain escaped characters.", this.LineNumber, this.SourcePath);
                Consume();
                return ((IdentifierToken)token).Name;
            }
            else
            {
                throw new SyntaxErrorException(string.Format("Expected identifier but found {0}", Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);
            }
        }

        /// <summary>
        /// Returns a value that indicates whether the current position is a valid position to end
        /// a statement.
        /// </summary>
        /// <returns> <c>true</c> if the current position is a valid position to end a statement;
        /// <c>false</c> otherwise. </returns>
        private bool AtValidEndOfStatement()
        {
            // A statement can be terminator in four ways: by a semi-colon (;), by a right brace (}),
            // by the end of a line or by the end of the program.
            return this.nextToken == PunctuatorToken.Semicolon ||
                this.nextToken == PunctuatorToken.RightBrace ||
                this.consumedLineTerminator == true ||
                this.nextToken == null;
        }

        /// <summary>
        /// Indicates that the next token should end the current statement.  This implies that the
        /// next token is a semicolon, right brace or a line terminator.
        /// </summary>
        private void ExpectEndOfStatement()
        {
            if (this.nextToken == PunctuatorToken.Semicolon)
                Consume();
            else
            {
                // Automatic semi-colon insertion.
                // If an illegal token is found then a semicolon is automatically inserted before
                // the offending token if one or more of the following conditions is true: 
                // 1. The offending token is separated from the previous token by at least one LineTerminator.
                // 2. The offending token is '}'.
                if (this.consumedLineTerminator == true || this.nextToken == PunctuatorToken.RightBrace)
                    return;

                // If the end of the input stream of tokens is encountered and the parser is unable
                // to parse the input token stream as a single complete ECMAScript Program, then a
                // semicolon is automatically inserted at the end of the input stream.
                if (this.nextToken == null)
                    return;

                // Otherwise, throw an error.
                throw new SyntaxErrorException(string.Format("Expected ';' but found {0}", Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);
            }
        }

        //     SCOPE HELPERS
        //_________________________________________________________________________________________

        /// <summary>
        /// Sets the initial scope.
        /// </summary>
        /// <param name="initialScope"> The initial scope </param>
        private void SetInitialScope(Scope initialScope)
        {
            if (initialScope == null)
                throw new ArgumentNullException(nameof(initialScope));
            this.currentScope = this.initialScope = initialScope;
        }

        /// <summary>
        /// Helper class to help manage scopes.
        /// </summary>
        private class ScopeContext : IDisposable
        {
            private readonly Parser parser;
            private readonly Scope previousScope;

            public ScopeContext(Parser parser)
            {
                this.parser = parser;
                previousScope = parser.currentScope;
            }

            public void Dispose()
            {
                parser.currentScope = previousScope;
            }
        }

        /// <summary>
        /// Sets the current scope and returns an object which can be disposed to restore the
        /// previous scope.
        /// </summary>
        /// <param name="scope"> The new scope. </param>
        /// <returns> An object which can be disposed to restore the previous scope. </returns>
        private ScopeContext CreateScopeContext(Scope scope)
        {
            var result = new ScopeContext(this);
            this.currentScope = scope ?? throw new ArgumentNullException(nameof(scope));
            return result;
        }



        //     PARSE METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Parses javascript source code.
        /// </summary>
        /// <returns> An expression that can be executed to run the program represented by the
        /// source code. </returns>
        public Statement Parse()
        {
            // Read the directive prologue.
            var result = new BlockStatement(new string[0], this.initialScope);
            bool prologueHasLegacyOctalEscape = false;
            while (true)
            {
                // Check if we should stop parsing.
                if (this.nextToken == this.endToken)
                    break;

                // A directive must start with a string literal token.  Record it now so that the
                // escape sequence and line continuation information is not lost.
                var directiveToken = this.nextToken as StringLiteralToken;
                if (directiveToken == null)
                    break;

                // If the statement starts with a string literal, it must be an expression.
                var beforeInitialToken = this.PositionAfterWhitespace;
                var expression = ParseExpression(PunctuatorToken.Semicolon);

                // The statement must be added to the AST so that eval("'test'") works.
                var initialStatement = new ExpressionStatement(this.labelsForCurrentStatement, expression);
                initialStatement.SourceSpan = new SourceCodeSpan(beforeInitialToken, this.PositionBeforeWhitespace);
                result.Statements.Add(initialStatement);

                // In order for the expression to be part of the directive prologue, it must
                // consist solely of a string literal.
                if ((expression is LiteralExpression) == false)
                    break;

                // Strict mode directive (which cannot contain escape sequences or line
                // continuations).
                if (directiveToken.Value == "use strict" && directiveToken.EscapeSequenceCount == 0 && directiveToken.LineContinuationCount == 0)
                {
                    // A function with a non-simple parameter list cannot contain this directive.
                    if (this.hasNonSimpleParameters)
                        throw new SyntaxErrorException("Illegal 'use strict' directive in function with non-simple parameter list.", this.LineNumber, this.SourcePath);

                    // An earlier directive cannot contain a legacy octal escape sequence.
                    if (prologueHasLegacyOctalEscape)
                        throw new SyntaxErrorException("Octal escape sequences are not allowed in strict mode.", this.LineNumber, this.SourcePath);
                    this.StrictMode = true;
                }
                if (directiveToken.HasLegacyOctalEscape)
                    prologueHasLegacyOctalEscape = true;

                // Read the end of the statement.  This must happen last so that the lexer has a
                // chance to act on the strict mode flag.
                ExpectEndOfStatement();
            }

            // If this is an eval, and strict mode is on, redefine the scope.
            if (this.StrictMode == true)
                this.initialScope.ConvertToStrictMode();

            // Read zero or more regular statements.
            while (true)
            {
                // Check if we should stop parsing.
                if (this.nextToken == this.endToken)
                    break;

                // Import and export declarations can only appear at the top level of a module.
                if (this.isModuleTopLevel && this.nextToken == KeywordToken.Import &&
                    GetTokenAfterNextToken() != PunctuatorToken.LeftParenthesis && GetTokenAfterNextToken() != PunctuatorToken.Dot)
                {
                    result.Statements.Add(ParseImportDeclaration());
                    continue;
                }
                if (this.isModuleTopLevel && this.nextToken == KeywordToken.Export)
                {
                    result.Statements.Add(ParseExportDeclaration());
                    continue;
                }

                // Parse a single statement.
                result.Statements.Add(ParseStatement(addingToExistingBlock: true));
            }

            if (this.isModuleTopLevel)
                FinishModule();
            return result;
        }

        /// <summary>
        /// Parses any statement other than a function declaration.
        /// </summary>
        /// <param name="addingToExistingBlock"> <c>true</c> if the statement is being added to an
        /// existing block statement, <c>false</c> if the statement represents a new block. </param>
        /// <returns> An expression that represents the statement. </returns>
        private Statement ParseStatement(bool addingToExistingBlock, bool isIfStatementBody = false)
        {
            // Statements can be nested arbitrarily deep.
            ScriptEngine.EnsureSufficientStack();

            // This is a new statement so clear any labels.
            this.labelsForCurrentStatement.Clear();
            this.isSingleStatementContext = !addingToExistingBlock;

            // Class declarations are disallowed in single-statement contexts.
            if (!addingToExistingBlock && this.nextToken == KeywordToken.Class)
                throw new SyntaxErrorException("Class declarations are not allowed in a single-statement context.", this.LineNumber, this.SourcePath);

            // Function declarations are disallowed in single-statement contexts, except (in
            // non-strict code) for non-generator functions in the body of an if statement.
            if (!addingToExistingBlock && this.nextToken == KeywordToken.Function)
            {
                if (this.StrictMode || !isIfStatementBody)
                    throw new SyntaxErrorException("Function declarations are not allowed in a single-statement context.", this.LineNumber, this.SourcePath);
                this.generatorDeclarationNotAllowed = true;
                this.functionDeclarationIsIfStatementBody = true;

                // The function declaration is treated as if it were in a block (Annex B.3.4).
                var blockScope = Scope.CreateBlockScope(this.currentScope);
                using (CreateScopeContext(blockScope))
                {
                    var block = new BlockStatement(new List<string>(this.labelsForCurrentStatement), blockScope);
                    block.Statements.Add(ParseStatementNoNewContext());
                    return block;
                }
            }
            if (!addingToExistingBlock && this.nextToken == IdentifierToken.Async && GetAsyncFunctionAhead() == AsyncFunctionAhead.Function)
                throw new SyntaxErrorException("Async function declarations are not allowed in a single-statement context.", this.LineNumber, this.SourcePath);

            // Parse the statement.
            Statement statement = ParseStatementNoNewContext();

            // Let and const statements are disallowed in single-statement contexts.
            if (!addingToExistingBlock &&
                statement is VarLetOrConstStatement varLetOrConstStatement &&
                varLetOrConstStatement.Keyword != KeywordToken.Var)
                throw new SyntaxErrorException("Lexical declaration cannot appear in a single-statement context.", this.LineNumber, this.SourcePath);

            return statement;
        }

        /// <summary>
        /// Parses any statement other than a function declaration, without beginning a new
        /// statement context.
        /// </summary>
        /// <returns> An expression that represents the statement. </returns>
        private Statement ParseStatementNoNewContext()
        {
            // Loops, switch statements and labelled statements are the targets of break and
            // continue statements.
            bool isLoop = this.nextToken == KeywordToken.Do || this.nextToken == KeywordToken.While || this.nextToken == KeywordToken.For;
            bool isSwitch = this.nextToken == KeywordToken.Switch;
            if (!isLoop && !isSwitch && this.labelsForCurrentStatement.Count == 0)
                return ParseStatementNoNewContext(isJumpTarget: false, null);
            var enclosingJumpTargets = this.jumpTargets;
            var labels = this.labelsForCurrentStatement.ToArray();
            foreach (var label in labels)
                for (var target = enclosingJumpTargets; target != null; target = target.Next)
                    if (Array.IndexOf(target.Labels, label) >= 0)
                        throw new SyntaxErrorException($"Label '{label}' has already been declared", this.LineNumber, this.SourcePath);
            this.jumpTargets = new JumpTarget(enclosingJumpTargets, labels, isLoop, labelledOnly: !isLoop && !isSwitch);
            try
            {
                return ParseStatementNoNewContext(isJumpTarget: true, enclosingJumpTargets);
            }
            finally
            {
                this.jumpTargets = enclosingJumpTargets;
            }
        }

        /// <summary>
        /// A statement that break or continue statements can target, in a list of the
        /// enclosing ones (innermost first) of the function being parsed.
        /// </summary>
        private sealed class JumpTarget
        {
            public JumpTarget(JumpTarget next, string[] labels, bool isLoop, bool labelledOnly)
            {
                this.Next = next;
                this.Labels = labels;
                this.IsLoop = isLoop;
                this.LabelledOnly = labelledOnly;
            }

            /// <summary> The enclosing target, or <c>null</c>. </summary>
            public readonly JumpTarget Next;

            /// <summary> The labels of the statement. </summary>
            public readonly string[] Labels;

            /// <summary> <c>true</c> for a loop (a continue target). </summary>
            public readonly bool IsLoop;

            /// <summary> <c>true</c> if only a break statement with a label can target it. </summary>
            public readonly bool LabelledOnly;
        }

        /// <summary>
        /// Throws a SyntaxError if a break or continue statement has no target (these errors are
        /// reported when the code is parsed, because functions are compiled when first called).
        /// </summary>
        /// <param name="label"> The label of the statement, or <c>null</c>. </param>
        /// <param name="isContinue"> <c>true</c> for a continue statement. </param>
        /// <param name="lineNumber"> The line number of the statement. </param>
        private void CheckJumpTarget(string label, bool isContinue, int lineNumber)
        {
            for (var target = this.jumpTargets; target != null; target = target.Next)
            {
                if (label == null)
                {
                    if (isContinue ? target.IsLoop : !target.LabelledOnly)
                        return;
                }
                else if (Array.IndexOf(target.Labels, label) >= 0)
                {
                    if (isContinue && !target.IsLoop)
                        throw new SyntaxErrorException($"The statement with label '{label}' is not a loop", lineNumber, this.SourcePath);
                    return;
                }
            }
            if (label != null)
                throw new SyntaxErrorException($"Undefined label '{label}'", lineNumber, this.SourcePath);
            throw new SyntaxErrorException(isContinue ? "Illegal continue statement" : "Illegal break statement", lineNumber, this.SourcePath);
        }

        /// <summary>
        /// Parses a statement, without the break and continue target of the statement itself.
        /// </summary>
        /// <param name="isJumpTarget"> <c>true</c> if the statement was added as a target (an
        /// expression statement, or a statement with more labels, is not one). </param>
        /// <param name="enclosingJumpTargets"> The break and continue targets enclosing the
        /// statement. </param>
        private Statement ParseStatementNoNewContext(bool isJumpTarget, JumpTarget enclosingJumpTargets)
        {
            if (this.nextToken == PunctuatorToken.LeftBrace)
                return ParseBlock();
            if (this.nextToken == KeywordToken.Var || this.nextToken == KeywordToken.Let || this.nextToken == KeywordToken.Const)
                return ParseVarLetOrConst((KeywordToken)this.nextToken);
            if (this.nextToken == PunctuatorToken.Semicolon)
                return ParseEmpty();
            if (this.nextToken == KeywordToken.If)
                return ParseIf();
            if (this.nextToken == KeywordToken.Do)
                return ParseDo();
            if (this.nextToken == KeywordToken.While)
                return ParseWhile();
            if (this.nextToken == KeywordToken.For)
                return ParseFor();
            if (this.nextToken == KeywordToken.Continue)
                return ParseContinue();
            if (this.nextToken == KeywordToken.Break)
                return ParseBreak();
            if (this.nextToken == KeywordToken.Return)
                return ParseReturn();
            if (this.nextToken == KeywordToken.With)
                return ParseWith();
            if (this.nextToken == KeywordToken.Switch)
                return ParseSwitch();
            if (this.nextToken == KeywordToken.Throw)
                return ParseThrow();
            if (this.nextToken == KeywordToken.Try)
                return ParseTry();
            if (this.nextToken == KeywordToken.Debugger)
                return ParseDebugger();
            if (this.nextToken == KeywordToken.Function)
                return ParseFunctionDeclaration();
            if (this.nextToken == KeywordToken.Class)
                return ParseClassDeclaration();
            if (this.nextToken == null)
                throw new SyntaxErrorException("Unexpected end of input", this.LineNumber, this.SourcePath);
            if (this.nextToken == IdentifierToken.Async && GetAsyncFunctionAhead() == AsyncFunctionAhead.Function)
                return ParseFunctionDeclaration();

            // "let [" and "let {" always start a let declaration.
            if (IsLetPatternAhead())
            {
                this.Consume();
                return ParseVarLetOrConst(KeywordToken.Let, consumeKeyword: false);
            }

            // The statement is either a label or an expression.
            if (isJumpTarget)
                this.jumpTargets = enclosingJumpTargets;
            return ParseLabelOrExpressionStatement();
        }

        /// <summary>
        /// Parses a block of statements.
        /// </summary>
        /// <param name="scope"> The scope of the block, or <c>null</c> to create one. </param>
        /// <returns> A BlockStatement containing the statements. </returns>
        /// <remarks> The value of a block statement is the value of the last statement in the block,
        /// or undefined if there are no statements in the block. </remarks>
        private BlockStatement ParseBlock(Scope scope = null)
        {
            scope = scope ?? Scope.CreateBlockScope(this.currentScope);
            using (CreateScopeContext(scope))
            {

                // Consume the start brace ({).
                this.Expect(PunctuatorToken.LeftBrace);

                // Read zero or more statements.
                var result = new BlockStatement(this.labelsForCurrentStatement, scope);
                while (true)
                {
                    // Check for the end brace (}).
                    if (this.nextToken == PunctuatorToken.RightBrace)
                        break;

                    // Parse a single statement.
                    result.Statements.Add(ParseStatement(addingToExistingBlock: true));
                }

                // Consume the end brace.
                this.Expect(PunctuatorToken.RightBrace);
                return result;

            }
        }

        /// <summary>
        /// Parses a var, let or const statement.
        /// </summary>
        /// <param name="keyword"> Indicates which type of statement is being parsed.  Must be var,
        /// let or const. </param>
        /// <param name="consumeKeyword"> Indicates whether the keyword token needs to be consumed. </param>
        /// <param name="insideForLoop"> Indicates whether we are parsing the initial declaration
        /// inside a for() statement. </param>
        /// <returns> A variable declaration statement. </returns>
        private VarLetOrConstStatement ParseVarLetOrConst(KeywordToken keyword, bool consumeKeyword = true, bool insideForLoop = false)
        {
            var result = new VarLetOrConstStatement(this.labelsForCurrentStatement, this.currentScope);
            result.Keyword = keyword;

            // Read past the first token (var, let or const).
            if (consumeKeyword)
                this.Expect(keyword);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // There can be multiple declarations.
            while (true)
            {
                // The next token must be a variable name or a destructuring pattern.
                VariableDeclaration declaration;
                if (this.nextToken == PunctuatorToken.LeftBracket || this.nextToken == PunctuatorToken.LeftBrace)
                {
                    declaration = new VariableDeclaration(keyword, ParseBindingPattern());
                    if (keyword == KeywordToken.Var)
                        declaration.Pattern.MakeVarBindingTargets();
                    foreach (var name in declaration.Pattern.BoundNames)
                        DeclareBoundName(keyword, name);
                }
                else
                {
                    declaration = new VariableDeclaration(keyword, ExpectIdentifier());
                    ValidateVariableName(declaration.VariableName);
                    DeclareBoundName(keyword, declaration.VariableName);
                }

                // The next token is either an equals sign (=), a semi-colon or a comma.
                if (this.nextToken == PunctuatorToken.Assignment)
                {
                    // Read past the equals token (=).
                    this.Expect(PunctuatorToken.Assignment);

                    // Read the setter expression.  In the head of a for loop, "in" is not an
                    // operator at the top level of the initializer.
                    declaration.InitExpression = insideForLoop
                        ? ParseExpression(PunctuatorToken.Semicolon, PunctuatorToken.Comma, KeywordToken.In)
                        : ParseExpression(PunctuatorToken.Semicolon, PunctuatorToken.Comma);
                    if (declaration.VariableName != null)
                        FunctionExpression.InferName(declaration.InitExpression, declaration.VariableName);
                }

                // Record the portion of the source document that will be highlighted when debugging.
                declaration.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

                // Add the declaration to the result.
                result.Declarations.Add(declaration);

                // If we are inside a for loop, then 'in' and 'of' are valid terminators.
                // Also, to match ParseExpression(), we don't consume the final semi-colon.
                if (insideForLoop && (this.nextToken == KeywordToken.In || this.nextToken == IdentifierToken.Of ||
                    (this.AtValidEndOfStatement() == true && this.nextToken != PunctuatorToken.Comma)))
                    return result;

                // const declarations must have an initializer, unless they are part of a
                // for-of/for-in statement.
                if (keyword == KeywordToken.Const && declaration.InitExpression == null)
                    throw new SyntaxErrorException("Missing initializer in const declaration.", this.LineNumber, this.SourcePath);
                if (declaration.Pattern != null && declaration.InitExpression == null)
                    throw new SyntaxErrorException("Missing initializer in destructuring declaration.", this.LineNumber, this.SourcePath);

                // Check if we are at the end of the statement.
                if (this.AtValidEndOfStatement() == true && this.nextToken != PunctuatorToken.Comma)
                    break;

                // Read past the comma token.
                this.Expect(PunctuatorToken.Comma);

                // Keep track of the start of the statement so that source debugging works correctly.
                start = this.PositionAfterWhitespace;
            }

            // Consume the end of the statement.
            this.ExpectEndOfStatement();

            return result;
        }

        /// <summary>
        /// Declares a variable of a var, let or const declaration in the current scope.
        /// </summary>
        /// <param name="keyword"> The type of declaration. </param>
        /// <param name="name"> The name of the variable. </param>
        private void DeclareBoundName(KeywordToken keyword, string name)
        {
            if (keyword != KeywordToken.Var && name == "let")
                throw new SyntaxErrorException("'let' is not allowed here.", this.LineNumber, this.SourcePath);
            if (keyword != KeywordToken.Var && this.currentScope.HasDeclaredVariable(name) &&
                !this.currentScope.IsImplicitArgumentsBinding(name) && !this.currentScope.IsFunctionNameBinding(name))
                throw new SyntaxErrorException($"Identifier '{name}' has already been declared.", this.LineNumber, this.SourcePath);
            if (keyword == KeywordToken.Var)
                CheckDeclaration(this.currentScope.TryDeclareVarName(name), name);
            else
                CheckDeclaration(this.currentScope.TryDeclareLexicalName(name, Scope.LexicalDeclarationKind.Other, this.StrictMode), name);
            this.currentScope.DeclareVariable(keyword, name);
        }

        /// <summary>
        /// Throws a SyntaxError if a declaration conflicts with another one.
        /// </summary>
        /// <param name="valid"> <c>false</c> if the declaration conflicts with another one. </param>
        /// <param name="name"> The declared name. </param>
        private void CheckDeclaration(bool valid, string name)
        {
            if (!valid)
                throw new SyntaxErrorException($"Identifier '{name}' has already been declared.", this.LineNumber, this.SourcePath);
        }

        /// <summary>
        /// Determines whether the next token, "let" (an identifier outside strict mode), starts
        /// a let declaration with a destructuring pattern: is followed by "[", or by "{" on the
        /// same line (otherwise "let" is an expression statement followed by a block).
        /// </summary>
        /// <returns> <c>true</c> if the next tokens are "let [" or "let {". </returns>
        private bool IsLetPatternAhead()
        {
            if (this.nextToken != IdentifierToken.Let)
                return false;
            int start = this.lexer.BeginLookahead();
            var originalState = this.lexer.ParserExpressionState;
            try
            {
                var token = ReadLookaheadToken(ParserExpressionState.Operator, out bool lineTerminator);
                return token == PunctuatorToken.LeftBracket || (token == PunctuatorToken.LeftBrace && !lineTerminator);
            }
            finally
            {
                this.lexer.EndLookahead(start);
                this.lexer.ParserExpressionState = originalState;
            }
        }

        /// <summary>
        /// Parses a binding pattern, e.g. "[a, b = 1]" or "{ a, b: [c] }", as used in
        /// declarations and parameter lists.  The next token must be "[" or "{".
        /// </summary>
        /// <returns> The pattern.  The names it binds are not declared. </returns>
        private PatternExpression ParseBindingPattern()
        {
            var elements = new List<PatternElement>();
            if (this.nextToken == PunctuatorToken.LeftBracket)
            {
                // An array pattern.
                this.Consume();
                while (this.nextToken != PunctuatorToken.RightBracket)
                {
                    // An elision, e.g. "[, a]".
                    if (this.nextToken == PunctuatorToken.Comma)
                    {
                        this.Consume();
                        elements.Add(new PatternElement());
                        continue;
                    }

                    var element = new PatternElement();
                    if (this.nextToken == PunctuatorToken.Ellipsis)
                    {
                        this.Consume();
                        element.IsRest = true;
                    }
                    element.Target = ParseBindingTarget();
                    if (this.nextToken == PunctuatorToken.Assignment)
                    {
                        if (element.IsRest)
                            throw new SyntaxErrorException("A rest element cannot have a default value.", this.LineNumber, this.SourcePath);
                        this.Consume();
                        element.DefaultValue = ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightBracket);
                    }
                    elements.Add(element);

                    // A rest element must be the last element.
                    if (element.IsRest)
                    {
                        if (this.nextToken != PunctuatorToken.RightBracket)
                            throw new SyntaxErrorException("A rest element must be the last element.", this.LineNumber, this.SourcePath);
                        break;
                    }
                    if (this.nextToken == PunctuatorToken.Comma)
                        this.Consume();
                    else if (this.nextToken != PunctuatorToken.RightBracket)
                        throw new SyntaxErrorException("Expected ',' or ']'.", this.LineNumber, this.SourcePath);
                }
                this.Consume(ParserExpressionState.Operator);
                return new ArrayPatternExpression(elements);
            }

            // An object pattern.
            this.Expect(PunctuatorToken.LeftBrace);
            while (this.nextToken != PunctuatorToken.RightBrace)
            {
                var element = new PatternElement();
                if (this.nextToken == PunctuatorToken.Ellipsis)
                {
                    // A rest element, e.g. "{ a, ...others }".
                    this.Consume();
                    element.IsRest = true;
                    var restName = ExpectIdentifier();
                    ValidateVariableName(restName);
                    element.Target = new NameExpression(this.currentScope, restName) { IsInitialization = true };
                    elements.Add(element);
                    if (this.nextToken != PunctuatorToken.RightBrace)
                        throw new SyntaxErrorException("A rest element must be the last element.", this.LineNumber, this.SourcePath);
                    break;
                }

                // "key: target" or the shorthand "name".
                var keyToken = this.nextToken;
                element.Key = ReadPropertyName(PropertyNameContext.AfterGetOrSet);
                if (element.Key.IsPrivate)
                    throw new SyntaxErrorException("Private names are only allowed in class bodies.", this.LineNumber, this.SourcePath);
                if (this.nextToken == PunctuatorToken.Colon)
                {
                    this.Consume();
                    element.Target = ParseBindingTarget();
                }
                else
                {
                    if (!(keyToken is IdentifierToken identifier))
                        throw new SyntaxErrorException($"Expected ':' but found {Token.ToText(this.nextToken)}.", this.LineNumber, this.SourcePath);
                    if (identifier.IsEscapedReservedWord)
                        throw new SyntaxErrorException($"Keyword '{identifier.Name}' must not contain escaped characters.", this.LineNumber, this.SourcePath);
                    ValidateVariableName(identifier.Name);
                    element.Target = new NameExpression(this.currentScope, identifier.Name) { IsInitialization = true };
                }
                if (this.nextToken == PunctuatorToken.Assignment)
                {
                    this.Consume();
                    element.DefaultValue = ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightBrace);
                }
                elements.Add(element);

                if (this.nextToken == PunctuatorToken.Comma)
                    this.Consume();
                else if (this.nextToken != PunctuatorToken.RightBrace)
                    throw new SyntaxErrorException("Expected ',' or '}'.", this.LineNumber, this.SourcePath);
            }
            this.Consume(ParserExpressionState.Operator);
            return new ObjectPatternExpression(elements);
        }

        /// <summary>
        /// Parses the target of an element of a binding pattern: a variable name or a nested
        /// pattern.
        /// </summary>
        /// <returns> A name expression or a pattern. </returns>
        private Expression ParseBindingTarget()
        {
            if (this.nextToken == PunctuatorToken.LeftBracket || this.nextToken == PunctuatorToken.LeftBrace)
                return ParseBindingPattern();
            var name = ExpectIdentifier();
            ValidateVariableName(name);

            // Binding patterns declare their names, so setting them initializes the binding.
            return new NameExpression(this.currentScope, name) { IsInitialization = true };
        }

        /// <summary>
        /// Parses an empty statement.
        /// </summary>
        /// <returns> An empty statement. </returns>
        private Statement ParseEmpty()
        {
            var result = new EmptyStatement(this.labelsForCurrentStatement);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Read past the semicolon.
            this.Expect(PunctuatorToken.Semicolon);

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            return result;
        }

        /// <summary>
        /// Parses an if statement.
        /// </summary>
        /// <returns> An expression representing the if statement. </returns>
        private IfStatement ParseIf()
        {
            var result = new IfStatement(this.labelsForCurrentStatement);

            // Consume the if keyword.
            this.Expect(KeywordToken.If);

            // Read the left parenthesis.
            this.Expect(PunctuatorToken.LeftParenthesis);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Parse the condition.
            result.Condition = ParseExpression(PunctuatorToken.RightParenthesis);

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            // Read the right parenthesis.
            this.Expect(PunctuatorToken.RightParenthesis);

            // Read the statements that will be executed when the condition is true.
            result.IfClause = ParseStatement(addingToExistingBlock: false, isIfStatementBody: true);

            // Optionally, read the else statement.
            if (this.nextToken == KeywordToken.Else)
            {
                // Consume the else keyword.
                this.Consume();

                // Read the statements that will be executed when the condition is false.
                result.ElseClause = ParseStatement(addingToExistingBlock: false, isIfStatementBody: true);
            }

            return result;
        }

        /// <summary>
        /// Parses a do statement.
        /// </summary>
        /// <returns> An expression representing the do statement. </returns>
        private DoWhileStatement ParseDo()
        {
            var result = new DoWhileStatement(this.labelsForCurrentStatement);

            // Consume the do keyword.
            this.Expect(KeywordToken.Do);

            // Read the statements that will be executed in the loop body.
            result.Body = ParseStatement(addingToExistingBlock: false);

            // Read the while keyword.
            this.Expect(KeywordToken.While);

            // Read the left parenthesis.
            this.Expect(PunctuatorToken.LeftParenthesis);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Parse the condition.
            start = this.PositionAfterWhitespace;
            result.ConditionStatement = new ExpressionStatement(ParseExpression(PunctuatorToken.RightParenthesis));
            result.ConditionStatement.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            // Read the right parenthesis.
            this.Expect(PunctuatorToken.RightParenthesis);

            // Consume the end of the statement. Note this doesn't use ExpectEndOfStatement()
            // because a semi-colon is not required here.
            if (this.nextToken == PunctuatorToken.Semicolon)
                Consume();

            return result;
        }

        /// <summary>
        /// Parses a while statement.
        /// </summary>
        /// <returns> A while statement. </returns>
        private WhileStatement ParseWhile()
        {
            var result = new WhileStatement(this.labelsForCurrentStatement);

            // Consume the while keyword.
            this.Expect(KeywordToken.While);

            // Read the left parenthesis.
            this.Expect(PunctuatorToken.LeftParenthesis);

            // Parse the condition.
            var start = this.PositionAfterWhitespace;
            result.ConditionStatement = new ExpressionStatement(ParseExpression(PunctuatorToken.RightParenthesis));
            result.ConditionStatement.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            // Read the right parenthesis.
            this.Expect(PunctuatorToken.RightParenthesis);

            // Read the statements that will be executed in the loop body.
            result.Body = ParseStatement(addingToExistingBlock: false);

            return result;
        }

        /// <summary>
        /// When parsing a for statement, used to keep track of what type it is.
        /// </summary>
        private enum ForStatementType
        {
            Unknown,
            For,
            ForIn,
            ForOf,
        }

        /// <summary>
        /// Parses a for statement, for-in statement, or a for-of statement.
        /// </summary>
        /// <returns> A for statement, for-in statement, or a for-of statement. </returns>
        private Statement ParseFor()
        {
            // Consume the for keyword.
            this.Expect(KeywordToken.For);

            // "for await (x of y)" iterates over an async iterable, in an async function.
            bool isAwait = false;
            if (this.isAsync && this.nextToken == IdentifierToken.Await)
            {
                this.Consume();
                isAwait = true;
                if (this.isModuleTopLevel)
                    this.moduleInfo.HasTopLevelAwait = true;
            }

            // Read the left parenthesis.
            this.Expect(PunctuatorToken.LeftParenthesis);

            // 'let' variables should have their own scope.
            using (CreateScopeContext(Scope.CreateBlockScope(this.currentScope)))
            {
                // Keep track of the start of the statement so that source debugging works correctly.
                var start = this.PositionAfterWhitespace;

                // There are lots of possibilities for the initialization statement:
                // i = 0;
                // var i = 0, j = 1;
                // var i in
                // var i of
                // let i in
                // let i of
                Statement initStatement = null;
                bool startsWithAsync = false;
                if (this.nextToken == KeywordToken.Var || this.nextToken == KeywordToken.Let || this.nextToken == KeywordToken.Const)
                {
                    // If the next token is var or const then we know we are parsing a declaration.
                    // This doesn't always work for 'let' unfortunately, because 'let' is only a
                    // reserved word in strict mode.
                    initStatement = ParseVarLetOrConst((KeywordToken)this.nextToken, consumeKeyword: true, insideForLoop: true);
                }
                else if (IsLetPatternAhead())
                {
                    // "let [" or "let {" outside strict mode.
                    this.Consume();
                    initStatement = ParseVarLetOrConst(KeywordToken.Let, consumeKeyword: false, insideForLoop: true);
                }
                else if (this.nextToken != PunctuatorToken.Semicolon)
                {
                    // Parse the init statement as an expression.
                    startsWithAsync = this.nextToken is IdentifierToken asyncToken && asyncToken.Name == "async" && !asyncToken.IsEscaped;
                    var initExpression = ParseExpression(PunctuatorToken.Semicolon, KeywordToken.In, IdentifierToken.Of);
                    if (this.nextToken is IdentifierToken && initExpression is NameExpression nameExpression && nameExpression.Name == "let" && !nameExpression.IsEscapedLet)
                    {
                        initStatement = ParseVarLetOrConst(KeywordToken.Let, consumeKeyword: false, insideForLoop: true);
                    }
                    else
                    {
                        initStatement = new ExpressionStatement(initExpression);
                        initStatement.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);
                    }
                }

                // The for-in and for-of expressions need a variable to assign to.  Is null for a regular for statement.
                IReferenceExpression forInOfReference = null;
                Statement forInVariableInitializer = null;
                if (this.nextToken == KeywordToken.In || this.nextToken == IdentifierToken.Of)
                {
                    // This is a for-in statement or a for-of statement.
                    if (initStatement is ExpressionStatement initExpressionStatement)
                    {
                        // "for (async of ...)" is not allowed (but "for ((async) of ...)" is).
                        if (this.nextToken == IdentifierToken.Of && !isAwait &&
                            initExpressionStatement.Expression is NameExpression asyncName && asyncName.Name == "async" && startsWithAsync)
                            throw new SyntaxErrorException("The left-hand side of a for-of loop may not be 'async'.", this.LineNumber, this.SourcePath);

                        // A parenthesized simple target, e.g. "for ((x) in obj)".
                        while (initExpressionStatement.Expression is GroupingExpression grouping &&
                            (grouping.Operand is NameExpression || grouping.Operand is MemberAccessExpression || grouping.Operand is GroupingExpression))
                            initExpressionStatement.Expression = grouping.Operand;

                        // A destructuring assignment pattern, e.g. "for ([a, b] of pairs)".
                        if (initExpressionStatement.Expression is ArrayLiteralExpression || initExpressionStatement.Expression is ObjectLiteralExpression)
                        {
                            initExpressionStatement.Expression = PatternExpression.FromLiteral(initExpressionStatement.Expression, this.LineNumber, this.SourcePath);
                            if (this.StrictMode)
                                CheckStrictModePattern(initExpressionStatement.Expression);
                        }
                        // A function call in non-strict code is evaluated, then throws a
                        // ReferenceError (Annex B).
                        var callTarget = initExpressionStatement.Expression;
                        while (callTarget is GroupingExpression callGrouping)
                            callTarget = callGrouping.Operand;
                        if (!this.StrictMode && callTarget is FunctionCallExpression webCompatCall && webCompatCall.IsWebCompatAssignmentTarget)
                            initExpressionStatement.Expression = new CallAssignmentTargetExpression(callTarget);
                        if ((initExpressionStatement.Expression is IReferenceExpression) == false ||
                            OperatorExpression.IsOptionalChain(initExpressionStatement.Expression))
                            throw new SyntaxErrorException("Invalid left-hand side in for loop.", this.LineNumber, this.SourcePath);
                        forInOfReference = (IReferenceExpression)initExpressionStatement.Expression;
                    }
                    else if (initStatement is VarLetOrConstStatement initVarLetOrConstStatement)
                    {
                        if (initVarLetOrConstStatement.Declarations.Count != 1)
                            throw new SyntaxErrorException("Invalid left-hand side in for loop; must have a single binding.", this.LineNumber, this.SourcePath);
                        var declaration = initVarLetOrConstStatement.Declarations[0];
                        if (declaration.Pattern != null)
                        {
                            if (declaration.InitExpression != null)
                                throw new SyntaxErrorException("A for-in or for-of loop variable cannot have an initializer.", this.LineNumber, this.SourcePath);
                            forInOfReference = declaration.Pattern;
                        }
                        else
                        {
                            // "for (var x = init in obj)" is allowed in non-strict code (Annex B.3.5).
                            if (declaration.InitExpression != null)
                            {
                                if (this.nextToken != KeywordToken.In || declaration.Keyword != KeywordToken.Var || this.StrictMode)
                                    throw new SyntaxErrorException("A for-in or for-of loop variable cannot have an initializer.", this.LineNumber, this.SourcePath);
                                forInVariableInitializer = initVarLetOrConstStatement;
                            }
                            forInOfReference = new NameExpression(this.currentScope, declaration.VariableName) { IsInitialization = declaration.Keyword != KeywordToken.Var };
                        }
                    }
                }
                else if (initStatement is VarLetOrConstStatement initDeclarations &&
                    initDeclarations.Declarations.Any(d => d.Pattern != null && d.InitExpression == null))
                    throw new SyntaxErrorException("Missing initializer in destructuring declaration.", this.LineNumber, this.SourcePath);


                if (isAwait && this.nextToken != IdentifierToken.Of)
                    throw new SyntaxErrorException("Expected 'of' in for await statement.", this.LineNumber, this.SourcePath);

                if (this.nextToken == KeywordToken.In)
                {
                    // for (x in y)
                    // for (var x in y)
                    // for (let x in y)
                    var result = new ForInStatement(this.labelsForCurrentStatement);
                    result.Scope = this.currentScope;
                    result.Variable = forInOfReference;
                    result.VariableSourceSpan = initStatement.SourceSpan;
                    result.VariableInitializer = forInVariableInitializer;

                    // Consume the "in".
                    this.Expect(KeywordToken.In);

                    // Parse the right-hand-side expression.
                    start = this.PositionAfterWhitespace;
                    result.TargetObject = ParseExpression(PunctuatorToken.RightParenthesis);
                    result.TargetObjectSourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

                    // Read the right parenthesis.
                    this.Expect(PunctuatorToken.RightParenthesis);

                    // Read the statements that will be executed in the loop body.
                    result.Body = ParseStatement(addingToExistingBlock: false);

                    return result;
                }
                else if (this.nextToken == IdentifierToken.Of)
                {
                    // for (x of y)
                    // for (var x of y)
                    // for (let x of y)
                    // "of" cannot contain escape sequences.
                    if (this.nextToken is IdentifierToken ofToken && ofToken.IsEscaped)
                        throw new SyntaxErrorException("Keywords cannot contain escape sequences.", this.LineNumber, this.SourcePath);
                    var result = new ForOfStatement(this.labelsForCurrentStatement);
                    result.IsAwait = isAwait;
                    result.Scope = this.currentScope;
                    result.Variable = forInOfReference;
                    result.VariableSourceSpan = initStatement.SourceSpan;

                    // Consume the "of".
                    this.Expect(IdentifierToken.Of);

                    // Parse the right-hand-side expression.
                    start = this.PositionAfterWhitespace;
                    result.TargetObject = ParseExpression(PunctuatorToken.RightParenthesis, PunctuatorToken.Comma); // Comma is not allowed.
                    result.TargetObjectSourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

                    // Read the right parenthesis.
                    this.Expect(PunctuatorToken.RightParenthesis);

                    // Read the statements that will be executed in the loop body.
                    result.Body = ParseStatement(addingToExistingBlock: false);

                    return result;
                }
                else
                {
                    var result = new ForStatement(this.labelsForCurrentStatement);
                    result.Scope = this.currentScope;

                    // Set the initialization statement.
                    if (initStatement != null)
                        result.InitStatement = initStatement;

                    // Read the semicolon.
                    this.Expect(PunctuatorToken.Semicolon);

                    // Parse the optional condition expression.
                    // Note: if the condition is omitted then it is considered to always be true.
                    if (this.nextToken != PunctuatorToken.Semicolon)
                    {
                        start = this.PositionAfterWhitespace;
                        result.ConditionStatement = new ExpressionStatement(ParseExpression(PunctuatorToken.Semicolon));
                        result.ConditionStatement.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);
                    }

                    // Read the semicolon.
                    // Note: automatic semicolon insertion never inserts a semicolon in the header of a
                    // for statement.
                    this.Expect(PunctuatorToken.Semicolon);

                    // Parse the optional increment expression.
                    if (this.nextToken != PunctuatorToken.RightParenthesis)
                    {
                        start = this.PositionAfterWhitespace;
                        result.IncrementStatement = new ExpressionStatement(ParseExpression(PunctuatorToken.RightParenthesis));
                        result.IncrementStatement.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);
                    }

                    // Read the right parenthesis.
                    this.Expect(PunctuatorToken.RightParenthesis);

                    // Read the statements that will be executed in the loop body.
                    result.Body = ParseStatement(addingToExistingBlock: false);

                    return result;
                }
            }
        }

        /// <summary>
        /// Parses a continue statement.
        /// </summary>
        /// <returns> A continue statement. </returns>
        private ContinueStatement ParseContinue()
        {
            var result = new ContinueStatement(this.labelsForCurrentStatement);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Consume the continue keyword.
            this.Expect(KeywordToken.Continue);

            // The continue statement can have an optional label to jump to.
            if (this.AtValidEndOfStatement() == false)
            {
                // continue [label]

                // Read the label name.
                result.Label = this.ExpectIdentifier();
            }
            CheckJumpTarget(result.Label, isContinue: true, start.Line);

            // Consume the semi-colon, if there was one.
            this.ExpectEndOfStatement();

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            return result;
        }

        /// <summary>
        /// Parses a break statement.
        /// </summary>
        /// <returns> A break statement. </returns>
        private BreakStatement ParseBreak()
        {
            var result = new BreakStatement(this.labelsForCurrentStatement);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Consume the break keyword.
            this.Expect(KeywordToken.Break);

            // The break statement can have an optional label to jump to.
            if (this.AtValidEndOfStatement() == false)
            {
                // break [label]

                // Read the label name.
                result.Label = this.ExpectIdentifier();
            }
            CheckJumpTarget(result.Label, isContinue: false, start.Line);

            // Consume the semi-colon, if there was one.
            this.ExpectEndOfStatement();

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            return result;
        }

        /// <summary>
        /// Parses a return statement.
        /// </summary>
        /// <returns> A return statement. </returns>
        private ReturnStatement ParseReturn()
        {
            if (!IsInFunctionContext || this.isStaticBlock)
                throw new SyntaxErrorException("Return statements are only allowed inside functions", this.LineNumber, this.SourcePath);

            var result = new ReturnStatement(this.labelsForCurrentStatement);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Consume the return keyword.
            this.Expect(KeywordToken.Return);

            if (this.AtValidEndOfStatement() == false)
            {
                // Parse the return value expression.
                result.Value = ParseExpression(PunctuatorToken.Semicolon);

                // In an async generator, the return value is awaited.
                if (this.isAsync && this.isGenerator)
                {
                    var await = new AwaitExpression(Operator.Await);
                    await.Push(result.Value);
                    result.Value = await;
                }
            }

            // Consume the end of the statement.
            this.ExpectEndOfStatement();

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            return result;
        }

        /// <summary>
        /// Parses a with statement.
        /// </summary>
        /// <returns> An expression representing the with statement. </returns>
        private WithStatement ParseWith()
        {
            // This statement is not allowed in strict mode.
            if (this.StrictMode == true)
                throw new SyntaxErrorException("The with statement is not supported in strict mode", this.LineNumber, this.SourcePath);

            var result = new WithStatement(this.labelsForCurrentStatement);

            // Make sure the scope isn't optimized away.
            this.methodOptimizationHints.HasWith = true;

            // Read past the "with" token.
            this.Expect(KeywordToken.With);

            // Read a left parenthesis token "(".
            this.Expect(PunctuatorToken.LeftParenthesis);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Read an object reference.
            result.WithObject = ParseExpression(PunctuatorToken.RightParenthesis);

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            // Read a right parenthesis token ")".
            this.Expect(PunctuatorToken.RightParenthesis);

            // Create a new scope and assign variables within the with statement to the scope.
            result.WithScope = Scope.CreateWithScope(this.currentScope);
            using (CreateScopeContext(result.WithScope))
            {
                // Read the body of the with statement.
                result.Body = ParseStatement(addingToExistingBlock: false);
            }

            return result;
        }

        /// <summary>
        /// Parses a switch statement.
        /// </summary>
        /// <returns> A switch statement. </returns>
        private SwitchStatement ParseSwitch()
        {
            var result = new SwitchStatement(this.labelsForCurrentStatement);

            // Consume the switch keyword.
            this.Expect(KeywordToken.Switch);

            // Read the left parenthesis.
            this.Expect(PunctuatorToken.LeftParenthesis);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Parse the switch expression.
            result.Value = ParseExpression(PunctuatorToken.RightParenthesis);

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            // Read the right parenthesis.
            this.Expect(PunctuatorToken.RightParenthesis);

            // Consume the start brace ({).
            this.Expect(PunctuatorToken.LeftBrace);

            // The case clauses share a block scope.
            result.Scope = Scope.CreateBlockScope(this.currentScope);
            using (CreateScopeContext(result.Scope))
            {
                SwitchCase defaultClause = null;
                while (true)
                {
                    if (this.nextToken == KeywordToken.Case)
                    {
                        var caseClause = new SwitchCase();

                        // Read the case keyword.
                        this.Expect(KeywordToken.Case);

                        // Parse the case expression.
                        caseClause.Value = ParseExpression(PunctuatorToken.Colon);

                        // Consume the colon.
                        this.Expect(PunctuatorToken.Colon);

                        // Zero or more statements can be added to the case statement.
                        while (this.nextToken != KeywordToken.Case && this.nextToken != KeywordToken.Default && this.nextToken != PunctuatorToken.RightBrace)
                            caseClause.BodyStatements.Add(ParseStatement(addingToExistingBlock: true));

                        // Add the case clause to the switch statement.
                        result.CaseClauses.Add(caseClause);
                    }
                    else if (this.nextToken == KeywordToken.Default)
                    {
                        // Make sure this is the only default clause.
                        if (defaultClause != null)
                            throw new SyntaxErrorException("Only one default clause is allowed.", this.LineNumber, this.SourcePath);

                        defaultClause = new SwitchCase();

                        // Read the case keyword.
                        this.Expect(KeywordToken.Default);

                        // Consume the colon.
                        this.Expect(PunctuatorToken.Colon);

                        // Zero or more statements can be added to the case statement.
                        while (this.nextToken != KeywordToken.Case && this.nextToken != KeywordToken.Default && this.nextToken != PunctuatorToken.RightBrace)
                            defaultClause.BodyStatements.Add(ParseStatement(addingToExistingBlock: true));

                        // Add the default clause to the switch statement.
                        result.CaseClauses.Add(defaultClause);
                    }
                    else if (this.nextToken == PunctuatorToken.RightBrace)
                    {
                        break;
                    }
                    else
                    {
                        // Statements cannot be added directly after the switch.
                        throw new SyntaxErrorException("Expected 'case' or 'default'.", this.LineNumber, this.SourcePath);
                    }
                }
            }

            // Consume the end brace.
            this.Consume();

            return result;
        }

        /// <summary>
        /// Parses a throw statement.
        /// </summary>
        /// <returns> A throw statement. </returns>
        private ThrowStatement ParseThrow()
        {
            var result = new ThrowStatement(this.labelsForCurrentStatement);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Consume the throw keyword.
            this.Expect(KeywordToken.Throw);

            // A line terminator is not allowed here.
            if (this.consumedLineTerminator == true)
                throw new SyntaxErrorException("Illegal newline after throw", this.LineNumber, this.SourcePath);

            // Parse the expression to throw.
            result.Value = ParseExpression(PunctuatorToken.Semicolon);

            // Consume the end of the statement.
            this.ExpectEndOfStatement();

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            return result;
        }

        /// <summary>
        /// Parses a try statement.
        /// </summary>
        /// <returns> A try-catch-finally statement. </returns>
        private TryCatchFinallyStatement ParseTry()
        {
            var result = new TryCatchFinallyStatement(this.labelsForCurrentStatement);

            // Consume the try keyword.
            this.Expect(KeywordToken.Try);

            // Parse the try block.
            result.TryBlock = ParseBlock();

            // The next token is either 'catch' or 'finally'.
            if (this.nextToken == KeywordToken.Catch)
            {
                // Consume the catch token.
                this.Expect(KeywordToken.Catch);

                if (this.nextToken == PunctuatorToken.LeftBrace)
                {
                    // catch { }

                    // Parse the statements inside the catch block.
                    result.CatchBlock = ParseBlock();
                }
                else
                {
                    // catch (e) { }

                    // Read the left parenthesis.
                    this.Expect(PunctuatorToken.LeftParenthesis);

                    if (this.nextToken == PunctuatorToken.LeftBracket || this.nextToken == PunctuatorToken.LeftBrace)
                    {
                        // A destructuring pattern, e.g. "catch ({ message })".  Its variables are
                        // in the scope of the catch block.
                        var catchScope = Scope.CreateBlockScope(this.currentScope);
                        using (CreateScopeContext(catchScope))
                            result.CatchPattern = ParseBindingPattern();
                        foreach (var name in result.CatchPattern.BoundNames)
                        {
                            if (catchScope.HasDeclaredVariable(name))
                                throw new SyntaxErrorException($"Identifier '{name}' has already been declared.", this.LineNumber, this.SourcePath);
                            CheckDeclaration(catchScope.TryDeclareLexicalName(name, Scope.LexicalDeclarationKind.Other, this.StrictMode), name);
                            catchScope.DeclareVariable(KeywordToken.Let, name);
                        }
                        this.Expect(PunctuatorToken.RightParenthesis);

                        // If the pattern contains a closure or a direct eval, the block has a
                        // scope of its own, which the closure does not see (a let declaration in
                        // the block still cannot have the name of a catch parameter).
                        if (ContainsClosureOrDirectEval(result.CatchPattern))
                        {
                            var blockScope = Scope.CreateBlockScope(catchScope);
                            result.CatchPatternScope = catchScope;
                            result.CatchBlock = ParseBlock(blockScope);
                            foreach (var name in result.CatchPattern.BoundNames)
                                if (blockScope.HasLexicalDeclaration(name))
                                    throw new SyntaxErrorException($"Identifier '{name}' has already been declared.", this.LineNumber, this.SourcePath);
                        }
                        else
                            result.CatchBlock = ParseBlock(catchScope);
                    }
                    else
                    {
                        // Read the name of the variable to assign the exception to.
                        result.CatchVariableName = this.ExpectIdentifier();
                        this.ValidateVariableName(result.CatchVariableName);

                        // Read the right parenthesis.
                        this.Expect(PunctuatorToken.RightParenthesis);

                        // Add the catch variable to the scope of the catch block (before parsing
                        // the block, so that conflicting declarations in it are detected).
                        var catchScope = Scope.CreateBlockScope(this.currentScope);
                        catchScope.TryDeclareLexicalName(result.CatchVariableName, Scope.LexicalDeclarationKind.SimpleCatchParameter, this.StrictMode);
                        catchScope.DeclareVariable(KeywordToken.Let, result.CatchVariableName);

                        // Parse the statements inside the catch block.
                        result.CatchBlock = ParseBlock(catchScope);
                    }
                }
            }

            if (this.nextToken == KeywordToken.Finally)
            {
                // Consume the finally token.
                this.Expect(KeywordToken.Finally);

                // Read the finally statements.
                result.FinallyBlock = ParseBlock();
            }

            // There must be a catch or finally block.
            if (result.CatchBlock == null && result.FinallyBlock == null)
                throw new SyntaxErrorException("Missing catch or finally after try", this.LineNumber, this.SourcePath);

            return result;
        }

        /// <summary>
        /// Parses a debugger statement.
        /// </summary>
        /// <returns> A debugger statement. </returns>
        private DebuggerStatement ParseDebugger()
        {
            var result = new DebuggerStatement(this.labelsForCurrentStatement);

            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Consume the debugger keyword.
            this.Expect(KeywordToken.Debugger);

            // Consume the end of the statement.
            this.ExpectEndOfStatement();

            // Record the portion of the source document that will be highlighted when debugging.
            result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

            return result;
        }

        /// <summary>
        /// Parses a function declaration.
        /// </summary>
        /// <returns> A statement representing the function. </returns>
        /// <param name="isDefaultExport"> <c>true</c> for "export default function": the name
        /// is optional. </param>
        private Statement ParseFunctionDeclaration(bool isDefaultExport = false)
        {
            // Record the start of the function.
            var startPosition = this.PositionAfterWhitespace;

            // "async function" declares an async function.
            bool isAsync = false;
            if (this.nextToken == IdentifierToken.Async)
            {
                Consume();
                isAsync = true;
            }

            // Consume the function keyword.
            this.Expect(KeywordToken.Function);

            // "function*" declares a generator function.
            bool isGenerator = false;
            bool generatorNotAllowed = this.generatorDeclarationNotAllowed;
            this.generatorDeclarationNotAllowed = false;
            bool isIfStatementBody = this.functionDeclarationIsIfStatementBody;
            this.functionDeclarationIsIfStatementBody = false;
            if (this.nextToken == PunctuatorToken.Multiply)
            {
                if (generatorNotAllowed)
                    throw new SyntaxErrorException("Generator declarations are not allowed in a single-statement context.", this.LineNumber, this.SourcePath);
                Consume();
                isGenerator = true;
            }

            // Read the function name.  An anonymous default export is named "default" and bound
            // to "*default*".
            string functionName, bindingName;
            if (isDefaultExport && this.nextToken == PunctuatorToken.LeftParenthesis)
            {
                functionName = "default";
                bindingName = ModuleInfo.DefaultBindingName;
            }
            else
            {
                functionName = bindingName = this.ExpectIdentifier();
                ValidateVariableName(functionName);
            }
            this.lastDeclaredName = bindingName;

            // Parse the function declaration.
            var expression = ParseFunction(
                        functionType: FunctionDeclarationType.Declaration,
                        parentScope: this.initialScope,
                        name: new PropertyName(functionName),
                        startPosition: startPosition,
                        codeContext: CodeContext.Function,
                        isGenerator: isGenerator,
                        isAsync: isAsync);

            // A function declared in a block is a lexical declaration of the block; otherwise it
            // is like a var declaration.  The body of an if statement is like a block of its own
            // (Annex B.3.4), so a declaration there conflicts with nothing.
            if (isIfStatementBody)
            {
            }
            else if (this.currentScope.IsBlock)
                CheckDeclaration(this.currentScope.TryDeclareLexicalName(functionName,
                    isGenerator || isAsync ? Scope.LexicalDeclarationKind.Other : Scope.LexicalDeclarationKind.PlainFunction, this.StrictMode), functionName);
            else if (this.currentScope.IsModule)
            {
                // At the top level of a module, a function declaration is a lexical declaration.
                CheckDeclaration(this.currentScope.TryDeclareLexicalName(bindingName, Scope.LexicalDeclarationKind.Other, this.StrictMode), bindingName);
            }
            else
                CheckDeclaration(this.currentScope.TryDeclareVarName(functionName), functionName);

            if (this.currentScope.IsBlock)
            {
                // A function declared in a block is bound in the block.  In non-strict code, a
                // plain function is also copied to a var binding when the declaration is
                // evaluated (Annex B.3.3).
                this.currentScope.DeclareBlockFunction(functionName, expression);
                if (!this.StrictMode && !isGenerator && !isAsync)
                {
                    this.currentScope.DeclareAnnexBFunctionVar(functionName);
                    return new BlockFunctionDeclarationStatement(this.labelsForCurrentStatement, this.currentScope, functionName);
                }
                return new EmptyStatement(this.labelsForCurrentStatement);
            }

            // Add the function to the top-level scope.
            this.currentScope.DeclareVariable(KeywordToken.Var, bindingName, hoistedFunction: expression);

            // Function declarations do nothing at the point of declaration - everything happens
            // at the top of the function/global code.
            return new EmptyStatement(this.labelsForCurrentStatement);
        }

        /// <summary>
        /// Parses a function declaration or a function expression.
        /// </summary>
        /// <param name="functionType"> The type of function to parse. </param>
        /// <param name="parentScope"> The parent scope for the function. </param>
        /// <param name="name"> The name of the function (can be computed at runtime). </param>
        /// <param name="startPosition"> The position of the start of the function. </param>
        /// <param name="codeContext"> Indicates the parsing context. </param>
        /// <returns> A function expression. </returns>
        private FunctionExpression ParseFunction(FunctionDeclarationType functionType, Scope parentScope, PropertyName name, SourceCodePosition startPosition, CodeContext codeContext, bool isGenerator = false, bool isAsync = false)
        {

            // Read the left parenthesis.
            this.Expect(PunctuatorToken.LeftParenthesis);

            // Create a new scope and assign variables within the function body to the scope.
            // Only a function expression has a binding for its own name (a declaration's name is
            // bound in the enclosing scope, and a method's name is not bound).
            var functionName = functionType == FunctionDeclarationType.Expression && codeContext == CodeContext.Function &&
                name.HasStaticName && name.StaticName.Length > 0 ? name.StaticName : null;
            var scope = Scope.CreateFunctionScope(functionName, null);
            scope.LexicalParentScope = this.currentScope;

            // Replace scope and methodOptimizationHints.
            var originalScope = this.currentScope;
            var originalMethodOptimizationHints = this.methodOptimizationHints;
            var newMethodOptimizationHints = new MethodOptimizationHints();
            this.methodOptimizationHints = newMethodOptimizationHints;
            this.currentScope = scope;

            // Read zero or more arguments.  The parameters of a nested function are not part of
            // the enclosing generator or async function.
            var originalIsGenerator = this.isGenerator;
            var originalIsAsync = this.isAsync;
            var originalArgumentsNotAllowed = this.argumentsNotAllowed;
            var originalIsStaticBlock = this.isStaticBlock;
            var originalContext = this.context;
            var originalNewTargetNotAllowed = this.newTargetNotAllowed;
            this.isGenerator = false;
            this.isAsync = false;
            this.argumentsNotAllowed = false;
            this.isStaticBlock = false;
            this.context = codeContext;     // For super and new.target in default values.
            this.newTargetNotAllowed = false;
            List<FunctionArgument> arguments;
            try
            {
                arguments = ParseFunctionArguments(PunctuatorToken.RightParenthesis, allowTrailingComma: !name.IsSetter);
            }
            finally
            {
                this.isGenerator = originalIsGenerator;
                this.isAsync = originalIsAsync;
                this.argumentsNotAllowed = originalArgumentsNotAllowed;
                this.isStaticBlock = originalIsStaticBlock;
                this.context = originalContext;
                this.newTargetNotAllowed = originalNewTargetNotAllowed;
            }

            // Restore scope and methodOptimizationHints.
            this.methodOptimizationHints = originalMethodOptimizationHints;
            this.currentScope = originalScope;

            // The parameters of a generator cannot contain "yield", nor those of an async
            // function "await".
            CheckGeneratorOrAsyncParameters(arguments, isGenerator, isAsync, this.LineNumber, this.SourcePath);

            // Duplicate parameter names are not allowed if a parameter has a default value, or
            // in a method.
            var boundNames = arguments.SelectMany(a => a.BoundNames).ToList();
            if ((arguments.Any(a => !a.IsSimple) || codeContext != CodeContext.Function) &&
                boundNames.Distinct().Count() != boundNames.Count)
                throw new SyntaxErrorException("Duplicate parameter names are not allowed here.", this.LineNumber, this.SourcePath);

            // Getters must have zero arguments.
            if (name.IsGetter && arguments.Count != 0)
                throw new SyntaxErrorException("Getters cannot have arguments", this.LineNumber, this.SourcePath);

            // Setters must have one argument (not a rest parameter).
            if (name.IsSetter && (arguments.Count != 1 || arguments[0].IsRest))
                throw new SyntaxErrorException("Setters must have a single argument", this.LineNumber, this.SourcePath);

            // Read the right parenthesis.
            this.Expect(PunctuatorToken.RightParenthesis);

            // Since the parser reads one token in advance, start capturing the function body here.
            var bodyTextBuilder = new System.Text.StringBuilder();
            var originalBodyTextBuilder = this.lexer.InputCaptureStringBuilder;
            this.lexer.InputCaptureStringBuilder = bodyTextBuilder;

            // Read the start brace.
            this.Expect(PunctuatorToken.LeftBrace);

            // This context has a nested function.
            this.methodOptimizationHints.HasNestedFunction = true;

            // Read the function body.
            var functionParser = CreateFunctionBodyParser(this, GetFunctionBodyScope(scope, arguments), newMethodOptimizationHints, codeContext);
            functionParser.hasNonSimpleParameters = arguments.Any(a => !a.IsSimple);
            functionParser.isGenerator = isGenerator;
            functionParser.isAsync = isAsync;
            var body = functionParser.Parse();

            // Transfer state back from the function parser.
            this.nextToken = functionParser.nextToken;
            this.positionBeforeWhitespace = functionParser.positionBeforeWhitespace;
            this.positionAfterWhitespace = functionParser.positionAfterWhitespace;
            this.lexer.StrictMode = this.StrictMode;
            this.lexer.InputCaptureStringBuilder = originalBodyTextBuilder;
            if (originalBodyTextBuilder != null)
                originalBodyTextBuilder.Append(bodyTextBuilder);

            SourceCodePosition endPosition;
            if (functionType == FunctionDeclarationType.Expression)
            {
                // The end token '}' will be consumed by the parent function.
                if (this.nextToken != PunctuatorToken.RightBrace)
                    throw new SyntaxErrorException("Expected '}'", this.LineNumber, this.SourcePath);

                // Record the end of the function body.
                endPosition = new SourceCodePosition(this.PositionAfterWhitespace.Line, this.PositionAfterWhitespace.Column + 1, this.PositionAfterWhitespace.Offset + 1);
            }
            else
            {
                // Consume the '}'.
                this.Expect(PunctuatorToken.RightBrace);

                // Record the end of the function body.
                endPosition = this.PositionBeforeWhitespace;
            }

            // Create a new function expression.
            var options = this.options.Clone();
            options.ForceStrictMode = functionParser.StrictMode;
            var context = new FunctionMethodGenerator(name, functionType, arguments,
                bodyTextBuilder.ToString(0, bodyTextBuilder.Length - 1), body, scope,
                this.SourcePath, new SourceCodeSpan(startPosition, endPosition), options,
                isMethod: codeContext == CodeContext.ObjectLiteralFunction || codeContext == CodeContext.ClassFunction);
            context.MethodOptimizationHints = functionParser.methodOptimizationHints;
            context.SourceText = GetSourceText(startPosition, endPosition);
            if (isGenerator)
                context.Kind = FunctionKind.Generator;
            context.IsAsync = isAsync;
            return new FunctionExpression(context, this.currentScope);
        }

        /// <summary>
        /// Gets the scope of the declarations in a function body: the scope of the parameters,
        /// unless there are parameter expressions (default values or patterns), which must not
        /// see the declarations of the body (a separate var environment).
        /// </summary>
        /// <param name="functionScope"> The scope of the parameters. </param>
        /// <param name="arguments"> The parameters. </param>
        /// <param name="isArrowFunction"> <c>true</c> for an arrow function, which has no arguments
        /// object. </param>
        private static Scope GetFunctionBodyScope(Scope functionScope, List<FunctionArgument> arguments, bool isArrowFunction = false)
        {
            var bodyScope = arguments.Any(a => a.DefaultValue != null || a.Pattern != null)
                ? Scope.CreateFunctionBodyScope(functionScope, arguments.SelectMany(a => a.BoundNames))
                : functionScope;
            bodyScope.SetAnnexBExcludedNames(arguments.SelectMany(a => a.BoundNames), excludeArguments: !isArrowFunction);
            return bodyScope;
        }

        /// <summary>
        /// Returns <c>true</c> if the given expression contains a function, a class or a direct
        /// eval call.
        /// </summary>
        /// <param name="node"> The expression.  Can be <c>null</c>. </param>
        private static bool ContainsClosureOrDirectEval(AstNode node)
        {
            if (node == null)
                return false;
            if (node is FunctionExpression || node is ClassExpression)
                return true;
            if (node is FunctionCallExpression call && call.Target is NameExpression target && target.Name == "eval")
                return true;
            foreach (var child in node.ChildNodes)
                if (ContainsClosureOrDirectEval(child))
                    return true;
            return false;
        }

        /// <summary>
        /// Records the parameter names on the direct eval calls in the given parameter
        /// expression (not looking inside nested functions other than arrow functions).
        /// </summary>
        private static void MarkEvalInParameters(AstNode node, ref string[] parameterNames, List<FunctionArgument> arguments)
        {
            if (node is FunctionCallExpression call && call.Target is NameExpression target && target.Name == "eval")
                call.EnclosingParameterNames = parameterNames ??= arguments.SelectMany(a => a.BoundNames).ToArray();
            if (node is FunctionExpression function && !function.IsArrowFunction)
                return;
            foreach (var child in node.ChildNodes)
                MarkEvalInParameters(child, ref parameterNames, arguments);
        }

        /// <summary>
        /// Parses a comma-separated list of function arguments.
        /// </summary>
        /// <param name="endToken"> The token that ends parsing. </param>
        /// <param name="allowTrailingComma"> <c>false</c> if a comma cannot follow the last
        /// argument (the parameter of a setter). </param>
        /// <returns> A list of parsed arguments. </returns>
        internal List<FunctionArgument> ParseFunctionArguments(Token endToken, bool allowTrailingComma = true)
        {
            var arguments = new List<FunctionArgument>();
            if (this.nextToken != endToken)
            {
                while (true)
                {
                    // A rest parameter, e.g. "...args".
                    var argument = new FunctionArgument();
                    if (this.nextToken == PunctuatorToken.Ellipsis)
                    {
                        this.Consume();
                        argument.IsRest = true;
                    }

                    // Read the argument name, or a destructuring pattern.
                    if (this.nextToken == PunctuatorToken.LeftBracket || this.nextToken == PunctuatorToken.LeftBrace)
                    {
                        argument.Pattern = ParseBindingPattern();
                        argument.Name = argument.Pattern.ToString();
                    }
                    else
                    {
                        argument.Name = this.ExpectIdentifier();
                        ValidateVariableName(argument.Name);
                    }

                    // A rest parameter is the last parameter, and has no default value.
                    if (argument.IsRest)
                    {
                        if (this.nextToken == PunctuatorToken.Assignment)
                            throw new SyntaxErrorException("A rest parameter cannot have a default value.", this.LineNumber, this.SourcePath);
                        foreach (var name in argument.BoundNames)
                            this.currentScope.DeclareVariable(KeywordToken.Var, name);
                        arguments.Add(argument);
                        if (this.nextToken != endToken)
                            throw new SyntaxErrorException("A rest parameter must be the last parameter.", this.LineNumber, this.SourcePath);
                        break;
                    }

                    // Check if the argument has a default value.
                    if (this.nextToken == PunctuatorToken.Assignment)
                    {
                        // Read past the assignment token.
                        Consume();

                        // Parse the expression that follows.
                        argument.DefaultValue = ParseExpression(PunctuatorToken.Comma, endToken);
                        if (argument.Pattern == null)
                            FunctionExpression.InferName(argument.DefaultValue, argument.Name);
                    }

                    // Add the variable to the scope so that it can be used in the default value of
                    // the next argument.  Do this *after* parsing the default value.
                    foreach (var name in argument.BoundNames)
                        this.currentScope.DeclareVariable(KeywordToken.Var, name);

                    // Add the argument to the list.
                    arguments.Add(argument);

                    if (this.nextToken == PunctuatorToken.Comma)
                    {
                        // Consume the comma.  A trailing comma is allowed, except in the
                        // parameter of a setter.
                        this.Consume();
                        if (this.nextToken == endToken && allowTrailingComma)
                            break;
                    }
                    else if (this.nextToken == endToken)
                        break;
                    else
                        throw new SyntaxErrorException("Expected ',' or ')'", this.LineNumber, this.SourcePath);
                }
            }
            // A direct eval in a parameter expression cannot declare a var with the name of a
            // parameter (the parameters are in a separate environment).
            // Nor can it declare "arguments" in a function that has an arguments object (that
            // is, not an arrow function).
            string[] parameterNames = null;
            if (this.currentScope.IsImplicitArgumentsBinding("arguments"))
                parameterNames = arguments.SelectMany(a => a.BoundNames).Append("arguments").ToArray();
            foreach (var argument in arguments)
            {
                if (argument.DefaultValue != null)
                    MarkEvalInParameters(argument.DefaultValue, ref parameterNames, arguments);
                if (argument.Pattern != null)
                    MarkEvalInParameters(argument.Pattern, ref parameterNames, arguments);
            }

            return arguments;
        }

        /// <summary>
        /// Parses a statement consisting of an expression or starting with a label.  These two
        /// cases are disambiguated here.
        /// </summary>
        /// <returns> A statement. </returns>
        private Statement ParseLabelOrExpressionStatement()
        {
            // Keep track of the start of the statement so that source debugging works correctly.
            var start = this.PositionAfterWhitespace;

            // Parse the statement as though it was an expression - but stop if there is an unexpected colon.
            var expression = ParseExpression(PunctuatorToken.Semicolon, PunctuatorToken.Colon);

            if (this.nextToken == PunctuatorToken.Colon && expression is NameExpression)
            {
                // The expression is actually a label.

                // Extract the label name.
                var labelName = ((NameExpression)expression).Name;
                if (this.labelsForCurrentStatement.Contains(labelName))
                    throw new SyntaxErrorException($"Label '{labelName}' has already been declared.", this.LineNumber, this.SourcePath);
                this.labelsForCurrentStatement.Add(labelName);

                // Read past the colon.
                this.Expect(PunctuatorToken.Colon);

                // A labelled generator or async function declaration is not allowed.  Labelled
                // function declarations are only allowed in non-strict code, and not in a
                // single-statement context.
                if (this.nextToken == KeywordToken.Function)
                {
                    if (this.StrictMode || this.isSingleStatementContext)
                        throw new SyntaxErrorException("Function declarations cannot be labelled here.", this.LineNumber, this.SourcePath);
                    this.generatorDeclarationNotAllowed = true;
                }
                if (this.nextToken == IdentifierToken.Async && GetAsyncFunctionAhead() == AsyncFunctionAhead.Function)
                    throw new SyntaxErrorException("Async function declarations cannot be labelled.", this.LineNumber, this.SourcePath);
                if (this.nextToken == KeywordToken.Class)
                    throw new SyntaxErrorException("Class declarations cannot be labelled.", this.LineNumber, this.SourcePath);

                // Read the rest of the statement.
                var labelledStatement = ParseStatementNoNewContext();

                // Lexical declarations cannot be labelled.
                if (labelledStatement is VarLetOrConstStatement labelledDeclaration && labelledDeclaration.Keyword != KeywordToken.Var)
                    throw new SyntaxErrorException("Lexical declarations cannot be labelled.", this.LineNumber, this.SourcePath);
                return labelledStatement;
            }
            else if (this.nextToken is IdentifierToken && expression is NameExpression nameExpression && nameExpression.Name == "let" && !nameExpression.IsEscapedLet &&
                !(this.consumedLineTerminator && (this.isSingleStatementContext || this.labelsForCurrentStatement.Count > 0)))
            {
                // Where a declaration is not allowed, "let" followed by a new line is an
                // expression statement (with automatic semicolon insertion).
                return ParseVarLetOrConst(KeywordToken.Let, consumeKeyword: false);
            }
            else
            {

                // Consume the end of the statement.
                this.ExpectEndOfStatement();

                // Create a new expression statement.
                var result = new ExpressionStatement(this.labelsForCurrentStatement, expression);

                // Record the portion of the source document that will be highlighted when debugging.
                result.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);

                return result;
            }
        }



        //     EXPRESSION PARSER
        //_________________________________________________________________________________________

        /// <summary>
        /// Represents a key by which to look up an operator.
        /// </summary>
        private struct OperatorKey : IEquatable<OperatorKey>
        {
            public Token Token;
            public bool PostfixOrInfix;

            public bool Equals(OperatorKey other)
            {
                return Equals(Token, other.Token) && PostfixOrInfix == other.PostfixOrInfix;
            }

            public override bool Equals(object obj)
            {
                return obj is OperatorKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                return Token.GetHashCode() ^ PostfixOrInfix.GetHashCode();
            }
        }

        /// <summary>
        /// Gets or sets a mapping from token -> operator.  There can be at most two operators per
        /// token (the prefix version and the infix/postfix version).
        /// </summary>
        private static Dictionary<OperatorKey, Operator> operatorLookup;

        /// <summary>
        /// Initializes the token -> operator mapping dictionary.
        /// </summary>
        /// <returns> The token -> operator mapping dictionary. </returns>
        private static Dictionary<OperatorKey, Operator> InitializeOperatorLookup()
        {
            var result = new Dictionary<OperatorKey, Operator>(55);
            foreach (var @operator in Operator.AllOperators)
            {
                result.Add(new OperatorKey() { Token = @operator.Token, PostfixOrInfix = @operator.HasLHSOperand }, @operator);
                if (@operator.SecondaryToken != null)
                {
                    // Note: the secondary token for the grouping operator and function call operator ')' is a duplicate.
                    result[new OperatorKey() { Token = @operator.SecondaryToken, PostfixOrInfix = @operator.HasRHSOperand }] = @operator;
                    if (@operator.InnerOperandIsOptional == true)
                        result[new OperatorKey() { Token = @operator.SecondaryToken, PostfixOrInfix = false }] = @operator;
                }
            }
            return result;
        }

        /// <summary>
        /// Finds a operator given a token and an indication whether the prefix or infix/postfix
        /// version is desired.
        /// </summary>
        /// <param name="token"> The token to search for. </param>
        /// <param name="postfixOrInfix"> <c>true</c> if the infix/postfix version of the operator
        /// is desired; <c>false</c> otherwise. </param>
        /// <returns> An Operator instance, or <c>null</c> if the operator could not be found. </returns>
        private static Operator OperatorFromToken(Token token, bool postfixOrInfix)
        {
            Operator result;
            if (operatorLookup == null)
            {
                // Initialize the operator lookup table.
                var temp = InitializeOperatorLookup();
                System.Threading.Thread.MemoryBarrier();
                operatorLookup = temp;
            }
            if (operatorLookup.TryGetValue(new OperatorKey() { Token = token, PostfixOrInfix = postfixOrInfix }, out result) == false)
            {
                // Tagged template literals are treated like function calls.
                if (token is TemplateLiteralToken)
                    return Operator.FunctionCall;
                return null;
            }
            return result;
        }

        /// <summary>
        /// Parses a javascript expression.
        /// </summary>
        /// <param name="endTokens"> One or more tokens that indicate the end of the expression. </param>
        /// <returns> An expression tree that represents the expression. </returns>
        private Expression ParseExpression(params Token[] endTokens)
        {
            // Expressions can be nested arbitrarily deep.
            ScriptEngine.EnsureSufficientStack();

            // The root of the expression tree.
            Expression root = null;

            // The active operator, i.e. the one last encountered.
            OperatorExpression unboundOperator = null;

            // The operand that was parsed last, if no operator was parsed after it, and its position.
            Expression lastTerminal = null;
            SourceCodePosition lastTerminalStart = default;

            while (this.nextToken != null)
            {
                // Yield expression in a generator, e.g. "yield value" or "yield* iterable".
                if (this.isGenerator && this.expressionState == ParserExpressionState.Literal &&
                    (this.nextToken == KeywordToken.Yield || (this.nextToken is IdentifierToken yieldToken && yieldToken.Name == "yield")))
                {
                    // A yield expression cannot be the operand of a unary or binary operator.
                    if (unboundOperator != null && !IsYieldExpressionAllowedAfter(unboundOperator.OperatorType))
                        throw new SyntaxErrorException("Unexpected 'yield' in expression.", this.LineNumber, this.SourcePath);
                    var yieldExpression = ParseYieldExpression(endTokens);
                    if (root == null)
                        root = yieldExpression;
                    else
                    {
                        Debug.Assert(unboundOperator != null && unboundOperator.AcceptingOperands == true);
                        unboundOperator.Push(yieldExpression);
                    }
                    lastTerminal = null;
                    this.expressionState = ParserExpressionState.Operator;
                    continue;
                }

                // Async function expression or async arrow function, e.g. "async function () {}",
                // "async x => x" or "async (a, b) => a + b".
                if (this.expressionState == ParserExpressionState.Literal &&
                    this.nextToken == IdentifierToken.Async &&
                    (unboundOperator == null || unboundOperator.OperatorType != OperatorType.MemberAccess))
                {
                    var asyncFunctionAhead = GetAsyncFunctionAhead();
                    if (asyncFunctionAhead != AsyncFunctionAhead.None)
                    {
                        var asyncStart = this.PositionAfterWhitespace;
                        Consume();
                        Expression asyncFunction;
                        if (asyncFunctionAhead == AsyncFunctionAhead.Function)
                        {
                            // The '}' of a function expression is not consumed.
                            asyncFunction = ParseFunctionExpression(asyncStart, isAsync: true);
                            Consume(ParserExpressionState.Operator);
                        }
                        else if (asyncFunctionAhead == AsyncFunctionAhead.ArrowWithIdentifier)
                        {
                            var parameterName = this.ExpectIdentifier();
                            asyncFunction = ParseArrowFunctionWithIdentifier(parameterName, asyncStart, endTokens, isAsync: true);
                        }
                        else
                            asyncFunction = ParseArrowFunctionWithParameterList(endTokens, isAsync: true, asyncStartPosition: asyncStart);
                        if (root == null)
                            root = asyncFunction;
                        else
                        {
                            Debug.Assert(unboundOperator != null && unboundOperator.AcceptingOperands == true);
                            unboundOperator.Push(asyncFunction);
                        }
                        lastTerminal = null;
                        this.expressionState = ParserExpressionState.Operator;
                        continue;
                    }
                }

                // In an async function, "await" is a prefix operator (unless it is a property name).
                bool isAwaitOperator = this.isAsync && this.expressionState == ParserExpressionState.Literal &&
                    this.nextToken == IdentifierToken.Await &&
                    (unboundOperator == null || unboundOperator.OperatorType != OperatorType.MemberAccess);
                if (isAwaitOperator && this.isModuleTopLevel)
                    this.moduleInfo.HasTopLevelAwait = true;

                // "import(specifier)" (ImportCall) and "import.meta".
                if (this.expressionState == ParserExpressionState.Literal && this.nextToken == KeywordToken.Import &&
                    (unboundOperator == null || unboundOperator.OperatorType != OperatorType.MemberAccess))
                {
                    var importExpression = ParseImportExpression(unboundOperator);
                    if (root == null)
                        root = importExpression;
                    else
                    {
                        Debug.Assert(unboundOperator != null && unboundOperator.AcceptingOperands == true);
                        unboundOperator.Push(importExpression);
                    }
                    lastTerminal = null;
                    this.expressionState = ParserExpressionState.Operator;
                    continue;
                }

                // Arrow function with a parameter list, e.g. "(a, b) => a + b".
                if (this.expressionState == ParserExpressionState.Literal &&
                    this.nextToken == PunctuatorToken.LeftParenthesis &&
                    IsArrowFunctionParameterListAhead())
                {
                    var arrowFunction = ParseArrowFunctionWithParameterList(endTokens);
                    if (root == null)
                        root = arrowFunction;
                    else
                    {
                        Debug.Assert(unboundOperator != null && unboundOperator.AcceptingOperands == true);
                        unboundOperator.Push(arrowFunction);
                    }
                    lastTerminal = null;
                    this.expressionState = ParserExpressionState.Operator;
                    continue;
                }

                // Arrow function with a single parameter, e.g. "a => a * 2".
                if (this.expressionState == ParserExpressionState.Operator && this.nextToken == PunctuatorToken.Arrow)
                {
                    if (!(lastTerminal is NameExpression parameter) ||
                        (root != lastTerminal && unboundOperator.OperatorType == OperatorType.MemberAccess))
                        throw new SyntaxErrorException("Unexpected token '=>' in expression.", this.LineNumber, this.SourcePath);
                    var arrowFunction = ParseArrowFunctionWithIdentifier(parameter.Name, lastTerminalStart, endTokens);
                    if (root == lastTerminal)
                        root = arrowFunction;
                    else
                    {
                        var popped = unboundOperator.Pop();
                        Debug.Assert(popped == lastTerminal);
                        unboundOperator.Push(arrowFunction);
                    }
                    lastTerminal = null;
                    this.expressionState = ParserExpressionState.Operator;
                    continue;
                }

                if ((this.nextToken is LiteralToken && (!(this.nextToken is TemplateLiteralToken) || this.expressionState == ParserExpressionState.Literal)) ||
                    (this.nextToken is IdentifierToken && !isAwaitOperator) ||
                    this.nextToken is PrivateNameToken ||
                    this.nextToken == KeywordToken.Function ||
                    this.nextToken == KeywordToken.Class ||
                    this.nextToken == KeywordToken.This ||
                    this.nextToken == KeywordToken.Super ||
                    (this.expressionState == ParserExpressionState.Literal &&
                        (this.nextToken == PunctuatorToken.LeftBrace || this.nextToken == PunctuatorToken.LeftBracket)) ||
                    (this.nextToken is KeywordToken && unboundOperator != null && unboundOperator.OperatorType == OperatorType.MemberAccess && this.expressionState == ParserExpressionState.Literal))
                {
                    // If a literal was found where an operator was expected, insert a semi-colon
                    // automatically (if this would fix the error and a line terminator was
                    // encountered) or throw an error.
                    if (this.expressionState != ParserExpressionState.Literal)
                    {
                        // Check for automatic semi-colon insertion.
                        if (Array.IndexOf(endTokens, PunctuatorToken.Semicolon) >= 0 && this.consumedLineTerminator == true)
                            break;

                        // Check for 'of' contextual keyword.
                        if (Array.IndexOf(endTokens, IdentifierToken.Of) >= 0)
                            break;

                        // Check for 'let' contextual keyword.
                        if (root is NameExpression nameExpression && nameExpression.Name == "let" && !nameExpression.IsEscapedLet && this.nextToken is IdentifierToken)
                            break;

                        throw new SyntaxErrorException(string.Format("Expected operator but found {0}", Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);
                    }

                    // New in ECMAScript 5 is the ability to use keywords as property names.
                    if ((this.nextToken is KeywordToken || (this.nextToken is LiteralToken && ((LiteralToken)this.nextToken).IsKeyword == true)) &&
                        unboundOperator != null &&
                        unboundOperator.OperatorType == OperatorType.MemberAccess &&
                        this.expressionState == ParserExpressionState.Literal)
                    {
                        this.nextToken = IdentifierToken.Create(this.nextToken.Text);
                    }

                    var terminalStart = this.PositionAfterWhitespace;
                    Expression terminal;
                    if (this.nextToken is LiteralToken)
                    {
                        if (this.nextToken is TemplateLiteralToken && ((TemplateLiteralToken)this.nextToken).SubstitutionFollows)
                        {
                            // Handle template literals with substitutions (template literals
                            // without substitutions are parsed the same as regular strings).
                            terminal = ParseTemplateLiteral();
                        }
                        else
                        {
                            // Otherwise, it's a simple literal.  (An untagged template literal
                            // cannot contain an invalid escape sequence.)
                            if (this.nextToken is TemplateLiteralToken template && template.CookedValue == null)
                                throw new SyntaxErrorException("Invalid escape sequence in template literal.", this.LineNumber, this.SourcePath);
                            terminal = new LiteralExpression(((LiteralToken)this.nextToken).Value);
                        }
                    }
                    else if (this.nextToken is IdentifierToken)
                    {
                        // If the token is an identifier, convert it to a NameExpression.
                        var identifierName = ((IdentifierToken)this.nextToken).Name;
                        if (((IdentifierToken)this.nextToken).IsEscapedReservedWord &&
                            !(unboundOperator != null && unboundOperator.OperatorType == OperatorType.MemberAccess && this.expressionState == ParserExpressionState.Literal))
                            throw new SyntaxErrorException($"Keyword '{identifierName}' must not contain escaped characters.", this.LineNumber, this.SourcePath);
                        terminal = new NameExpression(this.currentScope, identifierName)
                        {
                            IsEscapedLet = identifierName == "let" && this.nextToken != IdentifierToken.Let,
                        };

                        // In an async function, "await" (written with escape sequences) cannot
                        // be an identifier.
                        if ((this.isAsync || this.isModule) && identifierName == "await" &&
                            (unboundOperator == null || unboundOperator.OperatorType != OperatorType.MemberAccess))
                            throw new SyntaxErrorException(this.isAsync ? "'await' cannot be used as an identifier in an async function." :
                                "'await' cannot be used as an identifier in module code.", this.LineNumber, this.SourcePath);

                        // "arguments" cannot be used in a class field initializer or static
                        // block, nor "await" in a static block.
                        if ((this.argumentsNotAllowed && identifierName == "arguments" || this.isStaticBlock && identifierName == "await") &&
                            (unboundOperator == null || unboundOperator.OperatorType != OperatorType.MemberAccess) &&
                            !(identifierName == "arguments" && root == null && GetTokenAfterNextToken() == PunctuatorToken.Colon))
                            throw new SyntaxErrorException($"'{identifierName}' is not allowed in class field initializers or static initialization blocks.", this.LineNumber, this.SourcePath);

                        // Record each occurance of a variable name.
                        if (unboundOperator == null || unboundOperator.OperatorType != OperatorType.MemberAccess)
                        {
                            this.methodOptimizationHints.EncounteredVariable(identifierName);

                            // A direct eval call can add var bindings to any enclosing function
                            // scope at runtime.
                            if (identifierName == "eval")
                            {
                                this.initialScope.GetRootScope().MayHaveDirectEval = true;
                                this.currentScope.MarkDirectEval();
                            }
                        }
                    }
                    else if (this.nextToken is PrivateNameToken privateNameToken)
                    {
                        // A private name, e.g. "this.#x" or "#x in obj".
                        terminal = new PrivateNameExpression(this.currentScope, privateNameToken.Name);
                        RecordPrivateNameReference(privateNameToken.Name);
                    }
                    else if (this.nextToken == KeywordToken.This)
                    {
                        // Convert "this" to an expression.
                        terminal = new ThisExpression();

                        // Add method optimization info.
                        this.methodOptimizationHints.HasThis = true;
                    }
                    else if (this.nextToken == KeywordToken.Super)
                    {
                        // Convert "super" to an expression.
                        terminal = new SuperExpression();

                        // Add method optimization info.
                        this.methodOptimizationHints.HasThis = true;
                    }
                    else if (this.nextToken == PunctuatorToken.LeftBracket)
                        // Array literal.
                        terminal = ParseArrayLiteral();
                    else if (this.nextToken == PunctuatorToken.LeftBrace)
                        // Object literal.
                        terminal = ParseObjectLiteral();
                    else if (this.nextToken == KeywordToken.Function)
                        terminal = ParseFunctionExpression();
                    else if (this.nextToken == KeywordToken.Class)
                        terminal = ParseClassExpression();
                    else
                        throw new InvalidOperationException("Unsupported literal type.");

                    // Push the literal to the most recent unbound operator, or, if there is none, to
                    // the root of the tree.
                    if (root == null)
                    {
                        // This is the first term in an expression.
                        root = terminal;
                    }
                    else
                    {
                        Debug.Assert(unboundOperator != null && unboundOperator.AcceptingOperands == true);
                        unboundOperator.Push(terminal);
                    }
                    lastTerminal = terminal;
                    lastTerminalStart = terminalStart;
                }
                else if (this.nextToken is PunctuatorToken ||
                         this.nextToken is KeywordToken ||
                         isAwaitOperator ||
                        (this.nextToken is TemplateLiteralToken && this.expressionState == ParserExpressionState.Operator))
                {
                    lastTerminal = null;

                    // Optional chaining: "a?.b" is parsed like "a.b", and "a?.[b]" and "a?.(b)"
                    // like "a[b]" and "a(b)", with the new operator marked as optional.
                    bool isOptionalLink = false;
                    if (this.nextToken == PunctuatorToken.OptionalChaining && this.expressionState == ParserExpressionState.Operator)
                    {
                        var following = GetTokenAfterOptionalChaining();
                        if (following is TemplateLiteralToken)
                            throw new SyntaxErrorException("Tagged template cannot be used in optional chain.", this.LineNumber, this.SourcePath);
                        if (following == PunctuatorToken.LeftParenthesis || following == PunctuatorToken.LeftBracket)
                            Consume(ParserExpressionState.Operator);
                        isOptionalLink = true;
                    }

                    // The token is an operator (o1).
                    Operator newOperator = isOptionalLink && this.nextToken == PunctuatorToken.OptionalChaining ? Operator.MemberAccess :
                        OperatorFromToken(this.nextToken, postfixOrInfix: this.expressionState == ParserExpressionState.Operator);

                    // Make sure the token is actually an operator and not just a random keyword.
                    if (newOperator == null)
                    {
                        if (this.nextToken == PunctuatorToken.Dot &&
                            unboundOperator != null &&
                            unboundOperator.OperatorType == OperatorType.New &&
                            unboundOperator.AcceptingOperands &&
                            expressionState == ParserExpressionState.Literal)
                        {
                            // new.target is a pseudo-property, ugh.
                            Consume();
                            if (this.nextToken is IdentifierToken identifierToken && identifierToken.Name == "target" && !identifierToken.IsEscaped)
                            {
                                if (SuperAndNewTargetContext == null || this.newTargetNotAllowed)
                                    throw new SyntaxErrorException("new.target expression is not allowed here.", this.LineNumber, this.SourcePath);
                                Consume();
                                if (root == unboundOperator)
                                {
                                    root = new NewTargetExpression();
                                    unboundOperator = null;
                                }
                                else
                                {
                                    var node = root as OperatorExpression;
                                    while (node != null)
                                    {
                                        if (node.RightBranch == unboundOperator)
                                        {
                                            node.Pop();
                                            node.Push(new NewTargetExpression());
                                            unboundOperator = node;
                                            break;
                                        }
                                        node = node.RightBranch;
                                    }
                                }
                                expressionState = ParserExpressionState.Operator;
                                continue;
                            }
                            else
                                throw new SyntaxErrorException("Expected 'target'", this.LineNumber, this.SourcePath);
                        }

                        // Check if the token is an end token, for example a semi-colon.
                        if (Array.IndexOf(endTokens, this.nextToken) >= 0)
                            break;

                        // Check for automatic semi-colon insertion.
                        if (Array.IndexOf(endTokens, PunctuatorToken.Semicolon) >= 0 && (this.consumedLineTerminator == true || this.nextToken == PunctuatorToken.RightBrace))
                            break;

                        throw new SyntaxErrorException(string.Format("Unexpected token {0} in expression.", Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);
                    }

                    // Post-fix increment and decrement cannot have a line terminator in between
                    // the operator and the operand.
                    if (this.consumedLineTerminator == true && (newOperator == Operator.PostIncrement || newOperator == Operator.PostDecrement))
                        break;

                    // There are four possibilities:
                    // 1. The token is the second of a two-part operator (for example, the ':' in a
                    //    conditional operator.  In this case, we need to go up the tree until we find
                    //    an instance of the operator and make that the active unbound operator.
                    if (this.nextToken == newOperator.SecondaryToken)
                    {
                        // Traverse down the tree looking for the parent operator that corresponds to
                        // this token.
                        OperatorExpression parentExpression = null;
                        var node = root as OperatorExpression;
                        while (node != null)
                        {
                            if (node.Operator.Token == newOperator.Token && node.SecondTokenEncountered == false)
                                parentExpression = node;
                            if (node == unboundOperator)
                                break;
                            node = node.RightBranch;
                        }

                        // If the operator was not found, then this is a mismatched token, unless
                        // it is the end token.  For example, if an unbalanced right parenthesis is
                        // found in an if statement then it is merely the end of the test expression.
                        if (parentExpression == null)
                        {
                            // Check if the token is an end token, for example a right parenthesis.
                            if (Array.IndexOf(endTokens, this.nextToken) >= 0)
                                break;
                            // Check for automatic semi-colon insertion.
                            if (Array.IndexOf(endTokens, PunctuatorToken.Semicolon) >= 0 && this.consumedLineTerminator == true)
                                break;
                            throw new SyntaxErrorException("Mismatched closing token in expression.", this.LineNumber, this.SourcePath);
                        }

                        // A trailing comma in an argument list, e.g. "f(a, b,)": the comma
                        // operator has no right operand, so replace it with its left operand.
                        if (parentExpression.OperatorType == OperatorType.FunctionCall &&
                            unboundOperator is ListExpression trailingComma &&
                            trailingComma.OperandCount == 1 &&
                            parentExpression.RightBranch == trailingComma)
                        {
                            parentExpression.Pop();
                            parentExpression.Push(trailingComma.GetRawOperand(0));
                        }

                        // Mark that we have seen the closing token.
                        unboundOperator = parentExpression;
                        unboundOperator.SecondTokenEncountered = true;
                    }
                    else
                    {
                        // Check if the token is an end token, for example the comma in a variable
                        // declaration.
                        if (Array.IndexOf(endTokens, this.nextToken) >= 0)
                        {
                            // But make sure the token isn't inside an operator.
                            // For example, in the expression "var x = f(a, b)" the comma does not
                            // indicate the start of a new variable clause because it is inside the
                            // function call operator.
                            bool insideOperator = false;
                            var node = root as OperatorExpression;
                            while (node != null)
                            {
                                if (node.Operator.SecondaryToken != null && node.SecondTokenEncountered == false)
                                    insideOperator = true;
                                if (node == unboundOperator)
                                    break;
                                node = node.RightBranch;
                            }
                            if (insideOperator == false)
                                break;
                        }

                        // All the other situations involve the creation of a new operator.
                        var newExpression = OperatorExpression.FromOperator(newOperator, this.currentScope);
                        newExpression.IsOptional = isOptionalLink;
                        if (newExpression is AssignmentExpression newAssignment)
                            newAssignment.AllowsCallTarget = !this.StrictMode;

                        // 2. The new operator is a prefix operator.  The new operator becomes an operand
                        //    of the previous operator.
                        if (newOperator.HasLHSOperand == false)
                        {
                            if (root == null)
                                // "!"
                                root = newExpression;
                            else if (unboundOperator != null && unboundOperator.AcceptingOperands == true)
                            {
                                // "5 + !"
                                // Two operators in a row is problematic if the left operator is
                                // higher precedence than the right operator (e.g. "new ++a"), so
                                // this is disallowed by the spec.
                                if (unboundOperator.Precedence > newOperator.Precedence)
                                    throw new SyntaxErrorException($"Unexpected token {Token.ToText(this.nextToken)} in expression", this.LineNumber, this.SourcePath);
                                unboundOperator.Push(newExpression);
                            }
                            else
                            {
                                // "5 !" or "5 + 5 !"
                                // Check for automatic semi-colon insertion.
                                if (Array.IndexOf(endTokens, PunctuatorToken.Semicolon) >= 0 && this.consumedLineTerminator == true)
                                    break;
                                throw new SyntaxErrorException("Invalid use of prefix operator.", this.LineNumber, this.SourcePath);
                            }
                        }
                        else
                        {
                            // Search up the tree for an operator that has a lower precedence.
                            // Because we don't store the parent link, we have to traverse down the
                            // tree and take the last one we find instead.
                            OperatorExpression lowPrecedenceOperator = null;
                            if (unboundOperator == null ||
                                (newOperator.Associativity == OperatorAssociativity.LeftToRight && unboundOperator.Precedence < newOperator.Precedence) ||
                                (newOperator.Associativity == OperatorAssociativity.RightToLeft && unboundOperator.Precedence <= newOperator.Precedence))
                            {
                                // Performance optimization: look at the previous operator first.
                                lowPrecedenceOperator = unboundOperator;
                            }
                            else
                            {
                                // Search for a lower precedence operator by traversing the tree.
                                var node = root as OperatorExpression;
                                while (node != null && node != unboundOperator)
                                {
                                    if ((newOperator.Associativity == OperatorAssociativity.LeftToRight && node.Precedence < newOperator.Precedence) ||
                                        (newOperator.Associativity == OperatorAssociativity.RightToLeft && node.Precedence <= newOperator.Precedence))
                                        lowPrecedenceOperator = node;
                                    node = node.RightBranch;
                                }
                            }

                            if (lowPrecedenceOperator == null)
                            {
                                // 3. The new operator has a lower precedence (or if the associativity is left to
                                //    right, a lower or equal precedence) than all the parent operators.  The new
                                //    operator goes to the root of the tree and the previous operator becomes the
                                //    first operand for the new operator.
                                if (root != null)
                                    newExpression.Push(root);
                                root = newExpression;
                            }
                            else
                            {
                                // 4. Otherwise, the new operator can steal the last operand from the previous
                                //    operator and then put itself in the place of that last operand.
                                if (lowPrecedenceOperator.OperandCount == 0)
                                {
                                    // "! ++"
                                    // Check for automatic semi-colon insertion.
                                    if (Array.IndexOf(endTokens, PunctuatorToken.Semicolon) >= 0 && this.consumedLineTerminator == true)
                                        break;
                                    throw new SyntaxErrorException("Invalid use of prefix operator.", this.LineNumber, this.SourcePath);
                                }

                                // Two operators in a row is problematic if the right operator is
                                // higher precedence than the left operator (e.g. "a++[0]"), so
                                // this is disallowed by the spec.
                                if (lowPrecedenceOperator.Operator.HasLHSOperand && !lowPrecedenceOperator.Operator.HasRHSOperand &&
                                    newOperator.Precedence > lowPrecedenceOperator.Precedence)
                                {
                                    throw new SyntaxErrorException($"Unexpected token {Token.ToText(this.nextToken)} in expression", this.LineNumber, this.SourcePath);
                                }

                                newExpression.Push(lowPrecedenceOperator.Pop());
                                lowPrecedenceOperator.Push(newExpression);
                            }
                        }

                        if (this.nextToken is TemplateLiteralToken)
                        {
                            // Read the rest of the template literal, and add the strings and
                            // values as a TemplateLiteralExpression, which will turned into
                            // function arguments by the FunctionCallExpression.
                            var templateLiteral = ParseTemplateLiteral(isTagged: true);
                            templateLiteral.IsTagged = true;
                            newExpression.Push(templateLiteral);

                            // Make sure no more operands are added to the operator.  It stays the
                            // unbound operator, so that a following operator, e.g. ".a" in
                            // "1 + f`x`.a", finds its place in the tree.
                            newExpression.SecondTokenEncountered = true;
                            unboundOperator = newExpression;
                        }
                        else
                        {
                            unboundOperator = newExpression;
                        }
                    }
                }
                else
                {
                    throw new SyntaxErrorException(string.Format("Unexpected token {0} in expression", Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);
                }

                // Read the next token.
                this.Consume(root != null && (unboundOperator == null || unboundOperator.AcceptingOperands == false) ? ParserExpressionState.Operator : ParserExpressionState.Literal);
            }

            // Empty expressions are invalid.
            if (root == null)
                throw new SyntaxErrorException(string.Format("Expected an expression but found {0} instead", Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);

            // Check the AST is valid.
            root.CheckValidity(this.context == CodeContext.Eval ? this.EvalEnclosingContext ?? this.context : this.context, this.LineNumber, this.SourcePath);
            if (this.StrictMode)
                CheckStrictModeTargets(root);

            // A literal is the next valid expression token.
            this.expressionState = ParserExpressionState.Literal;
            this.lexer.ParserExpressionState = expressionState;

            // Resolve all the unbound operators into real operators.
            return root;
        }

        /// <summary>
        /// Parses an array literal (e.g. "[1, 2]").
        /// </summary>
        /// <returns> A literal expression that represents the array literal. </returns>
        private ArrayLiteralExpression ParseArrayLiteral()
        {
            // Read past the initial '[' token.
            Debug.Assert(this.nextToken == PunctuatorToken.LeftBracket);
            this.Consume();

            var items = new List<Expression>();
            bool trailingComma = false;
            while (true)
            {
                // If the next token is ']', then the array literal is complete.
                if (this.nextToken == PunctuatorToken.RightBracket)
                    break;
                trailingComma = false;

                // If the next token is ',', then the array element is undefined.
                if (this.nextToken == PunctuatorToken.Comma)
                    items.Add(null);
                else if (this.nextToken == PunctuatorToken.Ellipsis)
                {
                    // A spread element, e.g. "[...a]".
                    this.Consume();
                    items.Add(new SpreadExpression(ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightBracket)));
                }
                else
                    // Otherwise, read the next item in the array.
                    items.Add(ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightBracket));

                // Read past the comma.
                Debug.Assert(this.nextToken == PunctuatorToken.Comma || this.nextToken == PunctuatorToken.RightBracket);
                if (this.nextToken == PunctuatorToken.Comma)
                {
                    this.Consume();
                    trailingComma = items[items.Count - 1] != null;
                }
            }

            // The end token ']' will be consumed by the parent function.
            Debug.Assert(this.nextToken == PunctuatorToken.RightBracket);

            return new ArrayLiteralExpression(items) { HasTrailingComma = trailingComma };
        }

        /// <summary>
        /// Parses an object literal (e.g. "{a: 5}").
        /// </summary>
        /// <returns> A literal expression that represents the object literal. </returns>
        private ObjectLiteralExpression ParseObjectLiteral()
        {
            // Read past the initial '{' token.
            Debug.Assert(this.nextToken == PunctuatorToken.LeftBrace);
            this.Consume();

            var properties = new List<PropertyDeclaration>();
            bool trailingComma = false;
            while (true)
            {
                // If the next token is '}', then the object literal is complete.
                if (this.nextToken == PunctuatorToken.RightBrace)
                    break;

                // A spread property, e.g. "{ ...a }".
                if (this.nextToken == PunctuatorToken.Ellipsis)
                {
                    this.Consume();
                    properties.Add(new PropertyDeclaration(ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightBrace)));
                    trailingComma = this.nextToken == PunctuatorToken.Comma;
                    if (trailingComma)
                        this.Consume();
                    continue;
                }

                // Record the position in case it's a function.
                var startPosition = this.PositionAfterWhitespace;

                // Read the property name.
                var keyToken = this.nextToken;
                var propertyName = ReadPropertyName(PropertyNameContext.ObjectLiteral);
                if (propertyName.IsPrivate)
                    throw new SyntaxErrorException("Private names are only allowed in class bodies.", this.LineNumber, this.SourcePath);

                // Check if this is a getter or setter.
                Expression propertyValue;
                if (propertyName.IsGetter || propertyName.IsSetter)
                {
                    // Parse the function body.
                    var function = ParseFunction(
                        functionType: FunctionDeclarationType.Declaration,
                        parentScope: this.currentScope,
                        name: propertyName,
                        startPosition: startPosition,
                        codeContext: CodeContext.ObjectLiteralFunction);

                    // Add the getter or setter to the list of properties to set.
                    properties.Add(new PropertyDeclaration(propertyName, function));
                }
                else if ((propertyName.IsGenerator || propertyName.IsAsync) && this.nextToken != PunctuatorToken.LeftParenthesis)
                {
                    throw new SyntaxErrorException("Expected '(' after method name.", this.LineNumber, this.SourcePath);
                }
                else if (propertyName.HasStaticName && this.nextToken == PunctuatorToken.Assignment && keyToken is IdentifierToken)
                {
                    // A shorthand property with an initializer, e.g. "({ a = 1 } = o)".  Only
                    // valid in a destructuring assignment pattern.
                    if (((IdentifierToken)keyToken).IsEscapedReservedWord ||
                        (this.isGenerator && propertyName.StaticName == "yield") || ((this.isAsync || this.isStaticBlock) && propertyName.StaticName == "await") ||
                        (this.argumentsNotAllowed && propertyName.StaticName == "arguments"))
                        throw new SyntaxErrorException($"Unexpected '{propertyName.StaticName}' in shorthand property.", this.LineNumber, this.SourcePath);
                    this.Consume();
                    var initializer = ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightBrace);
                    var assignment = new AssignmentExpression(this.currentScope, propertyName.StaticName, initializer);
                    properties.Add(new PropertyDeclaration(propertyName, assignment) { IsCoverInitializedName = true });
                }
                else if (propertyName.HasStaticName && (this.nextToken == PunctuatorToken.Comma || this.nextToken == PunctuatorToken.RightBrace))
                {
                    // The name must be an identifier reference.
                    if (!(keyToken is IdentifierToken) || ((IdentifierToken)keyToken).IsEscapedReservedWord ||
                        (this.isGenerator && propertyName.StaticName == "yield") || ((this.isAsync || this.isStaticBlock) && propertyName.StaticName == "await") ||
                        (this.argumentsNotAllowed && propertyName.StaticName == "arguments"))
                        throw new SyntaxErrorException($"Unexpected '{propertyName.StaticName}' in shorthand property.", this.LineNumber, this.SourcePath);

                    // This is a shorthand property e.g. "var a = 1, b = 2, c = { a, b }" is the
                    // same as "var a = 1, b = 2, c = { a: a, b: b }".
                    properties.Add(new PropertyDeclaration(propertyName, new NameExpression(this.currentScope, propertyName.StaticName)));
                }
                else if (this.nextToken == PunctuatorToken.LeftParenthesis)
                {
                    // This is a shorthand function e.g. "var a = { b() { return 2; } }" is the
                    // same as "var a = { b: function() { return 2; } }".

                    // Parse the function.
                    var function = ParseFunction(
                        functionType: FunctionDeclarationType.Expression,
                        parentScope: this.currentScope,
                        name: propertyName,
                        startPosition: startPosition,
                        codeContext: CodeContext.ObjectLiteralFunction,
                        isGenerator: propertyName.IsGenerator,
                        isAsync: propertyName.IsAsync);

                    // Strangely enough, if declarationType is Expression then the last right
                    // brace ('}') is not consumed.
                    this.Expect(PunctuatorToken.RightBrace);

                    // Add the function to the list of properties to set.
                    properties.Add(new PropertyDeclaration(propertyName, function));
                }
                else
                {
                    // This is a regular property.
                    
                    // Read the colon.
                    this.Expect(PunctuatorToken.Colon);

                    // Now read the property value.
                    propertyValue = ParseExpression(PunctuatorToken.Comma, PunctuatorToken.RightBrace);

                    // An anonymous function is named after the property ("__proto__: value"
                    // sets the prototype instead).
                    if (propertyName.HasStaticName && propertyName.StaticName != "__proto__")
                        FunctionExpression.InferName(propertyValue, propertyName.StaticName);

                    // Add the property to the list.
                    properties.Add(new PropertyDeclaration(propertyName, propertyValue)
                    {
                        IsPrototypeSetter = propertyName.HasStaticName && propertyName.StaticName == "__proto__",
                    });
                }

                // Read past the comma.
                Debug.Assert(this.nextToken == PunctuatorToken.Comma || this.nextToken == PunctuatorToken.RightBrace);
                trailingComma = this.nextToken == PunctuatorToken.Comma;
                if (trailingComma)
                    this.Consume();
            }

            // The end token '}' will be consumed by the parent function.
            Debug.Assert(this.nextToken == PunctuatorToken.RightBrace);

            // "{ a = 1 }" and "{ __proto__: a, __proto__: b }" are errors unless the literal
            // becomes a destructuring pattern, which is known when the code is generated.
            if (properties.Any(p => p.IsCoverInitializedName) || properties.Count(p => p.IsPrototypeSetter) > 1)
                this.methodOptimizationHints.RequiresEagerCompilation = true;

            return new ObjectLiteralExpression(properties) { HasTrailingComma = trailingComma };
        }

        /// <summary>
        /// Throws a SyntaxError if a complete expression in strict mode code assigns to "eval"
        /// or "arguments", or deletes a variable.  These errors are reported when the code is
        /// parsed, because functions are compiled when first called.
        /// </summary>
        /// <param name="expression"> The expression to check. </param>
        private void CheckStrictModeTargets(Expression expression)
        {
            if (!(expression is OperatorExpression operatorExpression))
                return;
            ScriptEngine.EnsureSufficientStack();
            if (operatorExpression is AssignmentExpression && operatorExpression.OperandCount > 0)
            {
                var target = operatorExpression.GetOperand(0);
                if (target is NameExpression name && (name.Name == "eval" || name.Name == "arguments"))
                    throw new SyntaxErrorException($"The variable '{name.Name}' cannot be modified in strict mode.", this.LineNumber, this.SourcePath);
                if (target is PatternExpression)
                    CheckStrictModePattern(target);
            }
            else if (operatorExpression is UnaryExpression && operatorExpression.OperatorType == OperatorType.Delete &&
                operatorExpression.OperandCount == 1 && operatorExpression.GetOperand(0) is NameExpression deleted)
                throw new SyntaxErrorException($"Cannot delete {deleted.Name} because deleting a variable or argument is not allowed in strict mode", this.LineNumber, this.SourcePath);
            for (int i = 0; i < operatorExpression.OperandCount; i++)
                CheckStrictModeTargets(operatorExpression.GetRawOperand(i));
        }

        /// <summary>
        /// Marks the function for eager compilation if a destructuring pattern in strict mode
        /// code mentions "eval" or "arguments" (assigning to them is an error that is detected
        /// when the code is generated).
        /// </summary>
        /// <param name="pattern"> The pattern. </param>
        private void CheckStrictModePattern(AstNode pattern)
        {
            if (pattern is NameExpression name && (name.Name == "eval" || name.Name == "arguments"))
                this.methodOptimizationHints.RequiresEagerCompilation = true;
            foreach (var child in pattern.ChildNodes)
                CheckStrictModePattern(child);
        }

        private enum PropertyNameContext
        {
            ObjectLiteral,
            ClassBody,
            AfterStatic,
            AfterGetOrSet,
            AfterAsync,
        }

        /// <summary>
        /// Reads a property name, as used in object literals and class bodies.
        /// </summary>
        /// <param name="context">  </param>
        /// <returns> Details on the property name. </returns>
        private PropertyName ReadPropertyName(PropertyNameContext context)
        {
            // Read and consume the next token.
            var token = this.nextToken;
            Consume();

            if (token is LiteralToken literalToken)
            {
                // The property name can be a string or a number or (in ES5) a keyword like false, true or null.
                return new PropertyName(literalToken.ToPropertyName());
            }
            else if (token is IdentifierToken identifierToken)
            {
                // An identifier is also okay.
                // Note: that { get() { return 1; } } is valid (creates a function called 'get'),
                // and { get get() { return 1; } } is valid (creates a getter called 'get'),
                // but { get get get() { return 1; } } is not.
                if (context != PropertyNameContext.AfterGetOrSet && context != PropertyNameContext.AfterAsync)
                {
                    // An async method, e.g. "async name() { await 1; }".  There cannot be a line
                    // terminator after "async".
                    if (identifierToken == IdentifierToken.Async && !this.consumedLineTerminator &&
                        (!(this.nextToken is PunctuatorToken) || this.nextToken == PunctuatorToken.LeftBracket || this.nextToken == PunctuatorToken.Multiply))
                        return ReadPropertyName(PropertyNameContext.AfterAsync).WithFlags(PropertyNameFlags.Async);

                    var flags = PropertyNameFlags.None;
                    if (identifierToken.Name == "get" && !identifierToken.IsEscaped)
                        flags = PropertyNameFlags.Get;
                    else if (identifierToken.Name == "set" && !identifierToken.IsEscaped)
                        flags = PropertyNameFlags.Set;
                    if (flags != PropertyNameFlags.None && (!(this.nextToken is PunctuatorToken) || this.nextToken == PunctuatorToken.LeftBracket))
                        return ReadPropertyName(PropertyNameContext.AfterGetOrSet).WithFlags(flags);
                }
                return new PropertyName(identifierToken.Name);
            }
            else if (token is KeywordToken keywordToken)
            {
                // In ES5 a keyword like 'if' is also okay.
                if (keywordToken == KeywordToken.Static && context == PropertyNameContext.ClassBody &&
                    (!(this.nextToken is PunctuatorToken) || this.nextToken == PunctuatorToken.LeftBracket || this.nextToken == PunctuatorToken.Multiply))
                    return ReadPropertyName(PropertyNameContext.AfterStatic).WithFlags(PropertyNameFlags.Static);
                return new PropertyName(keywordToken.Name);
            }
            else if (token == PunctuatorToken.Multiply && context != PropertyNameContext.AfterGetOrSet)
            {
                // Generator method, e.g. "*name() { yield 1; }" (or "async *name() {}").
                return ReadPropertyName(PropertyNameContext.AfterGetOrSet).WithFlags(PropertyNameFlags.Generator);
            }
            else if (token is PrivateNameToken privateNameToken)
            {
                // A private name in a class body, e.g. "#x() {}".
                return new PropertyName(privateNameToken.Name).WithFlags(PropertyNameFlags.Private);
            }
            else if (token == PunctuatorToken.LeftBracket)
            {
                // ES6 computed property.
                var expression = ParseExpression(PunctuatorToken.RightBracket);
                this.Consume();
                return new PropertyName(expression);
            }
            else
                throw new SyntaxErrorException(string.Format("Expected property name but found {0}", Token.ToText(this.nextToken)), this.LineNumber, this.SourcePath);
        }

        /// <summary>
        /// Parses a function expression.
        /// </summary>
        /// <returns> A function expression. </returns>
        private FunctionExpression ParseFunctionExpression()
        {
            return ParseFunctionExpression(this.PositionAfterWhitespace, isAsync: false);
        }

        /// <summary>
        /// Parses a function expression, after the "async" keyword if there is one.
        /// </summary>
        /// <param name="startPosition"> The position of the start of the function. </param>
        /// <param name="isAsync"> <c>true</c> for an async function expression. </param>
        /// <returns> A function expression. </returns>
        private FunctionExpression ParseFunctionExpression(SourceCodePosition startPosition, bool isAsync)
        {
            // Consume the function keyword.
            this.Expect(KeywordToken.Function);

            // "function*" is a generator function.
            bool isGenerator = false;
            if (this.nextToken == PunctuatorToken.Multiply)
            {
                Consume();
                isGenerator = true;
            }

            // The function name is optional for function expressions.
            var functionName = string.Empty;
            if (this.nextToken is IdentifierToken)
            {
                // The name of a function expression is bound inside the function, so whether
                // "yield" or "await" is allowed depends on the function, not on the enclosing code
                // (or class static block).
                functionName = this.ExpectIdentifier();
                var originalIsGenerator = this.isGenerator;
                var originalIsAsync = this.isAsync;
                var originalIsStaticBlock = this.isStaticBlock;
                this.isGenerator = false;
                this.isAsync = false;
                this.isStaticBlock = false;
                ValidateVariableName(functionName);
                this.isGenerator = originalIsGenerator;
                this.isAsync = originalIsAsync;
                this.isStaticBlock = originalIsStaticBlock;
                if (isGenerator && functionName == "yield")
                    throw new SyntaxErrorException("A generator expression cannot be named 'yield'.", this.LineNumber, this.SourcePath);
                if (isAsync && functionName == "await")
                    throw new SyntaxErrorException("An async function expression cannot be named 'await'.", this.LineNumber, this.SourcePath);
            }

            // Parse the rest of the function.
            return ParseFunction(
                    functionType: FunctionDeclarationType.Expression,
                    parentScope: this.currentScope,
                    name: new PropertyName(functionName),
                    startPosition: startPosition,
                    codeContext: CodeContext.Function,
                    isGenerator: isGenerator,
                    isAsync: isAsync);
        }

        /// <summary>
        /// Determines whether a yield expression (which is an assignment expression) can be an
        /// operand of the given operator.
        /// </summary>
        /// <param name="operatorType"> The operator type. </param>
        /// <returns> <c>true</c> if a yield expression is allowed. </returns>
        private static bool IsYieldExpressionAllowedAfter(OperatorType operatorType)
        {
            switch (operatorType)
            {
                case OperatorType.Grouping:
                case OperatorType.Index:
                case OperatorType.FunctionCall:
                case OperatorType.New:
                case OperatorType.Spread:
                case OperatorType.Conditional:
                case OperatorType.Assignment:
                case OperatorType.CompoundAdd:
                case OperatorType.CompoundBitwiseAnd:
                case OperatorType.CompoundBitwiseOr:
                case OperatorType.CompoundBitwiseXor:
                case OperatorType.CompoundDivide:
                case OperatorType.CompoundModulo:
                case OperatorType.CompoundMultiply:
                case OperatorType.CompoundLeftShift:
                case OperatorType.CompoundSignedRightShift:
                case OperatorType.CompoundSubtract:
                case OperatorType.CompoundUnsignedRightShift:
                case OperatorType.CompoundExponentiation:
                case OperatorType.Comma:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Parses a yield expression in a generator: "yield", "yield value" or
        /// "yield* iterable".  Like an assignment expression, the operand extends to the next
        /// comma or closing token.
        /// </summary>
        /// <param name="endTokens"> The end tokens of the enclosing expression. </param>
        /// <returns> A yield expression. </returns>
        private Expression ParseYieldExpression(Token[] endTokens)
        {
            // Consume "yield"; a regular expression can follow.
            this.Consume();

            // "yield*" delegates to another iterable.
            bool isDelegate = false;
            if (this.nextToken == PunctuatorToken.Multiply && !this.consumedLineTerminator)
            {
                isDelegate = true;
                this.Consume();
            }

            // The operand is optional, and must be on the same line.
            Expression operand = null;
            if (isDelegate || (!this.consumedLineTerminator && this.nextToken != null &&
                Array.IndexOf(endTokens, this.nextToken) < 0 && Array.IndexOf(arrowFunctionBodyEndTokens, this.nextToken) < 0))
                operand = ParseExpression(endTokens.Concat(arrowFunctionBodyEndTokens).ToArray());

            // A yield expression without an operand cannot be the left operand of a binary
            // operator, e.g. "yield\n* 1".
            if (operand == null && this.nextToken is PunctuatorToken punctuator && yieldCannotPrecede.Contains(punctuator))
                throw new SyntaxErrorException($"Unexpected '{punctuator.Text}' after 'yield'.", this.LineNumber, this.SourcePath);

            return new YieldExpression(operand, isDelegate);
        }

        // Operators that cannot follow a yield expression (they cannot start an expression
        // either, so automatic semicolon insertion does not apply).
        private static readonly HashSet<PunctuatorToken> yieldCannotPrecede = new HashSet<PunctuatorToken>
        {
            PunctuatorToken.Multiply, PunctuatorToken.Modulo, PunctuatorToken.Exponentiation,
            PunctuatorToken.Equality, PunctuatorToken.Inequality, PunctuatorToken.StrictEquality, PunctuatorToken.StrictInequality,
            PunctuatorToken.LessThan, PunctuatorToken.GreaterThan, PunctuatorToken.LessThanOrEqual, PunctuatorToken.GreaterThanOrEqual,
            PunctuatorToken.LeftShift, PunctuatorToken.SignedRightShift, PunctuatorToken.UnsignedRightShift,
            PunctuatorToken.BitwiseAnd, PunctuatorToken.BitwiseOr, PunctuatorToken.BitwiseXor,
            PunctuatorToken.LogicalAnd, PunctuatorToken.LogicalOr, PunctuatorToken.NullishCoalescing, PunctuatorToken.Conditional,
            PunctuatorToken.Assignment, PunctuatorToken.CompoundAdd, PunctuatorToken.CompoundSubtract, PunctuatorToken.CompoundMultiply,
            PunctuatorToken.CompoundModulo, PunctuatorToken.CompoundLeftShift, PunctuatorToken.CompoundSignedRightShift,
            PunctuatorToken.CompoundUnsignedRightShift, PunctuatorToken.CompoundBitwiseAnd, PunctuatorToken.CompoundBitwiseOr,
            PunctuatorToken.CompoundBitwiseXor, PunctuatorToken.CompoundExponentiation, PunctuatorToken.CompoundLogicalAnd,
            PunctuatorToken.CompoundLogicalOr, PunctuatorToken.CompoundNullishCoalescing, PunctuatorToken.OptionalChaining,
            PunctuatorToken.Dot, PunctuatorToken.Arrow, PunctuatorToken.CompoundDivide,
        };

        /// <summary>
        /// The tokens that can end the expression body of an arrow function (in addition to the
        /// end tokens of the enclosing expression).
        /// </summary>
        private static readonly Token[] arrowFunctionBodyEndTokens = new Token[]
        {
            PunctuatorToken.Comma, PunctuatorToken.RightParenthesis, PunctuatorToken.RightBracket,
            PunctuatorToken.RightBrace, PunctuatorToken.Colon, PunctuatorToken.Semicolon,
        };

        /// <summary>
        /// Determines whether the next token, a left parenthesis, starts the parameter list of an
        /// arrow function: looks ahead for the matching right parenthesis followed by "=>". The
        /// tokens that are looked at are read again afterwards.
        /// </summary>
        /// <returns> <c>true</c> if the parenthesis starts an arrow function. </returns>
        private bool IsArrowFunctionParameterListAhead()
        {
            int start = this.lexer.BeginLookahead();
            var originalState = this.lexer.ParserExpressionState;
            try
            {
                return IsArrowFunctionParameterListRestAhead();
            }
            finally
            {
                this.lexer.EndLookahead(start);
                this.lexer.ParserExpressionState = originalState;
            }
        }

        /// <summary>
        /// The kinds of async function that can start with the "async" keyword.
        /// </summary>
        private enum AsyncFunctionAhead
        {
            /// <summary>
            /// "async" is an identifier.
            /// </summary>
            None,

            /// <summary>
            /// "async function".
            /// </summary>
            Function,

            /// <summary>
            /// "async x =>".
            /// </summary>
            ArrowWithIdentifier,

            /// <summary>
            /// "async (...) =>".
            /// </summary>
            ArrowWithParameterList,
        }

        /// <summary>
        /// Determines whether the next token, "async", starts an async function: looks ahead
        /// for "function", "identifier =>" or "(...) =>" on the same line.  The tokens that are
        /// looked at are read again afterwards.
        /// </summary>
        /// <returns> The kind of async function, or <see cref="AsyncFunctionAhead.None"/>. </returns>
        private AsyncFunctionAhead GetAsyncFunctionAhead()
        {
            int start = this.lexer.BeginLookahead();
            var originalState = this.lexer.ParserExpressionState;
            try
            {
                var token = ReadLookaheadToken(ParserExpressionState.Operator, out bool lineTerminator);
                if (lineTerminator)
                    return AsyncFunctionAhead.None;
                if (token == KeywordToken.Function)
                    return AsyncFunctionAhead.Function;
                if (token is IdentifierToken)
                {
                    token = ReadLookaheadToken(ParserExpressionState.Operator, out lineTerminator);
                    return token == PunctuatorToken.Arrow && !lineTerminator ? AsyncFunctionAhead.ArrowWithIdentifier : AsyncFunctionAhead.None;
                }
                if (token == PunctuatorToken.LeftParenthesis && IsArrowFunctionParameterListRestAhead())
                    return AsyncFunctionAhead.ArrowWithParameterList;
                return AsyncFunctionAhead.None;
            }
            finally
            {
                this.lexer.EndLookahead(start);
                this.lexer.ParserExpressionState = originalState;
            }
        }

        /// <summary>
        /// During a lookahead, after a left parenthesis has been read, determines whether the
        /// tokens are an arrow function parameter list: reads up to the matching right
        /// parenthesis followed by "=>".
        /// </summary>
        /// <returns> <c>true</c> if the parenthesis starts an arrow function. </returns>
        private bool IsArrowFunctionParameterListRestAhead()
        {
            // ( [[...]parameter [= expression] {, [...]parameter [= expression]} [,]] ) =>
            // where a parameter is an identifier or a destructuring pattern.  Most parenthesized
            // expressions are rejected at their first tokens.
            while (true)
            {
                var token = ReadLookaheadToken(ParserExpressionState.Literal, out _);

                // The end of the list (or a trailing comma).
                if (token == PunctuatorToken.RightParenthesis)
                    break;
                if (token == PunctuatorToken.Ellipsis)
                    token = ReadLookaheadToken(ParserExpressionState.Literal, out _);
                if (token is IdentifierToken)
                {
                    token = ReadLookaheadToken(ParserExpressionState.Operator, out _);
                    if (token == PunctuatorToken.Assignment)
                        token = SkipLookaheadExpression();
                }
                else if (token == PunctuatorToken.LeftBracket || token == PunctuatorToken.LeftBrace)
                {
                    // A pattern, with an optional default value.
                    token = SkipLookaheadExpression(token);
                }
                else
                    return false;
                if (token == PunctuatorToken.RightParenthesis)
                    break;
                if (token != PunctuatorToken.Comma)
                    return false;
            }
            var arrow = ReadLookaheadToken(ParserExpressionState.Operator, out bool lineTerminator);
            return arrow == PunctuatorToken.Arrow && !lineTerminator;
        }

        /// <summary>
        /// Gets the token that follows the current "?." token, without consuming anything.
        /// </summary>
        /// <returns> The token, or <c>null</c> at the end of the input. </returns>
        private Token GetTokenAfterOptionalChaining()
        {
            Debug.Assert(this.nextToken == PunctuatorToken.OptionalChaining);
            return GetTokenAfterNextToken();
        }

        /// <summary>
        /// Gets the token after the next token, without consuming any tokens, e.g. to tell
        /// whether an identifier is a label.
        /// </summary>
        /// <returns> The token after the next token. </returns>
        private Token GetTokenAfterNextToken()
        {
            int start = this.lexer.BeginLookahead();
            var originalState = this.lexer.ParserExpressionState;
            try
            {
                return ReadLookaheadToken(ParserExpressionState.Literal, out _);
            }
            finally
            {
                this.lexer.EndLookahead(start);
                this.lexer.ParserExpressionState = originalState;
            }
        }

        /// <summary>
        /// Reads the next non-whitespace token during a lookahead.
        /// </summary>
        /// <param name="state"> Indicates whether a literal or an operator is expected (to
        /// disambiguate the slash symbol). </param>
        /// <param name="lineTerminatorBefore"> Set to <c>true</c> if a line terminator precedes
        /// the token. </param>
        /// <returns> The token, or <c>null</c> at the end of the input. </returns>
        private Token ReadLookaheadToken(ParserExpressionState state, out bool lineTerminatorBefore)
        {
            lineTerminatorBefore = false;
            while (true)
            {
                this.lexer.ParserExpressionState = state;
                var token = this.lexer.NextToken();
                if (token is WhiteSpaceToken whiteSpace)
                {
                    if (whiteSpace.LineTerminatorCount > 0)
                        lineTerminatorBefore = true;
                    continue;
                }
                return token;
            }
        }

        /// <summary>
        /// Skips the tokens of an expression during a lookahead, up to the first comma or right
        /// parenthesis that is not nested in brackets.
        /// </summary>
        /// <param name="firstToken"> The first token of the expression, if it has already been
        /// read. </param>
        /// <returns> The comma or right parenthesis that ends the expression, or another token
        /// (or <c>null</c>) if the tokens are not balanced. </returns>
        private Token SkipLookaheadExpression(Token firstToken = null)
        {
            // The expected closing tokens; null stands for the end of a template substitution.
            var closingTokens = new Stack<Token>();
            var state = ParserExpressionState.Literal;
            while (true)
            {
                var token = firstToken ?? ReadLookaheadToken(state, out _);
                firstToken = null;
                if (token == null)
                    return null;
                if (closingTokens.Count == 0 && (token == PunctuatorToken.Comma || token == PunctuatorToken.RightParenthesis))
                    return token;

                if (token == PunctuatorToken.LeftParenthesis)
                    closingTokens.Push(PunctuatorToken.RightParenthesis);
                else if (token == PunctuatorToken.LeftBracket)
                    closingTokens.Push(PunctuatorToken.RightBracket);
                else if (token == PunctuatorToken.LeftBrace)
                    closingTokens.Push(PunctuatorToken.RightBrace);
                else if (token is TemplateLiteralToken template && template.SubstitutionFollows)
                {
                    closingTokens.Push(null);
                    state = ParserExpressionState.Literal;
                    continue;
                }
                else if (token == PunctuatorToken.RightParenthesis || token == PunctuatorToken.RightBracket || token == PunctuatorToken.RightBrace)
                {
                    if (closingTokens.Count == 0)
                        return token;
                    var expected = closingTokens.Pop();
                    if (expected == null && token == PunctuatorToken.RightBrace)
                    {
                        // The end of a template substitution: read the rest of the template.
                        this.lexer.ParserExpressionState = ParserExpressionState.TemplateContinuation;
                        if (!(this.lexer.ReadTemplateContinuation() is TemplateLiteralToken continuation))
                            return null;
                        if (continuation.SubstitutionFollows)
                        {
                            closingTokens.Push(null);
                            state = ParserExpressionState.Literal;
                        }
                        else
                            state = ParserExpressionState.Operator;
                        continue;
                    }
                    if (expected != token)
                        return null;
                }

                // A slash after an operand is a division, otherwise it starts a regular expression.
                state = token is IdentifierToken || token is PrivateNameToken || token is LiteralToken ||
                    token == PunctuatorToken.RightParenthesis || token == PunctuatorToken.RightBracket ||
                    token == PunctuatorToken.RightBrace || token == KeywordToken.This || token == KeywordToken.Super ?
                    ParserExpressionState.Operator : ParserExpressionState.Literal;
            }
        }

        /// <summary>
        /// Parses an arrow function with a parenthesized parameter list, e.g. "(a, b) => a + b".
        /// The next token must be the left parenthesis.
        /// </summary>
        /// <param name="endTokens"> The end tokens of the enclosing expression. </param>
        /// <param name="isAsync"> <c>true</c> for an async arrow function. </param>
        /// <param name="asyncStartPosition"> The position of the "async" keyword, if there is one. </param>
        /// <returns> A function expression. </returns>
        private FunctionExpression ParseArrowFunctionWithParameterList(Token[] endTokens, bool isAsync = false, SourceCodePosition? asyncStartPosition = null)
        {
            var startPosition = asyncStartPosition ?? this.PositionAfterWhitespace;
            this.Expect(PunctuatorToken.LeftParenthesis);

            // Parse the parameters in the scope of the arrow function.
            var scope = Scope.CreateFunctionScope(null, null, declareArguments: false);
            scope.LexicalParentScope = this.currentScope;
            var originalScope = this.currentScope;
            var originalMethodOptimizationHints = this.methodOptimizationHints;
            var newMethodOptimizationHints = new MethodOptimizationHints();
            this.methodOptimizationHints = newMethodOptimizationHints;
            this.currentScope = scope;
            var originalIsAsync = this.isAsync;
            if (isAsync)
                this.isAsync = false;
            var arguments = ParseFunctionArguments(PunctuatorToken.RightParenthesis);
            this.isAsync = originalIsAsync;
            this.methodOptimizationHints = originalMethodOptimizationHints;
            this.currentScope = originalScope;

            // The parameters of an async arrow function cannot contain "await".
            if (isAsync)
                CheckAsyncParameters(arguments, this.LineNumber, this.SourcePath);

            this.Expect(PunctuatorToken.RightParenthesis);
            return ParseArrowFunctionBody(scope, arguments, newMethodOptimizationHints, startPosition, endTokens, isAsync);
        }

        /// <summary>
        /// Parses an arrow function with a single parameter without parentheses, e.g. "a => a * 2".
        /// The next token must be the arrow.
        /// </summary>
        /// <param name="parameterName"> The name of the parameter. </param>
        /// <param name="startPosition"> The position of the parameter name. </param>
        /// <param name="endTokens"> The end tokens of the enclosing expression. </param>
        /// <param name="isAsync"> <c>true</c> for an async arrow function. </param>
        /// <returns> A function expression. </returns>
        private FunctionExpression ParseArrowFunctionWithIdentifier(string parameterName, SourceCodePosition startPosition, Token[] endTokens, bool isAsync = false)
        {
            ValidateVariableName(parameterName);
            if (isAsync && parameterName == "await")
                throw new SyntaxErrorException("Async function parameters cannot contain 'await'.", this.LineNumber, this.SourcePath);
            var scope = Scope.CreateFunctionScope(null, null, declareArguments: false);
            scope.LexicalParentScope = this.currentScope;
            scope.DeclareVariable(KeywordToken.Var, parameterName);
            var arguments = new List<FunctionArgument> { new FunctionArgument { Name = parameterName } };
            return ParseArrowFunctionBody(scope, arguments, new MethodOptimizationHints(), startPosition, endTokens, isAsync);
        }

        /// <summary>
        /// Parses the "=>" and the body of an arrow function.
        /// </summary>
        /// <param name="scope"> The scope of the arrow function, containing the parameters. </param>
        /// <param name="arguments"> The parameters. </param>
        /// <param name="methodOptimizationHints"> The optimization hints of the arrow function. </param>
        /// <param name="startPosition"> The position of the start of the arrow function. </param>
        /// <param name="endTokens"> The end tokens of the enclosing expression. </param>
        /// <param name="isAsync"> <c>true</c> for an async arrow function. </param>
        /// <returns> A function expression. </returns>
        private FunctionExpression ParseArrowFunctionBody(Scope scope, List<FunctionArgument> arguments,
            MethodOptimizationHints methodOptimizationHints, SourceCodePosition startPosition, Token[] endTokens, bool isAsync)
        {
            // Arrow function parameters can never have duplicate names.
            var names = new HashSet<string>();
            foreach (var name in arguments.SelectMany(a => a.BoundNames))
                if (!names.Add(name))
                    throw new SyntaxErrorException($"Duplicate parameter name '{name}' is not allowed in arrow functions.", this.LineNumber, this.SourcePath);

            // Arrow function parameters cannot contain yield or await expressions (which are
            // parsed as such in a generator or async function).
            if (arguments.Any(a => (a.DefaultValue != null && ContainsYieldOrAwaitExpression(a.DefaultValue)) ||
                    (a.Pattern != null && ContainsYieldOrAwaitExpression(a.Pattern))))
                throw new SyntaxErrorException("Arrow function parameters cannot contain yield or await expressions.", this.LineNumber, this.SourcePath);

            // The arrow must be on the same line as the parameters.
            if (this.nextToken != PunctuatorToken.Arrow)
                throw new SyntaxErrorException("Expected '=>'", this.LineNumber, this.SourcePath);
            if (this.consumedLineTerminator)
                throw new SyntaxErrorException("Line terminator not permitted before arrow.", this.LineNumber, this.SourcePath);

            // This context has a nested function.
            this.methodOptimizationHints.HasNestedFunction = true;

            // An arrow function inherits the context of the enclosing code (for super and
            // new.target), but can always contain return statements.
            var codeContext = SuperAndNewTargetContext ?? CodeContext.Function;

            // new.target is only allowed if there is an enclosing non-arrow function.
            bool newTargetNotAllowed = this.newTargetNotAllowed || SuperAndNewTargetContext == null;

            var bodyTextBuilder = new System.Text.StringBuilder();
            var originalBodyTextBuilder = this.lexer.InputCaptureStringBuilder;
            Statement body;
            Parser functionParser;
            string bodyText;
            SourceCodePosition endPosition;
            bool conciseBody = false;

            // Capture the text after the arrow.
            this.lexer.InputCaptureStringBuilder = bodyTextBuilder;
            Consume();
            if (this.nextToken == PunctuatorToken.LeftBrace)
            {
                // A function body: "=> { statements }".
                this.Expect(PunctuatorToken.LeftBrace);
                functionParser = CreateFunctionBodyParser(this, GetFunctionBodyScope(scope, arguments, isArrowFunction: true), methodOptimizationHints, codeContext);
                functionParser.newTargetNotAllowed = newTargetNotAllowed;
                functionParser.argumentsNotAllowed = this.argumentsNotAllowed;
                functionParser.hasNonSimpleParameters = arguments.Any(a => !a.IsSimple);
                functionParser.isAsync = isAsync;
                body = functionParser.Parse();
                this.nextToken = functionParser.nextToken;
                this.positionBeforeWhitespace = functionParser.positionBeforeWhitespace;
                this.positionAfterWhitespace = functionParser.positionAfterWhitespace;
                this.lexer.StrictMode = this.StrictMode;
                this.lexer.InputCaptureStringBuilder = originalBodyTextBuilder;
                originalBodyTextBuilder?.Append(bodyTextBuilder);
                if (this.nextToken != PunctuatorToken.RightBrace)
                    throw new SyntaxErrorException("Expected '}'", this.LineNumber, this.SourcePath);
                endPosition = new SourceCodePosition(this.PositionAfterWhitespace.Line, this.PositionAfterWhitespace.Column + 1, this.PositionAfterWhitespace.Offset + 1);

                // The text between the braces.
                var text = bodyTextBuilder.ToString();
                int bodyStart = text.IndexOf('{') + 1;
                bodyText = text.Substring(bodyStart, text.Length - 1 - bodyStart);

                // Consume the '}'; the arrow function is an operand.
                Consume(ParserExpressionState.Operator);
            }
            else
            {
                // An expression body: "=> expression".
                conciseBody = true;
                functionParser = CreateFunctionBodyParser(this, scope, methodOptimizationHints, codeContext);
                functionParser.newTargetNotAllowed = newTargetNotAllowed;
                functionParser.argumentsNotAllowed = this.argumentsNotAllowed;
                functionParser.isAsync = isAsync;
                body = functionParser.ParseArrowFunctionExpressionBody(endTokens);
                this.nextToken = functionParser.nextToken;
                this.consumedLineTerminator = functionParser.consumedLineTerminator;
                this.positionBeforeWhitespace = functionParser.positionBeforeWhitespace;
                this.positionAfterWhitespace = functionParser.positionAfterWhitespace;
                this.lexer.StrictMode = this.StrictMode;
                this.lexer.InputCaptureStringBuilder = originalBodyTextBuilder;
                endPosition = this.PositionBeforeWhitespace;

                // The text ends with the token after the expression; remove it.
                bodyText = bodyTextBuilder.ToString();
                originalBodyTextBuilder?.Append(bodyTextBuilder);
                if (this.nextToken != null && bodyText.EndsWith(this.nextToken.Text, StringComparison.Ordinal))
                    bodyText = bodyText.Substring(0, bodyText.Length - this.nextToken.Text.Length);
                bodyText = bodyText.Trim();
            }

            // Create a new function expression.
            var options = this.options.Clone();
            options.ForceStrictMode = functionParser.StrictMode;
            var context = new FunctionMethodGenerator(new PropertyName(string.Empty), FunctionDeclarationType.Expression,
                arguments, bodyText, body, scope, this.SourcePath, new SourceCodeSpan(startPosition, endPosition), options);
            context.MethodOptimizationHints = functionParser.methodOptimizationHints;
            context.SourceText = GetSourceText(startPosition, endPosition);
            context.Kind = FunctionKind.Arrow;
            context.IsAsync = isAsync;
            context.HasExpressionBody = conciseBody;
            return new FunctionExpression(context, this.currentScope);
        }

        /// <summary>
        /// Parses the expression body of an arrow function, as a return statement.
        /// </summary>
        /// <param name="endTokens"> The end tokens of the enclosing expression. </param>
        /// <returns> A block containing the return statement. </returns>
        private Statement ParseArrowFunctionExpressionBody(Token[] endTokens)
        {
            if (this.StrictMode)
                this.initialScope.ConvertToStrictMode();
            var result = new BlockStatement(new string[0], this.initialScope);
            var start = this.PositionAfterWhitespace;
            var returnStatement = new ReturnStatement(new string[0]);
            returnStatement.Value = ParseExpression(endTokens.Concat(arrowFunctionBodyEndTokens).ToArray());
            returnStatement.SourceSpan = new SourceCodeSpan(start, this.PositionBeforeWhitespace);
            result.Statements.Add(returnStatement);
            return result;
        }

        /// <summary>
        /// Parses a template literal (e.g. `Bought ${count} items`).
        /// </summary>
        /// <returns> An expression that represents the template literal. </returns>
        /// <param name="isTagged"> Indicates whether the template literal is tagged (an invalid
        /// escape sequence is a syntax error otherwise). </param>
        private TemplateLiteralExpression ParseTemplateLiteral(bool isTagged = false)
        {
            Debug.Assert(this.nextToken is TemplateLiteralToken);

            var strings = new List<string>();
            var values = new List<Expression>();
            var rawStrings = new List<string>();
            while (true)
            {
                // Record the template literal token value.
                var templateLiteralToken = (TemplateLiteralToken)this.nextToken;
                if (templateLiteralToken.CookedValue == null && !isTagged)
                    throw new SyntaxErrorException("Invalid escape sequence in template literal.", this.LineNumber, this.SourcePath);
                strings.Add(templateLiteralToken.CookedValue);
                rawStrings.Add(templateLiteralToken.RawText);

                // Check if we are at the end of the template literal.
                if (templateLiteralToken.SubstitutionFollows == false)
                    break;

                // Parse the substitution.
                this.Consume();     // Consume the template literal token.
                values.Add(ParseExpression(PunctuatorToken.RightBrace));

                // Consume the right brace, and continue scanning the template literal.
                // The TemplateContinuation option here indicates that the lexer should immediately
                // start constructing a template literal token.
                this.Consume(ParserExpressionState.TemplateContinuation);
            }

            // If this is an untagged template literal, return a UntaggedTemplateExpression.
            return new TemplateLiteralExpression(strings, values, rawStrings);
        }



        /// <summary>
        /// Parses a class declaration.
        /// </summary>
        /// <returns> A statement representing the class. </returns>
        /// <param name="isDefaultExport"> <c>true</c> for "export default class": the name is
        /// optional. </param>
        private Statement ParseClassDeclaration(bool isDefaultExport = false)
        {
            // Record the start of the function.
            var startPosition = this.PositionAfterWhitespace;

            // All parts of a class are strict mode code, including the name.  (The name is the
            // token after "class", so strict mode is set before reading "class".)
            var originalStrictMode = this.StrictMode;
            this.StrictMode = true;

            // Consume the function keyword.
            this.Expect(KeywordToken.Class);

            // Read the class name.  An anonymous default export is named "default" and bound to
            // "*default*".
            string className = null, bindingName;
            if (isDefaultExport && !(this.nextToken is IdentifierToken))
                bindingName = ModuleInfo.DefaultBindingName;
            else
            {
                className = bindingName = this.ExpectIdentifier();
                ValidateVariableName(className);
            }
            this.lastDeclaredName = bindingName;

            // Parse the heritage and the class body.
            var classExpression = ParseClassBody(className, startPosition, originalStrictMode);
            if (className == null)
                FunctionExpression.InferName(classExpression, "default");

            // Consume the end token.
            this.Consume();

            // For 'class A' construct an expression like 'A = class A'.
            CheckDeclaration(this.currentScope.TryDeclareLexicalName(bindingName, Scope.LexicalDeclarationKind.Other, this.StrictMode), bindingName);
            this.currentScope.DeclareVariable(KeywordToken.Let, bindingName);
            var result = new ExpressionStatement(this.labelsForCurrentStatement,
                new AssignmentExpression(this.currentScope, bindingName, classExpression, isInitialization: true));
            result.SourceSpan = new SourceCodeSpan(startPosition, this.PositionBeforeWhitespace);

            // A class declaration has an empty completion value.
            result.ContributesToEvalResult = false;
            return result;
        }

        /// <summary>
        /// Parses a class expression.
        /// </summary>
        /// <returns> A class expression. </returns>
        private ClassExpression ParseClassExpression()
        {
            // Record the start of the function.
            var startPosition = this.PositionAfterWhitespace;

            // All parts of a class are strict mode code, including the name.
            var originalStrictMode = this.StrictMode;
            this.StrictMode = true;

            // Consume the function keyword.
            this.Expect(KeywordToken.Class);

            // The class name is optional for class expressions.
            string className = null;
            if (this.nextToken is IdentifierToken)
            {
                className = this.ExpectIdentifier();
                ValidateVariableName(className);
            }

            // Parse the heritage and the rest of the class.
            return ParseClassBody(className, startPosition, originalStrictMode);
        }

        /// <summary>
        /// Parses the body of a class declaration or a class expression.
        /// </summary>
        /// <param name="className"> The name of the class (can be empty). </param>
        /// <param name="startPosition"> The position of the start of the function. </param>
        /// <param name="originalStrictMode"> The strict mode of the code that contains the class
        /// (the class itself is strict mode code). </param>
        /// <returns> A class expression. </returns>
        private ClassExpression ParseClassBody(string className, SourceCodePosition startPosition, bool originalStrictMode)
        {
            // Create a new scope to store the class name, if one was supplied, and the private
            // names.  The class name is an immutable binding, which is uninitialized while the
            // heritage is evaluated.
            var scope = Scope.CreateBlockScope(this.currentScope);
            if (className != null)
                scope.DeclareVariable(KeywordToken.Const, className);

            // Parse the extends bit: a left-hand-side expression.
            Expression extends = null;
            if (this.nextToken == KeywordToken.Extends)
            {
                using (CreateScopeContext(scope))
                {
                    this.Consume();
                    extends = ParseExpression(PunctuatorToken.LeftBrace);
                }
                if (extends is FunctionExpression heritageFunction && heritageFunction.IsArrow)
                    throw new SyntaxErrorException("Unexpected arrow function after 'extends'.", this.LineNumber, this.SourcePath);
            }

            // Read the left brace.
            this.Expect(PunctuatorToken.LeftBrace);

            var privateNames = new PrivateNameScope(this.privateNameScope);
            this.privateNameScope = privateNames;
            using (CreateScopeContext(scope))
            {

                var members = new List<ClassElement>();
                FunctionExpression constructor = null;
                while (true)
                {
                    // If the next token is '}', then the class is complete.
                    if (this.nextToken == PunctuatorToken.RightBrace)
                        break;

                    // A bare semi-colon is an allowed class element.
                    if (this.nextToken == PunctuatorToken.Semicolon)
                    {
                        Consume();
                        continue;
                    }

                    // Record the start of the member.  The source text of a method starts after
                    // "static".
                    var memberStartPosition = this.PositionAfterWhitespace;
                    var methodStartPosition = memberStartPosition;

                    // Read the name of the next class member.
                    // This will start with 'static', 'get', 'set', 'constructor' or a name.
                    PropertyName memberName;
                    if (this.nextToken == KeywordToken.Static)
                    {
                        Consume();
                        if (this.nextToken == PunctuatorToken.LeftBrace)
                        {
                            // A static block, e.g. "static { init(); }".
                            members.Add(new ClassElement(ClassElementKind.StaticBlock, new PropertyName(string.Empty).WithFlags(PropertyNameFlags.Static),
                                ParseClassStaticBlock(memberStartPosition)));
                            continue;
                        }

                        // "static" can also be the name of a method or field.
                        if (this.nextToken == PunctuatorToken.LeftParenthesis || this.nextToken == PunctuatorToken.Assignment ||
                            this.nextToken == PunctuatorToken.Semicolon || this.nextToken == PunctuatorToken.RightBrace)
                            memberName = new PropertyName("static");
                        else
                        {
                            methodStartPosition = this.PositionAfterWhitespace;
                            memberName = ReadPropertyName(PropertyNameContext.AfterStatic).WithFlags(PropertyNameFlags.Static);
                        }
                    }
                    else
                        memberName = ReadPropertyName(PropertyNameContext.ClassBody);

                    // A private name cannot be "#constructor".
                    if (memberName.IsPrivate && memberName.StaticName == "#constructor")
                        throw new SyntaxErrorException("Classes may not have a private element named '#constructor'.", this.LineNumber, this.SourcePath);

                    // Anything other than a method is a field, e.g. "x = 1;" or "#y;".
                    if (this.nextToken != PunctuatorToken.LeftParenthesis &&
                        !memberName.IsGetter && !memberName.IsSetter && !memberName.IsGenerator && !memberName.IsAsync)
                    {
                        members.Add(ParseClassField(memberName, memberStartPosition));
                        if (memberName.IsPrivate)
                            DeclarePrivateName(memberName);
                        continue;
                    }

                    // Determine the parser context.
                    bool isConstructor = !memberName.IsStatic && !memberName.IsPrivate && memberName.HasStaticName && memberName.StaticName == "constructor";
                    if (isConstructor && memberName.IsGenerator)
                        throw new SyntaxErrorException("A class constructor cannot be a generator.", this.LineNumber, this.SourcePath);
                    if (isConstructor && memberName.IsAsync)
                        throw new SyntaxErrorException("A class constructor cannot be async.", this.LineNumber, this.SourcePath);
                    if (isConstructor && (memberName.IsGetter || memberName.IsSetter))
                        throw new SyntaxErrorException("A class constructor cannot be a getter or setter.", this.LineNumber, this.SourcePath);
                    var parserContext = isConstructor ? (extends != null ? CodeContext.DerivedConstructor : CodeContext.Constructor) : CodeContext.ClassFunction;

                    // Parse the function declaration.
                    var expression = ParseFunction(
                        functionType: FunctionDeclarationType.Declaration,
                        parentScope: this.currentScope,
                        name: memberName,
                        startPosition: methodStartPosition,
                        codeContext: parserContext,
                        isGenerator: memberName.IsGenerator,
                        isAsync: memberName.IsAsync);

                    if (isConstructor)
                    {
                        // Only one constructor is allowed.
                        if (constructor == null)
                            constructor = expression;
                        else
                            throw new SyntaxErrorException("A class may only have one constructor.", this.LineNumber, this.SourcePath);
                    }
                    else if (memberName.IsStatic && !memberName.IsPrivate && memberName.HasStaticName && memberName.StaticName == "prototype")
                    {
                        // A static function called 'prototype' is not allowed.
                        throw new SyntaxErrorException("Classes may not have a static property named 'prototype'.", this.LineNumber, this.SourcePath);
                    }
                    else
                    {
                        members.Add(new ClassElement(ClassElementKind.Method, memberName, expression));
                        if (memberName.IsPrivate)
                            DeclarePrivateName(memberName);
                    }
                }

                // The end token '}' will be consumed by the parent function.
                Debug.Assert(this.nextToken == PunctuatorToken.RightBrace);

                // Restore strict mode.
                this.StrictMode = originalStrictMode;

                // Each private name used in the class body must be declared in it or in an
                // enclosing class body.  The private names are stored in hidden variables of
                // the class scope.
                this.privateNameScope = privateNames.Outer;
                foreach (var reference in privateNames.References)
                {
                    if (!privateNames.Declared.ContainsKey(reference.Key))
                        RecordPrivateNameReference(reference.Key, reference.Value);
                }
                foreach (var name in privateNames.DeclaredNames)
                    scope.DeclareVariable(KeywordToken.Const, name);

                return new ClassExpression(this.currentScope, className, extends, constructor, members, privateNames.DeclaredNames)
                {
                    SourceText = GetSourceText(startPosition, new SourceCodePosition(this.PositionAfterWhitespace.Line,
                        this.PositionAfterWhitespace.Column + 1, this.PositionAfterWhitespace.Offset + 1)),
                };

            }
        }

        /// <summary>
        /// Parses a class field, after its name, e.g. the " = 1;" in "x = 1;".
        /// </summary>
        /// <param name="name"> The name of the field. </param>
        /// <param name="startPosition"> The position of the start of the field. </param>
        /// <returns> A class element. </returns>
        private ClassElement ParseClassField(PropertyName name, SourceCodePosition startPosition)
        {
            // A field cannot be called "constructor", and a static field cannot be called
            // "prototype" either.
            if (name.HasStaticName && !name.IsPrivate &&
                (name.StaticName == "constructor" || (name.IsStatic && name.StaticName == "prototype")))
                throw new SyntaxErrorException($"Classes may not have a field named '{name.StaticName}'.", this.LineNumber, this.SourcePath);

            // The initializer is optional.
            FunctionExpression initializer = null;
            bool nameFunctionAfterKey = false;
            if (this.nextToken == PunctuatorToken.Assignment)
            {
                Consume();

                // The initializer is evaluated like a method with no parameters which returns
                // the value, with 'this' set to the object being constructed (or the class).
                var scope = Scope.CreateFunctionScope(string.Empty, null);
                scope.LexicalParentScope = this.currentScope;
                this.methodOptimizationHints.HasNestedFunction = true;
                var functionParser = CreateFunctionBodyParser(this, scope, new MethodOptimizationHints(), CodeContext.ClassFunction);
                functionParser.argumentsNotAllowed = true;
                var body = functionParser.ParseArrowFunctionExpressionBody(new Token[] { PunctuatorToken.Semicolon, PunctuatorToken.RightBrace });
                this.nextToken = functionParser.nextToken;
                this.consumedLineTerminator = functionParser.consumedLineTerminator;
                this.positionBeforeWhitespace = functionParser.positionBeforeWhitespace;
                this.positionAfterWhitespace = functionParser.positionAfterWhitespace;
                this.lexer.StrictMode = this.StrictMode;

                // An anonymous function is named after the field.
                var value = ((ReturnStatement)((BlockStatement)body).Statements[0]).Value;
                if (name.HasStaticName)
                    FunctionExpression.InferName(value, name.StaticName);
                else
                    nameFunctionAfterKey = FunctionExpression.IsAnonymousFunctionDefinition(value);

                var options = this.options.Clone();
                options.ForceStrictMode = true;
                var context = new FunctionMethodGenerator(new PropertyName(string.Empty), FunctionDeclarationType.Expression,
                    new List<FunctionArgument>(), string.Empty, body, scope, this.SourcePath,
                    new SourceCodeSpan(startPosition, this.PositionBeforeWhitespace), options);
                context.MethodOptimizationHints = functionParser.methodOptimizationHints;
                initializer = new FunctionExpression(context, this.currentScope);
            }

            // A field ends with a semi-colon, which can be inserted automatically.
            if (this.nextToken == PunctuatorToken.Semicolon)
                Consume();
            else if (this.nextToken != PunctuatorToken.RightBrace && !this.consumedLineTerminator)
                throw new SyntaxErrorException($"Expected ';' but found {Token.ToText(this.nextToken)}", this.LineNumber, this.SourcePath);

            return new ClassElement(ClassElementKind.Field, name, initializer) { NameFunctionAfterKey = nameFunctionAfterKey };
        }

        /// <summary>
        /// Parses a class static block, after the "static" keyword, e.g. "{ init(); }".
        /// </summary>
        /// <param name="startPosition"> The position of the start of the static block. </param>
        /// <returns> A function expression for the body of the static block. </returns>
        private FunctionExpression ParseClassStaticBlock(SourceCodePosition startPosition)
        {
            // The block is evaluated like a method with no parameters, with 'this' set to the
            // class.
            this.Expect(PunctuatorToken.LeftBrace);
            var scope = Scope.CreateFunctionScope(string.Empty, null);
            scope.LexicalParentScope = this.currentScope;
            this.methodOptimizationHints.HasNestedFunction = true;
            var functionParser = CreateFunctionBodyParser(this, scope, new MethodOptimizationHints(), CodeContext.ClassFunction);
            functionParser.argumentsNotAllowed = true;
            functionParser.isStaticBlock = true;
            var body = functionParser.Parse();
            this.nextToken = functionParser.nextToken;
            this.lexer.StrictMode = this.StrictMode;
            this.Expect(PunctuatorToken.RightBrace);

            var options = this.options.Clone();
            options.ForceStrictMode = true;
            var context = new FunctionMethodGenerator(new PropertyName(string.Empty), FunctionDeclarationType.Expression,
                new List<FunctionArgument>(), string.Empty, body, scope, this.SourcePath,
                new SourceCodeSpan(startPosition, this.PositionBeforeWhitespace), options);
            context.MethodOptimizationHints = functionParser.methodOptimizationHints;
            return new FunctionExpression(context, this.currentScope);
        }

        /// <summary>
        /// Declares a private name in the current class body.  A private name can only be
        /// declared once, except for a getter and a setter.
        /// </summary>
        /// <param name="name"> The name of the private field, method or accessor. </param>
        private void DeclarePrivateName(PropertyName name)
        {
            var kind = name.IsGetter ? PropertyNameFlags.Get : name.IsSetter ? PropertyNameFlags.Set : PropertyNameFlags.None;
            if (kind != PropertyNameFlags.None && name.IsStatic)
                kind |= PropertyNameFlags.Static;
            if (this.privateNameScope.Declared.TryGetValue(name.StaticName, out var existing))
            {
                // A getter and a setter (both static, or neither) can share a name.
                bool isPair = kind != PropertyNameFlags.None && existing != PropertyNameFlags.None &&
                    (existing ^ kind) == (PropertyNameFlags.Get | PropertyNameFlags.Set);
                if (!isPair)
                    throw new SyntaxErrorException($"Duplicate private name {name.StaticName}.", this.LineNumber, this.SourcePath);
                this.privateNameScope.Declared[name.StaticName] = existing | kind;
                return;
            }
            this.privateNameScope.Declared.Add(name.StaticName, kind);
            this.privateNameScope.DeclaredNames.Add(name.StaticName);
        }

        /// <summary>
        /// Records the use of a private name, which must be declared in the enclosing class
        /// body (or in a class body that encloses it).
        /// </summary>
        /// <param name="name"> The private name. </param>
        /// <param name="lineNumber"> The line number of the use, or 0 for the current line. </param>
        private void RecordPrivateNameReference(string name, int lineNumber = 0)
        {
            if (lineNumber == 0)
                lineNumber = this.LineNumber;
            if (this.privateNameScope != null)
                this.privateNameScope.References.Add(new KeyValuePair<string, int>(name, lineNumber));
            else if (this.EvalPrivateNameResolver == null || !this.EvalPrivateNameResolver(name))
                throw new SyntaxErrorException($"Private field '{name}' must be declared in an enclosing class.", lineNumber, this.SourcePath);
        }
    }

}