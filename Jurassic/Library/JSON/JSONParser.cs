using System;
using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{

    /// <summary>
    /// Reads JSON text and keeps track of the position, so that the parser can get the source
    /// text of each value.
    /// </summary>
    internal sealed class JSONSourceReader : System.IO.StringReader
    {
        /// <summary>
        /// Creates a reader for JSON source text that keeps track of its position.
        /// </summary>
        /// <param name="source"> The JSON text. </param>
        public JSONSourceReader(string source)
            : base(source)
        {
            this.Source = source;
        }

        /// <summary>
        /// The JSON text.
        /// </summary>
        public string Source { get; }

        /// <summary>
        /// The number of characters read so far.
        /// </summary>
        public int Position { get; private set; }

        /// <inheritdoc/>
        public override int Read()
        {
            int c = base.Read();
            if (c >= 0)
                this.Position++;
            return c;
        }
    }

    /// <summary>
    /// Converts a series of JSON tokens into a JSON object.
    /// </summary>
    internal sealed class JSONParser
    {
        private ScriptEngine engine;
        private JSONLexer lexer;
        private Token nextToken;

        // The source text and the position of the next token in it, if the lexer reads from a
        // JSONSourceReader.
        private JSONSourceReader sourceReader;
        private int nextTokenStart;
        private int nextTokenEnd;

        // The parse record of the last value parsed, if the reviver function needs them.
        private ParseRecord lastRecord;

        /// <summary>
        /// Records a parsed value with its source text (for a primitive) or the records of its
        /// elements or entries (JSON Parse Record).
        /// </summary>
        private sealed class ParseRecord
        {
            public object Value;
            public string Source;
            public List<ParseRecord> Elements;
            public Dictionary<string, ParseRecord> Entries;
        }


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a JSONParser instance with the given lexer supplying the tokens.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="lexer"> The lexical analyser that provides the tokens. </param>
        public JSONParser(ScriptEngine engine, JSONLexer lexer)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            if (lexer == null)
                throw new ArgumentNullException(nameof(lexer));
            this.engine = engine;
            this.lexer = lexer;
            this.sourceReader = lexer.Reader as JSONSourceReader;
            this.Consume();
        }



        //     PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets a function that can be used to transform values as they are being parsed.
        /// </summary>
        public FunctionInstance ReviverFunction
        {
            get;
            set;
        }



        //     TOKEN HELPERS
        //_________________________________________________________________________________________

        /// <summary>
        /// Discards the current token and reads the next one.
        /// </summary>
        private void Consume()
        {
            do
            {
                if (this.sourceReader != null)
                    this.nextTokenStart = this.sourceReader.Position;
                this.nextToken = this.lexer.NextToken();
            } while ((this.nextToken is WhiteSpaceToken) == true);
            if (this.sourceReader != null)
                this.nextTokenEnd = this.sourceReader.Position;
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
                throw new JavaScriptException(ErrorType.SyntaxError, string.Format("Expected '{0}'", token.Text));
        }



        //     PARSE METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Parses the JSON text (optionally applying the reviver function) and returns the resulting value.
        /// </summary>
        /// <returns> The result of parsing the JSON text. </returns>
        public object Parse()
        {
            // Parse the JSON text.
            object root = ParseValue();

            // We should now be at the end of the input.
            if (this.nextToken != null)
                throw new JavaScriptException(ErrorType.SyntaxError, "Expected end of input");

            // Apply the reviver function, if there is one.
            if (this.ReviverFunction != null)
            {
                var tempObject = this.engine.Object.Construct();
                tempObject.FastSetProperty(string.Empty, root, PropertyAttributes.FullAccess);
                return Internalize(tempObject, string.Empty, this.lastRecord);
            }

            return root;
        }

        /// <summary>
        /// Calls the reviver function for a property and, first, for the properties of its value
        /// (InternalizeJSONProperty in the spec).
        /// </summary>
        /// <param name="holder"> The object that has the property. </param>
        /// <param name="name"> The name of the property. </param>
        /// <param name="record"> The parse record of the property value, or <c>null</c>. </param>
        /// <returns> The value returned by the reviver function. </returns>
        private object Internalize(ObjectInstance holder, string name, ParseRecord record)
        {
            ScriptEngine.EnsureSufficientStack();
            object value = holder[name];

            // The context argument has the source text of a primitive value that is unchanged
            // since it was parsed.
            var context = this.engine.Object.Construct();
            List<ParseRecord> elementRecords = null;
            Dictionary<string, ParseRecord> entryRecords = null;
            if (record != null && TypeComparer.SameValue(record.Value, value))
            {
                if (!(value is ObjectInstance))
                    context.FastSetProperty("source", record.Source, PropertyAttributes.FullAccess);
                elementRecords = record.Elements;
                entryRecords = record.Entries;
            }

            if (value is ObjectInstance obj)
            {
                if (ArrayConstructor.IsArray(obj))
                {
                    double length = ArrayInstance.GetLengthOfArrayLike(obj);
                    for (double i = 0; i < length; i++)
                        InternalizeElement(obj, TypeConverter.ToString(i),
                            elementRecords != null && i < elementRecords.Count ? elementRecords[(int)i] : null);
                }
                else
                {
                    var keys = new List<string>();
                    foreach (var key in obj.OwnKeys)
                    {
                        if (key is string stringKey)
                        {
                            var descriptor = obj.GetOwnPropertyDescriptor(stringKey);
                            if (descriptor.Exists && descriptor.IsEnumerable)
                                keys.Add(stringKey);
                        }
                    }
                    foreach (var key in keys)
                    {
                        ParseRecord entryRecord = null;
                        entryRecords?.TryGetValue(key, out entryRecord);
                        InternalizeElement(obj, key, entryRecord);
                    }
                }
            }
            return this.ReviverFunction.CallFromNative("parse", holder, name, value, context);
        }

        /// <summary>
        /// Replaces a property of an object with the value returned by the reviver function, or
        /// deletes it if the reviver function returns undefined.
        /// </summary>
        private void InternalizeElement(ObjectInstance obj, string key, ParseRecord record)
        {
            var newValue = Internalize(obj, key, record);
            if (newValue == null || newValue == Undefined.Value)
                obj.Delete(key, throwOnError: false);
            else
                obj.DefineProperty(key, new PropertyDescriptor(newValue, PropertyAttributes.FullAccess), throwOnError: false);
        }

        /// <summary>
        /// Parses a value.
        /// </summary>
        /// <returns> A JSON value. </returns>
        private object ParseValue()
        {
            // Arrays and objects can be nested arbitrarily deep.
            ScriptEngine.EnsureSufficientStack();

            object result;
            if (this.nextToken is LiteralToken)
            {
                result = ((LiteralToken)this.nextToken).Value;
                if (this.ReviverFunction != null && this.sourceReader != null)
                    this.lastRecord = new ParseRecord { Value = result, Source = this.sourceReader.Source.Substring(this.nextTokenStart, this.nextTokenEnd - this.nextTokenStart) };
                this.Consume();
            }
            else if (this.nextToken == PunctuatorToken.LeftBrace)
            {
                result = ParseObjectLiteral();
            }
            else if (this.nextToken == PunctuatorToken.LeftBracket)
            {
                result = ParseArrayLiteral();
            }
            else if (this.nextToken == null)
                throw new JavaScriptException(ErrorType.SyntaxError, "Unexpected end of input");
            else
                throw new JavaScriptException(ErrorType.SyntaxError, string.Format("Unexpected token {0}", this.nextToken));
            return result;
        }

        /// <summary>
        /// Parses an array literal (e.g. "[1, 2]").
        /// </summary>
        /// <returns> A populated array. </returns>
        private ArrayInstance ParseArrayLiteral()
        {
            // Read past the initial '[' token.
            this.Expect(PunctuatorToken.LeftBracket);

            // Loop until the next token is ']'.
            var result = this.engine.Array.New();
            var records = this.ReviverFunction != null ? new List<ParseRecord>() : null;
            uint arrayIndex = 0;
            while (this.nextToken != PunctuatorToken.RightBracket)
            {
                // Expect a comma except for the first element.
                if (arrayIndex > 0)
                    this.Expect(PunctuatorToken.Comma);

                // Read the array element value.
                object elementValue = ParseValue();

                // Set the array element.
                if (elementValue != null)
                    result[arrayIndex] = elementValue;
                records?.Add(this.lastRecord);

                arrayIndex++;
            }

            // Read the end token ']'.
            this.Expect(PunctuatorToken.RightBracket);
            if (records != null)
                this.lastRecord = new ParseRecord { Value = result, Elements = records };

            // Return the array.
            return result;
        }

        /// <summary>
        /// Parses an object literal (e.g. "{a: 5}").
        /// </summary>
        /// <returns> A populated object. </returns>
        private ObjectInstance ParseObjectLiteral()
        {
            // Read past the initial '{' token.
            this.Expect(PunctuatorToken.LeftBrace);

            // If the next token is '}', then the object literal is complete.
            var result = this.engine.Object.Construct();
            var records = this.ReviverFunction != null ? new Dictionary<string, ParseRecord>() : null;
            bool expectComma = false;
            while (this.nextToken != PunctuatorToken.RightBrace)
            {
                // Expect a comma except for the first element.
                if (expectComma == true)
                    this.Expect(PunctuatorToken.Comma);
                expectComma = true;

                // Read the next property name.
                string propertyName;
                if (this.nextToken is LiteralToken)
                {
                    // The property name must be a string.
                    object literalValue = ((LiteralToken)this.nextToken).Value;
                    if ((literalValue is string) == false)
                        throw new JavaScriptException(ErrorType.SyntaxError, "Expected property name");
                    propertyName = (string)literalValue;
                }
                else
                    throw new JavaScriptException(ErrorType.SyntaxError, "Expected property name");
                this.Consume();

                // Read the colon.
                this.Expect(PunctuatorToken.Colon);

                // Now read the property value.
                var propertyValue = ParseValue();

                // Set the property value.
                result.FastSetProperty(propertyName, propertyValue, PropertyAttributes.FullAccess);
                if (records != null)
                    records[propertyName] = this.lastRecord;

            }

            // Read the end token '}'.
            this.Expect(PunctuatorToken.RightBrace);
            if (records != null)
                this.lastRecord = new ParseRecord { Value = result, Entries = records };

            // Return the object.
            return result;
        }
    }

}