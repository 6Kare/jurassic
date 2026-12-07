using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Jurassic.Library
{
    /// <summary>
    /// The exception thrown for an invalid regular expression pattern or flags. It becomes a
    /// SyntaxError: an early error for a regular expression literal, or a JavaScript exception
    /// for the RegExp constructor.
    /// </summary>
    internal sealed class RegExpSyntaxException : Exception
    {
        public RegExpSyntaxException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// The flags of a regular expression.
    /// </summary>
    internal struct RegExpFlags
    {
        public bool HasIndices;     // d
        public bool Global;         // g
        public bool IgnoreCase;     // i
        public bool Multiline;      // m
        public bool DotAll;         // s
        public bool Unicode;        // u
        public bool UnicodeSets;    // v
        public bool Sticky;         // y

        /// <summary>
        /// Parses a flags string. Throws a SyntaxError if a flag is unknown or repeated.
        /// </summary>
        /// <param name="flags"> The flags, e.g. "gi". </param>
        /// <returns> The parsed flags. </returns>
        public static RegExpFlags Parse(string flags)
        {
            var result = new RegExpFlags();
            foreach (char c in flags)
            {
                ref bool flag = ref result.Global;
                switch (c)
                {
                    case 'd': flag = ref result.HasIndices; break;
                    case 'g': flag = ref result.Global; break;
                    case 'i': flag = ref result.IgnoreCase; break;
                    case 'm': flag = ref result.Multiline; break;
                    case 's': flag = ref result.DotAll; break;
                    case 'u': flag = ref result.Unicode; break;
                    case 'v': flag = ref result.UnicodeSets; break;
                    case 'y': flag = ref result.Sticky; break;
                    default:
                        throw new RegExpSyntaxException($"Invalid regular expression flags '{flags}'");
                }
                if (flag)
                    throw new RegExpSyntaxException($"Invalid regular expression flags '{flags}'");
                flag = true;
            }
            if (result.Unicode && result.UnicodeSets)
                throw new RegExpSyntaxException($"Invalid regular expression flags '{flags}'");
            return result;
        }

        /// <summary>
        /// Returns the flags in the canonical order ("dgimsuvy").
        /// </summary>
        public override string ToString()
        {
            var result = new StringBuilder(8);
            if (HasIndices) result.Append('d');
            if (Global) result.Append('g');
            if (IgnoreCase) result.Append('i');
            if (Multiline) result.Append('m');
            if (DotAll) result.Append('s');
            if (Unicode) result.Append('u');
            if (UnicodeSets) result.Append('v');
            if (Sticky) result.Append('y');
            return result.ToString();
        }
    }

    /// <summary>
    /// Parses a JavaScript regular expression pattern (the ECMAScript grammar, plus the Annex B
    /// extensions when the u flag is not set), reports its early errors as SyntaxErrors, and
    /// translates it to an equivalent .NET regular expression pattern.
    /// </summary>
    /// <remarks>
    /// The translated pattern does not depend on <c>RegexOptions.ECMAScript</c>: character class
    /// escapes, anchors and word boundaries are spelled out with explicit character classes, the
    /// m and s flags (and modifiers) are applied by translating <c>^</c>, <c>$</c> and <c>.</c>,
    /// named groups become numbered groups (so that the group numbers are the JavaScript ones), a
    /// backreference to a group that did not participate matches the empty string, and in Unicode
    /// mode, surrogate pairs are matched as one character. Known differences: a quantified group
    /// keeps its capture from an earlier iteration (JavaScript resets it), case-insensitive
    /// matching follows .NET's case table, and only general categories and a few binary
    /// properties are supported as Unicode property escapes.
    /// </remarks>
    internal sealed class RegExpTranslator
    {
        /// <summary>
        /// The result of a translation.
        /// </summary>
        internal sealed class Result
        {
            /// <summary> The .NET pattern. </summary>
            public string Pattern;

            /// <summary> The number of capturing groups (not including the whole match). </summary>
            public int GroupCount;

            /// <summary> The name of each group (index 0 is the whole match), or <c>null</c> if
            /// the pattern has no named groups. </summary>
            public string[] GroupNames;
        }

        private const int MaxCodePoint = 0x10FFFF;
        private const string LineTerminators = @"\n\r\u2028\u2029";

        private readonly string pattern;
        private readonly bool unicode;          // u or v flag
        private readonly bool unicodeSets;      // v flag
        private readonly StringBuilder output = new StringBuilder();
        private int pos;

        // The modifiers that apply at the current position.
        private bool ignoreCase, multiline, dotAll;

        // Group information from the pre-scan.
        private int totalGroupCount;
        private List<string> groupNames;                    // index = group number - 1
        private Dictionary<string, List<int>> groupNumbers; // name -> group numbers
        private int groupCount;                             // groups opened so far
        private int lookbehindDepth;                        // > 0 inside a lookbehind

        // Whether the term, alternative or disjunction that was just parsed can match the empty
        // string (an approximation that errs on the side of true).
        private bool nullable;

        // The number of quantifiers that check for empty iterations (for unique group names).
        private int emptyCheckCount;

        // The names of the groups in the current alternative of each enclosing disjunction.
        private readonly List<HashSet<string>> namesInAlternative = new List<HashSet<string>>();

        private RegExpTranslator(string pattern, RegExpFlags flags)
        {
            this.pattern = pattern;
            this.unicode = flags.Unicode || flags.UnicodeSets;
            this.unicodeSets = flags.UnicodeSets;
            this.ignoreCase = flags.IgnoreCase;
            this.multiline = flags.Multiline;
            this.dotAll = flags.DotAll;
        }

        /// <summary>
        /// Translates a JavaScript regular expression pattern to a .NET pattern. Throws a
        /// SyntaxError if the pattern is invalid.
        /// </summary>
        /// <param name="pattern"> The JavaScript pattern. </param>
        /// <param name="flags"> The flags. </param>
        /// <returns> The translation. </returns>
        public static Result Translate(string pattern, RegExpFlags flags)
        {
            var translator = new RegExpTranslator(pattern, flags);
            translator.PreScan();
            if (flags.Sticky)
                translator.output.Append(@"\G(?:");

            // In Unicode mode, a match does not start between the two halves of a surrogate pair.
            if (translator.unicode)
                translator.output.Append(@"(?<![\uD800-\uDBFF](?=[\uDC00-\uDFFF]))");
            translator.namesInAlternative.Add(new HashSet<string>());
            translator.ParseDisjunction();
            if (translator.pos < pattern.Length)
                throw translator.Error(pattern[translator.pos] == ')' ? "Unmatched ')'" : "Unexpected character");
            if (flags.Sticky)
                translator.output.Append(')');

            string[] names = null;
            if (translator.groupNumbers != null)
            {
                names = new string[translator.totalGroupCount + 1];
                for (int i = 0; i < translator.groupNames.Count; i++)
                    names[i + 1] = translator.groupNames[i];
            }
            return new Result { Pattern = translator.output.ToString(), GroupCount = translator.totalGroupCount, GroupNames = names };
        }

        /// <summary>
        /// Creates a SyntaxError for this pattern.
        /// </summary>
        private RegExpSyntaxException Error(string message)
        {
            return new RegExpSyntaxException($"Invalid regular expression: /{pattern}/: {message}");
        }



        //     PRE-SCAN
        //_________________________________________________________________________________________

        /// <summary>
        /// Counts the capturing groups and collects the group names, which a backreference can
        /// refer to before the group.
        /// </summary>
        private void PreScan()
        {
            groupNames = new List<string>();
            bool inClass = false;
            for (int i = 0; i < pattern.Length; i++)
            {
                char c = pattern[i];
                if (c == '\\')
                    i++;
                else if (inClass)
                {
                    if (c == ']')
                        inClass = false;
                }
                else if (c == '[')
                    inClass = true;
                else if (c == '(')
                {
                    if (i + 1 < pattern.Length && pattern[i + 1] == '?')
                    {
                        if (i + 2 < pattern.Length && pattern[i + 2] == '<' && i + 3 < pattern.Length && pattern[i + 3] != '=' && pattern[i + 3] != '!')
                        {
                            int end = i + 3;
                            string name = ScanGroupName(ref end);
                            groupNames.Add(name);
                            if (name != null)
                            {
                                if (groupNumbers == null)
                                    groupNumbers = new Dictionary<string, List<int>>();
                                if (!groupNumbers.TryGetValue(name, out var numbers))
                                    groupNumbers[name] = numbers = new List<int>();
                                numbers.Add(groupNames.Count);
                            }
                        }
                    }
                    else
                        groupNames.Add(null);
                }
            }
            totalGroupCount = groupNames.Count;
        }

        /// <summary>
        /// Reads a group name followed by '&gt;' without reporting errors (for the pre-scan).
        /// </summary>
        private string ScanGroupName(ref int index)
        {
            int saved = pos;
            try
            {
                pos = index;
                var name = ParseGroupName();
                index = pos;
                return name;
            }
            catch (RegExpSyntaxException)
            {
                return null;
            }
            finally
            {
                pos = saved;
            }
        }



        //     PATTERN
        //_________________________________________________________________________________________

        private bool AtEnd => pos >= pattern.Length;

        private char Peek(int offset = 0) => pos + offset < pattern.Length ? pattern[pos + offset] : '\0';

        /// <summary>
        /// Disjunction :: Alternative ('|' Alternative)*
        /// </summary>
        private void ParseDisjunction()
        {
            // Groups can be nested arbitrarily deep.
            ScriptEngine.EnsureSufficientStack();
            bool anyNullable = false;
            while (true)
            {
                ParseAlternative();
                anyNullable |= nullable;
                nullable = anyNullable;
                if (AtEnd || Peek() != '|')
                    return;
                pos++;
                output.Append('|');
                namesInAlternative[namesInAlternative.Count - 1] = new HashSet<string>();
            }
        }

        /// <summary>
        /// Alternative :: Term*
        /// </summary>
        private void ParseAlternative()
        {
            bool allNullable = true;
            while (!AtEnd && Peek() != '|' && Peek() != ')')
            {
                ParseTerm();
                allNullable &= nullable;
            }
            nullable = allNullable;
        }

        /// <summary>
        /// Term :: Assertion | Atom Quantifier?
        /// </summary>
        private void ParseTerm()
        {
            int start = output.Length;
            int groupsBefore = groupCount;
            char c = Peek();

            // Assertions match the empty string.
            nullable = true;
            switch (c)
            {
                case '^':
                    pos++;
                    output.Append(multiline ? $"(?<![^{LineTerminators}])" : @"(?<![\s\S])");
                    return;
                case '$':
                    pos++;
                    output.Append(multiline ? $"(?![^{LineTerminators}])" : @"(?![\s\S])");
                    return;
                case '\\':
                    if (Peek(1) == 'b' || Peek(1) == 'B')
                    {
                        string w = WordCharacterClass();
                        output.Append(Peek(1) == 'b'
                            ? $"(?:(?<={w})(?!{w})|(?<!{w})(?={w}))"
                            : $"(?:(?<={w})(?={w})|(?<!{w})(?!{w}))");
                        pos += 2;
                        return;
                    }
                    break;
                case '(':
                    if (Peek(1) == '?' && (Peek(2) == '=' || Peek(2) == '!' || (Peek(2) == '<' && (Peek(3) == '=' || Peek(3) == '!'))))
                    {
                        bool lookbehind = Peek(2) == '<';
                        int length = lookbehind ? 4 : 3;
                        output.Append(pattern, pos, length);
                        pos += length;
                        if (lookbehind)
                            lookbehindDepth++;
                        ParseGroupBody();
                        if (lookbehind)
                            lookbehindDepth--;
                        output.Append(')');
                        nullable = true;

                        // Annex B: a lookahead can be quantified if the u flag is not set.
                        if (!lookbehind && !unicode)
                            ParseQuantifier(start, groupsBefore);
                        return;
                    }
                    break;
            }
            ParseAtom();
            ParseQuantifier(start, groupsBefore);
        }

        /// <summary>
        /// Parses a disjunction followed by ')', for a group.
        /// </summary>
        private void ParseGroupBody()
        {
            namesInAlternative.Add(new HashSet<string>());
            ParseDisjunction();
            if (Peek() != ')' || AtEnd)
                throw Error("Unterminated group");
            pos++;

            // The names of the group are in the current alternative of the parent disjunction.
            var inner = namesInAlternative[namesInAlternative.Count - 1];
            namesInAlternative.RemoveAt(namesInAlternative.Count - 1);
            namesInAlternative[namesInAlternative.Count - 1].UnionWith(inner);
        }

        /// <summary>
        /// Parses an optional quantifier after the atom that was output from the given position.
        /// </summary>
        /// <param name="atomStart"> The position of the atom in the output. </param>
        /// <param name="groupsBefore"> The number of groups before the atom (the atom contains
        /// the groups after it). </param>
        private void ParseQuantifier(int atomStart, int groupsBefore)
        {
            if (AtEnd)
                return;
            string quantifier;
            double min, max;
            char c = Peek();
            if (c == '*' || c == '+' || c == '?')
            {
                pos++;
                quantifier = c.ToString();
                min = c == '+' ? 1 : 0;
                max = c == '?' ? 1 : double.PositiveInfinity;
            }
            else if (c == '{')
            {
                int saved = pos;
                if (!TryParseBracedQuantifier(out min, out max))
                {
                    if (unicode)
                        throw Error("Incomplete quantifier");
                    pos = saved;
                    return;
                }
                if (min > max)
                    throw Error("numbers out of order in {} quantifier");
                string minText = Math.Min(min, int.MaxValue).ToString(CultureInfo.InvariantCulture);
                if (max == min)
                    quantifier = "{" + minText + "}";
                else if (double.IsPositiveInfinity(max))
                    quantifier = "{" + minText + ",}";
                else
                    quantifier = "{" + minText + "," + Math.Min(max, int.MaxValue).ToString(CultureInfo.InvariantCulture) + "}";
            }
            else
                return;
            if (Peek() == '?' && !AtEnd)
            {
                pos++;
                quantifier += "?";
            }
            // In JavaScript the groups in a quantified atom are reset at the start of each
            // iteration; .NET keeps the captures of earlier iterations, so pop them. A lookbehind
            // is matched from right to left, so there the reset goes after the atom.
            var reset = new StringBuilder();
            for (int group = groupsBefore + 1; group <= groupCount; group++)
                reset.Append("(?(").Append(group).Append(")(?<-").Append(group).Append(">))");
            if (lookbehindDepth > 0)
            {
                output.Insert(atomStart, "(?:");
                output.Append(reset);
            }
            else if (nullable && max > min && min <= MaxMandatoryIterationsChecked)
            {
                // RepeatMatcher: an iteration after the first min iterations fails if it matches
                // the empty string (then fewer iterations are tried); .NET accepts such an
                // iteration (with its captures) and ends the loop.  The remaining input at the
                // start of each iteration is captured: the iteration is empty if the input that
                // remains after it is the same.  The first min iterations pop a token instead.
                int number = ++emptyCheckCount;
                string rest = "jr" + number.ToString(CultureInfo.InvariantCulture);
                string mandatory = "jm" + number.ToString(CultureInfo.InvariantCulture);
                var prefix = new StringBuilder();
                for (int i = 0; i < (int)min; i++)
                    prefix.Append("(?<").Append(mandatory).Append(">)");
                prefix.Append("(?:").Append(reset).Append("(?=(?<").Append(rest).Append(@">[\s\S]*))");
                output.Insert(atomStart, prefix.ToString());
                string notEmpty = @"(?!\k<" + rest + @">(?![\s\S]))";
                if (min > 0)
                    output.Append("(?(").Append(mandatory).Append(")(?<-").Append(mandatory).Append(">)|").Append(notEmpty).Append(')');
                else
                    output.Append(notEmpty);
            }
            else
                output.Insert(atomStart, "(?:" + reset);
            output.Append(')');
            output.Append(quantifier);
            if (min == 0)
                nullable = true;
        }

        // The most mandatory iterations of a quantifier whose optional iterations are checked for
        // empty matches (each needs a token in the .NET pattern).
        private const int MaxMandatoryIterationsChecked = 100;

        /// <summary>
        /// Parses {n}, {n,} or {n,m}. Returns <c>false</c> (with the position unspecified) if
        /// the text is not a braced quantifier.
        /// </summary>
        private bool TryParseBracedQuantifier(out double min, out double max)
        {
            min = max = 0;
            if (Peek() != '{')
                return false;
            pos++;
            if (!TryParseDecimal(out min))
                return false;
            max = min;
            if (Peek() == ',' && !AtEnd)
            {
                pos++;
                if (!TryParseDecimal(out max))
                    max = double.PositiveInfinity;
            }
            if (Peek() != '}' || AtEnd)
                return false;
            pos++;
            return true;
        }

        /// <summary>
        /// Parses a sequence of decimal digits.
        /// </summary>
        private bool TryParseDecimal(out double value)
        {
            value = 0;
            int start = pos;
            while (!AtEnd && Peek() >= '0' && Peek() <= '9')
            {
                value = value * 10 + (Peek() - '0');
                pos++;
            }
            return pos > start;
        }

        /// <summary>
        /// Atom :: PatternCharacter | '.' | '\' AtomEscape | CharacterClass | Group
        /// </summary>
        private void ParseAtom()
        {
            // A group sets this from its disjunction; a backreference can match the empty string.
            nullable = false;
            char c = Peek();
            switch (c)
            {
                case '.':
                    pos++;
                    if (unicode)
                        output.Append(dotAll ? @"(?>[\uD800-\uDBFF][\uDC00-\uDFFF]|[\s\S])" : $"(?>[\\uD800-\\uDBFF][\\uDC00-\\uDFFF]|[^{LineTerminators}])");
                    else
                        output.Append(dotAll ? @"[\s\S]" : $"[^{LineTerminators}]");
                    return;
                case '(':
                    ParseGroup();
                    return;
                case '[':
                    ParseCharacterClass();

                    // A class with the v flag can contain the empty string (\q{}).
                    nullable = unicodeSets;
                    return;
                case '\\':
                    ParseAtomEscape();
                    return;
                case '*':
                case '+':
                case '?':
                    throw Error("Nothing to repeat");
                case ')':
                    throw Error("Unmatched ')'");
                case '{':
                    if (unicode)
                        throw Error("Lone quantifier brackets");
                    int saved = pos;
                    if (TryParseBracedQuantifier(out _, out _))
                        throw Error("Nothing to repeat");
                    pos = saved + 1;
                    AppendLiteral('{');
                    return;
                case '}':
                case ']':
                    if (unicode)
                        throw Error("Lone quantifier brackets");
                    pos++;
                    AppendLiteral(c);
                    return;
            }
            AppendLiteral(ReadPatternCodePoint());
        }

        /// <summary>
        /// Reads a character of the pattern (in Unicode mode, a surrogate pair is one code point).
        /// </summary>
        private int ReadPatternCodePoint()
        {
            char c = pattern[pos++];
            if (unicode && char.IsHighSurrogate(c) && !AtEnd && char.IsLowSurrogate(Peek()))
                return char.ConvertToUtf32(c, pattern[pos++]);
            return c;
        }

        /// <summary>
        /// Group :: '(' GroupSpecifier? Disjunction ')' | '(?:' Disjunction ')' | modifiers.
        /// </summary>
        private void ParseGroup()
        {
            pos++;
            if (Peek() != '?' || AtEnd)
            {
                // Capturing group.
                groupCount++;
                output.Append('(');
                ParseGroupBody();
                output.Append(')');
                return;
            }
            pos++;
            if (Peek() == ':' && !AtEnd)
            {
                pos++;
                output.Append("(?:");
                ParseGroupBody();
                output.Append(')');
                return;
            }
            if (Peek() == '<' && !AtEnd)
            {
                // Named capturing group.
                pos++;
                string name = ParseGroupName();
                foreach (var names in namesInAlternative)
                {
                    if (names.Contains(name))
                        throw Error("Duplicate capture group name");
                }
                namesInAlternative[namesInAlternative.Count - 1].Add(name);
                groupCount++;
                output.Append('(');
                ParseGroupBody();
                output.Append(')');
                return;
            }

            // Modifiers: (?ims-ims:...)
            bool savedIgnoreCase = ignoreCase, savedMultiline = multiline, savedDotAll = dotAll;
            var seen = new HashSet<char>();
            bool removing = false, any = false;
            while (true)
            {
                char c = Peek();
                if (AtEnd)
                    throw Error("Invalid group");
                if (c == ':')
                    break;
                if (c == '-' && !removing)
                {
                    removing = true;
                    pos++;
                    continue;
                }
                if ((c != 'i' && c != 'm' && c != 's') || !seen.Add(c))
                    throw Error("Invalid group");
                if (c == 'i') ignoreCase = !removing;
                else if (c == 'm') multiline = !removing;
                else dotAll = !removing;
                any = true;
                pos++;
            }
            if (!any)
                throw Error("Invalid group");
            pos++;
            output.Append("(?:");
            ParseGroupBody();
            output.Append(')');
            ignoreCase = savedIgnoreCase;
            multiline = savedMultiline;
            dotAll = savedDotAll;
        }

        /// <summary>
        /// Parses a group name and the '&gt;' that follows it.
        /// </summary>
        private string ParseGroupName()
        {
            var name = new StringBuilder();
            bool first = true;
            while (true)
            {
                if (AtEnd)
                    throw Error("Invalid capture group name");
                if (Peek() == '>')
                {
                    pos++;
                    break;
                }
                int cp;
                if (Peek() == '\\')
                {
                    pos++;
                    if (Peek() != 'u' || AtEnd)
                        throw Error("Invalid capture group name");
                    pos++;
                    cp = ParseUnicodeEscapeBody(allowBraces: true, combineSurrogates: true);
                    if (cp < 0)
                        throw Error("Invalid Unicode escape");
                }
                else
                {
                    char c = pattern[pos++];
                    cp = c;
                    if (char.IsHighSurrogate(c) && !AtEnd && char.IsLowSurrogate(Peek()))
                        cp = char.ConvertToUtf32(c, pattern[pos++]);
                }
                if (first ? !IsIdentifierStart(cp) : !IsIdentifierPart(cp))
                    throw Error("Invalid capture group name");
                name.Append(char.ConvertFromUtf32(cp));
                first = false;
            }
            if (first)
                throw Error("Invalid capture group name");
            return name.ToString();
        }

        private static bool IsIdentifierStart(int cp)
        {
            if (cp == '$' || cp == '_')
                return true;
            if (cp >= 0xD800 && cp <= 0xDFFF)
                return false;
            switch (CharUnicodeInfo.GetUnicodeCategory(cp))
            {
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.LetterNumber:
                    return true;
            }
            return false;
        }

        private static bool IsIdentifierPart(int cp)
        {
            if (IsIdentifierStart(cp) || cp == 0x200C || cp == 0x200D)
                return true;
            if (cp >= 0xD800 && cp <= 0xDFFF)
                return false;
            switch (CharUnicodeInfo.GetUnicodeCategory(cp))
            {
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.DecimalDigitNumber:
                case UnicodeCategory.ConnectorPunctuation:
                    return true;
            }
            return false;
        }



        //     ESCAPES
        //_________________________________________________________________________________________

        /// <summary>
        /// Parses '\' AtomEscape outside a character class.
        /// </summary>
        private void ParseAtomEscape()
        {
            pos++;
            if (AtEnd)
                throw Error("\\ at end of pattern");
            char c = Peek();

            // Backreferences.
            if (c >= '1' && c <= '9')
            {
                int start = pos;
                TryParseDecimal(out double number);
                if (number <= totalGroupCount)
                {
                    AppendBackreference(new[] { (int)number });
                    return;
                }
                if (unicode)
                    throw Error("Invalid escape");
                pos = start;
                AppendLiteral(ParseLegacyOctalOrIdentity());
                return;
            }

            if (c == 'k')
            {
                if (unicode || groupNumbers != null)
                {
                    pos++;
                    if (Peek() != '<' || AtEnd)
                        throw Error("Invalid named reference");
                    pos++;
                    string name = ParseGroupName();
                    if (groupNumbers == null || !groupNumbers.TryGetValue(name, out var numbers))
                        throw Error("Invalid named capture referenced");
                    AppendBackreference(numbers);
                    return;
                }
                pos++;
                AppendLiteral('k');
                return;
            }

            // Character class escapes.
            var set = TryParseCharacterClassEscape(out bool negated, out int[][] strings);
            if (strings != null)
            {
                // A property of strings (v flag only).
                if (negated)
                    throw Error("Invalid property name");
                AppendClassSet(ClassSet.FromSequences(strings, this), negated: false);
                return;
            }
            if (set != null)
            {
                // With the i flag, \P{...}, \W, \D and \S are the complement of the set, matched
                // case-insensitively (in v mode, the complement of the case-closed set).
                if (negated && unicode && ignoreCase)
                    AppendSet((unicodeSets ? CaseFolding.Close(set, unicode: true) : set).Complement(MaxCodePoint), negated: false);
                else
                    AppendSet(set, negated);
                return;
            }

            // Annex B: '\c' that is not followed by a letter is a backslash.
            if (c == 'c' && !unicode && !IsAsciiLetter(Peek(1)))
            {
                AppendLiteral('\\');
                return;
            }

            AppendLiteral(ParseCharacterEscape(inClass: false));
        }

        /// <summary>
        /// Outputs a backreference to the given groups (more than one for a duplicate name). A
        /// backreference to a group that did not participate matches the empty string.
        /// </summary>
        private void AppendBackreference(IList<int> numbers)
        {
            output.Append(ignoreCase ? "(?i:" : "(?:");
            for (int i = 0; i < numbers.Count; i++)
            {
                if (i > 0)
                    output.Append('|');
                output.Append("(?(").Append(numbers[i]).Append(")\\").Append(numbers[i]);
            }
            for (int i = 0; i < numbers.Count; i++)
                output.Append(')');
            output.Append(')');
            nullable = true;
        }

        /// <summary>
        /// Parses \d, \D, \s, \S, \w, \W, \p{...} and \P{...} (the backslash has been read).
        /// Returns <c>null</c> (without moving) if the escape is not one of them.
        /// </summary>
        private CodePointSet TryParseCharacterClassEscape(out bool negated)
        {
            var result = TryParseCharacterClassEscape(out negated, out var strings);
            if (strings != null)
                throw Error("Invalid property name");
            return result;
        }

        /// <summary>
        /// Parses \d, \D, \s, \S, \w, \W, \p{...} and \P{...} (the backslash has been read).
        /// Returns <c>null</c> (without moving) if the escape is not one of them.  In v mode, a
        /// property of strings returns its code point sequences in <paramref name="strings"/>.
        /// </summary>
        private CodePointSet TryParseCharacterClassEscape(out bool negated, out int[][] strings)
        {
            negated = false;
            strings = null;
            char c = Peek();
            CodePointSet result;
            switch (c)
            {
                case 'd': case 'D': result = CodePointSet.Digits; break;
                case 's': case 'S': result = CodePointSet.WhiteSpace; break;
                case 'w': case 'W': result = WordCharacters(); break;
                case 'p':
                case 'P':
                    if (!unicode)
                        return null;
                    pos++;
                    negated = c == 'P';
                    return ParseUnicodeProperty(out strings);
                default:
                    return null;
            }
            negated = char.IsUpper(c);
            pos++;
            return result;
        }

        /// <summary>
        /// The characters matched by \w (with the u and i flags, it also matches U+017F and
        /// U+212A, which are case variants of 's' and 'k').
        /// </summary>
        private CodePointSet WordCharacters()
        {
            if (unicode && ignoreCase)
                return CodePointSet.WordCharactersUnicodeIgnoreCase;
            return CodePointSet.WordCharacters;
        }

        /// <summary>
        /// A .NET character class for the word characters, for \b and \B.
        /// </summary>
        private string WordCharacterClass()
        {
            return unicode && ignoreCase ? @"[a-zA-Z0-9_\u017F\u212A]" : "[a-zA-Z0-9_]";
        }

        /// <summary>
        /// Parses a CharacterEscape (the backslash has been read) and returns the code point.
        /// </summary>
        private int ParseCharacterEscape(bool inClass)
        {
            char c = pattern[pos++];
            switch (c)
            {
                case 'f': return '\f';
                case 'n': return '\n';
                case 'r': return '\r';
                case 't': return '\t';
                case 'v': return '\v';
                case 'c':
                    if (IsAsciiLetter(Peek()) && !AtEnd)
                        return pattern[pos++] % 32;
                    if (!unicode && inClass && (char.IsDigit(Peek()) || Peek() == '_') && !AtEnd)
                        return pattern[pos++] % 32;
                    if (!unicode && inClass)
                    {
                        // Annex B: the backslash is a character, then 'c' is read again.
                        pos--;
                        return '\\';
                    }
                    throw Error("Invalid unicode escape");
                case '0':
                    if (!(Peek() >= '0' && Peek() <= '9') || AtEnd)
                        return 0;
                    if (unicode)
                        throw Error("Invalid decimal escape");
                    pos--;
                    return ParseLegacyOctalOrIdentity();
                case 'x':
                {
                    int value = ParseHexDigits(2);
                    if (value >= 0)
                        return value;
                    if (unicode)
                        throw Error("Invalid escape");
                    return 'x';
                }
                case 'u':
                {
                    int value = ParseUnicodeEscapeBody(allowBraces: unicode, combineSurrogates: unicode);
                    if (value >= 0)
                        return value;
                    if (unicode)
                        throw Error("Invalid Unicode escape");
                    return 'u';
                }
                case '-':
                    if (unicode && !inClass)
                        throw Error("Invalid escape");
                    return '-';
            }
            if (c >= '1' && c <= '9')
            {
                // Only reachable in a character class.
                if (unicode)
                    throw Error("Invalid class escape");
                pos--;
                return ParseLegacyOctalOrIdentity();
            }
            if (unicode)
            {
                if ("^$\\.*+?()[]{}|/".IndexOf(c) >= 0)
                    return c;
                throw Error("Invalid escape");
            }
            return c;
        }

        /// <summary>
        /// Annex B: parses a legacy octal escape (\0 to \377), or returns the digit 8 or 9.
        /// </summary>
        private int ParseLegacyOctalOrIdentity()
        {
            char c = pattern[pos];
            if (c == '8' || c == '9')
            {
                pos++;
                return c;
            }
            int value = c - '0';
            pos++;
            int maxDigits = value <= 3 ? 3 : 2;
            for (int i = 1; i < maxDigits && !AtEnd && Peek() >= '0' && Peek() <= '7'; i++)
                value = value * 8 + (pattern[pos++] - '0');
            return value;
        }

        /// <summary>
        /// Parses the given number of hex digits. Returns -1 (without moving) if they are missing.
        /// </summary>
        private int ParseHexDigits(int count)
        {
            if (pos + count > pattern.Length)
                return -1;
            int value = 0;
            for (int i = 0; i < count; i++)
            {
                int digit = HexValue(pattern[pos + i]);
                if (digit < 0)
                    return -1;
                value = value * 16 + digit;
            }
            pos += count;
            return value;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        /// <summary>
        /// Parses the part of a \u escape after the 'u'. Returns -1 (without moving) if it is
        /// invalid.
        /// </summary>
        private int ParseUnicodeEscapeBody(bool allowBraces, bool combineSurrogates)
        {
            int start = pos;
            if (allowBraces && Peek() == '{' && !AtEnd)
            {
                pos++;
                int value = 0, digits = 0;
                while (!AtEnd && HexValue(Peek()) >= 0)
                {
                    value = value * 16 + HexValue(pattern[pos++]);
                    digits++;
                    if (value > MaxCodePoint)
                    {
                        pos = start;
                        return -1;
                    }
                }
                if (digits == 0 || Peek() != '}' || AtEnd)
                {
                    pos = start;
                    return -1;
                }
                pos++;
                return value;
            }
            int unit = ParseHexDigits(4);
            if (unit < 0)
                return -1;
            if (combineSurrogates && char.IsHighSurrogate((char)unit) && Peek() == '\\' && Peek(1) == 'u')
            {
                int saved = pos;
                pos += 2;
                int low = ParseHexDigits(4);
                if (low >= 0 && char.IsLowSurrogate((char)low))
                    return char.ConvertToUtf32((char)unit, (char)low);
                pos = saved;
            }
            return unit;
        }

        private static bool IsAsciiLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');



        //     CHARACTER CLASSES
        //_________________________________________________________________________________________

        /// <summary>
        /// CharacterClass :: '[' '^'? ClassContents ']'
        /// </summary>
        private void ParseCharacterClass()
        {
            if (unicodeSets)
            {
                ParseClassSetCharacterClass();
                return;
            }
            pos++;
            bool negated = false;
            if (Peek() == '^' && !AtEnd)
            {
                negated = true;
                pos++;
            }
            var set = new CodePointSet();
            while (true)
            {
                if (AtEnd)
                    throw Error("Unterminated character class");
                if (Peek() == ']')
                {
                    pos++;
                    break;
                }
                var left = ParseClassAtom(out int leftChar);
                if (Peek() == '-' && Peek(1) != ']' && pos + 1 < pattern.Length)
                {
                    pos++;
                    var right = ParseClassAtom(out int rightChar);
                    if (left != null || right != null)
                    {
                        // Annex B: a range with a class escape is a union with '-'.
                        if (unicode)
                            throw Error("Invalid character class");
                        AddClassAtom(set, left, leftChar);
                        set.Add('-');
                        AddClassAtom(set, right, rightChar);
                        continue;
                    }
                    if (leftChar > rightChar)
                        throw Error("Range out of order in character class");
                    set.Add(leftChar, rightChar);
                    continue;
                }
                AddClassAtom(set, left, leftChar);
            }
            AppendSet(set, negated);
        }

        private static void AddClassAtom(CodePointSet set, CodePointSet atomSet, int atomChar)
        {
            if (atomSet != null)
                set.Add(atomSet);
            else
                set.Add(atomChar);
        }

        /// <summary>
        /// Parses a ClassAtom. Returns the set for a class escape (such as \d), or <c>null</c>
        /// and the code point of the character.
        /// </summary>
        private CodePointSet ParseClassAtom(out int codePoint)
        {
            codePoint = 0;
            if (Peek() != '\\')
            {
                codePoint = ReadPatternCodePoint();
                return null;
            }
            pos++;
            if (AtEnd)
                throw Error("\\ at end of pattern");
            if (Peek() == 'b')
            {
                pos++;
                codePoint = '\b';
                return null;
            }
            var set = TryParseCharacterClassEscape(out bool negated);
            if (set != null)
                return negated ? set.Complement(unicode ? MaxCodePoint : 0xFFFF) : set;
            if (Peek() == 'k' && !unicode)
            {
                // Annex B: \k is an identity escape if the pattern has no group names.
                if (groupNumbers != null)
                    throw Error("Invalid escape");
                pos++;
                codePoint = 'k';
                return null;
            }
            codePoint = ParseCharacterEscape(inClass: true);
            return null;
        }

        /// <summary>
        /// Outputs a set of characters.
        /// </summary>
        private void AppendSet(CodePointSet set, bool negated)
        {
            if (ignoreCase)
                set = CaseFolding.Close(set, unicode);
            if (!unicode)
            {
                if (set.IsEmpty)
                {
                    // [] matches nothing, [^] matches any character.
                    output.Append(negated ? @"[\s\S]" : "(?!)");
                    return;
                }
                output.Append(negated ? "[^" : "[");
                set.AppendClassRanges(output);
                output.Append(']');
                return;
            }
            if (negated)
            {
                // A code point that is not in the set (the lookahead keeps case-insensitive
                // matching right).  The group is atomic so that backtracking never splits a
                // surrogate pair.
                output.Append("(?:(?!");
                set.AppendUnicode(output);
                output.Append(@")(?>[\uD800-\uDBFF][\uDC00-\uDFFF]|[\s\S]))");
                return;
            }
            set.AppendUnicode(output);
        }

        /// <summary>
        /// Outputs a character.
        /// </summary>
        private void AppendLiteral(int codePoint)
        {
            if (ignoreCase)
            {
                var equivalents = CaseFolding.GetEquivalents(codePoint, unicode);
                if (equivalents != null)
                {
                    var set = new CodePointSet();
                    foreach (int equivalent in equivalents)
                        set.Add(equivalent);
                    AppendSet(set, negated: false);
                    return;
                }
            }
            if (codePoint > 0xFFFF)
            {
                string s = char.ConvertFromUtf32(codePoint);
                CodePointSet.AppendUnit(output, s[0]);
                CodePointSet.AppendUnit(output, s[1]);
            }
            else if (unicode && codePoint >= 0xD800 && codePoint <= 0xDBFF)
            {
                CodePointSet.AppendUnit(output, (char)codePoint);
                output.Append(@"(?![\uDC00-\uDFFF])");
            }
            else if (unicode && codePoint >= 0xDC00 && codePoint <= 0xDFFF)
            {
                output.Append(@"(?<![\uD800-\uDBFF])");
                CodePointSet.AppendUnit(output, (char)codePoint);
            }
            else
                CodePointSet.AppendUnit(output, (char)codePoint);
        }



        //     CHARACTER CLASSES (v FLAG)
        //_________________________________________________________________________________________

        /// <summary>
        /// The value of a character class in v mode: a set of code points and a set of strings
        /// (of zero or more than one code point).  With the i flag, the code points are closed
        /// under case folding and the strings are case-folded, so that the set operations can
        /// be done on them directly.
        /// </summary>
        private sealed class ClassSet
        {
            public CodePointSet Chars = new CodePointSet();
            public HashSet<string> Strings = new HashSet<string>(StringComparer.Ordinal);

            /// <summary> The MayContainStrings static semantics of the class (a negated class
            /// cannot contain strings). </summary>
            public bool MayContainStrings;

            public static ClassSet FromChars(CodePointSet chars, RegExpTranslator translator)
            {
                return new ClassSet { Chars = translator.ignoreCase ? CaseFolding.Close(chars, unicode: true) : new CodePointSet().Add(chars) };
            }

            public static ClassSet FromSequences(int[][] sequences, RegExpTranslator translator)
            {
                var result = new ClassSet { MayContainStrings = true };
                var chars = new CodePointSet();
                foreach (var sequence in sequences)
                {
                    if (sequence.Length == 1)
                        chars.Add(sequence[0]);
                    else
                        result.Strings.Add(translator.MakeString(sequence));
                }
                result.Chars = translator.ignoreCase ? CaseFolding.Close(chars, unicode: true) : chars;
                return result;
            }

            public static ClassSet Union(ClassSet a, ClassSet b)
            {
                var result = new ClassSet
                {
                    Chars = new CodePointSet().Add(a.Chars).Add(b.Chars),
                    MayContainStrings = a.MayContainStrings || b.MayContainStrings,
                };
                result.Strings.UnionWith(a.Strings);
                result.Strings.UnionWith(b.Strings);
                return result;
            }

            public static ClassSet Intersection(ClassSet a, ClassSet b)
            {
                var result = new ClassSet
                {
                    Chars = a.Chars.Intersect(b.Chars),
                    MayContainStrings = a.MayContainStrings && b.MayContainStrings,
                };
                result.Strings.UnionWith(a.Strings);
                result.Strings.IntersectWith(b.Strings);
                return result;
            }

            public static ClassSet Subtraction(ClassSet a, ClassSet b)
            {
                var result = new ClassSet
                {
                    Chars = a.Chars.Subtract(b.Chars),
                    MayContainStrings = a.MayContainStrings,
                };
                result.Strings.UnionWith(a.Strings);
                result.Strings.ExceptWith(b.Strings);
                return result;
            }
        }

        /// <summary>
        /// Converts a sequence of code points to a string (case-folded with the i flag).
        /// </summary>
        private string MakeString(IEnumerable<int> codePoints)
        {
            var result = new StringBuilder();
            foreach (int codePoint in codePoints)
            {
                int c = codePoint;
                if (ignoreCase)
                {
                    var equivalents = CaseFolding.GetEquivalents(c, unicode: true);
                    if (equivalents != null)
                    {
                        foreach (int equivalent in equivalents)
                            c = Math.Min(c, equivalent);
                    }
                }
                if (c > 0xFFFF)
                    result.Append(char.ConvertFromUtf32(c));
                else
                    result.Append((char)c);
            }
            return result.ToString();
        }

        /// <summary>
        /// Returns the code points of a string; a lone surrogate is a code point of its own.
        /// </summary>
        private static List<int> ToCodePoints(string s)
        {
            var result = new List<int>(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    result.Add(char.ConvertToUtf32(s[i], s[i + 1]));
                    i++;
                }
                else
                    result.Add(s[i]);
            }
            return result;
        }

        private bool IsAt(string text) => pos + text.Length <= pattern.Length && string.CompareOrdinal(pattern, pos, text, 0, text.Length) == 0;

        /// <summary>
        /// CharacterClass in v mode :: '[' '^'? ClassSetExpression ']'
        /// </summary>
        private void ParseClassSetCharacterClass()
        {
            pos++;
            bool negated = false;
            if (Peek() == '^' && !AtEnd)
            {
                negated = true;
                pos++;
            }
            var set = ParseClassSetContents();
            if (negated && set.MayContainStrings)
                throw Error("Negated character class may contain strings");
            AppendClassSet(set, negated);
        }

        /// <summary>
        /// ClassSetExpression :: ClassUnion | ClassIntersection | ClassSubtraction, followed by
        /// ']' (which is consumed).
        /// </summary>
        private ClassSet ParseClassSetContents()
        {
            if (Peek() == ']' && !AtEnd)
            {
                pos++;
                return new ClassSet();
            }
            var result = ParseClassSetOperand(out int firstChar, out bool firstIsChar);
            bool firstIsRange = false;
            if (firstIsChar && IsClassSetRangeDash())
            {
                result = ParseClassSetRange(firstChar);
                firstIsRange = true;
            }
            if (!firstIsRange && (IsAt("&&") || IsAt("--")))
            {
                // ClassIntersection or ClassSubtraction: all the operators are the same.
                string op = IsAt("&&") ? "&&" : "--";
                while (IsAt(op))
                {
                    pos += 2;
                    if (op == "&&" && Peek() == '&' && !AtEnd)
                        throw Error("Invalid set operation in character class");
                    var operand = ParseClassSetOperand(out _, out _);
                    result = op == "&&" ? ClassSet.Intersection(result, operand) : ClassSet.Subtraction(result, operand);
                }
                if (AtEnd)
                    throw Error("Unterminated character class");
                if (Peek() != ']')
                    throw Error("Invalid set operation in character class");
                pos++;
                return result;
            }

            // ClassUnion.
            while (true)
            {
                if (AtEnd)
                    throw Error("Unterminated character class");
                if (Peek() == ']')
                {
                    pos++;
                    return result;
                }
                if (IsAt("&&") || IsAt("--"))
                    throw Error("Invalid set operation in character class");
                var operand = ParseClassSetOperand(out int c, out bool isChar);
                if (isChar && IsClassSetRangeDash())
                    operand = ParseClassSetRange(c);
                result = ClassSet.Union(result, operand);
            }
        }

        /// <summary>
        /// Determines whether the next character is the '-' of a ClassSetRange.
        /// </summary>
        private bool IsClassSetRangeDash() => Peek() == '-' && !AtEnd && !IsAt("--");

        /// <summary>
        /// ClassSetRange :: ClassSetCharacter '-' ClassSetCharacter (the first character and
        /// the '-' have been read up to the '-').
        /// </summary>
        private ClassSet ParseClassSetRange(int start)
        {
            pos++;
            if (AtEnd)
                throw Error("Unterminated character class");
            if (Peek() == '[' || (Peek() == '\\' && (Peek(1) == 'q' || "dDsSwWpP".IndexOf(Peek(1)) >= 0)))
                throw Error("Invalid character class");
            int end = ParseClassSetCharacter();
            if (start > end)
                throw Error("Range out of order in character class");
            return ClassSet.FromChars(new CodePointSet().Add(start, end), this);
        }

        /// <summary>
        /// ClassSetOperand :: NestedClass | ClassStringDisjunction | ClassSetCharacter.
        /// </summary>
        /// <param name="codePoint"> The character, for a ClassSetCharacter. </param>
        /// <param name="isChar"> <c>true</c> if the operand is a ClassSetCharacter. </param>
        private ClassSet ParseClassSetOperand(out int codePoint, out bool isChar)
        {
            codePoint = 0;
            isChar = false;
            if (AtEnd)
                throw Error("Unterminated character class");
            char c = Peek();
            if (c == '[')
            {
                // NestedClass.
                pos++;
                bool negated = false;
                if (Peek() == '^' && !AtEnd)
                {
                    negated = true;
                    pos++;
                }
                var inner = ParseClassSetContents();
                if (!negated)
                    return inner;
                if (inner.MayContainStrings)
                    throw Error("Negated character class may contain strings");
                return new ClassSet { Chars = inner.Chars.Complement(MaxCodePoint) };
            }
            if (c == '\\')
            {
                char escape = Peek(1);
                if (escape == 'q')
                {
                    pos += 2;
                    if (Peek() != '{' || AtEnd)
                        throw Error("Invalid escape");
                    pos++;
                    return ParseClassStringDisjunction();
                }
                if ("dDsSwWpP".IndexOf(escape) >= 0 && pos + 1 < pattern.Length)
                {
                    pos++;
                    var set = TryParseCharacterClassEscape(out bool negated, out int[][] strings);
                    if (strings != null)
                    {
                        if (negated)
                            throw Error("Invalid property name");
                        return ClassSet.FromSequences(strings, this);
                    }
                    var result = ClassSet.FromChars(set, this);
                    if (negated)
                        result.Chars = result.Chars.Complement(MaxCodePoint);
                    return result;
                }
            }
            codePoint = ParseClassSetCharacter();
            isChar = true;
            return ClassSet.FromChars(new CodePointSet().Add(codePoint), this);
        }

        /// <summary>
        /// ClassStringDisjunction :: '\q{' ClassString ('|' ClassString)* '}' (the '\q{' has been
        /// read).
        /// </summary>
        private ClassSet ParseClassStringDisjunction()
        {
            var chars = new CodePointSet();
            var result = new ClassSet();
            var current = new List<int>();
            while (true)
            {
                if (AtEnd)
                    throw Error("Unterminated character class");
                char c = Peek();
                if (c == '}' || c == '|')
                {
                    pos++;
                    if (current.Count == 1)
                        chars.Add(current[0]);
                    else
                    {
                        result.Strings.Add(MakeString(current));
                        result.MayContainStrings = true;
                    }
                    current.Clear();
                    if (c == '}')
                        break;
                    continue;
                }
                current.Add(ParseClassSetCharacter());
            }
            result.Chars = ignoreCase ? CaseFolding.Close(chars, unicode: true) : chars;
            return result;
        }

        /// <summary>
        /// ClassSetCharacter: a character other than a ClassSetSyntaxCharacter and the first of
        /// a ClassSetReservedDoublePunctuator, or an escape.
        /// </summary>
        private int ParseClassSetCharacter()
        {
            if (AtEnd)
                throw Error("Unterminated character class");
            char c = Peek();
            if (c == '\\')
            {
                pos++;
                if (AtEnd)
                    throw Error("\\ at end of pattern");
                char escape = Peek();
                if (escape == 'b')
                {
                    pos++;
                    return '\b';
                }
                if ("&-!#%,:;<=>@`~".IndexOf(escape) >= 0)
                {
                    pos++;
                    return escape;
                }
                return ParseCharacterEscape(inClass: true);
            }
            if ("()[]{}/-|".IndexOf(c) >= 0)
                throw Error("Invalid character in character class");
            if ("&!#$%*+,.:;<=>?@^`~".IndexOf(c) >= 0 && Peek(1) == c && pos + 1 < pattern.Length)
                throw Error("Invalid set operation in character class");
            return ReadPatternCodePoint();
        }

        /// <summary>
        /// Outputs the value of a v mode character class: the strings (longest first), then the
        /// characters, then the empty string.
        /// </summary>
        private void AppendClassSet(ClassSet set, bool negated)
        {
            bool hasEmpty = set.Strings.Contains(string.Empty);
            int stringCount = set.Strings.Count - (hasEmpty ? 1 : 0);
            if (negated || (stringCount == 0 && !hasEmpty))
            {
                AppendSet(set.Chars, negated);
                return;
            }
            output.Append("(?:");
            bool any = false;
            if (stringCount > 0)
            {
                // The strings are matched with a trie: of the strings that match at a position
                // (which are prefixes of each other), the longest is tried first.
                var root = new TrieNode();
                foreach (var s in set.Strings)
                {
                    if (s.Length == 0)
                        continue;
                    var node = root;
                    foreach (int codePoint in ToCodePoints(s))
                    {
                        if (!node.Children.TryGetValue(codePoint, out var child))
                            node.Children[codePoint] = child = new TrieNode();
                        node = child;
                    }
                    node.Terminal = true;
                }
                AppendTrie(root);
                any = true;
            }
            if (!set.Chars.IsEmpty)
            {
                if (any)
                    output.Append('|');
                AppendSet(set.Chars, negated: false);
                any = true;
            }
            if (hasEmpty && any)
                output.Append('|');
            output.Append(')');
        }

        private sealed class TrieNode
        {
            public readonly SortedDictionary<int, TrieNode> Children = new SortedDictionary<int, TrieNode>();
            public bool Terminal;
        }

        private void AppendTrie(TrieNode node)
        {
            int count = node.Children.Count + (node.Terminal ? 1 : 0);
            if (node.Children.Count == 0)
                return;
            bool group = count > 1;
            if (group)
                output.Append("(?:");
            bool first = true;
            foreach (var pair in node.Children)
            {
                if (!first)
                    output.Append('|');
                first = false;
                AppendLiteral(pair.Key);
                AppendTrie(pair.Value);
            }
            if (node.Terminal)
                output.Append('|');
            if (group)
                output.Append(')');
        }



        //     UNICODE PROPERTIES
        //_________________________________________________________________________________________

        private static readonly Dictionary<string, string> generalCategoryAliases = CreateGeneralCategoryAliases();
        private static readonly Dictionary<string, CodePointSet> propertyCache = new Dictionary<string, CodePointSet>();

        /// <summary>
        /// Parses {Name} or {Name=Value} after \p or \P.  In v mode, a property of strings
        /// returns <c>null</c> and its code point sequences in <paramref name="strings"/>.
        /// </summary>
        private CodePointSet ParseUnicodeProperty(out int[][] strings)
        {
            strings = null;
            if (Peek() != '{' || AtEnd)
                throw Error("Invalid property name");
            int end = pattern.IndexOf('}', pos);
            if (end < 0)
                throw Error("Invalid property name");
            string text = pattern.Substring(pos + 1, end - pos - 1);
            pos = end + 1;
            string name = text, value = null;
            int equals = text.IndexOf('=');
            if (equals >= 0)
            {
                name = text.Substring(0, equals);
                value = text.Substring(equals + 1);
            }

            CodePointSet result = null;
            if (value == null)
            {
                // A general category value, or a binary property.
                if (generalCategoryAliases.TryGetValue(name, out var category))
                    result = GetGeneralCategory(category);
                else
                    result = GetBinaryProperty(name);
            }
            else if (name == "General_Category" || name == "gc")
            {
                if (generalCategoryAliases.TryGetValue(value, out var category))
                    result = GetGeneralCategory(category);
            }
            else if (name == "Script" || name == "sc")
                result = GetCachedSet("sc=" + value, () => UnicodePropertyData.GetScript(value, extensions: false));
            else if (name == "Script_Extensions" || name == "scx")
                result = GetCachedSet("scx=" + value, () => UnicodePropertyData.GetScript(value, extensions: true));
            if (result == null && value == null && unicodeSets)
            {
                strings = UnicodePropertyData.GetStringProperty(name);
                if (strings != null)
                    return null;
            }
            if (result == null)
                throw Error($"Invalid or unsupported property name '{text}'");
            return result;
        }

        /// <summary>
        /// Gets the code points of a binary property (e.g. "Alphabetic"), or <c>null</c> if the
        /// name is not a binary property.
        /// </summary>
        private static CodePointSet GetBinaryProperty(string name)
        {
            switch (name)
            {
                case "Any":
                    return new CodePointSet().Add(0, MaxCodePoint);
                case "ASCII":
                    return new CodePointSet().Add(0, 0x7F);
                case "Assigned":
                    return GetGeneralCategory("Cn").Complement(MaxCodePoint);
            }
            return GetCachedSet(name, () => UnicodePropertyData.GetBinaryProperty(name));
        }

        /// <summary>
        /// Gets the code points of a general category (a short name such as "Lu", or a group
        /// such as "L" or "LC"), according to the embedded Unicode data.
        /// </summary>
        private static CodePointSet GetGeneralCategory(string category)
        {
            return GetCachedSet("gc=" + category, () =>
            {
                var ranges = new List<int>();
                foreach (var leaf in generalCategoryLeaves)
                {
                    if (category == "LC" ? (leaf == "Lu" || leaf == "Ll" || leaf == "Lt") :
                        category.Length == 1 ? leaf[0] == category[0] : leaf == category)
                        ranges.AddRange(UnicodePropertyData.GetGeneralCategory(leaf));
                }
                return ranges.ToArray();
            });
        }

        private static readonly string[] generalCategoryLeaves =
        {
            "Lu", "Ll", "Lt", "Lm", "Lo", "Mn", "Mc", "Me", "Nd", "Nl", "No", "Pc", "Pd", "Ps", "Pe",
            "Pi", "Pf", "Po", "Sm", "Sc", "Sk", "So", "Zs", "Zl", "Zp", "Cc", "Cf", "Cs", "Co", "Cn",
        };

        /// <summary>
        /// Gets a cached code point set, creating it from (start, end) pairs the first time.
        /// The ranges function returns <c>null</c> if the property does not exist.
        /// </summary>
        private static CodePointSet GetCachedSet(string key, Func<int[]> getRanges)
        {
            lock (propertyCache)
            {
                if (propertyCache.TryGetValue(key, out var cached))
                    return cached;
                var ranges = getRanges();
                CodePointSet result = null;
                if (ranges != null)
                {
                    result = new CodePointSet();
                    for (int i = 0; i < ranges.Length; i += 2)
                        result.Add(ranges[i], ranges[i + 1]);
                }
                propertyCache[key] = result;
                return result;
            }
        }

        private static Dictionary<string, string> CreateGeneralCategoryAliases()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            void Add(string shortName, params string[] longNames)
            {
                result[shortName] = shortName;
                foreach (var name in longNames)
                    result[name] = shortName;
            }
            Add("L", "Letter");
            Add("LC", "Cased_Letter");
            Add("Lu", "Uppercase_Letter");
            Add("Ll", "Lowercase_Letter");
            Add("Lt", "Titlecase_Letter");
            Add("Lm", "Modifier_Letter");
            Add("Lo", "Other_Letter");
            Add("M", "Mark", "Combining_Mark");
            Add("Mn", "Nonspacing_Mark");
            Add("Mc", "Spacing_Mark");
            Add("Me", "Enclosing_Mark");
            Add("N", "Number");
            Add("Nd", "Decimal_Number", "digit");
            Add("Nl", "Letter_Number");
            Add("No", "Other_Number");
            Add("P", "Punctuation", "punct");
            Add("Pc", "Connector_Punctuation");
            Add("Pd", "Dash_Punctuation");
            Add("Ps", "Open_Punctuation");
            Add("Pe", "Close_Punctuation");
            Add("Pi", "Initial_Punctuation");
            Add("Pf", "Final_Punctuation");
            Add("Po", "Other_Punctuation");
            Add("S", "Symbol");
            Add("Sm", "Math_Symbol");
            Add("Sc", "Currency_Symbol");
            Add("Sk", "Modifier_Symbol");
            Add("So", "Other_Symbol");
            Add("Z", "Separator");
            Add("Zs", "Space_Separator");
            Add("Zl", "Line_Separator");
            Add("Zp", "Paragraph_Separator");
            Add("C", "Other");
            Add("Cc", "Control", "cntrl");
            Add("Cf", "Format");
            Add("Cs", "Surrogate");
            Add("Co", "Private_Use");
            Add("Cn", "Unassigned");
            return result;
        }



        //     SOURCE
        //_________________________________________________________________________________________

        /// <summary>
        /// Implements EscapeRegExpPattern: the value of the source property, which can be used
        /// in a regular expression literal.
        /// </summary>
        /// <param name="pattern"> The pattern. </param>
        /// <returns> The escaped pattern. </returns>
        public static string EscapeSource(string pattern)
        {
            if (pattern.Length == 0)
                return "(?:)";
            StringBuilder result = null;
            bool inClass = false;
            for (int i = 0; i < pattern.Length; i++)
            {
                char c = pattern[i];
                string replacement = null;
                if (c == '\\' && i + 1 < pattern.Length)
                {
                    // Keep the escape, but escape a line terminator after the backslash.
                    char next = pattern[i + 1];
                    if (next == '\n' || next == '\r' || next == '\u2028' || next == '\u2029')
                    {
                        replacement = EscapeLineTerminator(next);
                        result = result ?? new StringBuilder(pattern, 0, i, pattern.Length + 8);
                        result.Append(replacement);
                        i++;
                        continue;
                    }
                    result?.Append(c).Append(next);
                    i++;
                    continue;
                }
                if (c == '[')
                    inClass = true;
                else if (c == ']')
                    inClass = false;
                else if (c == '/' && !inClass)
                    replacement = "\\/";
                else if (c == '\n' || c == '\r' || c == '\u2028' || c == '\u2029')
                    replacement = EscapeLineTerminator(c);
                if (replacement != null)
                {
                    result = result ?? new StringBuilder(pattern, 0, i, pattern.Length + 8);
                    result.Append(replacement);
                }
                else
                    result?.Append(c);
            }
            return result?.ToString() ?? pattern;
        }

        private static string EscapeLineTerminator(char c)
        {
            switch (c)
            {
                case '\n': return "\\n";
                case '\r': return "\\r";
                case '\u2028': return "\\u2028";
                default: return "\\u2029";
            }
        }
    }

    /// <summary>
    /// Case-insensitive matching per the Canonicalize operation of the spec: without the u flag
    /// characters are compared by their simple uppercase mapping (but a non-ASCII character
    /// does not match an ASCII one); with the u flag by simple case folding.
    /// </summary>
    internal static class CaseFolding
    {
        private static Dictionary<int, int[]> legacyClasses, unicodeClasses;
        private static readonly object initLock = new object();

        /// <summary>
        /// Returns the characters that match the given character case-insensitively (including
        /// itself), or <c>null</c> if it only matches itself.
        /// </summary>
        public static int[] GetEquivalents(int codePoint, bool unicode)
        {
            return GetClasses(unicode).TryGetValue(codePoint, out var result) ? result : null;
        }

        /// <summary>
        /// Returns the set with all the case-insensitive equivalents of its characters added.
        /// </summary>
        public static CodePointSet Close(CodePointSet set, bool unicode)
        {
            var result = new CodePointSet().Add(set);
            foreach (var pair in GetClasses(unicode))
            {
                if (set.Contains(pair.Key))
                {
                    foreach (int equivalent in pair.Value)
                        result.Add(equivalent);
                }
            }
            return result;
        }

        private static Dictionary<int, int[]> GetClasses(bool unicode)
        {
            var result = unicode ? unicodeClasses : legacyClasses;
            if (result != null)
                return result;
            lock (initLock)
            {
                result = unicode ? unicodeClasses : legacyClasses;
                if (result != null)
                    return result;
                var groups = new Dictionary<int, List<int>>();
                int max = unicode ? 0x1FFFF : 0xFFFF;
                for (int c = 0; c <= max; c++)
                {
                    if (c >= 0xD800 && c <= 0xDFFF)
                        continue;
                    int canonical = unicode ? Fold(c) : CanonicalizeLegacy(c);
                    if (!groups.TryGetValue(canonical, out var list))
                        groups[canonical] = list = new List<int>();
                    list.Add(c);
                }
                result = new Dictionary<int, int[]>();
                foreach (var list in groups.Values)
                {
                    if (list.Count < 2)
                        continue;
                    var array = list.ToArray();
                    foreach (int c in array)
                        result[c] = array;
                }
                if (unicode)
                    unicodeClasses = result;
                else
                    legacyClasses = result;
                return result;
            }
        }

        /// <summary>
        /// Canonicalize without the u flag: the simple uppercase mapping, unless the full
        /// mapping is more than one character or maps a non-ASCII character to an ASCII one.
        /// </summary>
        private static int CanonicalizeLegacy(int c)
        {
            // Characters whose full uppercase mapping has more than one character (the others in
            // SpecialCasing.txt have no simple uppercase mapping).
            if ((c >= 0x1F80 && c <= 0x1FAF) || c == 0x1FB3 || c == 0x1FBC || c == 0x1FC3 || c == 0x1FCC || c == 0x1FF3 || c == 0x1FFC)
                return c;
            int upper = char.ToUpperInvariant((char)c);
            if (c >= 128 && upper < 128)
                return c;
            return upper;
        }

        /// <summary>
        /// Simple case folding (the C and S mappings of CaseFolding.txt), computed as the
        /// lowercase of the uppercase mapping except for the characters where that differs.
        /// </summary>
        private static int Fold(int c)
        {
            // U+0130 and U+0131 only have Turkic (T) or full (F) foldings.
            if (c == 0x130 || c == 0x131)
                return c;

            // Characters without simple case mappings that have a simple (S) folding.
            switch (c)
            {
                case 0x1FD3: return 0x0390;
                case 0x1FE3: return 0x03B0;
                case 0xFB05: return 0xFB06;
            }
            var rune = new Rune(c);
            return Rune.ToLowerInvariant(Rune.ToUpperInvariant(rune)).Value;
        }
    }

    /// <summary>
    /// A set of code points, stored as sorted, non-overlapping ranges.
    /// </summary>
    internal sealed class CodePointSet
    {
        private readonly List<(int Start, int End)> ranges = new List<(int, int)>();

        public static readonly CodePointSet Digits = new CodePointSet().Add('0', '9');
        public static readonly CodePointSet WordCharacters = new CodePointSet().Add('a', 'z').Add('A', 'Z').Add('0', '9').Add('_');
        public static readonly CodePointSet WordCharactersUnicodeIgnoreCase = new CodePointSet().Add(WordCharacters).Add(0x017F).Add(0x212A);
        public static readonly CodePointSet WhiteSpace = new CodePointSet()
            .Add('\t', '\r').Add(' ').Add(0x00A0).Add(0x1680).Add(0x2000, 0x200A).Add(0x2028, 0x2029)
            .Add(0x202F).Add(0x205F).Add(0x3000).Add(0xFEFF);

        public bool IsEmpty => ranges.Count == 0;

        /// <summary>
        /// Determines whether the set contains the given code point.
        /// </summary>
        public bool Contains(int codePoint)
        {
            int low = 0, high = ranges.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (codePoint < ranges[middle].Start)
                    high = middle - 1;
                else if (codePoint > ranges[middle].End)
                    low = middle + 1;
                else
                    return true;
            }
            return false;
        }

        public CodePointSet Add(int codePoint) => Add(codePoint, codePoint);

        public CodePointSet Add(int start, int end)
        {
            // Find the insertion point and merge overlapping or adjacent ranges.
            int i = 0;
            while (i < ranges.Count && ranges[i].End < start - 1)
                i++;
            int j = i;
            while (j < ranges.Count && ranges[j].Start <= end + 1)
            {
                start = Math.Min(start, ranges[j].Start);
                end = Math.Max(end, ranges[j].End);
                j++;
            }
            ranges.RemoveRange(i, j - i);
            ranges.Insert(i, (start, end));
            return this;
        }

        public CodePointSet Add(CodePointSet other)
        {
            foreach (var range in other.ranges)
                Add(range.Start, range.End);
            return this;
        }

        /// <summary>
        /// Returns the code points that are in both sets.
        /// </summary>
        public CodePointSet Intersect(CodePointSet other)
        {
            const int max = 0x10FFFF;
            return Complement(max).Add(other.Complement(max)).Complement(max);
        }

        /// <summary>
        /// Returns the code points of this set that are not in the other set.
        /// </summary>
        public CodePointSet Subtract(CodePointSet other)
        {
            const int max = 0x10FFFF;
            return Complement(max).Add(other).Complement(max);
        }

        /// <summary>
        /// Returns the code points from 0 to <paramref name="max"/> that are not in the set.
        /// </summary>
        public CodePointSet Complement(int max)
        {
            var result = new CodePointSet();
            int next = 0;
            foreach (var range in ranges)
            {
                if (range.Start > max)
                    break;
                if (range.Start > next)
                    result.ranges.Add((next, range.Start - 1));
                next = range.End + 1;
            }
            if (next <= max)
                result.ranges.Add((next, max));
            return result;
        }

        /// <summary>
        /// Appends the ranges (UTF-16 code units only) for the inside of a .NET character class.
        /// </summary>
        public void AppendClassRanges(StringBuilder output)
        {
            foreach (var (start, end) in ranges)
            {
                if (start > 0xFFFF)
                    break;
                AppendUnit(output, (char)start);
                if (end > start)
                {
                    output.Append('-');
                    AppendUnit(output, (char)Math.Min(end, 0xFFFF));
                }
            }
        }

        /// <summary>
        /// Appends a .NET expression that matches one code point of the set, where a surrogate
        /// pair is one code point and a lone surrogate is matched only if it is not part of a pair.
        /// </summary>
        public void AppendUnicode(StringBuilder output)
        {
            var alternatives = new List<string>();
            var bmp = new StringBuilder();
            var high = new StringBuilder();
            var low = new StringBuilder();
            foreach (var (start, end) in ranges)
            {
                AppendPart(bmp, start, end, 0, 0xD7FF);
                AppendPart(high, start, end, 0xD800, 0xDBFF);
                AppendPart(low, start, end, 0xDC00, 0xDFFF);
                AppendPart(bmp, start, end, 0xE000, 0xFFFF);
            }
            if (bmp.Length > 0)
                alternatives.Add("[" + bmp + "]");
            AppendAstral(alternatives);
            if (high.Length > 0)
                alternatives.Add("[" + high + @"](?![\uDC00-\uDFFF])");
            if (low.Length > 0)
                alternatives.Add(@"(?<![\uD800-\uDBFF])[" + low + "]");
            if (alternatives.Count == 0)
                output.Append("(?!)");
            else
            {
                output.Append("(?:");
                output.Append(string.Join("|", alternatives));
                output.Append(')');
            }
        }

        private static void AppendPart(StringBuilder output, int start, int end, int min, int max)
        {
            start = Math.Max(start, min);
            end = Math.Min(end, max);
            if (start > end)
                return;
            AppendUnit(output, (char)start);
            if (end > start)
            {
                output.Append('-');
                AppendUnit(output, (char)end);
            }
        }

        /// <summary>
        /// Appends the surrogate pair sequences for the supplementary code points of the set.
        /// The pairs are grouped by high surrogate: high surrogates whose low surrogates are all
        /// in the set share one alternative, and runs of high surrogates with the same low
        /// surrogates share another, which keeps the number of alternatives small.
        /// </summary>
        private void AppendAstral(List<string> alternatives)
        {
            // The low surrogate ranges for each high surrogate, in order.
            var groups = new List<(char High, string Lows)>();
            var lows = new StringBuilder();
            int currentHigh = -1;
            void Flush()
            {
                if (currentHigh >= 0)
                    groups.Add(((char)currentHigh, lows.ToString()));
                lows.Clear();
            }
            foreach (var (rangeStart, end) in ranges)
            {
                if (end < 0x10000)
                    continue;
                for (int start = Math.Max(rangeStart, 0x10000); start <= end; )
                {
                    int high = 0xD800 + ((start - 0x10000) >> 10);
                    int blockEnd = Math.Min(end, 0x10000 + ((high - 0xD800 + 1) << 10) - 1);
                    if (high != currentHigh)
                    {
                        Flush();
                        currentHigh = high;
                    }
                    AppendUnit(lows, (char)(0xDC00 + ((start - 0x10000) & 0x3FF)));
                    if (blockEnd > start)
                    {
                        lows.Append('-');
                        AppendUnit(lows, (char)(0xDC00 + ((blockEnd - 0x10000) & 0x3FF)));
                    }
                    start = blockEnd + 1;
                }
            }
            Flush();
            if (groups.Count == 0)
                return;

            string allLows = @"\uDC00-\uDFFF";
            var full = new StringBuilder();
            var partial = new List<string>();
            for (int i = 0; i < groups.Count; )
            {
                // A run of consecutive high surrogates with the same low surrogates.
                int j = i + 1;
                while (j < groups.Count && groups[j].High == groups[j - 1].High + 1 && groups[j].Lows == groups[i].Lows)
                    j++;
                var highs = new StringBuilder();
                AppendUnit(highs, groups[i].High);
                if (j - 1 > i)
                {
                    highs.Append('-');
                    AppendUnit(highs, groups[j - 1].High);
                }
                if (groups[i].Lows == allLows)
                    full.Append(highs);
                else
                    partial.Add("[" + highs + "][" + groups[i].Lows + "]");
                i = j;
            }
            if (full.Length > 0)
                alternatives.Add("[" + full + "][" + allLows + "]");
            alternatives.AddRange(partial);
        }

        /// <summary>
        /// Appends a UTF-16 code unit in a form that is literal in a .NET pattern.
        /// </summary>
        public static void AppendUnit(StringBuilder output, char c)
        {
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                output.Append(c);
            else
                output.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
        }
    }
}
