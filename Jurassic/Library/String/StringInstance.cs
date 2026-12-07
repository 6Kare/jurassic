using System;
using System.Collections.Generic;
using System.Text;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an instance of the JavaScript string object.
    /// </summary>
    public partial class StringInstance : ObjectInstance
    {
        private readonly string value;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new string instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="value"> The value to initialize the instance. </param>
        public StringInstance(ObjectInstance prototype, string value)
            : base(prototype)
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value));
            this.value = value;
            this.FastSetProperty("length", value.Length);
        }

        /// <summary>
        /// Creates a new empty string instance without any properties.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        private StringInstance(ObjectInstance prototype)
            : base(prototype)
        {
            this.value = string.Empty;
        }

        /// <summary>
        /// Creates the string prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, StringConstructor constructor)
        {
            // The prototype is itself a String object with the value "".
            var result = new StringInstance(engine.Object.InstancePrototype);
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue("length", 0, PropertyAttributes.Sealed));

            // String.prototype.trimLeft and trimRight are the same functions as trimStart and
            // trimEnd (Annex B).
            var trimStart = properties.Find(p => "trimStart".Equals(p.Key));
            var trimEnd = properties.Find(p => "trimEnd".Equals(p.Key));
            properties.Add(new PropertyNameAndValue("trimLeft", trimStart.Value, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue("trimRight", trimEnd.Value, PropertyAttributes.NonEnumerable));
            result.InitializeProperties(properties);
            return result;
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the primitive value of this object.
        /// </summary>
        public string Value
        {
            get { return this.value; }
        }

        /// <summary>
        /// Gets the number of characters in the string.
        /// </summary>
        public int Length
        {
            get { return this.value.Length; }
        }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Indicates whether this object might have array-indexed properties.
        /// </summary>
        internal override bool MayHaveIndexedProperties
        {
            get { return true; }
        }

        /// <summary>
        /// Gets a descriptor for the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property. </param>
        /// <returns> A property descriptor containing the property value and attributes. </returns>
        /// <remarks> The prototype chain is not searched. </remarks>
        public override PropertyDescriptor GetOwnPropertyDescriptor(uint index)
        {
            if (index < this.value.Length)
            {
                var result = this.value[(int)index].ToString();
                return new PropertyDescriptor(result, PropertyAttributes.Enumerable);
            }

            // Delegate to the base class.
            return base.GetOwnPropertyDescriptor(index);
        }

        /// <summary>
        /// Sets the value of the property with the given array index.  The characters of the
        /// string are read-only.
        /// </summary>
        /// <param name="index"> The array index of the property to set. </param>
        /// <param name="value"> The value to set the property to. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a setter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set. </param>
        /// <returns> <c>false</c> if an error occurred. </returns>
        public override bool SetPropertyValue(uint index, object value, object thisValue, bool throwOnError)
        {
            if (index < this.value.Length)
            {
                if (throwOnError)
                    throw new JavaScriptException(ErrorType.TypeError, $"Cannot assign to read only property '{index}' of string.");
                return false;
            }
            return base.SetPropertyValue(index, value, thisValue, throwOnError);
        }

        /// <summary>
        /// Deletes the property with the given array index.  The characters of the string cannot
        /// be deleted.
        /// </summary>
        /// <param name="index"> The array index of the property to delete. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be deleted. </param>
        /// <returns> <c>false</c> if the property could not be deleted. </returns>
        public override bool Delete(uint index, bool throwOnError)
        {
            if (index < this.value.Length)
            {
                if (throwOnError)
                    throw new JavaScriptException(ErrorType.TypeError, $"The property '{index}' cannot be deleted.");
                return false;
            }
            return base.Delete(index, throwOnError);
        }

        /// <summary>
        /// Defines or redefines the value and attributes of a property.  The prototype chain is
        /// not searched so if the property exists but only in the prototype chain a new property
        /// will be created.
        /// </summary>
        /// <param name="key"> The property key of the property to modify. </param>
        /// <param name="descriptor"> The property value and attributes. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set.  This can happen if the property is not configurable or the object is sealed. </param>
        /// <returns> <c>true</c> if the property was successfully modified; <c>false</c> otherwise. </returns>
        public override bool DefineProperty(object key, PropertyDescriptor descriptor, bool throwOnError)
        {
            // Check if the property is an indexed property.
            uint arrayIndex = ArrayInstance.ParseArrayIndex(key);
            if (arrayIndex < this.Length)
            {
                if (IsCompatiblePropertyDescriptor(IsExtensible, descriptor, GetOwnPropertyDescriptor(arrayIndex)))
                    return true;
                if (throwOnError)
                    throw new JavaScriptException(ErrorType.TypeError, $"Cannot redefine property: {arrayIndex}");
                return false;
            }

            // Delegate to the base class.
            return base.DefineProperty(key, descriptor, throwOnError);
        }

        /// <summary>
        /// Gets an enumerable list of every property name associated with this object.
        /// Does not include properties in the prototype chain.
        /// </summary>
        public override IEnumerable<object> OwnKeys
        {
            get
            {
                // Enumerate array indices.
                for (int i = 0; i < this.value.Length; i++)
                    yield return i.ToString();

                // Delegate to the base implementation.
                foreach (var key in base.OwnKeys)
                    yield return key;
            }
        }


        
        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns the character at the specified index.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="index"> The character position (starts at 0). </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "charAt", Flags = JSFunctionFlags.HasThisObject)]
        public static string CharAt(string thisObject, int index)
        {
            if (index < 0 || index >= thisObject.Length)
                return string.Empty;
            return thisObject[index].ToString();
        }

        /// <summary>
        /// Returns a number indicating the 16-bit UTF-16 character code at the given index.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="index"> The character position (starts at 0). </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "charCodeAt", Flags = JSFunctionFlags.HasThisObject)]
        public static double CharCodeAt(string thisObject, int index)
        {
            if (index < 0 || index >= thisObject.Length)
                return double.NaN;
            return (double)(int)thisObject[index];
        }

        /// <summary>
        /// Returns a number indicating the Unicode code point of the character at the given index.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="index"> The character position (starts at 0). </param>
        /// <returns></returns>
        public static double CodePointAt(string thisObject, int index)
        {
            var result = CodePointAtJS(thisObject, index);
            return result is double number ? number : double.NaN;
        }

        /// <summary>
        /// Returns a number indicating the Unicode code point of the character at the given index.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="index"> The character position (starts at 0). </param>
        /// <returns> The code point, or <c>undefined</c> if the position is out of range. </returns>
        [JSInternalFunction(Name = "codePointAt", Flags = JSFunctionFlags.HasThisObject)]
        internal static object CodePointAtJS(string thisObject, double index)
        {
            index = ArrayInstance.ToIntegerOrInfinity(index);
            if (index < 0 || index >= thisObject.Length)
                return Undefined.Value;
            return CodePointAtCore(thisObject, (int)index);
        }

        private static double CodePointAtCore(string thisObject, int index)
        {
            if (index < 0 || index >= thisObject.Length)
                return double.NaN;
            int firstCodePoint = (int) thisObject[index];
            if (firstCodePoint < 0xD800 || firstCodePoint > 0xDBFF || index + 1 == thisObject.Length)
                return firstCodePoint;
            int secondCodePoint = (int) thisObject[index + 1];
            if (secondCodePoint < 0xDC00 || secondCodePoint > 0xDFFF)
                return firstCodePoint;
            return (double)((firstCodePoint - 0xD800) * 1024 + (secondCodePoint - 0xDC00) + 0x10000);
        }

        /// <summary>
        /// Combines the text of two or more strings and returns a new string.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="strings"> The strings to concatenate with this string. </param>
        /// <returns> The result of combining this string with the given strings. </returns>
        [JSInternalFunction(Name = "concat", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static ConcatenatedString Concat(ScriptEngine engine, object thisObject, params object[] strings)
        {
            if (thisObject is ConcatenatedString)
            {
                // Append the strings together.
                ConcatenatedString result = (ConcatenatedString)thisObject;
                if (strings.Length == 0)
                    return result;
                result = result.Concatenate(strings[0]);
                for (int i = 1; i < strings.Length; i ++)
                    result.Append(strings[i]);
                return result;
            }
            else
            {
                // Convert "this" to a string.
                TypeUtilities.VerifyThisObject(engine, thisObject, "concat");
                var thisObject2 = TypeConverter.ToString(thisObject);

                // Append the strings together.
                var result = new ConcatenatedString(thisObject2);
                foreach (object str in strings)
                    result.Append(str);
                return result;
            }
        }

        
        /// <summary>
        /// Returns <c>true</c> if the calling String object contains the given string.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substring"> The substring to search for. </param>
        /// <param name="startIndex"> The character position within the string to start searching. </param>
        /// <returns> <c>true</c> if the substring was found; <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "includes", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool Includes(ScriptEngine engine, string thisObject, object substring, int startIndex = 0)
        {
            if (IsRegExp(substring))
                throw new JavaScriptException(ErrorType.TypeError, "Substring argument must not be a regular expression.");
            return IndexOf(thisObject, TypeConverter.ToString(substring), startIndex) >= 0;
        }

        
        /// <summary>
        /// Returns the index within the calling String object of the first occurrence of the specified value, or -1 if not found.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substring"> The substring to search for. </param>
        /// <param name="startIndex"> The character position to start searching from.  Defaults to 0. </param>
        /// <returns> The character position of the start of the substring, if it was found, or -1 if it wasn't. </returns>
        [JSInternalFunction(Name = "indexOf", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static int IndexOf(string thisObject, string substring, int startIndex = 0)
        {
            startIndex = Math.Min(Math.Max(startIndex, 0), thisObject.Length);
            return thisObject.IndexOf(substring, startIndex, StringComparison.Ordinal);
        }

        

        /// <summary>
        /// Returns the index within the calling String object of the specified value, searching
        /// backwards from the end of the string.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substring"> The substring to search for. </param>
        /// <param name="startIndex"> The index of the character to start searching. </param>
        /// <returns> The index of the substring, or <c>-1</c> if not found. </returns>
        [JSInternalFunction(Name = "lastIndexOf", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static int LastIndexOf(string thisObject, string substring, double startIndex = double.NaN)
        {
            // Limit startIndex to the length of the string.  This must be done first otherwise
            // when startIndex = MaxValue it wraps around to negative.
            int startIndex2 = double.IsNaN(startIndex) ? int.MaxValue : TypeConverter.ToInteger(startIndex);
            startIndex2 = Math.Min(startIndex2, thisObject.Length - 1);
            startIndex2 = Math.Min(startIndex2 + substring.Length - 1, thisObject.Length - 1);
            if (startIndex2 < 0)
            {
                if (thisObject == string.Empty && substring == string.Empty)
                    return 0;
                return -1;
            }
            return thisObject.LastIndexOf(substring, startIndex2, StringComparison.Ordinal);
        }

        /// <summary>
        /// Returns a number indicating whether a reference string comes before or after or is the
        /// same as the given string in sort order.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="str"> The string to compare with. </param>
        /// <returns> -1, 0 or 1 depending on whether the given string comes before or after or is
        /// the same as the given string in sort order. </returns>
        [JSInternalFunction(Name = "localeCompare", Flags = JSFunctionFlags.HasThisObject)]
        public static int LocaleCompare(string thisObject, string str)
        {
            // Canonically equivalent strings compare as equal.
            return string.Compare(NormalizeForComparison(thisObject), NormalizeForComparison(str));
        }

        /// <summary>
        /// Returns the canonical decomposition (NFD) of a string, or the string unchanged if it
        /// contains a lone surrogate (which cannot be normalized).
        /// </summary>
        private static string NormalizeForComparison(string value)
        {
            try
            {
                return value.IsNormalized(NormalizationForm.FormD) ? value : value.Normalize(NormalizationForm.FormD);
            }
            catch (ArgumentException)
            {
                return value;
            }
        }

        /// <summary>
        /// Finds the first match of the given substring within this string.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substrOrRegExp"> The substring or regular expression to search for. </param>
        /// <returns> An array containing the matched strings. </returns>
        [JSInternalFunction(Name = "match", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object Match(ScriptEngine engine, object thisObject, object substrOrRegExp)
        {
            if (thisObject == Null.Value || thisObject == Undefined.Value)
                throw new JavaScriptException(ErrorType.TypeError, "String.prototype.match called on null or undefined.");

            if (substrOrRegExp is ObjectInstance)
            {
                // Get the [Symbol.match] property value.
                var matchFunctionObj = TypeConverter.ToObject(engine, substrOrRegExp)[Symbol.Match];
                if (matchFunctionObj != Undefined.Value && matchFunctionObj != Null.Value)
                {
                    // If it's a function, call it and return the result.
                    if (matchFunctionObj is FunctionInstance matchFunction)
                        return matchFunction.CallLateBound(substrOrRegExp, thisObject);
                    else
                        throw new JavaScriptException(ErrorType.TypeError, "Symbol.match value is not a function.");
                }
            }

            // Convert the argument to a regex.
            string input = TypeConverter.ToString(thisObject);
            var regex = engine.RegExp.Construct(substrOrRegExp);

            // Call the [Symbol.match] function.
            return Invoke(regex, Symbol.Match, input);
        }

        /// <summary>
        /// Calls the method with the given symbol key of a regular expression.
        /// </summary>
        private static object Invoke(ObjectInstance regex, Symbol key, string input)
        {
            if (regex[key] is FunctionInstance function)
                return function.CallLateBound(regex, input);
            throw new JavaScriptException(ErrorType.TypeError, $"{key} is not a function.");
        }

        /// <summary>
        /// Returns a new string whose binary representation is in a particular Unicode normalization form.
        /// </summary>
        /// <param name="engine"> The current ScriptEngine instance. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="form"> A Unicode normalization form. </param>
        /// <returns> A new string whose binary representation is in a particular Unicode normalization form. </returns>
        [JSInternalFunction(Name = "normalize", Length = 0, Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static string Normalize(ScriptEngine engine, string thisObject, string form = "NFC")
        {
            switch (form)
            {
                case "NFC":
                    return thisObject.Normalize(NormalizationForm.FormC);
                case "NFD":
                    return thisObject.Normalize(NormalizationForm.FormD);
                case "NFKC":
                    return thisObject.Normalize(NormalizationForm.FormKC);
                case "NFKD":
                    return thisObject.Normalize(NormalizationForm.FormKD);
            }
            throw new JavaScriptException(ErrorType.RangeError, "The normalization form should be one of NFC, NFD, NFKC, NFKD.");
        }

        /// <summary>
        /// Wraps the string in double quotes (").  Any existing double quotes in the string are
        /// escaped using the backslash character.
        /// </summary>
        /// <param name="thisObject"> The string to wrap. </param>
        /// <returns> The input string wrapped with double quotes and with existing double quotes
        /// escaped. </returns>
        [JSInternalFunction(Name = "quote", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Quote(string thisObject)
        {
            var result = new StringBuilder(thisObject.Length + 2);
            result.Append('"');
            for (int i = 0; i < thisObject.Length; i++)
            {
                char c = thisObject[i];
                if (c == '"')
                    result.Append('\\');
                result.Append(c);
            }
            result.Append('"');
            return result.ToString();
        }

        /// <summary>
        /// Substitutes the given string or regular expression with the given text or the result
        /// of a replacement function.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substrOrRegExp"> The substring to replace -or- a regular expression that
        /// matches the text to replace. </param>
        /// <param name="replaceTextOrFunction"> The text to substitute -or- a function that
        /// returns the text to substitute. </param>
        /// <returns> A copy of this string with text replaced. </returns>
        [JSInternalFunction(Name = "replace", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object Replace(ScriptEngine engine, object thisObject, object substrOrRegExp, object replaceTextOrFunction)
        {
            if (thisObject == Null.Value || thisObject == Undefined.Value)
                throw new JavaScriptException(ErrorType.TypeError, "String.prototype.replace called on null or undefined.");

            if (substrOrRegExp is ObjectInstance)
            {
                // Get the [Symbol.replace] property value.
                var matchFunctionObj = TypeConverter.ToObject(engine, substrOrRegExp)[Symbol.Replace];
                if (matchFunctionObj != Undefined.Value && matchFunctionObj != Null.Value)
                {
                    // If it's a function, call it and return the result.
                    if (matchFunctionObj is FunctionInstance matchFunction)
                        return matchFunction.CallLateBound(substrOrRegExp, thisObject, replaceTextOrFunction);
                    else
                        throw new JavaScriptException(ErrorType.TypeError, "Symbol.replace value is not a function.");
                }
            }

            if (replaceTextOrFunction is FunctionInstance)
                return Replace(TypeConverter.ToString(thisObject), TypeConverter.ToString(substrOrRegExp), (FunctionInstance)replaceTextOrFunction);
            else
                return Replace(TypeConverter.ToString(thisObject), TypeConverter.ToString(substrOrRegExp), TypeConverter.ToString(replaceTextOrFunction));
        }

        /// <summary>
        /// Returns a copy of this string with text replaced.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substr"> The text to search for. </param>
        /// <param name="replaceText"> A string containing the text to replace for every successful
        /// match. </param>
        /// <returns> A copy of this string with text replaced. </returns>
        public static string Replace(string thisObject, string substr, string replaceText)
        {
            // Find the first occurrance of substr.
            int start = thisObject.IndexOf(substr, StringComparison.Ordinal);
            if (start == -1)
                return thisObject;
            int end = start + substr.Length;

            // Replace only the first match ($ patterns in the replacement text are expanded).
            var result = new StringBuilder(thisObject.Length + (replaceText.Length - substr.Length));
            result.Append(thisObject, 0, start);
            AppendSubstitution(result, substr, thisObject, start, replaceText);
            result.Append(thisObject, end, thisObject.Length - end);
            return result.ToString();
        }

        /// <summary>
        /// Returns a copy of this string with text replaced using a replacement function.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substr"> The text to search for. </param>
        /// <param name="replaceFunction"> A function that is called to produce the text to replace
        /// for every successful match. </param>
        /// <returns> A copy of this string with text replaced. </returns>
        public static string Replace(string thisObject, string substr, FunctionInstance replaceFunction)
        {
            // Find the first occurrance of substr.
            int start = thisObject.IndexOf(substr, StringComparison.Ordinal);
            if (start == -1)
                return thisObject;
            int end = start + substr.Length;

            // Get the replacement text from the provided function.
            var replaceText = TypeConverter.ToString(replaceFunction.CallFromNative("replace", Undefined.Value, substr, start, thisObject));

            // Replace only the first match.
            var result = new StringBuilder(thisObject.Length + (replaceText.Length - substr.Length));
            result.Append(thisObject, 0, start);
            result.Append(replaceText);
            result.Append(thisObject, end, thisObject.Length - end);
            return result.ToString();
        }

        /// <summary>
        /// Returns the position of the first substring match.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="substrOrRegExp"> The string or regular expression to search for. </param>
        /// <returns> The character position of the first match, or -1 if no match was found. </returns>
        [JSInternalFunction(Name = "search", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object Search(ScriptEngine engine, object thisObject, object substrOrRegExp)
        {
            if (thisObject == Null.Value || thisObject == Undefined.Value)
                throw new JavaScriptException(ErrorType.TypeError, "String.prototype.search called on null or undefined.");

            if (substrOrRegExp is ObjectInstance)
            {
                // Get the [Symbol.search] property value.
                var matchFunctionObj = TypeConverter.ToObject(engine, substrOrRegExp)[Symbol.Search];
                if (matchFunctionObj != Undefined.Value && matchFunctionObj != Null.Value)
                {
                    // If it's a function, call it and return the result.
                    if (matchFunctionObj is FunctionInstance matchFunction)
                        return matchFunction.CallLateBound(substrOrRegExp, thisObject);
                    else
                        throw new JavaScriptException(ErrorType.TypeError, "Symbol.search value is not a function.");
                }
            }

            // Convert the argument to a regex.
            string input = TypeConverter.ToString(thisObject);
            var regex = engine.RegExp.Construct(substrOrRegExp);

            // Call the [Symbol.search] function.
            return Invoke(regex, Symbol.Search, input);
        }

        /// <summary>
        /// Extracts a section of the string and returns a new string.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="start"> The character position to start extracting. </param>
        /// <param name="end"> The character position to stop extacting. </param>
        /// <returns> A section of the string. </returns>
        [JSInternalFunction(Name = "slice", Flags = JSFunctionFlags.HasThisObject)]
        public static string Slice(string thisObject, int start, int end = int.MaxValue)
        {
            // Negative offsets are measured from the end of the string.
            if (start < 0)
                start += thisObject.Length;
            if (end < 0)
                end += thisObject.Length;

            // Constrain the parameters to within the limits of the string.
            start = Math.Min(Math.Max(start, 0), thisObject.Length);
            end = Math.Min(Math.Max(end, 0), thisObject.Length);
            if (end <= start)
                return string.Empty;

            return thisObject.Substring(start, end - start);
        }

        /// <summary>
        /// Splits this string into an array of strings by separating the string into substrings.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="separator"> A string or regular expression that indicates where to split the string. </param>
        /// <param name="limit"> The maximum number of array items to return.  Defaults to unlimited. </param>
        /// <returns> An array containing the split strings. </returns>
        [JSInternalFunction(Name = "split", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object Split(ScriptEngine engine, object thisObject, object separator, object limit)
        {
            if (thisObject == Null.Value || thisObject == Undefined.Value)
                throw new JavaScriptException(ErrorType.TypeError, "String.prototype.split called on null or undefined.");

            if (separator is ObjectInstance)
            {
                // Get the [Symbol.split] property value.
                var matchFunctionObj = TypeConverter.ToObject(engine, separator)[Symbol.Split];
                if (matchFunctionObj != Undefined.Value && matchFunctionObj != Null.Value)
                {
                    // If it's a function, call it and return the result.
                    if (matchFunctionObj is FunctionInstance matchFunction)
                        return matchFunction.CallLateBound(separator, thisObject, limit);
                    else
                        throw new JavaScriptException(ErrorType.TypeError, "Symbol.split value is not a function.");
                }
            }

            // The receiver, the limit and the separator are converted in this order.
            var input = TypeConverter.ToString(thisObject);
            var limitUint = limit == Undefined.Value ? uint.MaxValue : TypeConverter.ToUint32(limit);
            var separatorString = TypeConverter.ToString(separator);
            if (limitUint == 0)
                return engine.Array.New();

            // If separator is undefined, then don't match anything.
            if (separator == Undefined.Value)
                return engine.Array.New(new object[] { input });

            // Call the strongly-typed string split method.
            return Split(engine, input, separatorString, limitUint);
        }

        /// <summary>
        /// Splits this string into an array of strings by separating the string into substrings.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="separator"> A string that indicates where to split the string. </param>
        /// <param name="limit"> The maximum number of array items to return.  Defaults to unlimited. </param>
        /// <returns> An array containing the split strings. </returns>
        public static ArrayInstance Split(ScriptEngine engine, string thisObject, string separator, uint limit = uint.MaxValue)
        {
            if (string.IsNullOrEmpty(separator))
            {
                // If the separator is empty, split the string into individual characters.
                var result = engine.Array.New();
                for (int i = 0; i < thisObject.Length; i ++)
                    result[i] = thisObject[i].ToString();
                return result;
            }
            var splitStrings = thisObject.Split(new string[] { separator }, StringSplitOptions.None);
            if (limit < splitStrings.Length)
            {
                var splitStrings2 = new string[limit];
                Array.Copy(splitStrings, splitStrings2, (int)limit);
                splitStrings = splitStrings2;
            }
            return engine.Array.New(splitStrings);
        }

        /// <summary>
        /// Returns the characters in a string beginning at the specified location through the specified number of characters.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="start"> The character position to start extracting. </param>
        /// <param name="length"> The number of characters to extract. </param>
        /// <returns> A substring of this string. </returns>
        [JSInternalFunction(Name = "substr", Flags = JSFunctionFlags.HasThisObject, Deprecated = true)]
        public static string Substr(string thisObject, int start, int length = int.MaxValue)
        {
            // If start is less than zero, it is measured from the end of the string.
            if (start < 0)
                start = Math.Max(start + thisObject.Length, 0);

            // Compute the actual length.
            length = Math.Max(Math.Min(length, thisObject.Length - start), 0);
            if (length <= 0)
                return string.Empty;

            // Extract the substring.
            return thisObject.Substring(start, length);
        }

        /// <summary>
        /// Returns the characters in a string between two indexes into the string.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="start"> The character position to start extracting. </param>
        /// <param name="end"> The character position to stop extracting. </param>
        /// <returns> A substring of this string. </returns>
        [JSInternalFunction(Name = "substring", Flags = JSFunctionFlags.HasThisObject)]
        public static string Substring(string thisObject, int start, int end = int.MaxValue)
        {
            return Slice(thisObject, Math.Max(Math.Min(start, end), 0), Math.Max(Math.Max(start, end), 0));
        }

        /// <summary>
        /// Converts the characters within this string to lowercase while respecting the current
        /// locale.
        /// </summary>
        /// <returns> A copy of this string with the characters converted to lowercase. </returns>
        [JSInternalFunction(Name = "toLocaleLowerCase", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToLocaleLowerCase(string thisObject)
        {
            var textInfo = System.Globalization.CultureInfo.CurrentCulture.TextInfo;
            var lower = ApplyFinalSigma(thisObject, textInfo.ToLower(thisObject));

            // A culture with Turkic casing rules (I lowercases to dotless i, as in Turkish and
            // Azeri) lowercases U+0130 to a plain "i", which its own mapping already did.  The
            // rules are detected from the culture's case mapping rather than from its name.
            if (textInfo.ToLower('I') == '\u0131')
                return lower;
            return ApplyFullLowercaseMapping(thisObject, lower);
        }

        /// <summary>
        /// Converts the characters within this string to uppercase while respecting the current
        /// locale.
        /// </summary>
        /// <returns> A copy of this string with the characters converted to uppercase. </returns>
        [JSInternalFunction(Name = "toLocaleUpperCase", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToLocaleUpperCase(string thisObject)
        {
            return ApplyFullUppercaseMapping(thisObject, thisObject.ToUpper());
        }

        /// <summary>
        /// Returns the calling string value converted to lowercase.
        /// </summary>
        /// <returns> A copy of this string with the characters converted to lowercase. </returns>
        [JSInternalFunction(Name = "toLowerCase", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToLowerCase(string thisObject)
        {
            return ApplyFullLowercaseMapping(thisObject, ApplyFinalSigma(thisObject, thisObject.ToLowerInvariant()));
        }

        /// <summary>
        /// Applies the unconditional lowercase mapping of the Unicode special casing that maps a
        /// character to more than one character: U+0130 (capital I with dot above) lowercases
        /// to "i" followed by U+0307 (combining dot above).
        /// </summary>
        /// <param name="original"> The string before lowercasing. </param>
        /// <param name="lower"> The lowercased string (same length as <paramref name="original"/>). </param>
        /// <returns> The lowercased string. </returns>
        private static string ApplyFullLowercaseMapping(string original, string lower)
        {
            if (original.IndexOf('\u0130') < 0)
                return lower;
            var result = new StringBuilder(lower.Length + 4);
            for (int i = 0; i < original.Length; i++)
            {
                if (original[i] == '\u0130')
                    result.Append("i\u0307");
                else
                    result.Append(lower[i]);
            }
            return result.ToString();
        }

        /// <summary>
        /// Applies the Final_Sigma rule of the Unicode special casing: a capital sigma at the end
        /// of a word lowercases to final sigma (U+03C2) instead of U+03C3.
        /// </summary>
        /// <param name="original"> The string before lowercasing. </param>
        /// <param name="lower"> The lowercased string (same length as <paramref name="original"/>). </param>
        /// <returns> The lowercased string with the final sigmas. </returns>
        private static string ApplyFinalSigma(string original, string lower)
        {
            if (original.IndexOf('\u03A3') < 0 || lower.Length != original.Length)
                return lower;
            char[] result = null;
            for (int i = 0; i < original.Length; i++)
            {
                if (original[i] == '\u03A3' && IsFinalSigma(original, i))
                {
                    if (result == null)
                        result = lower.ToCharArray();
                    result[i] = '\u03C2';
                }
            }
            return result == null ? lower : new string(result);
        }

        /// <summary>
        /// Determines whether the capital sigma at the given index is preceded by a cased letter
        /// and not followed by one, ignoring case-ignorable characters in between.
        /// </summary>
        private static bool IsFinalSigma(string s, int index)
        {
            int i = index - 1;
            while (i >= 0)
            {
                int start = i > 0 && char.IsLowSurrogate(s[i]) && char.IsHighSurrogate(s[i - 1]) ? i - 1 : i;
                if (!IsCaseIgnorable(s, start))
                {
                    if (!IsCased(s, start))
                        return false;
                    break;
                }
                i = start - 1;
            }
            if (i < 0)
                return false;
            i = index + 1;
            while (i < s.Length)
            {
                if (!IsCaseIgnorable(s, i))
                    return !IsCased(s, i);
                i += char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;
            }
            return true;
        }

        /// <summary>
        /// Approximates the Unicode Cased property: uppercase, lowercase and titlecase letters.
        /// </summary>
        private static bool IsCased(string s, int index)
        {
            var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(s, index);
            return category == System.Globalization.UnicodeCategory.UppercaseLetter ||
                category == System.Globalization.UnicodeCategory.LowercaseLetter ||
                category == System.Globalization.UnicodeCategory.TitlecaseLetter;
        }

        /// <summary>
        /// Approximates the Unicode Case_Ignorable property: marks, format characters, modifier
        /// letters and symbols, and the apostrophe, period and colon word-break characters.
        /// </summary>
        private static bool IsCaseIgnorable(string s, int index)
        {
            switch (s[index])
            {
                case '\'':
                case '.':
                case ':':
                case '\u00B7':
                case '\u0387':
                case '\u2018':
                case '\u2019':
                case '\u2024':
                case '\u2027':
                case '\uFE13':
                case '\uFE52':
                case '\uFE55':
                case '\uFF07':
                case '\uFF0E':
                case '\uFF1A':
                    return true;
            }
            switch (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(s, index))
            {
                case System.Globalization.UnicodeCategory.NonSpacingMark:
                case System.Globalization.UnicodeCategory.EnclosingMark:
                case System.Globalization.UnicodeCategory.Format:
                case System.Globalization.UnicodeCategory.ModifierLetter:
                case System.Globalization.UnicodeCategory.ModifierSymbol:
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Returns a string representing the current object.
        /// </summary>
        /// <returns> A string representing the current object. </returns>
        [JSInternalFunction(Name = "toString")]
        public new string ToString()
        {
            return this.value;
        }

        /// <summary>
        /// Returns the calling string value converted to uppercase.
        /// </summary>
        /// <returns> A copy of this string with the characters converted to uppercase. </returns>
        [JSInternalFunction(Name = "toUpperCase", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToUpperCase(string thisObject)
        {
            return ApplyFullUppercaseMapping(thisObject, thisObject.ToUpperInvariant());
        }

        /// <summary>
        /// Applies the unconditional uppercase mappings of the Unicode special casing, which map
        /// a character to more than one character (e.g. U+00DF, sharp s, uppercases to "SS").
        /// </summary>
        /// <param name="original"> The string before uppercasing. </param>
        /// <param name="upper"> The uppercased string, using the simple case mappings (same
        /// length as <paramref name="original"/>). </param>
        /// <returns> The uppercased string. </returns>
        private static string ApplyFullUppercaseMapping(string original, string upper)
        {
            StringBuilder result = null;
            int copied = 0;
            for (int i = 0; i < original.Length; i++)
            {
                char c = original[i];
                if (c >= '\u00DF' && fullUppercaseMappings.TryGetValue(c, out var mapping))
                {
                    if (result == null)
                        result = new StringBuilder(original.Length + 8);
                    result.Append(upper, copied, i - copied);
                    result.Append(mapping);
                    copied = i + 1;
                }
            }
            if (result == null)
                return upper;
            result.Append(upper, copied, upper.Length - copied);
            return result.ToString();
        }

        // The unconditional mappings of the Unicode special casing (SpecialCasing.txt) that
        // uppercase a character to more than one character.
        private static readonly Dictionary<char, string> fullUppercaseMappings = new Dictionary<char, string>
        {
            { '\u00DF', "\u0053\u0053" },
            { '\u0149', "\u02BC\u004E" },
            { '\u01F0', "\u004A\u030C" },
            { '\u0390', "\u0399\u0308\u0301" },
            { '\u03B0', "\u03A5\u0308\u0301" },
            { '\u0587', "\u0535\u0552" },
            { '\u1E96', "\u0048\u0331" },
            { '\u1E97', "\u0054\u0308" },
            { '\u1E98', "\u0057\u030A" },
            { '\u1E99', "\u0059\u030A" },
            { '\u1E9A', "\u0041\u02BE" },
            { '\u1F50', "\u03A5\u0313" },
            { '\u1F52', "\u03A5\u0313\u0300" },
            { '\u1F54', "\u03A5\u0313\u0301" },
            { '\u1F56', "\u03A5\u0313\u0342" },
            { '\u1F80', "\u1F08\u0399" },
            { '\u1F81', "\u1F09\u0399" },
            { '\u1F82', "\u1F0A\u0399" },
            { '\u1F83', "\u1F0B\u0399" },
            { '\u1F84', "\u1F0C\u0399" },
            { '\u1F85', "\u1F0D\u0399" },
            { '\u1F86', "\u1F0E\u0399" },
            { '\u1F87', "\u1F0F\u0399" },
            { '\u1F88', "\u1F08\u0399" },
            { '\u1F89', "\u1F09\u0399" },
            { '\u1F8A', "\u1F0A\u0399" },
            { '\u1F8B', "\u1F0B\u0399" },
            { '\u1F8C', "\u1F0C\u0399" },
            { '\u1F8D', "\u1F0D\u0399" },
            { '\u1F8E', "\u1F0E\u0399" },
            { '\u1F8F', "\u1F0F\u0399" },
            { '\u1F90', "\u1F28\u0399" },
            { '\u1F91', "\u1F29\u0399" },
            { '\u1F92', "\u1F2A\u0399" },
            { '\u1F93', "\u1F2B\u0399" },
            { '\u1F94', "\u1F2C\u0399" },
            { '\u1F95', "\u1F2D\u0399" },
            { '\u1F96', "\u1F2E\u0399" },
            { '\u1F97', "\u1F2F\u0399" },
            { '\u1F98', "\u1F28\u0399" },
            { '\u1F99', "\u1F29\u0399" },
            { '\u1F9A', "\u1F2A\u0399" },
            { '\u1F9B', "\u1F2B\u0399" },
            { '\u1F9C', "\u1F2C\u0399" },
            { '\u1F9D', "\u1F2D\u0399" },
            { '\u1F9E', "\u1F2E\u0399" },
            { '\u1F9F', "\u1F2F\u0399" },
            { '\u1FA0', "\u1F68\u0399" },
            { '\u1FA1', "\u1F69\u0399" },
            { '\u1FA2', "\u1F6A\u0399" },
            { '\u1FA3', "\u1F6B\u0399" },
            { '\u1FA4', "\u1F6C\u0399" },
            { '\u1FA5', "\u1F6D\u0399" },
            { '\u1FA6', "\u1F6E\u0399" },
            { '\u1FA7', "\u1F6F\u0399" },
            { '\u1FA8', "\u1F68\u0399" },
            { '\u1FA9', "\u1F69\u0399" },
            { '\u1FAA', "\u1F6A\u0399" },
            { '\u1FAB', "\u1F6B\u0399" },
            { '\u1FAC', "\u1F6C\u0399" },
            { '\u1FAD', "\u1F6D\u0399" },
            { '\u1FAE', "\u1F6E\u0399" },
            { '\u1FAF', "\u1F6F\u0399" },
            { '\u1FB2', "\u1FBA\u0399" },
            { '\u1FB3', "\u0391\u0399" },
            { '\u1FB4', "\u0386\u0399" },
            { '\u1FB6', "\u0391\u0342" },
            { '\u1FB7', "\u0391\u0342\u0399" },
            { '\u1FBC', "\u0391\u0399" },
            { '\u1FC2', "\u1FCA\u0399" },
            { '\u1FC3', "\u0397\u0399" },
            { '\u1FC4', "\u0389\u0399" },
            { '\u1FC6', "\u0397\u0342" },
            { '\u1FC7', "\u0397\u0342\u0399" },
            { '\u1FCC', "\u0397\u0399" },
            { '\u1FD2', "\u0399\u0308\u0300" },
            { '\u1FD3', "\u0399\u0308\u0301" },
            { '\u1FD6', "\u0399\u0342" },
            { '\u1FD7', "\u0399\u0308\u0342" },
            { '\u1FE2', "\u03A5\u0308\u0300" },
            { '\u1FE3', "\u03A5\u0308\u0301" },
            { '\u1FE4', "\u03A1\u0313" },
            { '\u1FE6', "\u03A5\u0342" },
            { '\u1FE7', "\u03A5\u0308\u0342" },
            { '\u1FF2', "\u1FFA\u0399" },
            { '\u1FF3', "\u03A9\u0399" },
            { '\u1FF4', "\u038F\u0399" },
            { '\u1FF6', "\u03A9\u0342" },
            { '\u1FF7', "\u03A9\u0342\u0399" },
            { '\u1FFC', "\u03A9\u0399" },
            { '\uFB00', "\u0046\u0046" },
            { '\uFB01', "\u0046\u0049" },
            { '\uFB02', "\u0046\u004C" },
            { '\uFB03', "\u0046\u0046\u0049" },
            { '\uFB04', "\u0046\u0046\u004C" },
            { '\uFB05', "\u0053\u0054" },
            { '\uFB06', "\u0053\u0054" },
            { '\uFB13', "\u0544\u0546" },
            { '\uFB14', "\u0544\u0535" },
            { '\uFB15', "\u0544\u053B" },
            { '\uFB16', "\u054E\u0546" },
            { '\uFB17', "\u0544\u053D" },
        };

        private static char[] trimCharacters = new char[] {
            // Whitespace
            '\x09', '\x0B', '\x0C', '\x20', '\xA0', '\xFEFF',

            // Unicode space separator
            '\u1680', '\u2000', '\u2001',
            '\u2002', '\u2003', '\u2004', '\u2005',
            '\u2006', '\u2007', '\u2008', '\u2009',
            '\u200A', '\u202F', '\u205F', '\u3000', 

            // Line terminators
            '\x0A', '\x0D', '\u2028', '\u2029',
        };

        /// <summary>
        /// Trims whitespace from the beginning and end of the string.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "trim", Flags = JSFunctionFlags.HasThisObject)]
        public static string Trim(string thisObject)
        {
            return thisObject.Trim(trimCharacters);
        }

        /// <summary>
        /// Trims whitespace from the beginning of the string.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "trimStart", Flags = JSFunctionFlags.HasThisObject)]
        public static string TrimStart(string thisObject)
        {
            return thisObject.TrimStart(trimCharacters);
        }

        /// <summary>
        /// Trims whitespace from the beginning of the string.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "trimEnd", Flags = JSFunctionFlags.HasThisObject)]
        public static string TrimEnd(string thisObject)
        {
            return thisObject.TrimEnd(trimCharacters);
        }

        /// <summary>
        /// Trims whitespace from the beginning of the string.
        /// </summary>
        /// <returns></returns>
        public static string TrimLeft(string thisObject)
        {
            return thisObject.TrimStart(trimCharacters);
        }

        /// <summary>
        /// Trims whitespace from the beginning of the string.
        /// </summary>
        /// <returns></returns>
        public static string TrimRight(string thisObject)
        {
            return thisObject.TrimEnd(trimCharacters);
        }

        /// <summary>
        /// Returns the underlying primitive value of the current object.
        /// </summary>
        /// <returns> The underlying primitive value of the current object. </returns>
        [JSInternalFunction(Name = "valueOf")]
        public new string ValueOf()
        {
            return this.value;
        }



        //     ECMASCRIPT 6 FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Determines whether a string begins with the characters of another string.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="searchStringObj"> The characters to be searched for at the start of this string. </param>
        /// <param name="position"> The position at which to begin searching.  Defaults to zero. </param>
        /// <returns> <c>true</c> if this string starts with the given string, <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "startsWith", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool StartsWith(string thisObject, object searchStringObj, int position = 0)
        {
            if (IsRegExp(searchStringObj))
                throw new JavaScriptException(ErrorType.TypeError, "Substring argument must not be a regular expression.");
            string searchString = TypeConverter.ToString(searchStringObj);
            if (position == 0)
                return thisObject.StartsWith(searchString);
            position = Math.Min(Math.Max(0, position), thisObject.Length);
            if (position + searchString.Length > thisObject.Length)
                return false;
            return thisObject.Substring(position, searchString.Length) == searchString;
        }

        /// <summary>
        /// Determines whether a string ends with the characters of another string.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="searchStringObj"> The characters to be searched for at the end of this string. </param>
        /// <param name="position"> Search within the string as if the string were only this long.
        /// Defaults to the string's actual length. </param>
        /// <returns> <c>true</c> if this string ends with the given string, <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "endsWith", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool EndsWith(string thisObject, object searchStringObj, int position = int.MaxValue)
        {
            if (IsRegExp(searchStringObj))
                throw new JavaScriptException(ErrorType.TypeError, "Substring argument must not be a regular expression.");
            string searchString = TypeConverter.ToString(searchStringObj);
            if (position == int.MaxValue)
                return thisObject.EndsWith(searchString);
            position = Math.Min(Math.Max(0, position), thisObject.Length);
            if (searchString.Length > position)
                return false;
            return thisObject.Substring(position - searchString.Length, searchString.Length) == searchString;
        }

        /// <summary>
        /// Determines whether a string contains the characters of another string.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="searchString"> The characters to be searched for. </param>
        /// <param name="position"> The position at which to begin searching.  Defaults to zero. </param>
        /// <returns> <c>true</c> if this string contains the given string, <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "contains", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool Contains(string thisObject, string searchString, int position = 0)
        {
            position = Math.Min(Math.Max(0, position), thisObject.Length);
            return thisObject.IndexOf(searchString, position) >= 0;
        }

        /// <summary>
        /// Repeats this string a number of times and returns the result.
        /// </summary>
        /// <param name="engine"> The current ScriptEngine instance. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="count"> The number of times to repeat the string.  Must be zero or higher. </param>
        /// <returns> A repeated string. </returns>
        public static string Repeat(ScriptEngine engine, string thisObject, int count)
        {
            return RepeatJS(engine, thisObject, count);
        }

        /// <summary>
        /// Repeats this string a number of times and returns the result.
        /// </summary>
        /// <param name="engine"> The current ScriptEngine instance. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="count"> The number of times to repeat the string.  Must be zero or higher. </param>
        /// <returns> A repeated string. </returns>
        [JSInternalFunction(Name = "repeat", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        internal static string RepeatJS(ScriptEngine engine, string thisObject, double count)
        {
            count = ArrayInstance.ToIntegerOrInfinity(count);
            if (count < 0 || double.IsPositiveInfinity(count))
                throw new JavaScriptException(ErrorType.RangeError, "The count parameter is out of range.");
            if (thisObject.Length == 0 || count == 0)
                return string.Empty;
            if (count * thisObject.Length > int.MaxValue)
                throw new JavaScriptException(ErrorType.RangeError, "Invalid string length.");
            return RepeatCore(thisObject, (int)count);
        }

        private static string RepeatCore(string thisObject, int count)
        {
            var result = new StringBuilder(thisObject.Length * count);
            for (int i = 0; i < count; i ++)
                result.Append(thisObject);
            return result.ToString();
        }

        /// <summary>
        /// Returns an iterator that iterates over the code points of the string.
        /// </summary>
        /// <returns> An iterator for the string instance. </returns>
        public ObjectInstance GetIterator()
        {
            return new StringIterator(Engine.StringIteratorPrototype, this.value);
        }

        /// <summary>
        /// Returns an iterator that iterates over the code points of the string.
        /// </summary>
        /// <param name="engine"> The current ScriptEngine instance. </param>
        /// <param name="thisObject"> The value of 'this' (converted to a string). </param>
        /// <returns> An iterator for the string. </returns>
        [JSInternalFunction(Name = "@@iterator", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        internal static ObjectInstance GetIteratorJS(ScriptEngine engine, object thisObject)
        {
            if (thisObject == Null.Value || thisObject == Undefined.Value)
                throw new JavaScriptException(ErrorType.TypeError, "String.prototype[Symbol.iterator] called on null or undefined.");
            return new StringIterator(engine.StringIteratorPrototype, TypeConverter.ToString(thisObject));
        }



        //     JAVASCRIPT FUNCTIONS (HTML WRAPPER FUNCTIONS)
        //_________________________________________________________________________________________

        /// <summary>
        /// Wraps the string with an anchor tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="name"> The name of the anchor. </param>
        /// <returns> </returns>
        [JSInternalFunction(Name = "anchor", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Anchor(string thisObject, string name)
        {
            return string.Format(@"<a name=""{1}"">{0}</a>", thisObject, name.Replace("\"", "&quot;"));
        }

        /// <summary>
        /// Wraps the string with a big tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "big", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Big(string thisObject)
        {
            return string.Format("<big>{0}</big>", thisObject);
        }

        /// <summary>
        /// Wraps the string with a blink tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "blink", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Blink(string thisObject)
        {
            return string.Format("<blink>{0}</blink>", thisObject);
        }

        /// <summary>
        /// Wraps the string with a bold (b) tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "bold", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Bold(string thisObject)
        {
            return string.Format("<b>{0}</b>", thisObject);
        }

        /// <summary>
        /// Wraps the string with a tt tag.
        /// </summary>
        /// <returns></returns>
        [JSInternalFunction(Name = "fixed", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Fixed(string thisObject)
        {
            return string.Format("<tt>{0}</tt>", thisObject);
        }

        /// <summary>
        /// Wraps the string with a font tag that specifies the given color.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="colorValue"> The color value or name. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "fontcolor", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string FontColor(string thisObject, string colorValue)
        {
            return string.Format(@"<font color=""{1}"">{0}</font>", thisObject, colorValue.Replace("\"", "&quot;"));
        }

        /// <summary>
        /// Wraps the string with a font tag that specifies the given font size.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="size"> The font size, specified as an integer. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "fontsize", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string FontSize(string thisObject, string size)
        {
            return string.Format(@"<font size=""{1}"">{0}</font>", thisObject, size.Replace("\"", "&quot;"));
        }

        /// <summary>
        /// Wraps the string with a italics (i) tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "italics", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Italics(string thisObject)
        {
            return string.Format("<i>{0}</i>", thisObject);
        }

        /// <summary>
        /// Wraps the string with a hyperlink.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="href"> The hyperlink URL. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "link", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Link(string thisObject, string href)
        {
            return string.Format(@"<a href=""{1}"">{0}</a>", thisObject, href.Replace("\"", "&quot;"));
        }

        /// <summary>
        /// Wraps the string in a <c>small</c> tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "small", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Small(string thisObject)
        {
            return string.Format("<small>{0}</small>", thisObject);
        }

        /// <summary>
        /// Wraps the string in a <c>strike</c> tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "strike", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Strike(string thisObject)
        {
            return string.Format("<strike>{0}</strike>", thisObject);
        }

        /// <summary>
        /// Wraps the string in a <c>sub</c> tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "sub", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Sub(string thisObject)
        {
            return string.Format("<sub>{0}</sub>", thisObject);
        }

        /// <summary>
        /// Wraps the string in a <c>sup</c> tag.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns></returns>
        [JSInternalFunction(Name = "sup", Flags = JSFunctionFlags.HasThisObject, NonStandard = true)]
        public static string Sup(string thisObject)
        {
            return string.Format("<sup>{0}</sup>", thisObject);
        }



        //     HELPER METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns the character (UTF-16 code unit) at the given index.  A negative index counts
        /// back from the end of the string.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="index"> The index of the character. </param>
        /// <returns> A string containing the character, or <c>undefined</c> if the index is out
        /// of range. </returns>
        [JSInternalFunction(Name = "at", Flags = JSFunctionFlags.HasThisObject)]
        public static object At(string thisObject, object index)
        {
            double relativeIndex = ArrayInstance.ToIntegerOrInfinity(index);
            double k = relativeIndex >= 0 ? relativeIndex : thisObject.Length + relativeIndex;
            if (k < 0 || k >= thisObject.Length)
                return Undefined.Value;
            return thisObject[(int)k].ToString();
        }

        /// <summary>
        /// Pads the start of the string with another string until it reaches the given length.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="maxLength"> The length of the resulting string. </param>
        /// <param name="fillString"> The string to pad with.  Defaults to a space. </param>
        /// <returns> The padded string. </returns>
        [JSInternalFunction(Name = "padStart", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static string PadStart(string thisObject, object maxLength, object fillString = null)
        {
            return Pad(thisObject, maxLength, fillString, atStart: true);
        }

        /// <summary>
        /// Pads the end of the string with another string until it reaches the given length.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="maxLength"> The length of the resulting string. </param>
        /// <param name="fillString"> The string to pad with.  Defaults to a space. </param>
        /// <returns> The padded string. </returns>
        [JSInternalFunction(Name = "padEnd", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static string PadEnd(string thisObject, object maxLength, object fillString = null)
        {
            return Pad(thisObject, maxLength, fillString, atStart: false);
        }

        /// <summary>
        /// Implements the StringPad abstract operation.
        /// </summary>
        private static string Pad(string thisObject, object maxLength, object fillString, bool atStart)
        {
            double intMaxLength = ArrayInstance.ToLength(maxLength);
            if (intMaxLength <= thisObject.Length)
                return thisObject;
            string filler = fillString == null || fillString == Undefined.Value ? " " : TypeConverter.ToString(fillString);
            if (filler.Length == 0)
                return thisObject;
            if (intMaxLength > MaxStringLength)
                throw new JavaScriptException(ErrorType.RangeError, "Invalid string length.");
            int fillLength = (int)intMaxLength - thisObject.Length;
            var result = new StringBuilder((int)intMaxLength);
            if (!atStart)
                result.Append(thisObject);
            while (fillLength > 0)
            {
                int count = Math.Min(fillLength, filler.Length);
                result.Append(filler, 0, count);
                fillLength -= count;
            }
            if (atStart)
                result.Append(thisObject);
            return result.ToString();
        }

        /// <summary>
        /// The maximum length of a string.
        /// </summary>
        private const int MaxStringLength = 0x3FFFFFDF;

        /// <summary>
        /// Returns a copy of this string with all matches of a string or global regular
        /// expression replaced.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="searchValue"> The text or global regular expression to search for. </param>
        /// <param name="replaceValue"> The replacement text (which may contain $ patterns) or a
        /// function that returns the replacement text. </param>
        /// <returns> A copy of this string with text replaced. </returns>
        [JSInternalFunction(Name = "replaceAll", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object ReplaceAll(ScriptEngine engine, object thisObject, object searchValue, object replaceValue)
        {
            if (thisObject == Null.Value || thisObject == Undefined.Value)
                throw new JavaScriptException(ErrorType.TypeError, "String.prototype.replaceAll called on null or undefined.");
            if (searchValue is ObjectInstance)
            {
                if (IsRegExp(searchValue))
                {
                    var flags = ((ObjectInstance)searchValue)["flags"];
                    if (flags == Null.Value || flags == Undefined.Value)
                        throw new JavaScriptException(ErrorType.TypeError, "The flags of the regular expression are null or undefined.");
                    if (TypeConverter.ToString(flags).IndexOf('g') < 0)
                        throw new JavaScriptException(ErrorType.TypeError, "replaceAll must be called with a global regular expression.");
                }
                var replacer = TypeConverter.ToObject(engine, searchValue)[Symbol.Replace];
                if (replacer != Undefined.Value && replacer != Null.Value)
                {
                    if (replacer is FunctionInstance replaceFunction)
                        return replaceFunction.CallLateBound(searchValue, thisObject, replaceValue);
                    throw new JavaScriptException(ErrorType.TypeError, "Symbol.replace value is not a function.");
                }
            }

            string input = TypeConverter.ToString(thisObject);
            string searchString = TypeConverter.ToString(searchValue);
            var replaceFunctionValue = replaceValue as FunctionInstance;
            string replaceText = replaceFunctionValue == null ? TypeConverter.ToString(replaceValue) : null;

            // Find all the matches first.
            var positions = new List<int>();
            int advanceBy = Math.Max(1, searchString.Length);
            int position = StringIndexOf(input, searchString, 0);
            while (position >= 0)
            {
                positions.Add(position);
                position = StringIndexOf(input, searchString, position + advanceBy);
            }

            int endOfLastMatch = 0;
            var result = new StringBuilder();
            foreach (int p in positions)
            {
                result.Append(input, endOfLastMatch, p - endOfLastMatch);
                if (replaceFunctionValue != null)
                    result.Append(TypeConverter.ToString(replaceFunctionValue.CallFromNative("replaceAll", Undefined.Value, searchString, p, input)));
                else
                    AppendSubstitution(result, searchString, input, p, replaceText);
                endOfLastMatch = p + searchString.Length;
            }
            if (endOfLastMatch < input.Length)
                result.Append(input, endOfLastMatch, input.Length - endOfLastMatch);
            return result.ToString();
        }

        /// <summary>
        /// Implements the StringIndexOf abstract operation.
        /// </summary>
        private static int StringIndexOf(string input, string searchValue, int fromIndex)
        {
            if (fromIndex > input.Length)
                return -1;
            return input.IndexOf(searchValue, fromIndex, StringComparison.Ordinal);
        }

        /// <summary>
        /// Implements the GetSubstitution abstract operation for a string pattern (no captures):
        /// appends the replacement text with $$, $&amp;, $` and $' expanded.
        /// </summary>
        /// <param name="result"> The string builder to append to. </param>
        /// <param name="matched"> The matched text. </param>
        /// <param name="input"> The string that was searched. </param>
        /// <param name="position"> The position of the match. </param>
        /// <param name="replaceText"> The replacement template. </param>
        private static void AppendSubstitution(StringBuilder result, string matched, string input, int position, string replaceText)
        {
            int dollar = replaceText.IndexOf('$');
            if (dollar < 0)
            {
                result.Append(replaceText);
                return;
            }
            result.Append(replaceText, 0, dollar);
            for (int i = dollar; i < replaceText.Length; i++)
            {
                char c = replaceText[i];
                if (c == '$' && i + 1 < replaceText.Length)
                {
                    char next = replaceText[i + 1];
                    if (next == '$')
                    {
                        result.Append('$');
                        i++;
                        continue;
                    }
                    if (next == '&')
                    {
                        result.Append(matched);
                        i++;
                        continue;
                    }
                    if (next == '`')
                    {
                        result.Append(input, 0, position);
                        i++;
                        continue;
                    }
                    if (next == '\'')
                    {
                        int tailPosition = Math.Min(position + matched.Length, input.Length);
                        result.Append(input, tailPosition, input.Length - tailPosition);
                        i++;
                        continue;
                    }
                }
                result.Append(c);
            }
        }

        /// <summary>
        /// Determines whether the string contains no lone surrogates.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns> <c>true</c> if the string is well-formed UTF-16. </returns>
        [JSInternalFunction(Name = "isWellFormed", Flags = JSFunctionFlags.HasThisObject)]
        public static bool IsWellFormed(string thisObject)
        {
            return FindLoneSurrogate(thisObject, 0) < 0;
        }

        /// <summary>
        /// Returns a copy of the string with each lone surrogate replaced with U+FFFD.
        /// </summary>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <returns> A well-formed string. </returns>
        [JSInternalFunction(Name = "toWellFormed", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToWellFormed(string thisObject)
        {
            int index = FindLoneSurrogate(thisObject, 0);
            if (index < 0)
                return thisObject;
            var chars = thisObject.ToCharArray();
            while (index >= 0)
            {
                chars[index] = '�';
                index = FindLoneSurrogate(thisObject, index + 1);
            }
            return new string(chars);
        }

        /// <summary>
        /// Finds the next lone surrogate in a string.
        /// </summary>
        /// <returns> The index of the lone surrogate, or <c>-1</c>. </returns>
        private static int FindLoneSurrogate(string value, int startIndex)
        {
            for (int i = startIndex; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                        i++;
                    else
                        return i;
                }
                else if (char.IsLowSurrogate(c))
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Returns an iterator of all the matches of a global regular expression.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The string that is being operated on. </param>
        /// <param name="regexp"> A global regular expression, or a value that is converted to one. </param>
        /// <returns> An iterator of match arrays. </returns>
        [JSInternalFunction(Name = "matchAll", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object MatchAll(ScriptEngine engine, object thisObject, object regexp)
        {
            if (thisObject == Null.Value || thisObject == Undefined.Value)
                throw new JavaScriptException(ErrorType.TypeError, "String.prototype.matchAll called on null or undefined.");
            if (regexp is ObjectInstance)
            {
                if (IsRegExp(regexp))
                {
                    var flags = ((ObjectInstance)regexp)["flags"];
                    if (flags == Null.Value || flags == Undefined.Value)
                        throw new JavaScriptException(ErrorType.TypeError, "The flags of the regular expression are null or undefined.");
                    if (TypeConverter.ToString(flags).IndexOf('g') < 0)
                        throw new JavaScriptException(ErrorType.TypeError, "matchAll must be called with a global regular expression.");
                }
                var matcher = TypeConverter.ToObject(engine, regexp)[Symbol.MatchAll];
                if (matcher != Undefined.Value && matcher != Null.Value)
                {
                    if (matcher is FunctionInstance matcherFunction)
                        return matcherFunction.CallLateBound(regexp, thisObject);
                    throw new JavaScriptException(ErrorType.TypeError, "Symbol.matchAll value is not a function.");
                }
            }
            string input = TypeConverter.ToString(thisObject);
            var rx = engine.RegExp.Construct(regexp == Undefined.Value ? "" : TypeConverter.ToString(regexp), "g");
            var method = rx[Symbol.MatchAll] as FunctionInstance;
            if (method == null)
                throw new JavaScriptException(ErrorType.TypeError, "Symbol.matchAll value is not a function.");
            return method.CallLateBound(rx, input);
        }

        /// <summary>
        /// Determines if the given object can be considered a RegExp-like object.
        /// </summary>
        /// <param name="o"> The object instance to check. </param>
        /// <returns> <c>true</c> if the object instance has [Symbol.match] value that is truthy;
        /// <c>false</c> otherwise. </returns>
        private static bool IsRegExp(object o)
        {
            if (o is ObjectInstance objectInstance)
            {
                // Get the [Symbol.match] property value.
                var match = objectInstance[Symbol.Match];
                if (match != Undefined.Value)
                    return TypeConverter.ToBoolean(match);
                return o is RegExpInstance;
            }
            else
                return false;
        }
    }
}
