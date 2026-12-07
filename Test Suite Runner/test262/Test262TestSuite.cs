using Jurassic.Compiler;
using Jurassic.Library;
using Newtonsoft.Json;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Jurassic.TestSuiteRunner
{
    /// <summary>
    /// Runs the official ECMAScript conformance test suite.
    /// Source: https://github.com/tc39/test262, either the bundled 2017 snapshot
    /// (test262-tests-20170825.zip, with the harness in the "harness" directory) or, with
    /// <c>--current</c>, the archive of a pinned commit (<see cref="CurrentCommit"/>), downloaded
    /// on first use into the git-ignored "cache" directory.
    /// </summary>
    /// <remarks>
    /// Follows https://github.com/tc39/test262/blob/main/INTERPRETING.md where Jurassic allows it:
    /// the harness (assert.js, sta.js, doneprintHandle.js for async tests and the files listed in
    /// <c>includes</c>) is concatenated in front of the test; tests run once in non-strict and once
    /// in strict mode unless <c>flags</c> says otherwise; <c>negative</c> tests pass when an error
    /// of the expected type is thrown (the phase is not checked); <c>async</c> tests pass when
    /// <c>$DONE()</c> prints "Test262:AsyncTestComplete". Module tests run the harness as a
    /// script, then the test as a module; imports are loaded from the test archive.
    /// </remarks>
    public class Test262TestSuite : TestSuite
    {
        private const string ZipFileName = "test262-tests-20170825.zip";

        /// <summary>
        /// The tc39/test262 commit used by <c>--current</c> (main on 2026-12-04).  To update,
        /// change this value and record the new baseline.
        /// </summary>
        public const string CurrentCommit = "b0f0d0972a66d8d35665c16edba725889faef15b";
        private const int MaxEventQueueActions = 100000;

        /// <summary>
        /// The ID of the test suite.
        /// </summary>
        public override string Id
        {
            get { return "test262"; }
        }

        /// <summary>
        /// The name of the test suite.
        /// </summary>
        public override string Name
        {
            get { return "test262"; }
        }

        /// <summary>
        /// Only tests whose path starts with one of these prefixes run (all tests if empty).
        /// Example: "language/statements/async-function/".
        /// </summary>
        public List<string> PathPrefixes { get; } = new List<string>();

        /// <summary>
        /// Only tests that list one of these features in their metadata run (all tests if empty).
        /// </summary>
        public List<string> Features { get; } = new List<string>();

        /// <summary>
        /// The number of worker processes.
        /// </summary>
        public int WorkerCount { get; set; } = Environment.ProcessorCount;

        /// <summary>
        /// The maximum time a single test may run.
        /// </summary>
        public TimeSpan TestTimeout { get; set; } = TimeSpan.FromSeconds(10);

        /// <summary>
        /// If set, the outcome of every test is written to this file (tab separated, sorted).
        /// </summary>
        public string ResultsPath { get; set; }

        /// <summary>
        /// <c>true</c> to run the tests of <see cref="CurrentCommit"/> instead of the 2017
        /// snapshot.
        /// </summary>
        public bool UseCurrent { get; set; }

        /// <summary>
        /// <c>true</c> to run the tests in <see cref="MemoryIntensiveTests"/>, with no memory limit
        /// on the worker processes.
        /// </summary>
        public bool RunMemoryIntensive { get; set; }

        /// <summary>
        /// Tests that need more memory than <see cref="WorkerHeapLimit"/>. Several of them running
        /// at once can exhaust the machine's memory and slow every worker down, so they are skipped
        /// (and counted as failed) unless <see cref="RunMemoryIntensive"/> is set.
        /// </summary>
        private static readonly HashSet<string> MemoryIntensiveTests = new HashSet<string>(StringComparer.Ordinal)
        {
            "staging/sm/Array/from_basics.js",
            "staging/sm/String/replace-math.js",
            "staging/sm/regress/regress-610026.js",
        };

        /// <summary>
        /// The GC heap limit of a worker process, unless <see cref="RunMemoryIntensive"/> is set.
        /// A test that exceeds it fails with an OutOfMemoryException instead of swapping.
        /// </summary>
        private const string WorkerHeapLimit = "0x40000000";     // 1 GB

        /// <summary>
        /// Creates a test suite from command line arguments:
        /// <c>[--current] [--workers N] [--timeout seconds] [--feature name]... [--memory-intensive] [--out file] [path-prefix]...</c>
        /// </summary>
        /// <param name="args"> The command line arguments after "test262". </param>
        /// <returns> A configured test suite. </returns>
        public static Test262TestSuite FromCommandLine(string[] args)
        {
            var suite = new Test262TestSuite();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--workers":
                        suite.WorkerCount = int.Parse(args[++i], CultureInfo.InvariantCulture);
                        break;
                    case "--timeout":
                        suite.TestTimeout = TimeSpan.FromSeconds(double.Parse(args[++i], CultureInfo.InvariantCulture));
                        break;
                    case "--feature":
                        suite.Features.Add(args[++i]);
                        break;
                    case "--out":
                        suite.ResultsPath = args[++i];
                        break;
                    case "--current":
                        suite.UseCurrent = true;
                        break;
                    case "--memory-intensive":
                        suite.RunMemoryIntensive = true;
                        break;
                    default:
                        if (args[i].StartsWith("--", StringComparison.Ordinal))
                            throw new ArgumentException($"Unknown option '{args[i]}'.");
                        suite.PathPrefixes.Add(args[i].Replace('\\', '/'));
                        break;
                }
            }
            return suite;
        }

        //     METADATA
        //_________________________________________________________________________________________

        /// <summary>
        /// The parsed YAML frontmatter of a test (only the keys the runner needs).
        /// </summary>
        private class TestMetadata
        {
            public List<string> Includes { get; } = new List<string>();
            public List<string> Flags { get; } = new List<string>();
            public List<string> Features { get; } = new List<string>();
            public string NegativePhase { get; set; }
            public string NegativeType { get; set; }
        }

        private static readonly Regex FrontmatterRegex = new Regex(@"/\*---(.*?)---\*/", RegexOptions.Singleline);

        /// <summary>
        /// Parses the subset of YAML used by test262 frontmatter: inline lists (<c>[a, b]</c>),
        /// block lists (<c>- a</c>) and the nested <c>negative</c> mapping.
        /// </summary>
        private static TestMetadata ParseMetadata(string source)
        {
            var metadata = new TestMetadata();
            var match = FrontmatterRegex.Match(source);
            if (!match.Success)
                return metadata;

            string currentKey = null;
            // Some tests use CR (or CRLF) line terminators.
            foreach (var line in match.Groups[1].Value.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None))
            {
                if (line.Trim().Length == 0)
                    continue;
                bool indented = char.IsWhiteSpace(line[0]);
                var trimmed = line.Trim();

                if (!indented)
                {
                    int colon = trimmed.IndexOf(':');
                    if (colon < 0)
                    {
                        currentKey = null;
                        continue;
                    }
                    currentKey = trimmed.Substring(0, colon).Trim();
                    var value = trimmed.Substring(colon + 1).Trim();
                    if (value.StartsWith("[", StringComparison.Ordinal) && value.EndsWith("]", StringComparison.Ordinal))
                    {
                        foreach (var item in value.Substring(1, value.Length - 2).Split(','))
                            AddListItem(metadata, currentKey, item.Trim());
                    }
                    continue;
                }

                // Indented line: a block list item or a nested key of 'negative'.
                if (trimmed.StartsWith("- ", StringComparison.Ordinal))
                    AddListItem(metadata, currentKey, trimmed.Substring(2).Trim());
                else if (currentKey == "negative")
                {
                    int colon = trimmed.IndexOf(':');
                    if (colon > 0)
                    {
                        var key = trimmed.Substring(0, colon).Trim();
                        var value = trimmed.Substring(colon + 1).Trim();
                        if (key == "phase")
                            metadata.NegativePhase = value;
                        else if (key == "type")
                            metadata.NegativeType = value;
                    }
                }
            }
            return metadata;
        }

        private static void AddListItem(TestMetadata metadata, string key, string item)
        {
            if (item.Length == 0)
                return;
            switch (key)
            {
                case "includes":
                    metadata.Includes.Add(item);
                    break;
                case "flags":
                    metadata.Flags.Add(item);
                    break;
                case "features":
                    metadata.Features.Add(item);
                    break;
            }
        }

        //     RUNNING
        //_________________________________________________________________________________________

        /// <summary>
        /// One run of a test: a test file in one mode (strict or non-strict).
        /// </summary>
        private class TestRun
        {
            public string Path { get; set; }
            public string Mode { get; set; }
            public Test262Request Request { get; set; }
            public bool Passed { get; set; }
            public string Message { get; set; }
        }

        /// <summary>
        /// The message sent to a worker process.
        /// </summary>
        public class Test262Request
        {
            public string Script { get; set; }
            public bool IsAsync { get; set; }
            public string NegativeType { get; set; }

            // The path of the test (relative to the test directory of the archive).
            public string Path { get; set; }

            // For a module test: the source of the test, which runs as a module after the
            // script (the harness).
            public string ModuleSource { get; set; }

            // The archive and the prefix of the test directory in it, to load imported modules.
            public string ZipPath { get; set; }
            public string TestPrefix { get; set; }
        }

        /// <summary>
        /// The message a worker process sends back.
        /// </summary>
        public class Test262Response
        {
            public bool Passed { get; set; }
            public string Message { get; set; }
        }

        /// <summary>
        /// Executes the test suite.
        /// </summary>
        public override void Run()
        {
            var testDir = Path.Combine(FindProjectDirectory(), "test262");

            // The 2017 snapshot contains the tests only; the archive of a commit contains the
            // repository: "test262-<commit>/test/..." and "test262-<commit>/harness/...".
            string zipPath, testPrefix;
            Dictionary<string, string> harness;
            if (UseCurrent)
            {
                zipPath = EnsureCurrentArchive(testDir);
                testPrefix = $"test262-{CurrentCommit}/test/";
                var harnessPrefix = $"test262-{CurrentCommit}/harness/";
                using (var zip = ZipFile.OpenRead(zipPath))
                {
                    harness = zip.Entries
                        .Where(e => e.FullName.StartsWith(harnessPrefix, StringComparison.Ordinal) && e.FullName.EndsWith(".js", StringComparison.Ordinal))
                        .ToDictionary(e => e.FullName.Substring(harnessPrefix.Length), e => ReadEntry(e));
                }
                Console.WriteLine($"test262 commit {CurrentCommit}");
            }
            else
            {
                zipPath = Path.Combine(testDir, ZipFileName);
                testPrefix = "";
                harness = Directory.GetFiles(Path.Combine(testDir, "harness"), "*.js")
                    .ToDictionary(f => Path.GetFileName(f), f => File.ReadAllText(f));
            }

            // Read the tests and expand them into runs.
            var runs = new List<TestRun>();
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in zip.Entries)
                {
                    var path = entry.FullName.Replace('\\', '/');
                    if (!path.StartsWith(testPrefix, StringComparison.Ordinal))
                        continue;
                    path = path.Substring(testPrefix.Length);
                    if (!path.EndsWith(".js", StringComparison.Ordinal) || path.Contains("_FIXTURE", StringComparison.Ordinal))
                        continue;
                    if (PathPrefixes.Count > 0 && !PathPrefixes.Any(p => path.StartsWith(p, StringComparison.Ordinal)))
                        continue;
                    var source = ReadEntry(entry);
                    var metadata = ParseMetadata(source);
                    if (Features.Count > 0 && !metadata.Features.Any(Features.Contains))
                        continue;
                    var pathRuns = CreateRuns(path, source, metadata, harness, zipPath, testPrefix);
                    if (!RunMemoryIntensive && MemoryIntensiveTests.Contains(path))
                        pathRuns = pathRuns.Select(r => new TestRun { Path = r.Path, Mode = r.Mode, Message = "Skipped: memory-intensive (run with --memory-intensive)." });
                    runs.AddRange(pathRuns);
                }
            }
            runs.Sort((a, b) => string.CompareOrdinal(a.Path + a.Mode, b.Path + b.Mode));
            Console.WriteLine($"Running {runs.Count} test runs from {runs.Select(r => r.Path).Distinct().Count()} files with {WorkerCount} workers...");

            // Execute the runs, each worker thread owning one worker process.
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var queue = new ConcurrentQueue<TestRun>(runs.Where(r => r.Request != null));
            int completed = 0;
            var threads = Enumerable.Range(0, Math.Max(1, WorkerCount)).Select(_ => new Thread(() =>
            {
                using (var pipeServer = new PipeServer(Id, RunMemoryIntensive ? null : WorkerHeapLimit))
                {
                    while (queue.TryDequeue(out var run))
                    {
                        Execute(pipeServer, run);
                        int done = Interlocked.Increment(ref completed);
                        if (done % 2000 == 0)
                            Console.WriteLine($"  {done} runs done ({timer.Elapsed.TotalSeconds:F0}s)");
                    }
                }
            })).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());

            // Report.
            foreach (var run in runs)
                ReportTestOutcome(run.Passed ? TestOutcome.Success : TestOutcome.Failed);
            Console.WriteLine();
            Console.WriteLine($"Finished in {timer.Elapsed.TotalSeconds:F0}s.");
            Console.WriteLine($"Passed: {SuccessfulTestCount} / {ExecutedTestCount} runs ({SuccessfulPercentage.ToString("P1", CultureInfo.InvariantCulture)})");
            Console.WriteLine();
            Console.WriteLine("Passed / total runs by directory:");
            foreach (var group in runs.GroupBy(r => DirectoryKey(r.Path)).OrderBy(g => g.Key, StringComparer.Ordinal))
                Console.WriteLine($"  {group.Key,-50} {group.Count(r => r.Passed),6} / {group.Count(),-6}");

            if (ResultsPath != null)
            {
                File.WriteAllLines(ResultsPath, runs.Select(r =>
                    $"{(r.Passed ? "PASS" : "FAIL")}\t{r.Path}\t{r.Mode}\t{OneLine(r.Message)}"));
                Console.WriteLine();
                Console.WriteLine($"Results written to {Path.GetFullPath(ResultsPath)}");
            }
        }

        /// <summary>
        /// Reads a text file from a zip archive.
        /// </summary>
        private static string ReadEntry(ZipArchiveEntry entry)
        {
            using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
                return reader.ReadToEnd();
        }

        /// <summary>
        /// Returns the path of the archive of <see cref="CurrentCommit"/>, downloading it from
        /// GitHub into the "cache" directory if it is not there yet.
        /// </summary>
        /// <param name="testDir"> The test262 directory of the project. </param>
        /// <returns> The path of the zip archive. </returns>
        private static string EnsureCurrentArchive(string testDir)
        {
            var cacheDir = Path.Combine(testDir, "cache");
            var zipPath = Path.Combine(cacheDir, $"test262-{CurrentCommit}.zip");
            if (File.Exists(zipPath))
                return zipPath;

            Directory.CreateDirectory(cacheDir);
            var url = $"https://codeload.github.com/tc39/test262/zip/{CurrentCommit}";
            Console.WriteLine($"Downloading {url}...");
            var tempPath = zipPath + ".download";
            using (var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            using (var response = client.GetAsync(url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
            {
                response.EnsureSuccessStatusCode();
                using (var input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                using (var output = File.Create(tempPath))
                    input.CopyTo(output);
            }

            // Check that the archive is readable before keeping it.
            using (ZipFile.OpenRead(tempPath))
            {
            }
            File.Move(tempPath, zipPath);
            return zipPath;
        }

        /// <summary>
        /// Groups a test path by its first two directories, e.g. "built-ins/Array".
        /// </summary>
        private static string DirectoryKey(string path)
        {
            var parts = path.Split('/');
            return parts.Length > 2 ? parts[0] + "/" + parts[1] : parts[0];
        }

        private static string OneLine(string text)
        {
            if (text == null)
                return "";
            text = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            return text.Length > 300 ? text.Substring(0, 300) : text;
        }

        /// <summary>
        /// Expands a test file into its runs (non-strict and/or strict).
        /// </summary>
        private static IEnumerable<TestRun> CreateRuns(string path, string source, TestMetadata metadata, Dictionary<string, string> harness,
            string zipPath, string testPrefix)
        {
            bool isModule = metadata.Flags.Contains("module");

            // Build the harness prelude.
            var prelude = new StringBuilder();
            bool raw = metadata.Flags.Contains("raw");
            bool isAsync = metadata.Flags.Contains("async");
            string missing = null;
            if (!raw)
            {
                var files = new List<string> { "assert.js", "sta.js" };
                if (isAsync)
                    files.Add("doneprintHandle.js");
                files.AddRange(metadata.Includes);
                foreach (var file in files.Distinct())
                {
                    if (harness.TryGetValue(file, out var text))
                        prelude.AppendLine(text);
                    else
                        missing = file;
                }
            }

            var modes = new List<string>();
            if (isModule)
                modes.Add("module");
            else if (raw || metadata.Flags.Contains("noStrict"))
                modes.Add("non-strict");
            else if (metadata.Flags.Contains("onlyStrict"))
                modes.Add("strict");
            else
            {
                modes.Add("non-strict");
                modes.Add("strict");
            }

            foreach (var mode in modes)
            {
                if (missing != null)
                {
                    yield return new TestRun { Path = path, Mode = mode, Message = $"Missing harness file '{missing}'." };
                    continue;
                }
                var script = isModule ? prelude.ToString() : (mode == "strict" ? "\"use strict\";\n" : "") + prelude + source;
                yield return new TestRun
                {
                    Path = path,
                    Mode = mode,
                    Request = new Test262Request
                    {
                        Script = script,
                        IsAsync = isAsync,
                        NegativeType = metadata.NegativeType,
                        Path = path,
                        ModuleSource = isModule ? source : null,
                        ZipPath = Path.GetFullPath(zipPath),
                        TestPrefix = testPrefix,
                    },
                };
            }
        }

        /// <summary>
        /// Runs one test in a worker process and records the outcome.
        /// </summary>
        private void Execute(PipeServer pipeServer, TestRun run)
        {
            try
            {
                var response = JsonConvert.DeserializeObject<Test262Response>(
                    pipeServer.Send(JsonConvert.SerializeObject(run.Request), TestTimeout));
                run.Passed = response.Passed;
                run.Message = response.Message;
            }
            catch (IOException)
            {
                run.Message = "Worker process crashed.";
            }
            catch (TimeoutException)
            {
                run.Message = $"Timed out after {TestTimeout.TotalSeconds}s.";
            }
        }

        //     WORKER PROCESS
        //_________________________________________________________________________________________

        /// <summary>
        /// Processes worker process requests.
        /// </summary>
        /// <param name="request"> The request to process. </param>
        public override string ProcessRequest(string request)
        {
            var message = JsonConvert.DeserializeObject<Test262Request>(request);
            return JsonConvert.SerializeObject(RunTest(message));
        }

        /// <summary>
        /// Runs one test script in a fresh script engine.
        /// </summary>
        private static Test262Response RunTest(Test262Request request)
        {
            var engine = new ScriptEngine();
            var output = new StringBuilder();
            engine.SetGlobalFunction("print", new Action<object>(value => output.AppendLine(TypeConverter.ToString(value))));
            engine.Execute("var $262 = { global: this };");

            // evalScript runs its argument as a new script (with its own global declarations).
            ((ObjectInstance)engine.GetGlobalValue("$262"))["evalScript"] = new ClrStubFunction(engine, "evalScript", 1,
                (e, thisObj, args) => e.Evaluate(TypeConverter.ToString(args.Length > 0 ? args[0] : Undefined.Value)));

            // detachArrayBuffer detaches an ArrayBuffer (DetachArrayBuffer).
            ((ObjectInstance)engine.GetGlobalValue("$262"))["detachArrayBuffer"] = new ClrStubFunction(engine, "detachArrayBuffer", 1,
                (e, thisObj, args) =>
                {
                    if (!(args.Length > 0 && args[0] is ArrayBufferInstance buffer))
                        throw new JavaScriptException(ErrorType.TypeError, "Not an ArrayBuffer.");
                    buffer.Detach();
                    return Null.Value;
                });

            // Imported modules are loaded from the test archive.
            engine.ModuleLoader = new Test262ModuleLoader(request.ZipPath, request.TestPrefix, request.Path);

            try
            {
                if (request.ModuleSource == null)
                    engine.Execute(new StringScriptSource(request.Script, request.Path));
                else
                    engine.Execute(request.Script);
                PromiseInstance modulePromise = null;
                if (request.ModuleSource != null)
                    modulePromise = engine.EvaluateModule(new StringScriptSource(request.ModuleSource, request.Path), request.Path);
                for (int i = 0; i < MaxEventQueueActions && engine.ExecuteNextEventQueueAction(); i++)
                {
                }

                // An error thrown by the module (or a SyntaxError of a module it imports)
                // rejects the promise; CreateTask() throws it.
                modulePromise?.CreateTask();
            }
            catch (JavaScriptException ex)
            {
                var errorName = GetErrorName(engine, ex);
                if (request.NegativeType != null)
                {
                    return errorName == request.NegativeType
                        ? new Test262Response { Passed = true }
                        : new Test262Response { Message = $"Expected {request.NegativeType} but got {ErrorText(errorName, ex.Message)}" };
                }
                return new Test262Response { Message = ErrorText(errorName, ex.Message) };
            }
            catch (SyntaxErrorException ex)
            {
                return request.NegativeType == "SyntaxError"
                    ? new Test262Response { Passed = true }
                    : new Test262Response { Message = $"SyntaxError: {ex.Message}" };
            }
            catch (Exception ex)
            {
                // An exception that isn't a JavaScript error is always an engine bug.
                return new Test262Response { Message = $"Internal error {ex.GetType().Name}: {ex.Message}" };
            }

            if (request.NegativeType != null)
                return new Test262Response { Message = $"Expected {request.NegativeType} but no error was thrown." };
            if (request.IsAsync)
            {
                var text = output.ToString();
                if (text.Contains("Test262:AsyncTestComplete", StringComparison.Ordinal))
                    return new Test262Response { Passed = true };
                return new Test262Response { Message = text.Length > 0 ? "Async test failed: " + text : "Async test did not call $DONE." };
            }
            return new Test262Response { Passed = true };
        }

        /// <summary>
        /// Formats an error as "Name: message" without repeating the name when the message
        /// already starts with it.
        /// </summary>
        private static string ErrorText(string errorName, string message)
        {
            return message != null && message.StartsWith(errorName + ":", StringComparison.Ordinal) ? message : $"{errorName}: {message}";
        }

        /// <summary>
        /// Gets the name of the error type of a JavaScript exception, e.g. "TypeError" or
        /// "Test262Error".
        /// </summary>
        private static string GetErrorName(ScriptEngine engine, JavaScriptException ex)
        {
            if (ex.ErrorType != null)
                return ex.ErrorType.Value.ToString();
            if (ex.GetErrorObject(engine) is ObjectInstance errorObject)
            {
                if (errorObject["constructor"] is FunctionInstance constructor && !string.IsNullOrEmpty(constructor.Name))
                    return constructor.Name;
                return TypeConverter.ToString(errorObject["name"]);
            }
            return "(non-object thrown)";
        }
    }
}
