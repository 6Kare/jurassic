using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Jurassic.Library
{
    /// <summary>
    /// The Unicode property data used by RegExp property escapes (\p{...} and \P{...}): general
    /// categories, scripts, script extensions, binary properties and properties of strings.  The data is generated from
    /// the Unicode Character Database by UnicodeData/generate.py and embedded in the assembly.
    /// </summary>
    internal static class UnicodePropertyData
    {
        private const string ResourceName = "Jurassic.UnicodeData.bin";

        private enum RecordKind : byte
        {
            GeneralCategory = 0,
            Script = 1,
            ScriptExtensions = 2,
            Binary = 3,
            ScriptAlias = 4,
            BinaryAlias = 5,
            StringProperty = 6,
        }

        private const byte FormatVersion = 2;

        private sealed class Data
        {
            public string UnicodeVersion;
            public readonly Dictionary<string, int[]> GeneralCategories = new Dictionary<string, int[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, int[]> Scripts = new Dictionary<string, int[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, int[]> ScriptExtensions = new Dictionary<string, int[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, int[]> BinaryProperties = new Dictionary<string, int[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> ScriptAliases = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> BinaryAliases = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, int[][]> StringProperties = new Dictionary<string, int[][]>(StringComparer.Ordinal);
        }

        private static readonly Lazy<Data> data = new Lazy<Data>(Load);

        /// <summary>
        /// Gets the version of the Unicode data, e.g. "17.0.0".
        /// </summary>
        public static string UnicodeVersion => data.Value.UnicodeVersion;

        /// <summary>
        /// Gets the code point ranges of a general category, by short name (e.g. "Lu").  Only
        /// the leaf categories (two letters, apart from "LC") are available.
        /// </summary>
        /// <param name="shortName"> The short name of the category. </param>
        /// <returns> The ranges, as pairs of (start, end); empty if there are none. </returns>
        public static int[] GetGeneralCategory(string shortName)
        {
            return data.Value.GeneralCategories.TryGetValue(shortName, out var ranges) ? ranges : Array.Empty<int>();
        }

        /// <summary>
        /// Gets the code point ranges of a Script or Script_Extensions value.
        /// </summary>
        /// <param name="name"> The script name or alias (e.g. "Latin" or "Latn"). </param>
        /// <param name="extensions"> <c>true</c> for Script_Extensions. </param>
        /// <returns> The ranges, as pairs of (start, end), or <c>null</c> if the name is not a
        /// script. </returns>
        public static int[] GetScript(string name, bool extensions)
        {
            var d = data.Value;
            if (d.ScriptAliases.TryGetValue(name, out var canonicalName))
                name = canonicalName;
            if (!d.Scripts.TryGetValue(name, out var ranges))
                return null;
            if (extensions && d.ScriptExtensions.TryGetValue(name, out var extensionRanges))
                return extensionRanges;
            return ranges;
        }

        /// <summary>
        /// Gets the code point ranges of a binary property (apart from Any, ASCII and Assigned).
        /// </summary>
        /// <param name="name"> The property name or alias (e.g. "Alphabetic" or "Alpha"). </param>
        /// <returns> The ranges, as pairs of (start, end), or <c>null</c> if the name is not a
        /// binary property. </returns>
        public static int[] GetBinaryProperty(string name)
        {
            var d = data.Value;
            if (d.BinaryAliases.TryGetValue(name, out var canonicalName))
                name = canonicalName;
            return d.BinaryProperties.TryGetValue(name, out var ranges) ? ranges : null;
        }

        /// <summary>
        /// Gets the strings of a property of strings (e.g. "RGI_Emoji"), as code point
        /// sequences.
        /// </summary>
        /// <param name="name"> The property name. </param>
        /// <returns> The code point sequences, or <c>null</c> if the name is not a property of
        /// strings. </returns>
        public static int[][] GetStringProperty(string name)
        {
            var d = data.Value;
            if (name == "RGI_Emoji")
            {
                // RGI_Emoji is the union of the other properties of strings.
                var result = new List<int[]>();
                foreach (var sequences in d.StringProperties.Values)
                    result.AddRange(sequences);
                return result.ToArray();
            }
            return d.StringProperties.TryGetValue(name, out var value) ? value : null;
        }

        private static int[] idStart, idContinue;

        /// <summary>
        /// Determines whether a code point has the ID_Start property (it can start an
        /// identifier).
        /// </summary>
        /// <param name="codePoint"> The code point. </param>
        /// <returns> <c>true</c> if the code point has the ID_Start property. </returns>
        public static bool IsIdStart(int codePoint)
        {
            var ranges = idStart ?? (idStart = GetBinaryProperty("ID_Start"));
            return Contains(ranges, codePoint);
        }

        /// <summary>
        /// Determines whether a code point has the ID_Continue property (it can be part of an
        /// identifier).
        /// </summary>
        /// <param name="codePoint"> The code point. </param>
        /// <returns> <c>true</c> if the code point has the ID_Continue property. </returns>
        public static bool IsIdContinue(int codePoint)
        {
            var ranges = idContinue ?? (idContinue = GetBinaryProperty("ID_Continue"));
            return Contains(ranges, codePoint);
        }

        /// <summary>
        /// Determines whether a code point is in a list of (start, end) pairs, using a binary
        /// search.
        /// </summary>
        private static bool Contains(int[] ranges, int codePoint)
        {
            int low = 0, high = ranges.Length / 2 - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (codePoint < ranges[middle * 2])
                    high = middle - 1;
                else if (codePoint > ranges[middle * 2 + 1])
                    low = middle + 1;
                else
                    return true;
            }
            return false;
        }

        private static Data Load()
        {
            using (var stream = typeof(UnicodePropertyData).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException($"The resource '{ResourceName}' is missing.");
                using (var zlib = new ZLibStream(stream, CompressionMode.Decompress))
                using (var reader = new BinaryReader(zlib))
                {
                    if (reader.ReadByte() != 'J' || reader.ReadByte() != 'S' || reader.ReadByte() != 'U' || reader.ReadByte() != 'D' ||
                        reader.ReadByte() != FormatVersion)
                        throw new InvalidOperationException($"The resource '{ResourceName}' has an unknown format.");
                    var result = new Data();
                    result.UnicodeVersion = reader.ReadString();
                    int count = reader.Read7BitEncodedInt();
                    for (int i = 0; i < count; i++)
                    {
                        var kind = (RecordKind)reader.ReadByte();
                        string name = reader.ReadString();
                        switch (kind)
                        {
                            case RecordKind.GeneralCategory:
                                result.GeneralCategories.Add(name, ReadRanges(reader));
                                break;
                            case RecordKind.Script:
                                result.Scripts.Add(name, ReadRanges(reader));
                                break;
                            case RecordKind.ScriptExtensions:
                                result.ScriptExtensions.Add(name, ReadRanges(reader));
                                break;
                            case RecordKind.Binary:
                                result.BinaryProperties.Add(name, ReadRanges(reader));
                                break;
                            case RecordKind.ScriptAlias:
                                result.ScriptAliases.Add(name, reader.ReadString());
                                break;
                            case RecordKind.BinaryAlias:
                                result.BinaryAliases.Add(name, reader.ReadString());
                                break;
                            case RecordKind.StringProperty:
                                result.StringProperties.Add(name, ReadSequences(reader));
                                break;
                            default:
                                throw new InvalidOperationException($"The resource '{ResourceName}' has an unknown format.");
                        }
                    }
                    return result;
                }
            }
        }

        private static int[][] ReadSequences(BinaryReader reader)
        {
            var result = new int[reader.Read7BitEncodedInt()][];
            for (int i = 0; i < result.Length; i++)
            {
                var sequence = new int[reader.Read7BitEncodedInt()];
                for (int j = 0; j < sequence.Length; j++)
                    sequence[j] = reader.Read7BitEncodedInt();
                result[i] = sequence;
            }
            return result;
        }

        private static int[] ReadRanges(BinaryReader reader)
        {
            int count = reader.Read7BitEncodedInt();
            var result = new int[count * 2];
            int previousEnd = -1;
            for (int i = 0; i < count; i++)
            {
                int start = previousEnd + 1 + reader.Read7BitEncodedInt();
                int end = start + reader.Read7BitEncodedInt();
                result[i * 2] = start;
                result[i * 2 + 1] = end;
                previousEnd = end;
            }
            return result;
        }
    }
}
