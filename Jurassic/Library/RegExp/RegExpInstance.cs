using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an instance of the RegExp object.
    /// </summary>
    /// <remarks>
    /// The JavaScript pattern is translated to a .NET regular expression by
    /// <see cref="RegExpTranslator"/>.
    /// </remarks>
    public partial class RegExpInstance : ObjectInstance
    {
        private Regex value;
        private string originalSource;
        private RegExpFlags flags;
        private string flagsString;
        private int groupCount;
        private string[] groupNames;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new regular expression instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="pattern"> The regular expression pattern. </param>
        /// <param name="flags"> The flags, any of "dgimsuy" (for example "gi"). </param>
        internal RegExpInstance(ObjectInstance prototype, string pattern, string flags = null)
            : this(prototype)
        {
            if (pattern == null)
                throw new ArgumentNullException(nameof(pattern));
            Initialize(pattern, flags ?? string.Empty);
        }

        /// <summary>
        /// Creates a new regular expression instance with no pattern yet (RegExpAlloc).
        /// <see cref="Initialize"/> must be called next.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        private RegExpInstance(ObjectInstance prototype)
            : base(prototype)
        {
            InitializeProperties(new PropertyNameAndValue[]
                {
                    new PropertyNameAndValue("lastIndex", 0, PropertyAttributes.Writable),
                });
        }

        /// <summary>
        /// Creates a new regular expression instance by copying the pattern and flags from another
        /// RegExp instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="existingInstance"> The instance to copy the pattern and flags from. </param>
        internal RegExpInstance(ObjectInstance prototype, RegExpInstance existingInstance)
            : this(prototype)
        {
            if (existingInstance == null)
                throw new ArgumentNullException(nameof(existingInstance));
            CopyFrom(existingInstance);
        }

        /// <summary>
        /// Implements RegExpAlloc and RegExpInitialize: creates a regular expression instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="pattern"> The pattern (undefined is the empty pattern). </param>
        /// <param name="flags"> The flags (undefined is no flags). </param>
        /// <returns> A new regular expression instance. </returns>
        internal static RegExpInstance Create(ObjectInstance prototype, object pattern, object flags)
        {
            var result = new RegExpInstance(prototype);
            result.Initialize(pattern, flags);
            return result;
        }

        /// <summary>
        /// Implements RegExpInitialize: sets the pattern and flags, and sets lastIndex to 0.
        /// </summary>
        private void Initialize(object pattern, object flags)
        {
            string patternString = pattern == Undefined.Value ? string.Empty : TypeConverter.ToString(pattern);
            string flagsString = flags == Undefined.Value ? string.Empty : TypeConverter.ToString(flags);
            Initialize(patternString, flagsString);
            SetPropertyValue("lastIndex", 0, this, throwOnError: true);
        }

        /// <summary>
        /// Parses and translates the pattern and flags.
        /// </summary>
        private void Initialize(string pattern, string flagsString)
        {
            RegExpFlags parsedFlags;
            RegExpTranslator.Result translation;
            try
            {
                parsedFlags = RegExpFlags.Parse(flagsString);
                translation = RegExpTranslator.Translate(pattern, parsedFlags);
            }
            catch (RegExpSyntaxException ex)
            {
                throw new JavaScriptException(ErrorType.SyntaxError, ex.Message);
            }

            // Case-insensitive matching is done by the translation (.NET's case equivalences
            // differ from JavaScript's).
            var options = RegexOptions.CultureInvariant;
            try
            {
                this.value = new Regex(translation.Pattern, options, this.Engine.RegexTimeout);
            }
            catch (ArgumentException ex)
            {
                // Wrap the exception so that it can be caught within javascript code.
                throw new JavaScriptException(ErrorType.SyntaxError, $"Invalid regular expression: /{pattern}/: {ex.Message}");
            }
            this.originalSource = pattern;
            this.flags = parsedFlags;
            this.flagsString = parsedFlags.ToString();
            this.groupCount = translation.GroupCount;
            this.groupNames = translation.GroupNames;
        }

        private void CopyFrom(RegExpInstance other)
        {
            this.value = other.value;
            this.originalSource = other.originalSource;
            this.flags = other.flags;
            this.flagsString = other.flagsString;
            this.groupCount = other.groupCount;
            this.groupNames = other.groupNames;
        }

        /// <summary>
        /// Creates the RegExp prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, RegExpConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            AddGetter(engine, properties, "flags", GetFlags);
            AddGetter(engine, properties, "source", (e, thisObject) =>
            {
                if (thisObject is RegExpInstance regExp)
                    return regExp.Source;
                if (thisObject == e.RegExp.InstancePrototype)
                    return "(?:)";
                throw new JavaScriptException(ErrorType.TypeError, "RegExp.prototype.source getter called on an incompatible object.");
            });
            AddFlagGetter(engine, properties, "hasIndices", f => f.HasIndices);
            AddFlagGetter(engine, properties, "global", f => f.Global);
            AddFlagGetter(engine, properties, "ignoreCase", f => f.IgnoreCase);
            AddFlagGetter(engine, properties, "multiline", f => f.Multiline);
            AddFlagGetter(engine, properties, "dotAll", f => f.DotAll);
            AddFlagGetter(engine, properties, "unicode", f => f.Unicode);
            AddFlagGetter(engine, properties, "unicodeSets", f => f.UnicodeSets);
            AddFlagGetter(engine, properties, "sticky", f => f.Sticky);
            result.InitializeProperties(properties);
            constructor.BuiltinExec = (FunctionInstance)result["exec"];
            return result;
        }

        /// <summary>
        /// Adds an accessor property with a getter to the given list.
        /// </summary>
        private static void AddGetter(ScriptEngine engine, List<PropertyNameAndValue> properties, string name, Func<ScriptEngine, object, object> getter)
        {
            var function = new ClrStubFunction(engine, "get " + name, 0, (e, thisObject, args) => getter(e, thisObject));
            properties.Add(new PropertyNameAndValue(name, new PropertyDescriptor(function, null, PropertyAttributes.Configurable)));
        }

        /// <summary>
        /// Adds the getter of a flag property, such as RegExp.prototype.global.
        /// </summary>
        private static void AddFlagGetter(ScriptEngine engine, List<PropertyNameAndValue> properties, string name, Func<RegExpFlags, bool> getFlag)
        {
            AddGetter(engine, properties, name, (e, thisObject) =>
            {
                if (thisObject is RegExpInstance regExp)
                    return getFlag(regExp.flags);
                if (thisObject == e.RegExp.InstancePrototype)
                    return Undefined.Value;
                throw new JavaScriptException(ErrorType.TypeError, $"RegExp.prototype.{name} getter called on an incompatible object.");
            });
        }

        /// <summary>
        /// The getter of RegExp.prototype.flags, which reads the flag properties of any object.
        /// </summary>
        private static object GetFlags(ScriptEngine engine, object thisObject)
        {
            if (!(thisObject is ObjectInstance obj))
                throw new JavaScriptException(ErrorType.TypeError, "RegExp.prototype.flags getter called on a non-object.");
            var result = new StringBuilder(8);
            if (TypeConverter.ToBoolean(obj["hasIndices"])) result.Append('d');
            if (TypeConverter.ToBoolean(obj["global"])) result.Append('g');
            if (TypeConverter.ToBoolean(obj["ignoreCase"])) result.Append('i');
            if (TypeConverter.ToBoolean(obj["multiline"])) result.Append('m');
            if (TypeConverter.ToBoolean(obj["dotAll"])) result.Append('s');
            if (TypeConverter.ToBoolean(obj["unicode"])) result.Append('u');
            if (TypeConverter.ToBoolean(obj["unicodeSets"])) result.Append('v');
            if (TypeConverter.ToBoolean(obj["sticky"])) result.Append('y');
            return result.ToString();
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Indicates whether the legacy features (the RegExp.$1 etc. properties and compile) are
        /// enabled for this regular expression ([[LegacyFeaturesEnabled]]); they are disabled for
        /// instances of subclasses of RegExp.
        /// </summary>
        internal bool LegacyFeaturesEnabled { get; set; } = true;

        /// <summary>
        /// Gets the .NET regular expression that the pattern was translated to.
        /// </summary>
        public Regex Value
        {
            get { return this.value; }
        }

        /// <summary>
        /// Gets the regular expression pattern, escaped so that it can be used in a regular
        /// expression literal (the value of the source property).
        /// </summary>
        public string Source
        {
            get { return RegExpTranslator.EscapeSource(this.originalSource); }
        }

        /// <summary>
        /// Gets a string that contains the flags, for example "gi".
        /// </summary>
        public string Flags
        {
            get { return this.flagsString; }
        }

        /// <summary>
        /// Gets the regular expression pattern as it was given ([[OriginalSource]]).
        /// </summary>
        internal string OriginalSource
        {
            get { return this.originalSource; }
        }

        /// <summary>
        /// Gets a value that indicates whether the global flag is set.  If this flag is set it
        /// indicates that a search should find all occurrences of the pattern within the searched
        /// string, not just the first one.
        /// </summary>
        public bool Global
        {
            get { return this.flags.Global; }
        }

        /// <summary>
        /// Gets a value that indicates whether the multiline flag is set.  If this flag is set it
        /// indicates that the ^ and $ tokens should match the start and end of lines and not just
        /// the start and end of the string.
        /// </summary>
        public bool Multiline
        {
            get { return this.flags.Multiline; }
        }

        /// <summary>
        /// Gets a value that indicates whether the ignoreCase flag is set.  If this flag is set it
        /// indicates that a search should ignore differences in case between the pattern and the
        /// matched string.
        /// </summary>
        public bool IgnoreCase
        {
            get { return this.flags.IgnoreCase; }
        }

        /// <summary>
        /// Gets a value that indicates whether the dotAll flag (s) is set: '.' also matches line
        /// terminators.
        /// </summary>
        public bool DotAll
        {
            get { return this.flags.DotAll; }
        }

        /// <summary>
        /// Gets a value that indicates whether the unicode flag (u) is set.
        /// </summary>
        public bool Unicode
        {
            get { return this.flags.Unicode; }
        }

        /// <summary>
        /// Gets a value that indicates whether the sticky flag (y) is set: a match must start at
        /// lastIndex.
        /// </summary>
        public bool Sticky
        {
            get { return this.flags.Sticky; }
        }

        /// <summary>
        /// Gets a value that indicates whether the hasIndices flag (d) is set: match results have
        /// an indices property.
        /// </summary>
        public bool HasIndices
        {
            get { return this.flags.HasIndices; }
        }

        /// <summary>
        /// Gets the character position to start searching when the global flag is set.
        /// </summary>
        public int LastIndex
        {
            get { return TypeConverter.ToInteger(this["lastIndex"]); }
            set { this["lastIndex"] = value; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Compiles the regular expression for faster execution.
        /// </summary>
        /// <param name="pattern"> The regular expression pattern. </param>
        /// <param name="flags"> The flags, for example "gi". </param>
        public ObjectInstance Compile(string pattern, string flags = null)
        {
            return Compile((object)pattern ?? Undefined.Value, (object)flags ?? Undefined.Value);
        }

        /// <summary>
        /// Reinitializes the regular expression with a new pattern and flags (Annex B
        /// RegExp.prototype.compile).
        /// </summary>
        /// <param name="pattern"> The regular expression pattern, or a regular expression. </param>
        /// <param name="flags"> The flags, for example "gi". </param>
        [JSInternalFunction(Deprecated = true, Name = "compile")]
        public ObjectInstance Compile(object pattern, object flags)
        {
            if (!LegacyFeaturesEnabled)
                throw new JavaScriptException(ErrorType.TypeError, "RegExp.prototype.compile cannot be used on an instance of a RegExp subclass.");
            if (pattern is RegExpInstance other)
            {
                if (flags != Undefined.Value)
                    throw new JavaScriptException(ErrorType.TypeError, "Cannot supply flags when constructing one RegExp from another.");
                CopyFrom(other);
                SetPropertyValue("lastIndex", 0, this, throwOnError: true);
                return this;
            }
            Initialize(pattern, flags);
            return this;
        }

        /// <summary>
        /// Returns a boolean value that indicates whether or not a pattern exists in a searched string.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> <c>true</c> if the regular expression has at least one match in the given
        /// string; <c>false</c> otherwise. </returns>
        public bool Test(string input)
        {
            return Test(Engine, this, input);
        }

        /// <summary>
        /// Returns a boolean value that indicates whether or not a pattern exists in a searched
        /// string (RegExp.prototype.test).
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The regular expression. </param>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> <c>true</c> if there is a match. </returns>
        [JSInternalFunction(Name = "test", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static bool Test(ScriptEngine engine, object thisObject, object input)
        {
            var regExp = RequireObject(thisObject, "test");
            string inputString = TypeConverter.ToString(input);
            if (IsBuiltinExec(engine, regExp, out var instance))
                return instance.ExecCore(inputString) != null;
            return RegExpExec(regExp, inputString) != Null.Value;
        }

        /// <summary>
        /// Executes a search on a string using a regular expression pattern, and returns an array
        /// containing the results of that search.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> Returns an array containing the match and submatch details, or <c>null</c> if
        /// no match was found.  The array returned by the exec method has the properties index
        /// (the position of the match), input (the searched string) and groups (the named groups),
        /// and indices if the d flag is set. </returns>
        [JSInternalFunction(Name = "exec")]
        public object Exec(string input)
        {
            var match = ExecCore(input);
            if (match == null)
                return Null.Value;
            return CreateMatchResult(input, match);
        }

        /// <summary>
        /// Implements RegExpBuiltinExec, without creating the result object: matches the
        /// expression at lastIndex and updates lastIndex if the g or y flag is set.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> The match, or <c>null</c>. </returns>
        private Match ExecCore(string input)
        {
            double lastIndex = ArrayInstance.ToLength(this["lastIndex"]);
            bool globalOrSticky = this.flags.Global || this.flags.Sticky;
            if (!globalOrSticky)
                lastIndex = 0;
            if (lastIndex > input.Length)
            {
                SetPropertyValue("lastIndex", 0, this, throwOnError: true);
                return null;
            }
            var match = this.value.Match(input, (int)lastIndex);
            if (!match.Success)
            {
                if (globalOrSticky)
                    SetPropertyValue("lastIndex", 0, this, throwOnError: true);
                return null;
            }
            if (globalOrSticky)
                SetPropertyValue("lastIndex", match.Index + match.Length, this, throwOnError: true);

            // Set the deprecated RegExp properties.
            if (LegacyFeaturesEnabled)
                this.Engine.RegExp.SetDeprecatedProperties(input, match, this.groupCount);
            else
                this.Engine.RegExp.InvalidateDeprecatedProperties();
            return match;
        }

        /// <summary>
        /// Creates the array returned by exec().
        /// </summary>
        private ArrayInstance CreateMatchResult(string input, Match match)
        {
            var values = GetCaptures(match);
            var result = this.Engine.Array.New(values);
            // The properties are created with CreateDataProperty (not Set).
            result.FastSetProperty("index", match.Index, PropertyAttributes.FullAccess);
            result.FastSetProperty("input", input, PropertyAttributes.FullAccess);
            var groups = CreateGroupsObject(values);
            result.FastSetProperty("groups", (object)groups ?? Undefined.Value, PropertyAttributes.FullAccess);
            if (this.flags.HasIndices)
            {
                var indices = new object[values.Length];
                for (int i = 0; i < values.Length; i++)
                {
                    var group = match.Groups[i];
                    indices[i] = group.Success ? this.Engine.Array.New(new object[] { group.Index, group.Index + group.Length }) : (object)Undefined.Value;
                }
                var indicesArray = this.Engine.Array.New(indices);
                indicesArray.FastSetProperty("groups", (object)CreateGroupsObject(indices) ?? Undefined.Value, PropertyAttributes.FullAccess);
                result.FastSetProperty("indices", indicesArray, PropertyAttributes.FullAccess);
            }
            return result;
        }

        /// <summary>
        /// Gets the captured strings of a match (undefined for a group that did not participate).
        /// </summary>
        private object[] GetCaptures(Match match)
        {
            var values = new object[this.groupCount + 1];
            for (int i = 0; i <= this.groupCount; i++)
            {
                var group = match.Groups[i];
                values[i] = group.Success ? group.Value : (object)Undefined.Value;
            }
            return values;
        }

        /// <summary>
        /// Creates the groups object of a match result: a property for each group name, with the
        /// value of the group with that name that participated. Returns <c>null</c> if the
        /// pattern has no named groups.
        /// </summary>
        private ObjectInstance CreateGroupsObject(object[] values)
        {
            if (this.groupNames == null)
                return null;
            var groups = CreateRootObject(this.Engine);
            for (int i = 1; i < values.Length; i++)
            {
                string name = this.groupNames[i];
                if (name == null)
                    continue;
                if (groups.GetOwnPropertyDescriptor(name).Exists == false || values[i] != Undefined.Value)
                    groups.FastSetProperty(name, values[i], PropertyAttributes.FullAccess);
            }
            return groups;
        }

        /// <summary>
        /// Finds all regular expression matches within the given string.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> An array containing the matched strings. </returns>
        public object Match(string input)
        {
            return Match(Engine, this, input);
        }

        /// <summary>
        /// Implements RegExp.prototype[@@match]: returns the result of exec() if the g flag is not
        /// set, or an array of all the matched strings.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The regular expression. </param>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> The match result, an array of the matched strings, or <c>null</c>. </returns>
        [JSInternalFunction(Name = "@@match", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object Match(ScriptEngine engine, object thisObject, object input)
        {
            var regExp = RequireObject(thisObject, "[Symbol.match]");
            string inputString = TypeConverter.ToString(input);
            string flags = TypeConverter.ToString(regExp["flags"]);
            if (flags.IndexOf('g') < 0)
                return RegExpExec(regExp, inputString);
            bool fullUnicode = flags.IndexOf('u') >= 0 || flags.IndexOf('v') >= 0;
            regExp.SetPropertyValue("lastIndex", 0, regExp, throwOnError: true);
            var results = new List<object>();
            bool builtin = IsBuiltinExec(engine, regExp, out var instance);
            while (true)
            {
                string matchString;
                if (builtin)
                {
                    var match = instance.ExecCore(inputString);
                    if (match == null)
                        break;
                    matchString = match.Value;
                }
                else
                {
                    var result = RegExpExec(regExp, inputString);
                    if (result == Null.Value)
                        break;
                    matchString = TypeConverter.ToString(((ObjectInstance)result)[0]);
                }
                results.Add(matchString);
                if (matchString.Length == 0)
                    AdvanceLastIndex(regExp, inputString, fullUnicode);
            }
            if (results.Count == 0)
                return Null.Value;
            return engine.Array.New(results.ToArray());
        }

        /// <summary>
        /// Returns an iterator of all the matches of the regular expression within the given
        /// string (RegExp.prototype[@@matchAll]).
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The regular expression. </param>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> An iterator of match arrays. </returns>
        [JSInternalFunction(Name = "@@matchAll", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static ObjectInstance MatchAll(ScriptEngine engine, object thisObject, object input)
        {
            var regExp = RequireObject(thisObject, "[Symbol.matchAll]");
            string inputString = TypeConverter.ToString(input);
            var constructor = TypeUtilities.GetSpeciesConstructor(regExp, engine.RegExp);
            string flags = TypeConverter.ToString(regExp["flags"]);
            var matcher = constructor.ConstructLateBound(constructor, regExp, flags);
            double lastIndex = ArrayInstance.ToLength(regExp["lastIndex"]);
            matcher.SetPropertyValue("lastIndex", lastIndex, matcher, throwOnError: true);
            bool global = flags.IndexOf('g') >= 0;
            bool fullUnicode = flags.IndexOf('u') >= 0 || flags.IndexOf('v') >= 0;
            return new Iterator(engine, EnumerateMatches(matcher, inputString, global, fullUnicode), "RegExp String Iterator");
        }

        /// <summary>
        /// Yields the matches of a RegExp String Iterator.
        /// </summary>
        private static IEnumerable<object> EnumerateMatches(ObjectInstance matcher, string input, bool global, bool fullUnicode)
        {
            while (true)
            {
                var match = RegExpExec(matcher, input);
                if (match == Null.Value)
                    yield break;
                if (!global)
                {
                    yield return match;
                    yield break;
                }
                if (TypeConverter.ToString(((ObjectInstance)match)[0]).Length == 0)
                    AdvanceLastIndex(matcher, input, fullUnicode);
                yield return match;
            }
        }

        /// <summary>
        /// Implements the RegExpExec abstract operation: calls the exec method of the object.
        /// </summary>
        /// <param name="regExp"> The regular expression object. </param>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> The match result object, or <c>null</c>. </returns>
        internal static object RegExpExec(ObjectInstance regExp, string input)
        {
            var exec = regExp["exec"];
            if (exec is FunctionInstance execFunction)
            {
                if (regExp is RegExpInstance instance && exec == regExp.Engine.RegExp.BuiltinExec)
                    return instance.Exec(input);
                var result = execFunction.CallLateBound(regExp, input);
                if (!(result is ObjectInstance) && result != Null.Value)
                    throw new JavaScriptException(ErrorType.TypeError, "The result of RegExp exec must be an object or null.");
                return result;
            }
            if (regExp is RegExpInstance regExpInstance)
                return regExpInstance.Exec(input);
            throw new JavaScriptException(ErrorType.TypeError, "RegExp exec method called on an incompatible object.");
        }

        /// <summary>
        /// Determines whether exec() of the given object is the built-in one, in which case the
        /// match results can be used directly (reading them has no side effects).
        /// </summary>
        private static bool IsBuiltinExec(ScriptEngine engine, ObjectInstance regExp, out RegExpInstance instance)
        {
            instance = regExp as RegExpInstance;
            return instance != null && regExp["exec"] == engine.RegExp.BuiltinExec;
        }

        /// <summary>
        /// Sets lastIndex to the index after the next character (after an empty match).
        /// </summary>
        private static void AdvanceLastIndex(ObjectInstance regExp, string input, bool fullUnicode)
        {
            double thisIndex = ArrayInstance.ToLength(regExp["lastIndex"]);
            regExp.SetPropertyValue("lastIndex", AdvanceStringIndex(input, thisIndex, fullUnicode), regExp, throwOnError: true);
        }

        /// <summary>
        /// Implements the AdvanceStringIndex abstract operation.
        /// </summary>
        private static double AdvanceStringIndex(string input, double index, bool fullUnicode)
        {
            if (!fullUnicode || index + 1 >= input.Length)
                return index + 1;
            int i = (int)index;
            if (char.IsHighSurrogate(input[i]) && char.IsLowSurrogate(input[i + 1]))
                return index + 2;
            return index + 1;
        }

        /// <summary>
        /// Returns a copy of the given string with text replaced using a regular expression.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <param name="replaceValue"> The replacement text, or a function that returns it. </param>
        /// <returns> A copy of the given string with text replaced using a regular expression. </returns>
        public string Replace(string input, object replaceValue)
        {
            return Replace(Engine, this, input, replaceValue);
        }

        /// <summary>
        /// Returns a copy of the given string with text replaced using a regular expression.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <param name="replaceText"> A string containing the text to replace for every successful match. </param>
        /// <returns> A copy of the given string with text replaced using a regular expression. </returns>
        public string Replace(string input, string replaceText)
        {
            return Replace(Engine, this, input, replaceText);
        }

        /// <summary>
        /// Returns a copy of the given string with text replaced using a regular expression.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <param name="replaceFunction"> A function that is called to produce the text to replace
        /// for every successful match. </param>
        /// <returns> A copy of the given string with text replaced using a regular expression. </returns>
        public string Replace(string input, FunctionInstance replaceFunction)
        {
            return Replace(Engine, this, input, replaceFunction);
        }

        /// <summary>
        /// A match found by RegExp.prototype[@@replace].
        /// </summary>
        private struct ReplaceMatch
        {
            public string Matched;
            public int Position;
            public object[] Captures;   // index 0 unused
            public object NamedCaptures;
        }

        /// <summary>
        /// Implements RegExp.prototype[@@replace]: returns a copy of the given string with text
        /// replaced using a regular expression.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The regular expression. </param>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <param name="replaceValue"> The replacement text, or a function that returns it. </param>
        /// <returns> The new string. </returns>
        [JSInternalFunction(Name = "@@replace", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static string Replace(ScriptEngine engine, object thisObject, object input, object replaceValue)
        {
            var regExp = RequireObject(thisObject, "[Symbol.replace]");
            string inputString = TypeConverter.ToString(input);
            var replaceFunction = replaceValue as FunctionInstance;
            string replaceText = replaceFunction == null ? TypeConverter.ToString(replaceValue) : null;
            string flags = TypeConverter.ToString(regExp["flags"]);
            bool global = flags.IndexOf('g') >= 0;
            bool fullUnicode = false;
            if (global)
            {
                fullUnicode = flags.IndexOf('u') >= 0 || flags.IndexOf('v') >= 0;
                regExp.SetPropertyValue("lastIndex", 0, regExp, throwOnError: true);
            }

            // Find the matches.
            var matches = new List<ReplaceMatch>();
            bool builtin = IsBuiltinExec(engine, regExp, out var instance);
            while (true)
            {
                ReplaceMatch replaceMatch;
                if (builtin)
                {
                    var match = instance.ExecCore(inputString);
                    if (match == null)
                        break;
                    var captures = instance.GetCaptures(match);
                    replaceMatch = new ReplaceMatch
                    {
                        Matched = match.Value,
                        Position = match.Index,
                        Captures = captures,
                        NamedCaptures = (object)instance.CreateGroupsObject(captures) ?? Undefined.Value,
                    };
                }
                else
                {
                    var result = RegExpExec(regExp, inputString);
                    if (result == Null.Value)
                        break;
                    replaceMatch = ReadMatchResult((ObjectInstance)result, inputString.Length);
                }
                matches.Add(replaceMatch);
                if (!global)
                    break;
                if (replaceMatch.Matched.Length == 0)
                    AdvanceLastIndex(regExp, inputString, fullUnicode);
            }

            // Build the result.
            var builder = new StringBuilder();
            int nextSourcePosition = 0;
            foreach (var match in matches)
            {
                string replacement;
                if (replaceFunction != null)
                {
                    var arguments = new List<object>(match.Captures.Length + 3) { match.Matched };
                    for (int i = 1; i < match.Captures.Length; i++)
                        arguments.Add(match.Captures[i]);
                    arguments.Add(match.Position);
                    arguments.Add(inputString);
                    if (match.NamedCaptures != Undefined.Value)
                        arguments.Add(match.NamedCaptures);
                    replacement = TypeConverter.ToString(replaceFunction.CallLateBound(Undefined.Value, arguments.ToArray()));
                }
                else
                {
                    object namedCaptures = match.NamedCaptures;
                    if (namedCaptures != Undefined.Value)
                        namedCaptures = TypeConverter.ToObject(engine, namedCaptures);
                    var substitution = new StringBuilder();
                    AppendSubstitution(substitution, match.Matched, inputString, match.Position, match.Captures, namedCaptures as ObjectInstance, replaceText);
                    replacement = substitution.ToString();
                }
                if (match.Position >= nextSourcePosition)
                {
                    builder.Append(inputString, nextSourcePosition, match.Position - nextSourcePosition);
                    builder.Append(replacement);
                    nextSourcePosition = match.Position + match.Matched.Length;
                }
            }
            if (nextSourcePosition >= inputString.Length)
                return builder.ToString();
            builder.Append(inputString, nextSourcePosition, inputString.Length - nextSourcePosition);
            return builder.ToString();
        }

        /// <summary>
        /// Reads a match result object returned by a user-defined exec() method.
        /// </summary>
        private static ReplaceMatch ReadMatchResult(ObjectInstance result, int inputLength)
        {
            double resultLength = ArrayInstance.GetLengthOfArrayLike(result);
            int captureCount = (int)Math.Max(Math.Min(resultLength - 1, int.MaxValue - 1), 0);
            string matched = TypeConverter.ToString(result[0]);
            double position = ArrayInstance.ToIntegerOrInfinity(result["index"]);
            position = Math.Max(Math.Min(position, inputLength), 0);
            var captures = new object[captureCount + 1];
            for (int n = 1; n <= captureCount; n++)
            {
                var capture = result[n];
                captures[n] = capture == Undefined.Value ? capture : TypeConverter.ToString(capture);
            }
            return new ReplaceMatch
            {
                Matched = matched,
                Position = (int)position,
                Captures = captures,
                NamedCaptures = result["groups"],
            };
        }

        /// <summary>
        /// Implements GetSubstitution: appends the replacement text with $$, $&amp;, $`, $',
        /// $n, $nn and $&lt;name&gt; replaced.
        /// </summary>
        /// <param name="result"> The string builder to append to. </param>
        /// <param name="matched"> The matched text. </param>
        /// <param name="input"> The searched string. </param>
        /// <param name="position"> The position of the match. </param>
        /// <param name="captures"> The captured strings (index 0 is not used), each a string or
        /// undefined. </param>
        /// <param name="namedCaptures"> The groups object, or <c>null</c>. </param>
        /// <param name="replacement"> The replacement template. </param>
        internal static void AppendSubstitution(StringBuilder result, string matched, string input, int position,
            object[] captures, ObjectInstance namedCaptures, string replacement)
        {
            int captureCount = captures.Length - 1;
            for (int i = 0; i < replacement.Length; i++)
            {
                char c = replacement[i];
                if (c != '$' || i == replacement.Length - 1)
                {
                    result.Append(c);
                    continue;
                }
                char next = replacement[i + 1];
                if (next == '$')
                {
                    result.Append('$');
                    i++;
                }
                else if (next == '&')
                {
                    result.Append(matched);
                    i++;
                }
                else if (next == '`')
                {
                    result.Append(input, 0, position);
                    i++;
                }
                else if (next == '\'')
                {
                    int tailPosition = Math.Min(position + matched.Length, input.Length);
                    result.Append(input, tailPosition, input.Length - tailPosition);
                    i++;
                }
                else if (next >= '0' && next <= '9')
                {
                    // $n or $nn, where nn is used if it refers to a capture.
                    int index = next - '0';
                    int length = 1;
                    if (i + 2 < replacement.Length && replacement[i + 2] >= '0' && replacement[i + 2] <= '9')
                    {
                        int twoDigits = index * 10 + (replacement[i + 2] - '0');
                        if (twoDigits >= 1 && twoDigits <= captureCount)
                        {
                            index = twoDigits;
                            length = 2;
                        }
                    }
                    if (index < 1 || index > captureCount)
                    {
                        result.Append('$');
                        continue;
                    }
                    if (captures[index] is string capture)
                        result.Append(capture);
                    i += length;
                }
                else if (next == '<')
                {
                    int end = replacement.IndexOf('>', i + 2);
                    if (namedCaptures == null || end < 0)
                    {
                        result.Append('$');
                        continue;
                    }
                    string groupName = replacement.Substring(i + 2, end - i - 2);
                    var capture = namedCaptures[groupName];
                    if (capture != Undefined.Value)
                        result.Append(TypeConverter.ToString(capture));
                    i = end;
                }
                else
                    result.Append('$');
            }
        }

        /// <summary>
        /// Returns the position of the first substring match in a regular expression search.
        /// </summary>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> The character position of the first match, or -1 if no match was found. </returns>
        public int Search(string input)
        {
            return TypeConverter.ToInteger(Search(Engine, this, input));
        }

        /// <summary>
        /// Implements RegExp.prototype[@@search]: returns the position of the first match.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The regular expression. </param>
        /// <param name="input"> The string on which to perform the search. </param>
        /// <returns> The position of the first match, or -1 if there is no match. </returns>
        [JSInternalFunction(Name = "@@search", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object Search(ScriptEngine engine, object thisObject, object input)
        {
            var regExp = RequireObject(thisObject, "[Symbol.search]");
            string inputString = TypeConverter.ToString(input);
            var previousLastIndex = regExp["lastIndex"];
            if (!TypeComparer.SameValue(previousLastIndex, 0))
                regExp.SetPropertyValue("lastIndex", 0, regExp, throwOnError: true);
            var result = RegExpExec(regExp, inputString);
            var currentLastIndex = regExp["lastIndex"];
            if (!TypeComparer.SameValue(currentLastIndex, previousLastIndex))
                regExp.SetPropertyValue("lastIndex", previousLastIndex, regExp, throwOnError: true);
            if (result == Null.Value)
                return -1;
            return ((ObjectInstance)result)["index"];
        }

        /// <summary>
        /// Splits the given string into an array of strings by separating the string into substrings.
        /// </summary>
        /// <param name="input"> The string to split. </param>
        /// <param name="limit"> The maximum number of array items to return.  Defaults to unlimited. </param>
        /// <returns> An array containing the split strings. </returns>
        public ArrayInstance Split(string input, uint limit = uint.MaxValue)
        {
            return Split(Engine, this, input, (double)limit);
        }

        /// <summary>
        /// Implements RegExp.prototype[@@split]: splits the given string into an array of strings.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The regular expression. </param>
        /// <param name="input"> The string to split. </param>
        /// <param name="limit"> The maximum number of array items to return (undefined for no
        /// limit). </param>
        /// <returns> An array containing the split strings. </returns>
        [JSInternalFunction(Name = "@@split", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static ArrayInstance Split(ScriptEngine engine, object thisObject, object input, object limit)
        {
            var regExp = RequireObject(thisObject, "[Symbol.split]");
            string inputString = TypeConverter.ToString(input);
            var constructor = TypeUtilities.GetSpeciesConstructor(regExp, engine.RegExp);
            string flags = TypeConverter.ToString(regExp["flags"]);
            bool unicodeMatching = flags.IndexOf('u') >= 0 || flags.IndexOf('v') >= 0;
            string newFlags = flags.IndexOf('y') >= 0 ? flags : flags + "y";
            var splitter = constructor.ConstructLateBound(constructor, regExp, newFlags);
            var results = new List<object>();
            uint lim = limit == Undefined.Value ? uint.MaxValue : TypeConverter.ToUint32(limit);
            if (lim == 0)
                return engine.Array.New(results.ToArray());

            // A new RegExp with the built-in exec() can be used directly: its lastIndex is not
            // observable.
            bool builtin = IsBuiltinExec(engine, splitter, out var splitterInstance) && constructor == engine.RegExp;

            if (inputString.Length == 0)
            {
                bool matches = builtin ? splitterInstance.value.Match(inputString, 0).Success : RegExpExec(splitter, inputString) != Null.Value;
                if (!matches)
                    results.Add(inputString);
                return engine.Array.New(results.ToArray());
            }

            int size = inputString.Length;
            int p = 0, q = 0;
            while (q < size)
            {
                int e;
                object[] captures;
                if (builtin)
                {
                    var match = splitterInstance.value.Match(inputString, q);
                    if (!match.Success)
                    {
                        q = (int)AdvanceStringIndex(inputString, q, unicodeMatching);
                        continue;
                    }
                    if (splitterInstance.LegacyFeaturesEnabled)
                        engine.RegExp.SetDeprecatedProperties(inputString, match, splitterInstance.groupCount);
                    else
                        engine.RegExp.InvalidateDeprecatedProperties();
                    e = Math.Min(match.Index + match.Length, size);
                    captures = e == p ? null : splitterInstance.GetCaptures(match);
                }
                else
                {
                    splitter.SetPropertyValue("lastIndex", q, splitter, throwOnError: true);
                    var z = RegExpExec(splitter, inputString);
                    if (z == Null.Value)
                    {
                        q = (int)AdvanceStringIndex(inputString, q, unicodeMatching);
                        continue;
                    }
                    e = (int)Math.Min(ArrayInstance.ToLength(splitter["lastIndex"]), size);
                    captures = null;
                    if (e != p)
                    {
                        var zObject = (ObjectInstance)z;
                        int captureCount = (int)Math.Max(Math.Min(ArrayInstance.GetLengthOfArrayLike(zObject) - 1, int.MaxValue - 1), 0);
                        captures = new object[captureCount + 1];
                        for (int i = 1; i <= captureCount; i++)
                            captures[i] = zObject[i];
                    }
                }
                if (e == p)
                {
                    q = (int)AdvanceStringIndex(inputString, q, unicodeMatching);
                    continue;
                }
                results.Add(inputString.Substring(p, q - p));
                if (results.Count == lim)
                    return engine.Array.New(results.ToArray());
                p = e;
                for (int i = 1; i < captures.Length; i++)
                {
                    results.Add(captures[i]);
                    if (results.Count == lim)
                        return engine.Array.New(results.ToArray());
                }
                q = p;
            }
            results.Add(inputString.Substring(p));
            return engine.Array.New(results.ToArray());
        }

        /// <summary>
        /// Returns a string representing the current object.
        /// </summary>
        /// <param name="thisObject"> The object that is being operated on. </param>
        /// <returns> A string representing the current object. </returns>
        [JSInternalFunction(Name = "toString", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToString(ObjectInstance thisObject)
        {
            return string.Format("/{0}/{1}",
                TypeConverter.ToString(thisObject["source"]),
                TypeConverter.ToString(thisObject["flags"]));
        }



        //     PRIVATE IMPLEMENTATION METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Throws a TypeError if the this value of a RegExp.prototype method is not an object.
        /// </summary>
        private static ObjectInstance RequireObject(object thisObject, string methodName)
        {
            if (thisObject is ObjectInstance obj)
                return obj;
            throw new JavaScriptException(ErrorType.TypeError, $"RegExp.prototype.{methodName} called on a non-object.");
        }
    }
}
