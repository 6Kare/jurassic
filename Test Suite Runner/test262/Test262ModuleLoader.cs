using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using Jurassic.Library;

namespace Jurassic.TestSuiteRunner
{
    /// <summary>
    /// Loads the modules imported by a test262 test (e.g. "./instn-iee-bndng-cls_FIXTURE.js")
    /// from the test archive.  Module ids are paths relative to the test directory of the
    /// archive.
    /// </summary>
    internal sealed class Test262ModuleLoader : ModuleLoader
    {
        // The archive stays open in the worker process.
        private static string openZipPath;
        private static Dictionary<string, ZipArchiveEntry> entries;

        private readonly string zipPath;
        private readonly string testPrefix;
        private readonly string testPath;

        /// <summary>
        /// Creates a loader.
        /// </summary>
        /// <param name="zipPath"> The path of the test archive. </param>
        /// <param name="testPrefix"> The prefix of the test directory in the archive. </param>
        /// <param name="testPath"> The path of the test, relative to the test directory. </param>
        public Test262ModuleLoader(string zipPath, string testPrefix, string testPath)
        {
            this.zipPath = zipPath;
            this.testPrefix = testPrefix ?? "";
            this.testPath = testPath;
        }

        public override string Resolve(string specifier, string referrerId, IReadOnlyDictionary<string, string> attributes)
        {
            // Code that is not in a module (e.g. eval code) imports relative to the test.
            var referrer = referrerId ?? this.testPath;
            var parts = new List<string>(referrer.Split('/'));
            parts.RemoveAt(parts.Count - 1);
            foreach (var part in specifier.Split('/'))
            {
                if (part == "." || part == "")
                    continue;
                if (part == "..")
                {
                    if (parts.Count > 0)
                        parts.RemoveAt(parts.Count - 1);
                }
                else
                    parts.Add(part);
            }
            return string.Join("/", parts);
        }

        public override ValueTask<ScriptSource> Load(string moduleId, IReadOnlyDictionary<string, string> attributes)
        {
            if (entries == null || openZipPath != this.zipPath)
            {
                var zip = ZipFile.OpenRead(this.zipPath);
                entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
                foreach (var entry in zip.Entries)
                    entries[entry.FullName.Replace('\\', '/')] = entry;
                openZipPath = this.zipPath;
            }
            if (!entries.TryGetValue(this.testPrefix + moduleId, out var moduleEntry))
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot find module '{moduleId}'.");
            string text;
            using (var reader = new StreamReader(moduleEntry.Open(), Encoding.UTF8))
                text = reader.ReadToEnd();
            return new ValueTask<ScriptSource>(new StringScriptSource(text, moduleId));
        }
    }
}
