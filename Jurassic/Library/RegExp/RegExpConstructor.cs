using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the built-in javascript RegExp object.
    /// </summary>
    public partial class RegExpConstructor : ClrStubFunction
    {
        private string lastInput;

        // The value of RegExp.input, which can be set.
        private string inputValue;

        // Indicates whether the deprecated properties were invalidated by a match of a regular
        // expression whose legacy features are disabled.
        private bool legacyPropertiesInvalid;
        private System.Text.RegularExpressions.Match lastMatch;
        private int lastGroupCount;


        /// <summary>
        /// The constructor takes the prototype of the new object from new.target itself.
        /// </summary>
        internal override bool ConstructorUsesNewTarget
        {
            get { return true; }
        }



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new RegExp object.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal RegExpConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__CallImpl)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "RegExp", 2, RegExpInstance.CreatePrototype(Engine, this));
            AddDeprecatedProperties(properties);
            properties.Add(CreateSpeciesProperty(Engine));
            InitializeProperties(properties);
        }


        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// A reference to the constructor function that is used to create derived objects.
        /// The script-visible get [Symbol.species] accessor returns the this value, whatever it is.
        /// </summary>
        public FunctionInstance Species
        {
            get { return this; }
        }



        //     DEPRECATED PROPERTIES
        //_________________________________________________________________________________________

        // Deprecated properties:
        // $1, ..., $9          Parenthesized substring matches, if any.
        // input ($_)           The string against which a regular expression is matched.
        // lastMatch ($&)       The last matched characters.
        // lastParen ($+)       The last parenthesized substring match, if any.
        // leftContext ($`)     The substring preceding the most recent match.
        // rightContext ($')    The substring following the most recent match.

        /// <summary>
        /// Adds the deprecated RegExp properties to the given list.
        /// </summary>
        /// <param name="properties"> The list to add to. </param>
        private void AddDeprecatedProperties(List<PropertyNameAndValue> properties)
        {
            // Set the deprecated properties to their default values.
            this.AddDeprecatedProperty(properties, "$1", GetGroup1Adapter);
            this.AddDeprecatedProperty(properties, "$2", GetGroup2Adapter);
            this.AddDeprecatedProperty(properties, "$3", GetGroup3Adapter);
            this.AddDeprecatedProperty(properties, "$4", GetGroup4Adapter);
            this.AddDeprecatedProperty(properties, "$5", GetGroup5Adapter);
            this.AddDeprecatedProperty(properties, "$6", GetGroup6Adapter);
            this.AddDeprecatedProperty(properties, "$7", GetGroup7Adapter);
            this.AddDeprecatedProperty(properties, "$8", GetGroup8Adapter);
            this.AddDeprecatedProperty(properties, "$9", GetGroup9Adapter);
            this.AddDeprecatedProperty(properties, "input", GetInputAdapter, SetInputAdapter);
            this.AddDeprecatedProperty(properties, "$_", GetInputAdapter, SetInputAdapter);
            this.AddDeprecatedProperty(properties, "lastMatch", GetLastMatchAdapter);
            this.AddDeprecatedProperty(properties, "$&", GetLastMatchAdapter);
            this.AddDeprecatedProperty(properties, "lastParen", GetLastParenAdapter);
            this.AddDeprecatedProperty(properties, "$+", GetLastParenAdapter);
            this.AddDeprecatedProperty(properties, "leftContext", GetLeftContextAdapter);
            this.AddDeprecatedProperty(properties, "$`", GetLeftContextAdapter);
            this.AddDeprecatedProperty(properties, "rightContext", GetRightContextAdapter);
            this.AddDeprecatedProperty(properties, "$'", GetRightContextAdapter);
        }

        /// <summary>
        /// Initializes a single deprecated property.
        /// </summary>
        /// <param name="properties"> The list to add to. </param>
        /// <param name="propertyName"> The name of the property. </param>
        /// <param name="getter"> The property getter. </param>
        /// <param name="setter"> The property setter, or <c>null</c>. </param>
        private void AddDeprecatedProperty(List<PropertyNameAndValue> properties, string propertyName, Func<ScriptEngine, object, object[], object> getter,
            Func<ScriptEngine, object, object[], object> setter = null)
        {
            // GetLegacyRegExpStaticProperty: the receiver must be the RegExp constructor itself,
            // and the values must not have been invalidated by a match of a subclass instance.
            var getterFunction = new ClrStubFunction(this.Engine.Function.InstancePrototype, (engine, thisObj, args) =>
            {
                if (thisObj != this)
                    throw new JavaScriptException(ErrorType.TypeError, $"RegExp.{propertyName} can only be read from the RegExp constructor.");
                if (this.legacyPropertiesInvalid && (setter == null || this.inputValue == null))
                    throw new JavaScriptException(ErrorType.TypeError, $"RegExp.{propertyName} is not available after a match of a RegExp subclass.");
                return getter(engine, thisObj, args);
            });
            ClrStubFunction setterFunction = null;
            if (setter != null)
            {
                setterFunction = new ClrStubFunction(this.Engine.Function.InstancePrototype, (engine, thisObj, args) =>
                {
                    if (thisObj != this)
                        throw new JavaScriptException(ErrorType.TypeError, $"RegExp.{propertyName} can only be set on the RegExp constructor.");
                    return setter(engine, thisObj, args);
                });
            }
            properties.Add(new PropertyNameAndValue(propertyName, new PropertyDescriptor(new PropertyAccessorValue(getterFunction, setterFunction), PropertyAttributes.Configurable)));
        }

        /// <summary>
        /// Sets the deprecated RegExp properties.
        /// </summary>
        /// <param name="input"> The string against which a regular expression is matched. </param>
        /// <param name="match"> The regular expression match to base the properties on. </param>
        /// <param name="groupCount"> The number of capturing groups of the regular expression
        /// (the .NET pattern can have more groups). </param>
        internal void SetDeprecatedProperties(string input, System.Text.RegularExpressions.Match match, int groupCount)
        {
            this.legacyPropertiesInvalid = false;
            this.inputValue = input;
            this.lastInput = input;
            this.lastMatch = match;
            this.lastGroupCount = groupCount;
        }

        /// <summary>
        /// Gets the value of a capturing group of the last match, or an empty string.
        /// </summary>
        /// <param name="number"> The group number. </param>
        private string GetLastGroupValue(int number)
        {
            if (this.lastMatch == null || number > this.lastGroupCount)
                return string.Empty;
            return this.lastMatch.Groups[number].Value;
        }

        /// <summary>
        /// Gets the value of RegExp.input and RegExp.$_.
        /// </summary>
        /// <returns> The value of RegExp.input and RegExp.$_. </returns>
        public string GetInput()
        {
            return this.inputValue ?? string.Empty;
        }

        /// <summary>
        /// Adapter for GetInput().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetInputAdapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetInput();
        }

        /// <summary>
        /// Sets the value of RegExp.input and RegExp.$_.
        /// </summary>
        private object SetInputAdapter(ScriptEngine engine, object thisObj, object[] args)
        {
            this.inputValue = TypeConverter.ToString(args.Length > 0 ? args[0] : Undefined.Value);
            return Undefined.Value;
        }

        /// <summary>
        /// Invalidates the deprecated RegExp properties after a match of a regular expression
        /// whose legacy features are disabled (InvalidateLegacyRegExpStaticProperties): reading
        /// them throws a TypeError until the next match of a RegExp instance.
        /// </summary>
        internal void InvalidateDeprecatedProperties()
        {
            this.legacyPropertiesInvalid = true;
            this.inputValue = null;
            this.lastInput = null;
            this.lastMatch = null;
        }

        /// <summary>
        /// Gets the value of RegExp.$1.
        /// </summary>
        /// <returns> The value of RegExp.$1. </returns>
        public string GetGroup1()
        {
            return GetLastGroupValue(1);
        }

        /// <summary>
        /// Adapter for GetGroup1().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup1Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup1();
        }

        /// <summary>
        /// Gets the value of RegExp.$2.
        /// </summary>
        /// <returns> The value of RegExp.$2. </returns>
        public string GetGroup2()
        {
            return GetLastGroupValue(2);
        }

        /// <summary>
        /// Adapter for GetGroup2().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup2Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup2();
        }

        /// <summary>
        /// Gets the value of RegExp.$3.
        /// </summary>
        /// <returns> The value of RegExp.$3. </returns>
        public string GetGroup3()
        {
            return GetLastGroupValue(3);
        }

        /// <summary>
        /// Adapter for GetGroup3().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup3Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup3();
        }

        /// <summary>
        /// Gets the value of RegExp.$4.
        /// </summary>
        /// <returns> The value of RegExp.$4. </returns>
        public string GetGroup4()
        {
            return GetLastGroupValue(4);
        }

        /// <summary>
        /// Adapter for GetGroup4().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup4Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup4();
        }

        /// <summary>
        /// Gets the value of RegExp.$5.
        /// </summary>
        /// <returns> The value of RegExp.$5. </returns>
        public string GetGroup5()
        {
            return GetLastGroupValue(5);
        }

        /// <summary>
        /// Adapter for GetGroup5().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup5Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup5();
        }

        /// <summary>
        /// Gets the value of RegExp.$6.
        /// </summary>
        /// <returns> The value of RegExp.$6. </returns>
        public string GetGroup6()
        {
            return GetLastGroupValue(6);
        }

        /// <summary>
        /// Adapter for GetGroup6().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup6Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup6();
        }

        /// <summary>
        /// Gets the value of RegExp.$7.
        /// </summary>
        /// <returns> The value of RegExp.$7. </returns>
        public string GetGroup7()
        {
            return GetLastGroupValue(7);
        }

        /// <summary>
        /// Adapter for GetGroup7().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup7Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup7();
        }

        /// <summary>
        /// Gets the value of RegExp.$8.
        /// </summary>
        /// <returns> The value of RegExp.$8. </returns>
        public string GetGroup8()
        {
            return GetLastGroupValue(8);
        }

        /// <summary>
        /// Adapter for GetGroup8().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup8Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup8();
        }

        /// <summary>
        /// Gets the value of RegExp.$9.
        /// </summary>
        /// <returns> The value of RegExp.$9. </returns>
        public string GetGroup9()
        {
            return GetLastGroupValue(9);
        }

        /// <summary>
        /// Adapter for GetGroup9().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetGroup9Adapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetGroup9();
        }

        /// <summary>
        /// Gets the value of RegExp.lastMatch and RegExp.$&amp;.
        /// </summary>
        /// <returns> The value of RegExp.lastMatch and RegExp.$&amp;. </returns>
        public string GetLastMatch()
        {
            if (this.lastMatch == null)
                return string.Empty;
            return this.lastMatch.Value;
        }

        /// <summary>
        /// Adapter for GetLastMatch().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetLastMatchAdapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetLastMatch();
        }

        /// <summary>
        /// Gets the value of RegExp.lastParen and RegExp.$+.
        /// </summary>
        /// <returns> The value of RegExp.lastParen and RegExp.$+. </returns>
        public string GetLastParen()
        {
            if (this.lastMatch == null)
                return string.Empty;
            return this.lastGroupCount > 0 ? GetLastGroupValue(this.lastGroupCount) : string.Empty;
        }

        /// <summary>
        /// Adapter for GetLastParen().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetLastParenAdapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetLastParen();
        }

        /// <summary>
        /// Gets the value of RegExp.leftContext and RegExp.$`.
        /// </summary>
        /// <returns> The value of RegExp.leftContext and RegExp.$`. </returns>
        public string GetLeftContext()
        {
            if (this.lastMatch == null)
                return string.Empty;
            return this.lastInput.Substring(0, this.lastMatch.Index);
        }

        /// <summary>
        /// Adapter for GetLeftContext().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetLeftContextAdapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetLeftContext();
        }

        /// <summary>
        /// Gets the value of RegExp.rightContext and RegExp.$'.
        /// </summary>
        /// <returns> The value of RegExp.rightContext and RegExp.$'. </returns>
        public string GetRightContext()
        {
            if (this.lastMatch == null)
                return string.Empty;
            return this.lastInput.Substring(this.lastMatch.Index + this.lastMatch.Length);
        }

        /// <summary>
        /// Adapter for GetRightContext().
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object GetRightContextAdapter(ScriptEngine engine, object thisObj, object[] args)
        {
            return GetRightContext();
        }




        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the RegExp object is invoked like a function e.g. RegExp('abc', 'g') or
        /// RegExp(/abc/).  If a string is passed as the first parameter it creates a new regular
        /// expression instance.  Otherwise, if a regular expression is passed it returns the given
        /// regular expression verbatim.
        /// </summary>
        /// <param name="patternOrRegExp"> A regular expression pattern or a regular expression. </param>
        /// <param name="flags"> The flags, any of "dgimsuy" (for example "gi"). </param>
        public ObjectInstance Call(object patternOrRegExp, string flags = null)
        {
            return CallImpl(patternOrRegExp, (object)flags ?? Undefined.Value);
        }

        /// <summary>
        /// Implements RegExp(pattern, flags) called as a function.
        /// </summary>
        [JSCallFunction]
        private ObjectInstance CallImpl(object patternOrRegExp, object flags)
        {
            if (flags == Undefined.Value && IsRegExp(patternOrRegExp) &&
                ((ObjectInstance)patternOrRegExp)["constructor"] == this)
                return (ObjectInstance)patternOrRegExp;
            return Construct(this, patternOrRegExp, flags);
        }

        /// <summary>
        /// Called when the new keyword is used on the RegExp object e.g. new RegExp(/abc/).
        /// Creates a new regular expression instance.
        /// </summary>
        /// <param name="patternOrRegExp"> The regular expression pattern, or a regular expression
        /// to clone. </param>
        /// <param name="flags"> The flags, any of "dgimsuy" (for example "gi"). </param>
        public RegExpInstance Construct(object patternOrRegExp, string flags = null)
        {
            return Construct(this, patternOrRegExp, (object)flags ?? Undefined.Value);
        }

        /// <summary>
        /// Called when the new keyword is used on the RegExp object e.g. new RegExp(/abc/).
        /// Creates a new regular expression instance.
        /// </summary>
        /// <param name="newTarget"> The value of the new.target expression. </param>
        /// <param name="patternOrRegExp"> The regular expression pattern, or a regular expression
        /// to clone. </param>
        /// <param name="flags"> The flags (undefined to copy them from a regular expression). </param>
        [JSConstructorFunction]
        private RegExpInstance Construct(FunctionInstance newTarget, object patternOrRegExp, object flags)
        {
            bool patternIsRegExp = IsRegExp(patternOrRegExp);
            var prototype = (newTarget["prototype"] as ObjectInstance) ?? this.InstancePrototype;
            RegExpInstance result;
            if (patternOrRegExp is RegExpInstance regExp)
            {
                // new RegExp(regExp) copies the matcher; new RegExp(regExp, flags) recompiles it.
                if (flags == Undefined.Value)
                    result = new RegExpInstance(prototype, regExp);
                else
                    result = RegExpInstance.Create(prototype, regExp.OriginalSource, flags);
            }
            else if (patternIsRegExp)
            {
                // new RegExp(regExp-like, flags)
                var regExpLike = (ObjectInstance)patternOrRegExp;
                var pattern = regExpLike["source"];
                if (flags == Undefined.Value)
                    flags = regExpLike["flags"];
                result = RegExpInstance.Create(prototype, pattern, flags);
            }
            else
                result = RegExpInstance.Create(prototype, patternOrRegExp, flags);

            // The legacy features (RegExp.$1 etc. and compile) are disabled for subclasses.
            result.LegacyFeaturesEnabled = newTarget == this;
            return result;
        }

        /// <summary>
        /// Escapes the characters of a string that have a meaning in a regular expression
        /// (RegExp.escape, ES2025).
        /// </summary>
        /// <param name="value"> The string to escape. </param>
        /// <returns> A string that matches the given string when used as a pattern. </returns>
        [JSInternalFunction(Name = "escape")]
        public static string Escape(object value)
        {
            if (!(value is string || value is ConcatenatedString))
                throw new JavaScriptException(ErrorType.TypeError, "RegExp.escape requires a string.");
            string input = TypeConverter.ToString(value);
            var result = new System.Text.StringBuilder(input.Length * 2);
            for (int i = 0; i < input.Length; i++)
            {
                int c = input[i];
                if (char.IsHighSurrogate(input[i]) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]))
                {
                    result.Append(input, i, 2);
                    i++;
                    continue;
                }

                // An initial digit or ASCII letter is escaped, so that the result can follow
                // \0, \1 or \c.
                if (result.Length == 0 && ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')))
                {
                    result.Append("\\x").Append(c.ToString("x2"));
                    continue;
                }
                if ("^$\\.*+?()[]{}|/".IndexOf((char)c) >= 0)
                {
                    result.Append('\\').Append((char)c);
                    continue;
                }
                switch (c)
                {
                    case '\t': result.Append("\\t"); continue;
                    case '\n': result.Append("\\n"); continue;
                    case '\v': result.Append("\\v"); continue;
                    case '\f': result.Append("\\f"); continue;
                    case '\r': result.Append("\\r"); continue;
                }
                if (",-=<>#&!%:;@~'`\"".IndexOf((char)c) >= 0 || c == 0xFEFF || c == 0x2028 || c == 0x2029 ||
                    char.GetUnicodeCategory((char)c) == System.Globalization.UnicodeCategory.SpaceSeparator ||
                    char.IsSurrogate((char)c))
                {
                    if (c <= 0xFF)
                        result.Append("\\x").Append(c.ToString("x2"));
                    else
                        result.Append("\\u").Append(c.ToString("x4"));
                    continue;
                }
                result.Append((char)c);
            }
            return result.ToString();
        }

        /// <summary>
        /// Implements the IsRegExp abstract operation.
        /// </summary>
        /// <param name="value"> The value to check. </param>
        /// <returns> <c>true</c> if the value is an object that should be treated as a regular
        /// expression. </returns>
        internal static bool IsRegExp(object value)
        {
            if (!(value is ObjectInstance obj))
                return false;
            var matcher = obj[Symbol.Match];
            if (matcher != Undefined.Value)
                return TypeConverter.ToBoolean(matcher);
            return obj is RegExpInstance;
        }



        //     .NET HELPERS
        //_________________________________________________________________________________________

        /// <summary>
        /// The built-in RegExp.prototype.exec function. RegExp methods call the matcher directly
        /// if exec has not been replaced.
        /// </summary>
        internal FunctionInstance BuiltinExec { get; set; }
    }
}
