using System;
using System.Collections.Generic;
using System.Text;

namespace Jurassic.Library
{
    /// <summary>
    /// Implements the base64 and hex functions of Uint8Array and Uint8Array.prototype
    /// (fromBase64, fromHex, toBase64, toHex, setFromBase64 and setFromHex).
    /// </summary>
    internal static class Uint8ArrayBase64
    {
        private const string Base64Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

        /// <summary>
        /// Adds fromBase64 and fromHex to the properties of the Uint8Array constructor.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="properties"> The properties of the constructor. </param>
        public static void AddConstructorProperties(ScriptEngine engine, List<PropertyNameAndValue> properties)
        {
            properties.Add(CreateFunction(engine, "fromBase64", 1, (e, thisObj, args) => FromBase64(e, Argument(args, 0), Argument(args, 1))));
            properties.Add(CreateFunction(engine, "fromHex", 1, (e, thisObj, args) => FromHex(e, Argument(args, 0))));
        }

        /// <summary>
        /// Adds toBase64, toHex, setFromBase64 and setFromHex to the properties of
        /// Uint8Array.prototype.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="properties"> The properties of the prototype. </param>
        public static void AddPrototypeProperties(ScriptEngine engine, List<PropertyNameAndValue> properties)
        {
            properties.Add(CreateFunction(engine, "toBase64", 0, (e, thisObj, args) => ToBase64(thisObj, Argument(args, 0))));
            properties.Add(CreateFunction(engine, "toHex", 0, (e, thisObj, args) => ToHex(thisObj)));
            properties.Add(CreateFunction(engine, "setFromBase64", 1, (e, thisObj, args) => SetFromBase64(e, thisObj, Argument(args, 0), Argument(args, 1))));
            properties.Add(CreateFunction(engine, "setFromHex", 1, (e, thisObj, args) => SetFromHex(e, thisObj, Argument(args, 0))));
        }

        private static PropertyNameAndValue CreateFunction(ScriptEngine engine, string name, int length, Func<ScriptEngine, object, object[], object> call)
        {
            return new PropertyNameAndValue(name, new ClrStubFunction(engine.FunctionInstancePrototype, name, length, call), PropertyAttributes.NonEnumerable);
        }

        private static object Argument(object[] args, int index)
        {
            return index < args.Length ? args[index] : Undefined.Value;
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        private static TypedArrayInstance FromBase64(ScriptEngine engine, object input, object options)
        {
            var text = RequireString(input);
            var optionsObject = GetOptionsObject(options);
            bool url = GetAlphabet(optionsObject);
            var lastChunkHandling = GetLastChunkHandling(optionsObject);
            var bytes = new List<byte>();
            var error = DecodeBase64(text, url, lastChunkHandling, long.MaxValue, bytes, out _);
            if (error != null)
                throw new JavaScriptException(ErrorType.SyntaxError, error);
            return CreateUint8Array(engine, bytes);
        }

        private static TypedArrayInstance FromHex(ScriptEngine engine, object input)
        {
            var text = RequireString(input);
            var bytes = new List<byte>();
            var error = DecodeHex(text, long.MaxValue, bytes, out _);
            if (error != null)
                throw new JavaScriptException(ErrorType.SyntaxError, error);
            return CreateUint8Array(engine, bytes);
        }

        private static string ToBase64(object thisObj, object options)
        {
            var array = ValidateUint8Array(thisObj);
            var optionsObject = GetOptionsObject(options);
            bool url = GetAlphabet(optionsObject);
            bool omitPadding = optionsObject != null && TypeConverter.ToBoolean(optionsObject["omitPadding"]);
            var result = Convert.ToBase64String(GetBytes(array));
            if (url)
                result = result.Replace('+', '-').Replace('/', '_');
            if (omitPadding)
                result = result.TrimEnd('=');
            return result;
        }

