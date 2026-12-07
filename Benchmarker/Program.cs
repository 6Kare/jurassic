using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Jurassic;

namespace Benchmarker
{
    class Program
    {
        private static readonly string[] AllSuites = { "sunspider", "v8", "ubench", "features", "host" };

        // The directories of the script suites, relative to the Files directory.
        private static readonly Dictionary<string, string> ScriptSuiteDirectories = new Dictionary<string, string>
        {
            { "sunspider", "sunspider-0.9.1" },
            { "v8", "v8" },
            { "ubench", "ubench" },
            { "features", "features" },
        };

        /// <summary>
        /// Usage: Benchmarker [--suite a,b] [--filter text] [--iterations n] [--warmup n]
        /// [--json file] [--list]
        /// </summary>
        static int Main(string[] args)
        {
            // Up the thread priority so nothing gets in the way of the benchmarking.
            System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.AboveNormal;

            var suites = GetOption(args, "--suite")?.Split(',') ?? AllSuites;
            var filter = GetOption(args, "--filter");
            int iterations = int.Parse(GetOption(args, "--iterations") ?? "5");
            int warmup = int.Parse(GetOption(args, "--warmup") ?? "1");
            var jsonPath = GetOption(args, "--json");
            foreach (var suite in suites)
                if (!AllSuites.Contains(suite))
                    throw new ArgumentException($"Unknown suite '{suite}'. The suites are: {string.Join(", ", AllSuites)}.");

            // Process-cold timings: the first engine and the first script include the JIT
            // compilation of the engine and the compiler.
            var stopwatch = Stopwatch.StartNew();
            var coldEngine = new ScriptEngine();
            double coldEngineMs = stopwatch.Elapsed.TotalMilliseconds;
            stopwatch.Restart();
            coldEngine.Execute("var o = { a: [1, 2, 3] }; for (var i = 0; i < 10; i++) o.a.push(i * 2); JSON.stringify(o);");
            double coldScriptMs = stopwatch.Elapsed.TotalMilliseconds;

            // Collect the benchmarks.
            var benchmarks = new List<Benchmark>();
            var filesDirectory = Path.Combine(FindProjectDirectory(), "Files");
            foreach (var suite in suites)
            {
                if (suite == "host")
                    benchmarks.AddRange(HostBenchmarks.Create());
                else
                {
                    var files = Directory.GetFiles(Path.Combine(filesDirectory, ScriptSuiteDirectories[suite]), "*.js");
                    Array.Sort(files, StringComparer.Ordinal);
                    foreach (var path in files)
                        benchmarks.Add(new ScriptBenchmark(suite, Path.GetFileNameWithoutExtension(path), path, File.ReadAllText(path)));
                }
            }
            if (filter != null)
                benchmarks = benchmarks.Where(b => b.FullName.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            if (args.Contains("--list"))
            {
                foreach (var benchmark in benchmarks)
                    Console.WriteLine(benchmark.FullName);
                return 0;
            }

            Console.WriteLine($"First engine: {coldEngineMs:n1} ms, first script: {coldScriptMs:n1} ms");
            Console.WriteLine($"{benchmarks.Count} benchmarks, {warmup} warm-up and {iterations} measured iterations each; median times in ms,");
            Console.WriteLine("median allocations of the run phase in KB and its gen0/gen1/gen2 collections.");
            Console.WriteLine();
            Console.WriteLine($"{"benchmark",-44} {"compile",9} {"first",9} {"run",9} {"run KB",11} {"run GCs",9}");

            var results = new List<(Benchmark Benchmark, Dictionary<string, PhaseResult> Phases, string Error)>();
            int failures = 0;
            foreach (var benchmark in benchmarks)
            {
                var phases = new Dictionary<string, PhaseResult>();
                string error = null;
                try
                {
                    for (int i = 0; i < warmup + iterations; i++)
                    {
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        bool measured = i >= warmup;
                        benchmark.RunIteration((phase, measurement) =>
                        {
                            if (!measured)
                                return;
                            if (!phases.TryGetValue(phase, out var result))
                                phases.Add(phase, result = new PhaseResult());
                            result.Add(measurement);
                        });
                    }
                }
                catch (Exception ex)
                {
                    error = ex.GetType().Name + ": " + ex.Message;
                    failures++;
                }
                results.Add((benchmark, phases, error));
                if (error != null)
                    Console.WriteLine($"{benchmark.FullName,-44} FAILED {error}");
                else
                {
                    phases.TryGetValue("run", out var run);
                    string kb = run == null ? "" : (run.AllocatedBytes / 1024.0).ToString("n0");
                    string gcs = run == null ? "" : $"{run.Gen0}/{run.Gen1}/{run.Gen2}";
                    Console.WriteLine($"{benchmark.FullName,-44} {Format(phases, "compile"),9} {Format(phases, "first"),9} {Format(phases, "run"),9} {kb,11} {gcs,9}");
                }
            }

            // Totals per suite (sums of the medians).
            Console.WriteLine();
            foreach (var group in results.Where(r => r.Error == null).GroupBy(r => r.Benchmark.Suite))
            {
                double Sum(string phase) => group.Sum(r => r.Phases.TryGetValue(phase, out var p) ? p.Median : 0);
                double runKB = group.Sum(r => r.Phases.TryGetValue("run", out var p) ? p.AllocatedBytes / 1024.0 : 0);
                long runGen0 = group.Sum(r => r.Phases.TryGetValue("run", out var p) ? p.Gen0 : 0);
                long runGen1 = group.Sum(r => r.Phases.TryGetValue("run", out var p) ? p.Gen1 : 0);
                long runGen2 = group.Sum(r => r.Phases.TryGetValue("run", out var p) ? p.Gen2 : 0);
                Console.WriteLine($"{"total " + group.Key,-44} {Sum("compile"),9:n1} {Sum("first"),9:n1} {Sum("run"),9:n1} {runKB,11:n0} {$"{runGen0}/{runGen1}/{runGen2}",9}");
            }
            if (failures > 0)
                Console.WriteLine($"{failures} benchmark(s) failed.");

            if (jsonPath != null)
            {
                var report = new
                {
                    schema = 3,
                    runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                    os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                    timestamp = DateTimeOffset.UtcNow,
                    warmup,
                    iterations,
                    coldEngineMs,
                    coldScriptMs,
                    benchmarks = results.Select(r => new
                    {
                        suite = r.Benchmark.Suite,
                        name = r.Benchmark.Name,
                        error = r.Error,
                        phases = r.Phases.ToDictionary(p => p.Key, p => new
                        {
                            min = p.Value.Min,
                            median = p.Value.Median,
                            mean = p.Value.Mean,
                            stdDev = p.Value.StandardDeviation,
                            samples = p.Value.Samples,
                            allocatedBytes = p.Value.AllocatedBytes,
                            gen0 = p.Value.Gen0,
                            gen1 = p.Value.Gen1,
                            gen2 = p.Value.Gen2,
                        }),
                    }).ToArray(),
                };
                File.WriteAllText(jsonPath, System.Text.Json.JsonSerializer.Serialize(report, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                Console.WriteLine("Results written to {0}", Path.GetFullPath(jsonPath));
            }
            return failures == 0 ? 0 : 1;
        }

        private static string GetOption(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private static string Format(Dictionary<string, PhaseResult> phases, string phase)
        {
            return phases.TryGetValue(phase, out var result) ? result.Median.ToString("n1") : "";
        }

        /// <summary>
        /// Finds the Benchmarker project directory (which contains the benchmark files), starting
        /// from the directory of the running assembly.
        /// </summary>
        private static string FindProjectDirectory()
        {
            var dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir, "Benchmarker.csproj")))
                    return dir;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            throw new DirectoryNotFoundException("Could not find the Benchmarker project directory.");
        }

        //private static void SaveAndVerifyDLL(string code, string path = null)
        //{
        //    path = SaveDLL(code, path);

        //    // Copy Jurassic.dll to the same path.
        //    var jurassicDllPath = Path.Combine(Path.GetDirectoryName(path), "Jurassic.dll");
        //    File.Copy("Jurassic.dll", jurassicDllPath, overwrite: true);

        //    try
        //    {
        //        VerifyDLL(path);
        //    }
        //    finally
        //    {
        //        File.Delete(path);
        //        File.Delete(jurassicDllPath);
        //    }

        //    //System.Diagnostics.Process.Start(@"C:\Program Files (x86)\Microsoft SDKs\Windows\v8.1A\bin\NETFX 4.5.1 Tools\x64\ildasm.exe", dllPath);
        //}

        //private static string GetFunctionIL(string functionName, string code)
        //{
        //    var scriptEngine = new ScriptEngine();
        //    scriptEngine.EnableILAnalysis = true;
        //    scriptEngine.Execute(code);
        //    var function = (Jurassic.Library.UserDefinedFunction)scriptEngine.GetGlobalValue(functionName);
        //    if (function == null)
        //        throw new ArgumentException(string.Format("The function {0} was not found.", functionName));
        //    return function.DisassembledIL;
        //}

        //private static string SaveDLL(string code, string path = null)
        //{
        //    // Make sure the path is valid.
        //    if (string.IsNullOrEmpty(path))
        //        path = Path.GetTempFileName();
        //    else if (Path.GetDirectoryName(path) == "")
        //        path = Path.Combine(Path.GetTempPath(), path);

        //    // Create a dynamic assembly and module.
        //    AssemblyBuilder assemblyBuilder = AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName(Path.GetFileNameWithoutExtension(path)),
        //        AssemblyBuilderAccess.RunAndSave, Path.GetDirectoryName(path), true, null);
        //    ModuleBuilder module = assemblyBuilder.DefineDynamicModule("Module", Path.GetFileName(path));

        //    // Generate the code.
        //    var scriptEngine = new ScriptEngine();
        //    scriptEngine.EnableDebugging = true;
        //    scriptEngine.EnableILAnalysis = true;
        //    scriptEngine.ReflectionEmitInfo = new ScriptEngine.ReflectionEmitModuleInfo() { AssemblyBuilder = assemblyBuilder, ModuleBuilder = module };
        //    scriptEngine.Execute(code);

        //    // Save it.
        //    assemblyBuilder.Save(Path.GetFileName(path));
        //    return path;
        //}

        //private static void VerifyDLL(string path)
        //{
        //    var p = new System.Diagnostics.Process();
        //    p.StartInfo.UseShellExecute = false;
        //    p.StartInfo.RedirectStandardOutput = true;
        //    p.StartInfo.FileName = @"C:\Program Files (x86)\Microsoft SDKs\Windows\v8.1A\bin\NETFX 4.5.1 Tools\x64\peverify.exe";
        //    p.StartInfo.Arguments = path;
        //    p.Start();
        //    Console.WriteLine(p.StandardOutput.ReadToEnd());
        //    p.WaitForExit();
        //}
    }
}
