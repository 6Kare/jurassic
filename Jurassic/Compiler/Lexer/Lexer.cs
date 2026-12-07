using System;
using System.Globalization;
using System.IO;
using System.Text;
using ErrorType = Jurassic.Library.ErrorType;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents the current expression state of the parser.
    /// </summary>
    internal enum ParserExpressionState
    {
        /// <summary>
        /// Indicates the context is not known.  The lexer will guess.
        /// </summary>
        Unknown,

        /// <summary>
        /// Indicates the next token can be a literal.
        /// </summary>
        Literal,

        /// <summary>
        /// Indicates the next token can be an operator.
        /// </summary>
        Operator,

        /// <summary>
        /// Indicates the next token is the continuation of a template literal.
        /// </summary>
        TemplateContinuation,
    }

    /// <summary>
    /// Converts a JavaScript source file into a series of tokens.
    /// </summary>
    internal class Lexer : IDisposable
    {
        private ScriptSource source;
        private TextReader reader;

        // Characters that were read from the reader by PeekAt() but not yet consumed.
        private readonly int[] peekBuffer = new int[3];
        private int peekCount;
        private int lineNumber, columnNumber;

        // Indicates whether only white space and comments were read since the start of the input
        // or the last line terminator, so that "-->" starts a comment (Annex B).
        private bool atLineStart = true;


        // Every character read from the input so far (the index of a character is its offset).
        private readonly StringBuilder sourceText = new StringBuilder();

        /// <summary>
        /// Gets or sets a value that indicates whether the source can start with a hashbang
        /// comment ("#!").  Only scripts can (not the parameters or the body of a function
        /// created by the Function constructor).
        /// </summary>
        internal bool AllowHashbang { get; set; } = true;

        /// <summary>
        /// Gets or sets a value that indicates whether the input starts at the start of a line,
        /// so that "-->" there starts a comment (Annex B).  The parameters of a function created
        /// by the Function constructor do not.
        /// </summary>
        internal bool StartsAtLineStart
        {
            get { return this.atLineStart; }
            set { this.atLineStart = value; }
        }

        /// <summary>
        /// Creates a Lexer instance with the given source of text.
        /// </summary>
        /// <param name="source"> The source of javascript code. </param>
        public Lexer(ScriptSource source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            this.source = source;
            this.reader = source.GetReader();
            this.lineNumber = 1;
            this.columnNumber = 1;
        }

        /// <summary>
        /// Cleans up any resources used by the lexer.
        /// </summary>
        public void Dispose()
        {
            this.reader.Dispose();
        }

        /// <summary>
        /// Gets the reader that was supplied to the constructor.
        /// </summary>
        public ScriptSource Source
        {
            get { return this.source; }
        }

        /// <summary>
        /// Gets the line number of the next token.
        /// </summary>
        public int LineNumber
        {
            get { return this.tokenBufferIndex < this.tokenBuffer.Count ? this.tokenBuffer[this.tokenBufferIndex].LineNumber : this.lineNumber; }
        }

        /// <summary>
        /// Gets the column number of the start of the next token.
        /// </summary>
        public int ColumnNumber
        {
            get { return this.tokenBufferIndex < this.tokenBuffer.Count ? this.tokenBuffer[this.tokenBufferIndex].ColumnNumber : this.columnNumber; }
        }

        /// <summary>
        /// Gets the offset (in characters from the start of the input) of the start of the next
        /// token.
        /// </summary>
        public int Offset
        {
            get { return this.tokenBufferIndex < this.tokenBuffer.Count ? this.tokenBuffer[this.tokenBufferIndex].Offset : CurrentOffset; }
        }

        /// <summary>
        /// Gets the offset of the next character that belongs to a token that has not been read.
        /// </summary>
        private int CurrentOffset
        {
            get { return this.sourceText.Length - (this.pendingChar >= 0 ? 1 : 0); }
        }

        /// <summary>
        /// Gets the source text between the given offsets, or <c>null</c> if the range has not
        /// been read.
        /// </summary>
        /// <param name="start"> The offset of the first character. </param>
        /// <param name="end"> The offset after the last character. </param>
        /// <returns> The source text. </returns>
        public string GetSourceText(int start, int end)
        {
            if (start < 0 || end < start || end > this.sourceText.Length)
                return null;
            return this.sourceText.ToString(start, end - start);
        }



        //     LOOKAHEAD
        //_________________________________________________________________________________________

        /// <summary>
        /// A token that was read during a lookahead, and will be returned again.
        /// </summary>
        private struct BufferedToken
        {
            // The token, or null at the end of the input.
            public Token Token;

            // The position of the start of the token.
            public int LineNumber, ColumnNumber, Offset;

            // The characters that were read to produce the token.
            public string Text;

            // Indicates the token was read as the continuation of a template literal.
            public bool IsTemplateContinuation;

            // The strict mode of the lexer when the token was read.
            public bool StrictMode;
        }

        // Tokens read during a lookahead; tokens before tokenBufferIndex have been returned.
        private readonly System.Collections.Generic.List<BufferedToken> tokenBuffer = new System.Collections.Generic.List<BufferedToken>();
        private int tokenBufferIndex;
        private int lookaheadDepth;
        private readonly StringBuilder lookaheadCapture = new StringBuilder();

        /// <summary>
        /// Starts a lookahead: the tokens read until the matching call to
        /// <see cref="EndLookahead(int)"/> are read again afterwards. Lookaheads can be nested.
        /// </summary>
        /// <returns> A value to pass to <see cref="EndLookahead(int)"/>. </returns>
        public int BeginLookahead()
        {
            this.lookaheadDepth++;
            return this.tokenBufferIndex;
        }

        /// <summary>
        /// Ends a lookahead: the tokens read since the matching call to
        /// <see cref="BeginLookahead"/> will be read again.
        /// </summary>
        /// <param name="start"> The value returned by <see cref="BeginLookahead"/>. </param>
        public void EndLookahead(int start)
        {
            if (this.lookaheadDepth == 0)
                throw new InvalidOperationException("No lookahead is in progress.");
            this.lookaheadDepth--;
            this.tokenBufferIndex = start;
        }

        /// <summary>
        /// Reads the next token, either from the lookahead buffer or from the input.
        /// </summary>
        /// <param name="templateContinuation"> <c>true</c> to read the continuation of a template
        /// literal after a substitution. </param>
        /// <returns> A token, or <c>null</c> if there are no more tokens. </returns>
        private Token ReadToken(bool templateContinuation)
        {
            if (this.tokenBufferIndex < this.tokenBuffer.Count)
            {
                // Return a token that was read before.
                var buffered = this.tokenBuffer[this.tokenBufferIndex++];
                if (buffered.IsTemplateContinuation != templateContinuation)
                    throw new InvalidOperationException("The token was read in a different lexer state.");
                if (this.lookaheadDepth == 0)
                {
                    // The characters are consumed now.
                    this.InputCaptureStringBuilder?.Append(buffered.Text);
                    if (this.tokenBufferIndex == this.tokenBuffer.Count)
                    {
                        this.tokenBuffer.Clear();
                        this.tokenBufferIndex = 0;
                    }
                }

                // Some words are only reserved in strict mode (e.g. "static"), which can have
                // changed since the token was read (e.g. in a class body).
                if (buffered.StrictMode != this.StrictMode &&
                    (buffered.Token is KeywordToken || buffered.Token is IdentifierToken) &&
                    buffered.Token.Text != "async" && buffered.Token.Text != "await")
                    return KeywordToken.FromString(buffered.Token.Text, this.CompatibilityMode, this.StrictMode);
                return buffered.Token;
            }

            if (this.lookaheadDepth == 0)
                return templateContinuation ? ReadStringLiteral('`') : ReadNextToken();

            // Record the token so it can be returned again.
            int startLine = this.lineNumber, startColumn = this.columnNumber, startOffset = CurrentOffset;
            this.lookaheadCapture.Clear();
            var token = templateContinuation ? ReadStringLiteral('`') : ReadNextToken();
            this.tokenBuffer.Add(new BufferedToken
            {
                Token = token,
                LineNumber = startLine,
                ColumnNumber = startColumn,
                Offset = startOffset,
                Text = this.lookaheadCapture.ToString(),
                IsTemplateContinuation = templateContinuation,
                StrictMode = this.StrictMode,
            });
            this.tokenBufferIndex++;
            return token;
        }

        /// <summary>
        /// Reads the continuation of a template literal, after the closing brace of a
        /// substitution.
        /// </summary>
        /// <returns> A template literal token. </returns>
        public Token ReadTemplateContinuation()
        {
            return ReadToken(templateContinuation: true);
        }

        /// <summary>
        /// Gets or sets a callback that interrogates the parser to determine whether a literal or
        /// an operator is valid as the next token.  This is only required to disambiguate the
        /// slash symbol (/) which can be a division operator or a regular expression literal.
        /// </summary>
        public ParserExpressionState ParserExpressionState { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the lexer should operate in strict mode.
        /// </summary>
        public bool StrictMode { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether the source is module code, where
        /// HTML-like comments are not allowed.
        /// </summary>
        public bool IsModule { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates what compatibility mode to use.
        /// </summary>
        public CompatibilityMode CompatibilityMode { get; set; }

        /// <summary>
        /// Gets or sets a string builder that will be appended with characters as they are read
        /// from the input stream.
        /// </summary>
        public StringBuilder InputCaptureStringBuilder { get; set; }

        /// <summary>
        /// Returns the next character without reading it.
        /// </summary>
        /// <returns> The next character, or <c>-1</c> at the end of the input stream. </returns>
        private int PeekChar()
        {
            return this.peekCount == 0 ? this.reader.Peek() : this.peekBuffer[0];
        }

        /// <summary>
        /// Returns a character after the next one without reading it.
        /// </summary>
        /// <param name="offset"> The offset of the character: 0 for the next character. </param>
        /// <returns> The character, or <c>-1</c> at the end of the input stream. </returns>
        private int PeekAt(int offset)
        {
            while (this.peekCount <= offset)
                this.peekBuffer[this.peekCount++] = this.reader.Read();
            return this.peekBuffer[offset];
        }

        /// <summary>
        /// Reads the next character from the input stream.
        /// </summary>
        /// <returns> The character that was read, or <c>-1</c> if the end of the input stream has
        /// been reached. </returns>
        private int ReadNextChar()
        {
            this.columnNumber++;
            int c;
            if (this.peekCount == 0)
                c = this.reader.Read();
            else
            {
                c = this.peekBuffer[0];
                this.peekCount--;
                for (int i = 0; i < this.peekCount; i++)
                    this.peekBuffer[i] = this.peekBuffer[i + 1];
            }
            if (c >= 0)
            {
                this.sourceText.Append((char)c);
                // During a lookahead the characters are captured when the token is read again.
                var capture = this.lookaheadDepth > 0 ? this.lookaheadCapture : this.InputCaptureStringBuilder;
                capture?.Append((char)c);
                this.templateRawTextCapture?.Append((char)c);
            }
            return c;
        }

        // Needed to disambiguate regular expressions.
        private Token lastSignificantToken;

        // A character that was read but belongs to the next token, or -1 if there is none.
        private int pendingChar = -1;

        // Receives the raw text of the template literal being read.
        private StringBuilder templateRawTextCapture;

        /// <summary>
        /// Reads the next token, from the lookahead buffer or from the reader.
        /// </summary>
        /// <returns> A token, or <c>null</c> if there are no more tokens. </returns>
        public Token NextToken()
        {
            return ReadToken(templateContinuation: false);
        }

        /// <summary>
        /// Reads the next token from the reader.
        /// </summary>
        /// <returns> A token, or <c>null</c> if there are no more tokens. </returns>
        private Token ReadNextToken()
        {
            var token = ReadNextTokenCore();
            if (token is WhiteSpaceToken whiteSpace)
            {
                if (whiteSpace.LineTerminatorCount > 0)
                    this.atLineStart = true;
            }
            else
                this.atLineStart = false;
            return token;
        }

        /// <summary>
        /// Reads the next token from the reader.
        /// </summary>
        /// <returns> A token, or <c>null</c> if there are no more tokens. </returns>
        private Token ReadNextTokenCore()
        {
            int c1;
            if (this.pendingChar >= 0)
            {
                c1 = this.pendingChar;
                this.pendingChar = -1;
            }
            else
                c1 = ReadNextChar();

            if (c1 == '<' && !this.IsModule && PeekChar() == '!' && PeekAt(1) == '-' && PeekAt(2) == '-')
            {
                // "<!--" starts a single line comment (Annex B).
                ReadNextChar();
                ReadNextChar();
                ReadNextChar();
                return ReadSingleLineComment();
            }
            else if (c1 == '-' && this.atLineStart && !this.IsModule && PeekChar() == '-' && PeekAt(1) == '>')
            {
                // "-->" at the start of a line starts a single line comment (Annex B).
                ReadNextChar();
                ReadNextChar();
                return ReadSingleLineComment();
            }
            else if (IsPunctuatorStartChar(c1) == true)
            {
                // Punctuator (puntcuation + operators).
                this.lastSignificantToken = ReadPunctuator(c1);
                return this.lastSignificantToken;
            }
            else if (IsWhiteSpace(c1) == true)
            {
                // White space.
                return ReadWhiteSpace();
            }
            else if (IsIdentifierStartChar(c1) == true)
            {
                // Identifier or reserved word.
                this.lastSignificantToken = ReadIdentifier(c1);
                return this.lastSignificantToken;
            }
            else if (char.IsHighSurrogate((char)c1) && char.IsLowSurrogate((char)PeekChar()))
            {
                // An identifier starting with a supplementary character.
                int codePoint = char.ConvertToUtf32((char)c1, (char)ReadNextChar());
                if (IsIdentifierStartChar(codePoint) == false)
                    throw new SyntaxErrorException(string.Format("Unexpected character '{0}'.", char.ConvertFromUtf32(codePoint)), this.lineNumber, this.Source.Path);
                this.lastSignificantToken = ReadIdentifier(codePoint);
                return this.lastSignificantToken;
            }
            else if (IsStringLiteralStartChar(c1) == true)
            {
                // String literal.
                this.lastSignificantToken = ReadStringLiteral(c1);
                return this.lastSignificantToken;
            }
            else if (IsNumericLiteralStartChar(c1) == true)
            {
                // Number literal.
                this.lastSignificantToken = ReadNumericLiteral(c1);
                return this.lastSignificantToken;
            }
            else if (IsLineTerminator(c1) == true)
            {
                // Line Terminator.
                this.lastSignificantToken = ReadLineTerminator(c1);
                return this.lastSignificantToken;
            }
            else if (c1 == '#' && this.AllowHashbang && this.sourceText.Length == 1 && PeekChar() == '!')
            {
                // A hashbang comment ("#!") at the very start of the source (ES2023).
                ReadNextChar();
                return ReadSingleLineComment();
            }
            else if (c1 == '#')
            {
                // A private name in a class body, e.g. "#x".
                this.lastSignificantToken = ReadPrivateName();
                return this.lastSignificantToken;
            }
            else if (c1 == '/')
            {
                // Comment or divide or regular expression.
                this.lastSignificantToken = ReadDivideCommentOrRegularExpression();
                return this.lastSignificantToken;
            }
            else if (c1 == -1)
            {
                // End of input.
                this.lastSignificantToken = null;
                return null;
            }
            else
                throw new SyntaxErrorException(string.Format("Unexpected character '{0}'.", (char)c1), this.lineNumber, this.Source.Path);
        }

        /// <summary>
        /// Reads an identifier token.
        /// </summary>
        /// <param name="firstChar"> The first character of the identifier. </param>
        /// <returns> An identifier token, literal token or a keyword token. </returns>
        private Token ReadIdentifier(int firstChar)
        {
            // Process the first character.
            var name = new StringBuilder();
            bool containsEscape = firstChar == '\\';
            if (firstChar == '\\')
            {
                // Unicode escape sequence.
                if (ReadNextChar() != 'u')
                    throw new SyntaxErrorException("Invalid escape sequence in identifier.", this.lineNumber, this.Source.Path);
                firstChar = PeekChar();
                if (firstChar == '{')
                {
                    // ECMAScript 6 extended unicode escape sequence.
                    string extendedCharacter = ReadExtendedUnicodeSequence();
                    if (IsIdentifierStartChar(extendedCharacter.Length == 2 ? char.ConvertToUtf32(extendedCharacter, 0) : extendedCharacter[0]) == false || extendedCharacter[0] == '\\')
                        throw new SyntaxErrorException("Invalid character in identifier.", this.lineNumber, this.Source.Path);
                    name.Append(extendedCharacter);
                }
                else
                {
                    firstChar = ReadHexEscapeSequence(4);
                    if (IsIdentifierStartChar(firstChar) == false || firstChar == '\\')
                        throw new SyntaxErrorException("Invalid character in identifier.", this.lineNumber, this.Source.Path);
                    name.Append((char)firstChar);
                }
            }
            else if (firstChar > 0xFFFF)
                name.Append(char.ConvertFromUtf32(firstChar));
            else
                name.Append((char)firstChar);

            // Read characters until we hit the first non-identifier character.
            while (true)
            {
                int c = PeekChar();
                if (c != -1 && char.IsHighSurrogate((char)c))
                {
                    // A supplementary character (which cannot be the start of any other token).
                    ReadNextChar();
                    int low = PeekChar();
                    if (low == -1 || !char.IsLowSurrogate((char)low))
                        throw new SyntaxErrorException(string.Format("Unexpected character '{0}'.", (char)c), this.lineNumber, this.Source.Path);
                    ReadNextChar();
                    int codePoint = char.ConvertToUtf32((char)c, (char)low);
                    if (IsIdentifierChar(codePoint) == false)
                        throw new SyntaxErrorException(string.Format("Unexpected character '{0}'.", char.ConvertFromUtf32(codePoint)), this.lineNumber, this.Source.Path);
                    name.Append((char)c).Append((char)low);
                    continue;
                }
                if (IsIdentifierChar(c) == false || c == -1)
                    break;

                if (c == '\\')
                {
                    // Unicode escape sequence.
                    containsEscape = true;
                    ReadNextChar();
                    if (ReadNextChar() != 'u')
                        throw new SyntaxErrorException("Invalid escape sequence in identifier.", this.lineNumber, this.Source.Path);
                    c = PeekChar();
                    if (c == '{')
                    {
                        // ECMAScript 6 extended unicode escape sequence.
                        string extendedCharacter = ReadExtendedUnicodeSequence();
                        if (IsIdentifierChar(extendedCharacter.Length == 2 ? char.ConvertToUtf32(extendedCharacter, 0) : extendedCharacter[0]) == false)
                            throw new SyntaxErrorException("Invalid character in identifier.", this.lineNumber, this.Source.Path);
                        name.Append(extendedCharacter);
                    }
                    else
                    { 
                        c = ReadHexEscapeSequence(4);
                        if (IsIdentifierChar(c) == false)
                            throw new SyntaxErrorException("Invalid character in identifier.", this.lineNumber, this.Source.Path);
                        name.Append((char)c);
                    }
                }
                else
                {
                    // Add the character we peeked at to the identifier name.
                    name.Append((char)c);

                    // Advance the input stream.
                    ReadNextChar();
                }
            }

            // "async", "await", "get", "set", "of", "target" (in new.target), "meta" (in
            // import.meta), "as", "from" and "let" (outside strict mode) cannot contain escape
            // sequences when used as keywords.
            if (containsEscape && (name.ToString() == "async" || name.ToString() == "await" || (name.ToString() == "let" && !this.StrictMode) ||
                name.ToString() == "get" || name.ToString() == "set" || name.ToString() == "of" || name.ToString() == "target" ||
                name.ToString() == "meta" || name.ToString() == "as" || name.ToString() == "from"))
                return IdentifierToken.CreateEscaped(name.ToString());

            // Check if the identifier is actually a keyword, boolean literal, or null literal.
            var result = KeywordToken.FromString(name.ToString(), this.CompatibilityMode, this.StrictMode);

            // Reserved words cannot contain escape sequences (but they can be used as property names).
            if (containsEscape && !(result is IdentifierToken))
                return IdentifierToken.CreateEscapedReservedWord(name.ToString());
            return result;
        }

        /// <summary>
        /// Reads a private name, e.g. "#x".  The '#' has already been read.
        /// </summary>
        /// <returns> A private name token. </returns>
        private Token ReadPrivateName()
        {
            int c = ReadNextChar();
            if (c >= 0 && char.IsHighSurrogate((char)c) && char.IsLowSurrogate((char)PeekChar()))
                c = char.ConvertToUtf32((char)c, (char)ReadNextChar());
            if (IsIdentifierStartChar(c) == false)
                throw new SyntaxErrorException("Invalid or unexpected token '#'.", this.lineNumber, this.Source.Path);
            return new PrivateNameToken("#" + ReadIdentifier(c).Text);
        }

        /// <summary>
        /// Reads a punctuation token.
        /// </summary>
        /// <param name="firstChar"> The first character of the punctuation token. </param>
        /// <returns> A punctuation token. </returns>
        private Token ReadPunctuator(int firstChar)
        {
            // The most likely case is the the punctuator is a single character and is followed by a space.
            var punctuator = PunctuatorToken.FromString(new string((char)firstChar, 1));
            if (PeekChar() == ' ')
                return punctuator;

            // Otherwise, read characters until we find a string that is not a punctuator.
            var punctuatorText = new StringBuilder(4);
            punctuatorText.Append((char)firstChar);
            while (true)
            {
                int c = PeekChar();
                if (c == -1)
                    break;

                // Try to parse the text as a punctuator.
                punctuatorText.Append((char)c);
                var longPunctuator = PunctuatorToken.FromString(punctuatorText.ToString());
                if (longPunctuator == null)
                    break;
                punctuator = longPunctuator;

                // Advance the input stream.
                ReadNextChar();

                // "?." followed by a digit is "?" and a number, e.g. "a ?.5 : b".
                if (punctuator == PunctuatorToken.OptionalChaining)
                {
                    c = PeekChar();
                    if (c >= '0' && c <= '9')
                    {
                        this.pendingChar = '.';
                        return PunctuatorToken.Conditional;
                    }
                    break;
                }
            }
            return punctuator;
        }

        /// <summary>
        /// Creates a TextReader that calls ReadNextChar().
        /// </summary>
        private class LexerReader : TextReader
        {
            private Lexer lexer;
            public LexerReader(Lexer lexer)
            {
                this.lexer = lexer;
            }

            public override int Read()
            {
                return this.lexer.ReadNextChar();
            }

            public override int Peek()
            {
                return this.lexer.PeekChar();
            }
        }

        /// <summary>
        /// Reads a numeric literal token.
        /// </summary>
        /// <param name="firstChar"> The first character of the token. </param>
        /// <returns> A numeric literal token. </returns>
        private Token ReadNumericLiteral(int firstChar)
        {
            // Literals with numeric separators ("1_000", ".1_1") or a BigInt suffix ("10n") are
            // read here; a lone '.' or a legacy literal starting with '0' and a digit is read the
            // original way below.
            int next = PeekChar();
            if (firstChar == '.' ? next >= '0' && next <= '9' : !(firstChar == '0' && next >= '0' && next <= '9'))
                return ReadModernNumericLiteral(firstChar);

            // We need to keep track of the column and possibly capture the input into a string.
            var reader = new LexerReader(this);

            NumberParser.ParseCoreStatus status;
            double result = NumberParser.ParseCore(reader, (char)firstChar, out status);

            // Handle various error cases.
            switch (status)
            {
                case NumberParser.ParseCoreStatus.NoDigits:
                    // If the number consists solely of a period, return that as a token, unless
                    // it is followed by two more periods (spread or rest).
                    if (PeekChar() != '.')
                        return PunctuatorToken.Dot;
                    ReadNextChar();
                    if (PeekChar() != '.')
                        throw new SyntaxErrorException("Unexpected token '..'.", this.lineNumber, this.Source.Path);
                    ReadNextChar();
                    return PunctuatorToken.Ellipsis;
                case NumberParser.ParseCoreStatus.NoExponent:
                    throw new SyntaxErrorException("Invalid number.", this.lineNumber, this.Source.Path);
                case NumberParser.ParseCoreStatus.InvalidHexLiteral:
                    throw new SyntaxErrorException("Invalid hexidecimal literal.", this.lineNumber, this.Source.Path);
                case NumberParser.ParseCoreStatus.ES3OctalLiteral:
                    // ES3 octal literals are not supported in strict mode.
                    if (this.StrictMode)
                        throw new SyntaxErrorException("Octal numbers are not allowed in strict mode.", this.lineNumber, this.Source.Path);
                    break;
                case NumberParser.ParseCoreStatus.InvalidOctalLiteral:
                    throw new SyntaxErrorException("Invalid octal literal.", this.lineNumber, this.Source.Path);
                case NumberParser.ParseCoreStatus.InvalidBinaryLiteral:
                    throw new SyntaxErrorException("Invalid binary literal.", this.lineNumber, this.Source.Path);
            }
            CheckNumericLiteralEnd();

            // Return the result as an integer if possible, otherwise return it as a double.
            if (result == (double)(int)result)
                return new LiteralToken((int)result);
            return new LiteralToken(result);
        }

        /// <summary>
        /// Reads an integer value.
        /// </summary>
        /// <param name="initialValue"> The initial value, derived from the first character. </param>
        /// <param name="digitsRead"> The number of digits that were read from the stream. </param>
        /// <returns> The numeric value, or <c>double.NaN</c> if no number was present. </returns>
        private Token ReadModernNumericLiteral(int firstChar)
        {
            var text = new StringBuilder();
            text.Append((char)firstChar);
            int radix = 10;
            bool isInteger = true;
            int prefix = PeekChar();
            if (firstChar == '0' && (prefix == 'x' || prefix == 'X' || prefix == 'o' || prefix == 'O' || prefix == 'b' || prefix == 'B'))
            {
                // Hexadecimal, octal or binary, e.g. "0xFF".
                ReadNextChar();
                text.Append((char)prefix);
                radix = prefix == 'x' || prefix == 'X' ? 16 : prefix == 'o' || prefix == 'O' ? 8 : 2;
                if (ReadDigitsWithSeparators(text, radix, initialDigits: 0) == 0)
                    throw new SyntaxErrorException(radix == 16 ? "Invalid hexidecimal literal." : radix == 8 ? "Invalid octal literal." : "Invalid binary literal.", this.lineNumber, this.Source.Path);
            }
            else
            {
                // A decimal literal, e.g. "1_000.5e3" or ".5_1".  A separator cannot follow a
                // leading zero.
                if (firstChar == '0' && PeekChar() == '_')
                    throw new SyntaxErrorException("Numeric separators are not allowed after a leading 0.", this.lineNumber, this.Source.Path);
                if (firstChar == '.')
                {
                    isInteger = false;
                    ReadDigitsWithSeparators(text, 10, initialDigits: 0);
                }
                else
                    ReadDigitsWithSeparators(text, 10, initialDigits: 1);
                if (firstChar != '.' && PeekChar() == '.')
                {
                    ReadNextChar();
                    text.Append('.');
                    isInteger = false;
                    if (PeekChar() == '_')
                        throw new SyntaxErrorException("Invalid numeric separator.", this.lineNumber, this.Source.Path);
                    ReadDigitsWithSeparators(text, 10, initialDigits: 0);
                }
                int e = PeekChar();
                if (e == 'e' || e == 'E')
                {
                    ReadNextChar();
                    text.Append((char)e);
                    isInteger = false;
                    int sign = PeekChar();
                    if (sign == '+' || sign == '-')
                    {
                        ReadNextChar();
                        text.Append((char)sign);
                    }
                    if (ReadDigitsWithSeparators(text, 10, initialDigits: 0) == 0)
                        throw new SyntaxErrorException("Invalid number.", this.lineNumber, this.Source.Path);
                }
            }

            // A BigInt literal, e.g. "10n".
            if (PeekChar() == 'n')
            {
                if (!isInteger)
                    throw new SyntaxErrorException("Invalid BigInt literal.", this.lineNumber, this.Source.Path);
                ReadNextChar();
                var digits = radix == 10 ? text.ToString() : text.ToString(2, text.Length - 2);
                var value = System.Numerics.BigInteger.Zero;
                foreach (char c in digits)
                    value = value * radix + (c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10);
                CheckNumericLiteralEnd();
                return new LiteralToken(new BigIntValue(value));
            }
            CheckNumericLiteralEnd();

            // Otherwise, compute the number value the original way.
            var numberText = text.ToString();
            double result = NumberParser.ParseCore(new System.IO.StringReader(numberText.Substring(1)), numberText[0], out _);
            if (result == (double)(int)result && !(result == 0 && double.IsNegative(result)))
                return new LiteralToken((int)result);
            return new LiteralToken(result);
        }

        /// <summary>
        /// Throws a syntax error if a numeric literal is immediately followed by an identifier
        /// or a digit, e.g. "3in".
        /// </summary>
        private void CheckNumericLiteralEnd()
        {
            int c = PeekChar();
            if (c != -1 && (IsIdentifierStartChar(c) || (c >= '0' && c <= '9')))
                throw new SyntaxErrorException("Invalid or unexpected token after numeric literal.", this.lineNumber, this.Source.Path);
        }

        /// <summary>
        /// Reads digits in the given radix, which can be separated by single underscores, e.g.
        /// "1_000".  The underscores are not added to the text.
        /// </summary>
        /// <param name="text"> Receives the digits. </param>
        /// <param name="radix"> The radix (2, 8, 10 or 16). </param>
        /// <param name="initialDigits"> The number of digits read already, just before these. </param>
        /// <returns> The number of digits read. </returns>
        private int ReadDigitsWithSeparators(StringBuilder text, int radix, int initialDigits)
        {
            int count = 0;
            bool afterSeparator = false;
            while (true)
            {
                int c = PeekChar();
                bool isDigit = radix == 16 ? (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F') :
                    c >= '0' && c < '0' + radix;
                if (isDigit)
                {
                    ReadNextChar();
                    text.Append((char)c);
                    count++;
                    afterSeparator = false;
                }
                else if (c == '_')
                {
                    if (count + initialDigits == 0 || afterSeparator)
                        throw new SyntaxErrorException("Invalid numeric separator.", this.lineNumber, this.Source.Path);
                    ReadNextChar();
                    afterSeparator = true;
                }
                else
                    break;
            }
            if (afterSeparator)
                throw new SyntaxErrorException("Numeric separators are not allowed at the end of a number.", this.lineNumber, this.Source.Path);
            return count;
        }

        private double ReadInteger(double initialValue, out int digitsRead)
        {
            double result = initialValue;
            digitsRead = 0;

            while (true)
            {
                int c = PeekChar();
                if (c < '0' || c > '9')
                    break;
                ReadNextChar();
                digitsRead++;
                result = result * 10 + (c - '0');
            }

            return result;
        }

        /// <summary>
        /// Reads a string literal.
        /// </summary>
        /// <param name="firstChar"> The first character of the string literal. </param>
        /// <returns> A string literal. </returns>
        public Token ReadStringLiteral(int firstChar)
        {
            System.Diagnostics.Debug.Assert(firstChar == '\'' || firstChar == '"' || firstChar == '`');
            var contents = new StringBuilder();
            int lineTerminatorCount = 0;
            int escapeSequenceCount = 0;
            bool isTemplate = firstChar == '`';

            // A legacy octal escape sequence (or \8 and \9) makes a "use strict" directive that
            // follows in the same directive prologue a syntax error.
            bool hasLegacyOctalEscape = false;

            // A template literal with an invalid escape sequence has no cooked value (which is a
            // syntax error unless the template is tagged).
            bool hasInvalidEscape = false;

            // In order to support tagged template literals properly, we need to capture the raw
            // text, including escape sequences.
            if (firstChar == '`')
                this.templateRawTextCapture = new StringBuilder();

            int c;
            while (true)
            {
                c = ReadNextChar();
                if (c == firstChar)
                    break;
                if (c == -1)
                    throw new SyntaxErrorException("Unexpected end of input in string literal.", this.lineNumber, this.Source.Path);
                if (IsLineTerminator(c))
                {
                    // Line terminators are only allowed in template literals, apart from U+2028
                    // and U+2029, which are allowed in string literals too (ES2019).  CR and CRLF
                    // become LF; U+2028 and U+2029 are kept.
                    bool isSeparator = c == 0x2028 || c == 0x2029;
                    if (firstChar != '`' && !isSeparator)
                        throw new SyntaxErrorException("Unexpected line terminator in string literal.", this.lineNumber, this.Source.Path);
                    ReadLineTerminator(c);
                    if (firstChar != '`')
                        lineTerminatorCount++;
                    contents.Append(isSeparator ? (char)c : '\n');
                }
                else if (c == '\\')
                {
                    // Escape sequence or line continuation.
                    c = ReadNextChar();
                    if (IsLineTerminator(c))
                    {
                        // Line continuation.
                        ReadLineTerminator(c);

                        // Keep track of the number of line terminators so the parser can compute
                        // line numbers correctly.
                        lineTerminatorCount++;

                        // Increment the internal line number so errors can be tracked properly.
                        this.lineNumber++;
                        this.columnNumber = 1;
                    }
                    else
                    {
                        // Escape sequence.
                        switch (c)
                        {
                            case 'b':
                                // Backspace.
                                contents.Append((char)0x08);
                                break;
                            case 'f':
                                // Form feed.
                                contents.Append((char)0x0C);
                                break;
                            case 'n':
                                // Line feed.
                                contents.Append((char)0x0A);
                                break;
                            case 'r':
                                // Carriage return.
                                contents.Append((char)0x0D);
                                break;
                            case 't':
                                // Horizontal tab.
                                contents.Append((char)0x09);
                                break;
                            case 'v':
                                // Vertical tab.
                                contents.Append((char)0x0B);
                                break;
                            case 'x':
                                // ASCII escape.
                                if (isTemplate)
                                {
                                    var hex = TryReadTemplateHexEscapeSequence(2);
                                    if (hex == null)
                                        hasInvalidEscape = true;
                                    else
                                        contents.Append(hex);
                                }
                                else
                                    contents.Append(ReadHexEscapeSequence(2));
                                break;
                            case 'u':
                                // Unicode escape.
                                c = PeekChar();
                                if (isTemplate)
                                {
                                    var unicode = c == '{' ? TryReadTemplateExtendedUnicodeSequence() : TryReadTemplateHexEscapeSequence(4);
                                    if (unicode == null)
                                        hasInvalidEscape = true;
                                    else
                                        contents.Append(unicode);
                                }
                                else if (c == '{')
                                    // ECMAScript 6 hex escape sequence.
                                    contents.Append(ReadExtendedUnicodeSequence());
                                else
                                    contents.Append(ReadHexEscapeSequence(4));
                                break;
                            case '0':
                                // Null character or octal escape sequence ("\0" followed by a
                                // digit is a legacy octal escape sequence).
                                c = PeekChar();
                                if (c >= '0' && c <= '9')
                                {
                                    if (isTemplate)
                                        hasInvalidEscape = true;
                                    else
                                    {
                                        hasLegacyOctalEscape = true;
                                        contents.Append(ReadOctalEscapeSequence(firstChar, 0));
                                    }
                                }
                                else
                                    contents.Append((char)0);
                                break;
                            case '1':
                            case '2':
                            case '3':
                            case '4':
                            case '5':
                            case '6':
                            case '7':
                                // Octal escape sequence.
                                if (isTemplate)
                                    hasInvalidEscape = true;
                                else
                                {
                                    hasLegacyOctalEscape = true;
                                    contents.Append(ReadOctalEscapeSequence(firstChar, c - '0'));
                                }
                                break;
                            case '8':
                            case '9':
                                // NonOctalDecimalEscapeSequence: the digit itself, except in strict
                                // mode code and template literals.
                                if (isTemplate)
                                    hasInvalidEscape = true;
                                else if (this.StrictMode)
                                    throw new SyntaxErrorException("Invalid escape sequence in strict mode.", this.lineNumber, this.Source.Path);
                                else
                                {
                                    hasLegacyOctalEscape = true;
                                    contents.Append((char)c);
                                }
                                break;
                            default:
                                contents.Append((char)c);
                                break;
                        }
                        escapeSequenceCount ++;
                    }
                }
                else if (c == '$' && firstChar == '`')
                {
                    // This is a template literal substitution if the next character is '{'
                    if (PeekChar() == '{')
                    {
                        // Yes, this is a substitution!
                        ReadNextChar();
                        break;
                    }
                    else
                    {
                        // Not a substitution.
                        contents.Append((char)c);
                    }
                }
                else
                {
                    contents.Append((char)c);
                }
            }

            // Template literals return a different type of token.
            if (firstChar == '`')
            {
                // CR and CRLF become LF in the raw text too.
                var rawText = this.templateRawTextCapture.ToString(0, this.templateRawTextCapture.Length - (c == '$' ? 2 : 1));
                rawText = rawText.Replace("\r\n", "\n").Replace('\r', '\n');
                this.templateRawTextCapture = null;
                return new TemplateLiteralToken(hasInvalidEscape ? null : contents.ToString(), rawText, substitutionFollows: c == '$');
            }

            // Return a regular string literal token.
            return new StringLiteralToken(contents.ToString(), escapeSequenceCount, lineTerminatorCount) { HasLegacyOctalEscape = hasLegacyOctalEscape };
        }

        /// <summary>
        /// Reads a hexidecimal number with the given number of digits and turns it into a character.
        /// </summary>
        /// <returns> The character corresponding to the escape sequence, or the content that was read
        /// from the input if a valid hex number was not read. </returns>
        private char ReadHexEscapeSequence(int digitCount)
        {
            var contents = new StringBuilder(digitCount);
            for (int i = 0; i < digitCount; i++)
            {
                int c = ReadNextChar();
                contents.Append((char)c);
                if (IsHexDigit(c) == false)
                    throw new SyntaxErrorException(string.Format("Invalid hex digit '{0}' in escape sequence.", (char)c), this.lineNumber, this.Source.Path);
            }
            return (char)int.Parse(contents.ToString(), System.Globalization.NumberStyles.HexNumber);
        }

        /// <summary>
        /// Reads an octal number turns it into a single-byte character.
        /// </summary>
        /// <param name="stringDelimiter"> The first character delimiting the string literal. </param>
        /// <param name="firstDigit"> The value of the first digit. </param>
        /// <returns> The character corresponding to the escape sequence. </returns>
        private char ReadOctalEscapeSequence(int stringDelimiter, int firstDigit)
        {
            // Octal escape sequences are not allowed in strict mode.
            if (this.StrictMode)
                throw new SyntaxErrorException("Octal escape sequences are not allowed in strict mode.", this.lineNumber, this.Source.Path);

            // Octal escape sequences are not allowed in template strings.
            if (stringDelimiter == '`')
                throw new SyntaxErrorException("Octal escape sequences are not allowed in template strings.", this.lineNumber, this.Source.Path);

            int numericValue = firstDigit;
            for (int i = 0; i < 2; i++)
            {
                int c = PeekChar();
                if (c < '0' || c > '7')
                    break;
                numericValue = numericValue * 8 + (c - '0');
                ReadNextChar();
                if (numericValue * 8 > 255)
                    break;
            }
            return (char)numericValue;
        }

        /// <summary>
        /// Reads the hex digits of an escape sequence in a template literal.  Unlike in a string
        /// literal, an invalid escape sequence is not an error: the characters that are not hex
        /// digits are not consumed.
        /// </summary>
        /// <param name="digitCount"> The number of hex digits. </param>
        /// <returns> The character, or <c>null</c> if the escape sequence is invalid. </returns>
        private string TryReadTemplateHexEscapeSequence(int digitCount)
        {
            int value = 0;
            for (int i = 0; i < digitCount; i++)
            {
                int c = PeekChar();
                if (!IsHexDigit(c))
                    return null;
                ReadNextChar();
                value = value * 16 + HexDigitValue(c);
            }
            return ((char)value).ToString();
        }

        /// <summary>
        /// Reads an extended unicode escape sequence (e.g. "\u{20BB7}") in a template literal.
        /// </summary>
        /// <returns> The character or characters, or <c>null</c> if the escape sequence is invalid. </returns>
        private string TryReadTemplateExtendedUnicodeSequence()
        {
            ReadNextChar();     // The '{'.
            int value = 0, digitCount = 0;
            while (true)
            {
                int c = PeekChar();
                if (c == '}' && digitCount > 0)
                {
                    ReadNextChar();
                    break;
                }
                if (!IsHexDigit(c))
                    return null;
                ReadNextChar();
                value = value * 16 + HexDigitValue(c);
                digitCount++;
                if (value > 0x10FFFF)
                    return null;
            }
            if (value >= 0xD800 && value <= 0xDFFF)
                return ((char)value).ToString();
            return char.ConvertFromUtf32(value);
        }

        private static int HexDigitValue(int c)
        {
            if (c >= '0' && c <= '9')
                return c - '0';
            if (c >= 'a' && c <= 'f')
                return c - 'a' + 10;
            return c - 'A' + 10;
        }

        /// <summary>
        /// Reads an extended unicode escape sequence in the form "\u{20BB7}".
        /// </summary>
        /// <returns> The character or characters corresponding to the escape sequence. </returns>
        private string ReadExtendedUnicodeSequence()
        {
            // Skip the first curly bracket.
            int c = ReadNextChar();
            if (c != '{')
                throw new InvalidOperationException("Expected '{' character.");

            // Read hex digits.
            var contents = new StringBuilder(6);
            while (true)
            {
                c = ReadNextChar();
                if (c == '}')
                    break;
                if (contents.Length >= 6)
                    throw new SyntaxErrorException("Escape sequence too long.", this.lineNumber, this.Source.Path);
                contents.Append((char)c);
                if (IsHexDigit(c) == false)
                    throw new SyntaxErrorException(string.Format("Invalid hex digit '{0}' in escape sequence.", (char)c), this.lineNumber, this.Source.Path);
            }
            if (contents.Length == 0)
                throw new SyntaxErrorException("Invalid Unicode escape sequence.", this.lineNumber, this.Source.Path);

            // Convert the number into a string.
            int codePoint = int.Parse(contents.ToString(), NumberStyles.HexNumber);
            if (codePoint <= 65535)
                return new string((char)codePoint, 1);
            return new string(new char[] { (char)((codePoint - 65536) / 1024 + 0xD800), (char)((codePoint - 65536) % 1024 + 0xDC00) });
        }

        /// <summary>
        /// Reads past a single line comment.
        /// </summary>
        /// <returns> Always returns <c>null</c>. </returns>
        private Token ReadSingleLineComment()
        {
            // Read all the characters up to the newline.
            // The newline is a seperate token.
            while (true)
            {
                int c = PeekChar();
                if (IsLineTerminator(c) || c == -1)
                    break;
                ReadNextChar();
            }

            return new WhiteSpaceToken(0);
        }

        /// <summary>
        /// Reads past a multi-line comment.
        /// </summary>
        /// <returns> A line terminator token if the multi-line comment contains a newline character;
        /// otherwise returns <c>null</c>. </returns>
        private Token ReadMultiLineComment()
        {
            // Multi-line comments that are actually on multiple lines are treated slighly
            // differently from multi-line comments that only span a single line, with respect
            // to implicit semi-colon insertion.
            int lineTerminatorCount = 0;

            // Read the first character.
            int c1 = ReadNextChar();
            if (c1 == -1)
                throw new SyntaxErrorException("Unexpected end of input in multi-line comment.", this.lineNumber, this.Source.Path);

            // Read all the characters up to the "*/".
            while (true)
            {
                int c2 = ReadNextChar();

                if (IsLineTerminator(c1) == true)
                {
                    // Keep track of the number of line terminators so the parser can compute
                    // line numbers correctly.
                    lineTerminatorCount++;

                    // Increment the internal line number so errors can be tracked properly.
                    this.lineNumber++;
                    this.columnNumber = 1;

                    // If the sequence is CRLF then only count that as one new line rather than two.
                    if (c1 == 0x0D && c2 == 0x0A)   // CRLF
                        c1 = c2 = ReadNextChar();
                }
                else if (c2 == -1)
                    throw new SyntaxErrorException("Unexpected end of input in multi-line comment.", this.lineNumber, this.Source.Path);

                // Look for */ combination.
                if (c1 == '*' && c2 == '/')
                    break;
                c1 = c2;
            }

            return new WhiteSpaceToken(lineTerminatorCount);
        }

        /// <summary>
        /// Reads past whitespace.
        /// </summary>
        /// <returns> Always returns <c>null</c>. </returns>
        private Token ReadWhiteSpace()
        {
            // Read all the characters up to the next non-whitespace character.
            while (true)
            {
                int c = PeekChar();
                if (IsWhiteSpace(c) == false || c == -1)
                    break;

                // Advance the reader.
                ReadNextChar();
            }
            return new WhiteSpaceToken(0);
        }

        /// <summary>
        /// Reads a line terminator (a newline).
        /// </summary>
        /// <param name="firstChar"> The first character of the line terminator. </param>
        /// <returns> A newline token. </returns>
        private Token ReadLineTerminator(int firstChar)
        {
            // Check for a CRLF sequence, if so that counts as one line terminator and not two.
            int c = PeekChar();
            if (firstChar == 0x0D && c == 0x0A)   // CRLF
                ReadNextChar();

            // Increment the internal line number so errors can be tracked properly.
            this.lineNumber++;
            this.columnNumber = 1;

            // Return a line terminator token.
            return new WhiteSpaceToken(1);
        }

        /// <summary>
        /// Reads a divide operator ('/' or '/='), a comment ('//' or '/*'), or a regular expression
        /// literal.
        /// </summary>
        /// <returns> A punctuator token or a regular expression token. </returns>
        private Token ReadDivideCommentOrRegularExpression()
        {
            // Comment or divide or regular expression.
            int c2 = PeekChar();
            if (c2 == '*')
            {
                // Multi-line comment.

                // Skip the asterisk.
                ReadNextChar();

                return ReadMultiLineComment();
            }
            else if (c2 == '/')
            {
                // Single-line comment.

                // Skip the slash.
                ReadNextChar();

                return ReadSingleLineComment();
            }
            else
            {
                // Divide or regular expression.

                // Determine from the context whether the token is a regular expression
                // or a division operator.
                bool isDivisionOperator;
                switch (this.ParserExpressionState)
                {
                    case ParserExpressionState.Literal:
                        isDivisionOperator = false;
                        break;
                    case ParserExpressionState.Operator:
                        isDivisionOperator = true;
                        break;
                    default:
                        // If the parser context is unknown, the token before the slash is
                        // what determines whether the token is a divide operator or a
                        // regular expression literal.
                        isDivisionOperator =
                            this.lastSignificantToken is IdentifierToken ||
                            this.lastSignificantToken is PrivateNameToken ||
                            this.lastSignificantToken is LiteralToken ||
                            this.lastSignificantToken == PunctuatorToken.RightParenthesis ||
                            this.lastSignificantToken == PunctuatorToken.Increment ||
                            this.lastSignificantToken == PunctuatorToken.Decrement ||
                            this.lastSignificantToken == PunctuatorToken.RightBracket ||
                            this.lastSignificantToken == PunctuatorToken.RightBrace;
                        break;
                }

                if (isDivisionOperator)
                {
                    // Two division operators: "/" and "/=".
                    if (c2 == '=')
                    {
                        ReadNextChar();
                        return PunctuatorToken.CompoundDivide;
                    }
                    else
                        return PunctuatorToken.Divide;
                }
                else
                {
                    // Regular expression.
                    return ReadRegularExpression();
                }
            }
        }

        /// <summary>
        /// Reads a regular expression literal.
        /// </summary>
        /// <returns> A regular expression token. </returns>
        private Token ReadRegularExpression()
        {
            // The first slash has already been read.

            // Read the regular expression body.
            var body = new StringBuilder();
            bool insideCharacterClass = false;
            while (true)
            {
                // Read the next character.
                int c = ReadNextChar();

                // Check for special cases.
                if (c == '/' && insideCharacterClass == false)
                    break;
                else if (c == '\\')
                {
                    // Escape sequence.  Escaped characters are never special.
                    body.Append((char)c);
                    c = ReadNextChar();
                }
                else if (c == '[')
                    insideCharacterClass = true;
                else if (c == ']')
                    insideCharacterClass = false;
                
                // Note: a line terminator or EOF is not allowed in a regular expression, even if
                // it is escaped with a backslash.  Therefore, these checks have to come after the
                // checks above.
                if (IsLineTerminator(c))
                    throw new SyntaxErrorException("Unexpected line terminator in regular expression literal.", this.lineNumber, this.Source.Path);
                else if (c == -1)
                    throw new SyntaxErrorException("Unexpected end of input in regular expression literal.", this.lineNumber, this.Source.Path);

                // Append the character to the regular expression.
                body.Append((char)c);
            }

            // Read the flags.
            var flags = new StringBuilder(3);
            while (true)
            {
                int c = PeekChar();
                if (IsIdentifierChar(c) == false || c == -1)
                    break;

                if (c == '\\')
                {
                    // Regular expression flags cannot contain escape sequences.
                    throw new SyntaxErrorException("Invalid regular expression flags.", this.lineNumber, this.Source.Path);
                }
                else
                {
                    // Add the character we peeked at to the flags.
                    flags.Append((char)c);

                    // Advance the input stream.
                    ReadNextChar();
                }
            }

            // An invalid pattern or invalid flags are an early error.
            try
            {
                Library.RegExpTranslator.Translate(body.ToString(), Library.RegExpFlags.Parse(flags.ToString()));
            }
            catch (Library.RegExpSyntaxException ex)
            {
                throw new SyntaxErrorException(ex.Message, this.lineNumber, this.Source.Path);
            }

            // Create a new literal token.
            return new LiteralToken(new RegularExpressionLiteral(body.ToString(), flags.ToString()));
        }

        /// <summary>
        /// Determines if the given character is whitespace.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the character is whitespace; <c>false</c> otherwise. </returns>
        private static bool IsWhiteSpace(int c)
        {
            return c == 0x09 || c == 0x0B || c == 0x0C || c == 0x20 || c == 0xA0 ||
                c == 0x1680 || (c >= 8192 && c <= 8202) || c == 0x202F ||
                c == 0x205F || c == 0x3000 || c == 0xFEFF;
        }

        /// <summary>
        /// Determines if the given character is a line terminator.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the character is a line terminator; <c>false</c> otherwise. </returns>
        private static bool IsLineTerminator(int c)
        {
            return c == 0x0A || c == 0x0D || c == 0x2028 || c == 0x2029;
        }

        /// <summary>
        /// Determines if the given character is valid as the first character of an identifier.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the character is is valid as the first character of an identifier;
        /// <c>false</c> otherwise. </returns>
        private static bool IsIdentifierStartChar(int c)
        {
            if (c < 0x80)
                return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '$' || c == '_' || c == '\\';
            return Jurassic.Library.UnicodePropertyData.IsIdStart(c);
        }

        /// <summary>
        /// Determines if the given character is valid as a character of an identifier.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the character is is valid as a character of an identifier;
        /// <c>false</c> otherwise. </returns>
        private static bool IsIdentifierChar(int c)
        {
            if (c < 0x80)
                return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '$' || c == '_' || c == '\\';
            return c == 0x200C || c == 0x200D || Jurassic.Library.UnicodePropertyData.IsIdContinue(c);  // ZWNJ, ZWJ.
        }

        /// <summary>
        /// Determines if the given character is valid as the first character of a punctuator.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the character is is valid as the first character of an punctuator;
        /// <c>false</c> otherwise. </returns>
        private static bool IsPunctuatorStartChar(int c)
        {
            return
                c == '{' || c == '}' || c == '(' || c == ')' || c == '[' || c == ']' || c == ';' ||
                c == ',' || c == '<' || c == '>' || c == '=' || c == '!' || c == '+' || c == '-' ||
                c == '*' || c == '%' || c == '&' || c == '|' || c == '^' || c == '~' || c == '?' ||
                c == ':';
        }

        /// <summary>
        /// Determines if the given character is valid as the first character of a numeric literal.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the character is is valid as the first character of a numeric
        /// literal; <c>false</c> otherwise. </returns>
        private bool IsNumericLiteralStartChar(int c)
        {
            return c == '.' || (c >= '0' && c <= '9');
        }

        /// <summary>
        /// Determines if the given character is valid as the first character of a string literal.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the character is is valid as the first character of a string
        /// literal; <c>false</c> otherwise. </returns>
        private bool IsStringLiteralStartChar(int c)
        {
            return c == '"' || c == '\'' || c == '`';
        }

        /// <summary>
        /// Determines if the given character is valid in a hexidecimal number.
        /// </summary>
        /// <param name="c"> The character to test. </param>
        /// <returns> <c>true</c> if the given character is valid in a hexidecimal number; <c>false</c>
        /// otherwise. </returns>
        private static bool IsHexDigit(int c)
        {
            return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
        }
    }

}