        private static string ToHex(object thisObj)
        {
            var bytes = GetBytes(ValidateUint8Array(thisObj));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        private static ObjectInstance SetFromBase64(ScriptEngine engine, object thisObj, object input, object options)
        {
            var array = ValidateUint8Array(thisObj);
            var text = RequireString(input);
            var optionsObject = GetOptionsObject(options);
            bool url = GetAlphabet(optionsObject);
            var lastChunkHandling = GetLastChunkHandling(optionsObject);
            if (array.IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The typed array is detached or out of bounds.");
            var bytes = new List<byte>();
            var error = DecodeBase64(text, url, lastChunkHandling, array.CurrentLength, bytes, out int read);
            return SetBytes(engine, array, bytes, read, error);
        }

        private static ObjectInstance SetFromHex(ScriptEngine engine, object thisObj, object input)
        {
            var array = ValidateUint8Array(thisObj);
            var text = RequireString(input);
            if (array.IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The typed array is detached or out of bounds.");
            var bytes = new List<byte>();
            var error = DecodeHex(text, array.CurrentLength, bytes, out int read);
            return SetBytes(engine, array, bytes, read, error);
        }



        //     HELPERS
        //_________________________________________________________________________________________

        private static string RequireString(object value)
        {
            if (!TypeUtilities.IsString(value))
                throw new JavaScriptException(ErrorType.TypeError, "The input must be a string.");
            return value.ToString();
        }

        private static TypedArrayInstance ValidateUint8Array(object value)
        {
            if (!(value is TypedArrayInstance array) || array.Type != TypedArrayType.Uint8Array)
                throw new JavaScriptException(ErrorType.TypeError, "The this value must be a Uint8Array.");
            return array;
        }

        /// <summary>
        /// Implements GetOptionsObject: returns <c>null</c> for undefined (no options).
        /// </summary>
        private static ObjectInstance GetOptionsObject(object options)
        {
            if (options == Undefined.Value)
                return null;
            if (options is ObjectInstance obj)
                return obj;
            throw new JavaScriptException(ErrorType.TypeError, "The options argument must be an object.");
        }

        /// <summary>
        /// Gets the alphabet option: returns <c>true</c> for "base64url".
        /// </summary>
        private static bool GetAlphabet(ObjectInstance options)
        {
            var value = options == null ? Undefined.Value : options["alphabet"];
            if (value == Undefined.Value)
                return false;
            if (TypeUtilities.IsString(value))
            {
                var alphabet = value.ToString();
                if (alphabet == "base64")
                    return false;
                if (alphabet == "base64url")
                    return true;
            }
            throw new JavaScriptException(ErrorType.TypeError, "The alphabet option must be \"base64\" or \"base64url\".");
        }

        private static string GetLastChunkHandling(ObjectInstance options)
        {
            var value = options == null ? Undefined.Value : options["lastChunkHandling"];
            if (value == Undefined.Value)
                return "loose";
            if (TypeUtilities.IsString(value))
            {
                var handling = value.ToString();
                if (handling == "loose" || handling == "strict" || handling == "stop-before-partial")
                    return handling;
            }
            throw new JavaScriptException(ErrorType.TypeError, "The lastChunkHandling option must be \"loose\", \"strict\" or \"stop-before-partial\".");
        }

        /// <summary>
        /// Implements GetUint8ArrayBytes.
        /// </summary>
        private static byte[] GetBytes(TypedArrayInstance array)
        {
            if (array.IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The typed array is detached or out of bounds.");
            var result = new byte[array.CurrentLength];
            Array.Copy(array.Buffer.Buffer, array.ByteOffset, result, 0, result.Length);
            return result;
        }

        private static TypedArrayInstance CreateUint8Array(ScriptEngine engine, List<byte> bytes)
        {
            var result = engine.Uint8Array.Construct(bytes.Count);
            bytes.CopyTo(result.Buffer.Buffer, result.ByteOffset);
            return result;
        }

        /// <summary>
        /// Writes the decoded bytes into the array, then throws the decoding error if there was
        /// one, or else returns the { read, written } result.
        /// </summary>
        private static ObjectInstance SetBytes(ScriptEngine engine, TypedArrayInstance array, List<byte> bytes, int read, string error)
        {
            bytes.CopyTo(array.Buffer.Buffer, array.ByteOffset);
            if (error != null)
                throw new JavaScriptException(ErrorType.SyntaxError, error);
            var result = engine.Object.Construct();
            result.InitializeProperties(new List<PropertyNameAndValue>(2)
            {
                new PropertyNameAndValue("read", read, PropertyAttributes.FullAccess),
                new PropertyNameAndValue("written", bytes.Count, PropertyAttributes.FullAccess),
            });
            return result;
        }

        private static bool IsAsciiWhitespace(char c)
        {
            return c == '\t' || c == '\n' || c == '\f' || c == '\r' || c == ' ';
        }

        private static int SkipAsciiWhitespace(string text, int index)
        {
            while (index < text.Length && IsAsciiWhitespace(text[index]))
                index++;
            return index;
        }

        /// <summary>
        /// Implements FromBase64: decodes up to <paramref name="maxLength"/> bytes.
        /// </summary>
        /// <returns> The error message, or <c>null</c> if there was no error. </returns>
        private static string DecodeBase64(string text, bool url, string lastChunkHandling, long maxLength, List<byte> bytes, out int read)
        {
            read = 0;
            if (maxLength == 0)
                return null;
            const string invalid = "The string is not valid base64.";
            var chunk = new char[4];
            int chunkLength = 0;
            int index = 0;
            int length = text.Length;
            while (true)
            {
                index = SkipAsciiWhitespace(text, index);
                if (index == length)
                {
                    if (chunkLength > 0)
                    {
                        if (lastChunkHandling == "stop-before-partial")
                            return null;
                        if (lastChunkHandling == "strict" || chunkLength == 1)
                            return invalid;
                        DecodeBase64Chunk(chunk, chunkLength, false, bytes);
                    }
                    read = length;
                    return null;
                }
                char c = text[index++];
                if (c == '=')
                {
                    if (chunkLength < 2)
                        return invalid;
                    index = SkipAsciiWhitespace(text, index);
                    if (chunkLength == 2)
                    {
                        if (index == length)
                            return lastChunkHandling == "stop-before-partial" ? null : invalid;
                        if (text[index] == '=')
                            index = SkipAsciiWhitespace(text, index + 1);
                    }
                    if (index < length)
                        return invalid;
                    if (!DecodeBase64Chunk(chunk, chunkLength, lastChunkHandling == "strict", bytes))
                        return invalid;
                    read = length;
                    return null;
                }
                if (url)
                {
                    if (c == '+' || c == '/')
                        return invalid;
                    if (c == '-')
                        c = '+';
                    else if (c == '_')
                        c = '/';
                }
                if (Base64Alphabet.IndexOf(c) < 0)
                    return invalid;
                long remaining = maxLength - bytes.Count;
                if ((remaining == 1 && chunkLength == 2) || (remaining == 2 && chunkLength == 3))
                    return null;
                chunk[chunkLength++] = c;
                if (chunkLength == 4)
                {
                    DecodeBase64Chunk(chunk, 4, false, bytes);
                    chunkLength = 0;
                    read = index;
                    if (bytes.Count == maxLength)
                        return null;
                }
            }
        }

        /// <summary>
        /// Implements DecodeBase64Chunk.
        /// </summary>
        /// <returns> <c>false</c> if the unused bits of a partial chunk are not zero and
        /// <paramref name="throwOnExtraBits"/> is <c>true</c>. </returns>
        private static bool DecodeBase64Chunk(char[] chunk, int chunkLength, bool throwOnExtraBits, List<byte> bytes)
        {
            int bits = 0;
            for (int i = 0; i < 4; i++)
                bits = (bits << 6) | (i < chunkLength ? Base64Alphabet.IndexOf(chunk[i]) : 0);
            byte b0 = (byte)(bits >> 16), b1 = (byte)(bits >> 8), b2 = (byte)bits;
            if (chunkLength == 2)
            {
                if (throwOnExtraBits && b1 != 0)
                    return false;
                bytes.Add(b0);
            }
            else if (chunkLength == 3)
            {
                if (throwOnExtraBits && b2 != 0)
                    return false;
                bytes.Add(b0);
                bytes.Add(b1);
            }
            else
            {
                bytes.Add(b0);
                bytes.Add(b1);
                bytes.Add(b2);
            }
            return true;
        }

        /// <summary>
        /// Implements FromHex: decodes up to <paramref name="maxLength"/> bytes.
        /// </summary>
        /// <returns> The error message, or <c>null</c> if there was no error. </returns>
        private static string DecodeHex(string text, long maxLength, List<byte> bytes, out int read)
        {
            read = 0;
            if (text.Length % 2 != 0)
                return "The hex string must have an even length.";
            while (read < text.Length && bytes.Count < maxLength)
            {
                int high = HexValue(text[read]), low = HexValue(text[read + 1]);
                if (high < 0 || low < 0)
                    return "The string is not valid hex.";
                read += 2;
                bytes.Add((byte)((high << 4) | low));
            }
            return null;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9')
                return c - '0';
            if (c >= 'a' && c <= 'f')
                return c - 'a' + 10;
            if (c >= 'A' && c <= 'F')
                return c - 'A' + 10;
            return -1;
        }
    }
}
