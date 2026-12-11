using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Jurassic;
using Jurassic.Library;

namespace Benchmarker
{
    /// <summary>
    /// A benchmark of the host API: the setup (not timed) creates the state, then the action is
    /// timed as the "run" phase.
    /// </summary>
    internal sealed class HostBenchmark : Benchmark
    {
        private readonly Func<Action> setup;
        private readonly bool allThreads;

        /// <param name="name"> The name of the benchmark. </param>
        /// <param name="setup"> Prepares an iteration and returns the action to time. </param>
        /// <param name="allThreads"> <c>true</c> if the action runs code on other threads (the
        /// allocations of all threads are counted). </param>
        public HostBenchmark(string name, Func<Action> setup, bool allThreads = false)
            : base("host", name)
        {
            this.setup = setup;
            this.allThreads = allThreads;
        }

        public override void RunIteration(Action<string, Measurement> record)
        {
            var action = this.setup();
            record("run", Measure(action, this.allThreads));
        }
    }

    /// <summary>
    /// The benchmarks of the host API (the ways a host application uses the engine).
    /// </summary>
    internal static class HostBenchmarks
    {
        public static IEnumerable<Benchmark> Create()
        {
            // Engine creation.
            yield return new HostBenchmark("engine-create-x500", () => () =>
            {
                for (int i = 0; i < 500; i++)
                    new ScriptEngine();
            });

            // Evaluating many small expressions (each one is compiled).
            yield return new HostBenchmark("evaluate-expression-x500", () =>
            {
                var engine = new ScriptEngine();
                engine.SetGlobalValue("x", 5);
                return () =>
                {
                    for (int i = 0; i < 500; i++)
                        Check(engine.Evaluate("x * 2 + 1"), 11);
                };
            });
            yield return new HostBenchmark("execute-statements-x200", () =>
            {
                var engine = new ScriptEngine();
                engine.Execute("var total = 0;");
                return () =>
                {
                    for (int i = 0; i < 200; i++)
                        engine.Execute("var o = { a: 1, b: [1, 2] }; total += o.a + o.b.length;");
                    Check(engine.GetGlobalValue("total"), 600);
                };
            });

            // A new engine for every script: a short setup script and a script library (a module
            // wrapped in a function) are run before the script itself, all from source text.
            yield return new HostBenchmark("engine-per-script-x20", () => () => RunEnginePerScript(20, null));

            // The same with a compilation cache shared by the engines (if the engine has one;
            // the cache is not timed when it is filled).
            yield return new HostBenchmark("engine-per-script-cached-x200", () =>
            {
                var cache = CreateCompilationCache();
                RunEnginePerScript(1, cache);
                return () => RunEnginePerScript(200, cache);
            });

            // A compiled expression evaluated many times.
            yield return new HostBenchmark("compiled-eval-x200000", () =>
            {
                var engine = new ScriptEngine();
                engine.SetGlobalValue("x", 5);
                var compiled = CompiledEval.Compile(new StringScriptSource("x * 2 + 1"));
                return () =>
                {
                    for (int i = 0; i < 200000; i++)
                        Check(compiled.Evaluate(engine), 11);
                };
            });

            // Global variables and calls from the host.
            yield return new HostBenchmark("global-values-x500000", () =>
            {
                var engine = new ScriptEngine();
                return () =>
                {
                    for (int i = 0; i < 500000; i++)
                    {
                        engine.SetGlobalValue("v", i);
                        Check(engine.GetGlobalValue("v"), i);
                    }
                };
            });
            yield return new HostBenchmark("call-global-function-x300000", () =>
            {
                var engine = new ScriptEngine();
                engine.Execute("function add(a, b) { return a + b; }");
                return () =>
                {
                    for (int i = 0; i < 300000; i++)
                        Check(engine.CallGlobalFunction("add", i, 1), i + 1);
                };
            });
            yield return new HostBenchmark("function-call-x500000", () =>
            {
                var engine = new ScriptEngine();
                var function = (FunctionInstance)engine.Evaluate("(function (o) { return o.a + 1; })");
                var argument = engine.Object.Construct();
                argument["a"] = 1;
                return () =>
                {
                    for (int i = 0; i < 500000; i++)
                        Check(function.Call(Undefined.Value, argument), 2);
                };
            });

            // Objects created by the host and read by scripts.
            yield return new HostBenchmark("host-object-create-x40000", () =>
            {
                var engine = new ScriptEngine();
                engine.Execute("function sum(o) { return o.a + o.b + o.c + o.items.length; }");
                return () =>
                {
                    for (int i = 0; i < 40000; i++)
                    {
                        var o = engine.Object.Construct();
                        o["a"] = 1;
                        o["b"] = 2;
                        o["c"] = "x";
                        o["items"] = engine.Array.New(new object[] { 1, 2, 3 });
                        Check(engine.CallGlobalFunction("sum", o), "3x3");
                    }
                };
            });

            // Objects with [JSFunction] methods created in each engine, as a host that
            // creates an engine per request does: includes PopulateFunctions and the binders.
            yield return new HostBenchmark("host-object-per-engine-x50", () =>
            {
                var script = CompiledScript.Compile(new StringScriptSource(@"
                    var r = api.add(1, 2) + api.concat('a', 'b').length + api.count([1, 2, 3]) +
                        api.scale(2) + api.flag(true) + api.max(1, 5, 3) + api.text().length;
                    if (r !== 23) throw new Error('wrong result: ' + r);"));
                return () =>
                {
                    for (int i = 0; i < 50; i++)
                    {
                        var engine = new ScriptEngine();
                        engine.SetGlobalValue("api", new ApiObject(engine));
                        script.Execute(engine);
                    }
                };
            });

            // Many host objects of the same type created in one engine, as a host that wraps its
            // data in proxy objects does: the cost of PopulateFunctions once the type was seen.
            yield return new HostBenchmark("proxy-object-create-x2000", () =>
            {
                var engine = new ScriptEngine();
                new ProxyObject(engine);
                return () =>
                {
                    for (int i = 0; i < 2000; i++)
                    {
                        var proxy = new ProxyObject(engine);
                        Check(proxy.CallMemberFunction("getName"), "proxy");
                    }
                };
            });

            // .NET classes exposed to scripts.
            yield return new HostBenchmark("clr-object-instance-methods", () =>
            {
                var engine = new ScriptEngine();
                engine.SetGlobalValue("host", new HostObject(engine));
                var script = CompiledScript.Compile(new StringScriptSource(@"
                    var s = 0;
                    for (var i = 0; i < 300000; i++)
                        s = host.add(s, host.version);
                    if (s !== 1500000) throw new Error('wrong result: ' + s);"));
                return () => script.Execute(engine);
            });
            yield return new HostBenchmark("clr-exposed-types", () =>
            {
                var engine = new ScriptEngine { EnableExposedClrTypes = true };
                engine.SetGlobalValue("builder", new StringBuilder());
                engine.SetGlobalValue("point", new Point { X = 1, Y = 2 });
                var script = CompiledScript.Compile(new StringScriptSource(@"
                    builder.Clear();
                    var s = 0;
                    for (var i = 0; i < 5000; i++) {
                        builder.Append('x');
                        s += point.X + point.Length();
                    }
                    if (builder.Length !== 5000) throw new Error('wrong length');"));
                return () => script.Execute(engine);
            });

            // JSON text passed between the host and scripts.
            yield return new HostBenchmark("json-roundtrip-x20", () =>
            {
                var engine = new ScriptEngine();
                engine.Execute("function roundtrip(s) { var o = JSON.parse(s); o.count++; return JSON.stringify(o); }");
                var json = CreateJson();
                return () =>
                {
                    for (int i = 0; i < 20; i++)
                        engine.CallGlobalFunction("roundtrip", json);
                };
            });

            // Exceptions thrown by scripts and caught by the host.
            yield return new HostBenchmark("script-exception-x5000", () =>
            {
                var engine = new ScriptEngine();
                engine.Execute("function fail(i) { throw new TypeError('failed ' + i); }");
                return () =>
                {
                    for (int i = 0; i < 5000; i++)
                    {
                        try
                        {
                            engine.CallGlobalFunction("fail", i);
                            throw new InvalidOperationException("No exception.");
                        }
                        catch (JavaScriptException)
                        {
                        }
                    }
                };
            });

            // The event queue, run by the host.
            yield return new HostBenchmark("event-queue-x200000", () =>
            {
                var engine = new ScriptEngine();
                engine.Execute("var count = 0; function tick() { count++; }");
                var tick = (FunctionInstance)engine.GetGlobalValue("tick");
                return () =>
                {
                    for (int i = 0; i < 200000; i++)
                        engine.EnqueueEvent(() => tick.Call(Undefined.Value));
                    while (engine.ExecuteNextEventQueueAction())
                    {
                    }
                    Check(engine.GetGlobalValue("count"), 200000);
                };
            });
            yield return new HostBenchmark("promise-from-host-x10000", () =>
            {
                var engine = new ScriptEngine();
                engine.Execute("var total = 0; async function handle(p) { const value = await p; total += value; }");
                var handle = (FunctionInstance)engine.GetGlobalValue("handle");
                return () =>
                {
                    for (int i = 0; i < 10000; i++)
                        handle.Call(Undefined.Value, engine.Promise.Resolve(1));
                    while (engine.ExecuteNextEventQueueAction())
                    {
                    }
                    Check(engine.GetGlobalValue("total"), 10000);
                };
            });

            // Multicore scaling: the same work in an engine per thread, on 1 to 8 threads at
            // once (each thread does the same amount of work, so ideal scaling keeps the time
            // constant).
            foreach (int threads in new[] { 1, 2, 4, 8 })
            {
                yield return new HostBenchmark(threads == 1 ? "parallel-1-thread" : $"parallel-{threads}-threads", () =>
                {
                    var script = ParallelScript.Value;
                    return () =>
                    {
                        using var start = new Barrier(threads);
                        var workers = new Thread[threads];
                        Exception failure = null;
                        for (int t = 0; t < threads; t++)
                        {
                            workers[t] = new Thread(() =>
                            {
                                try
                                {
                                    var engine = new ScriptEngine();
                                    start.SignalAndWait();
                                    for (int r = 0; r < 3; r++)
                                        script.Execute(engine);
                                }
                                catch (Exception ex)
                                {
                                    failure = ex;
                                }
                            });
                            workers[t].Start();
                        }
                        foreach (var worker in workers)
                            worker.Join();
                        if (failure != null)
                            throw failure;
                    };
                }, allThreads: true);
            }

            // Modules: a chain of 100 modules loaded, linked and evaluated in a new engine.
            yield return new HostBenchmark("module-chain-100", () =>
            {
                var engine = new ScriptEngine { ModuleLoader = new GraphModuleLoader(100) };
                return () =>
                {
                    var ns = engine.EvaluateModuleAndWait(new StringScriptSource("import { value } from 'm0'; export const result = value;", "main"), "main");
                    Check(ns.GetExport("result"), 100);
                };
            });
            yield return new HostBenchmark("module-import-cached-x20000", () =>
            {
                var engine = new ScriptEngine { ModuleLoader = new GraphModuleLoader(5) };
                engine.ImportModuleAndWait("m0");
                return () =>
                {
                    for (int i = 0; i < 20000; i++)
                        Check(engine.ImportModuleAndWait("m0").GetExport("value"), 5);
                };
            });
        }

        // The work of the parallel benchmarks: closures, objects, method calls, Math.random.
        /// <summary>
        /// Runs the scripts of the engine-per-script scenario, each time in a new engine.
        /// </summary>
        private static void RunEnginePerScript(int count, object cache)
        {
            for (int i = 0; i < count; i++)
            {
                var engine = new ScriptEngine { EnableExposedClrTypes = true };
                CompilationCacheProperty?.SetValue(engine, cache);
                engine.SetGlobalValue("$Amount", 21);
                engine.Execute(SetupScript);
                engine.Execute(new StringScriptSource(LibraryModule, "Lib"));
                Check(engine.Evaluate(LibraryCall), 47);
            }
        }

        // ScriptEngine.CompilationCache, looked up by reflection so that the benchmark also
        // runs with versions of the engine that do not have it (and compile every time).
        private static readonly System.Reflection.PropertyInfo CompilationCacheProperty = typeof(ScriptEngine).GetProperty("CompilationCache");

        private static object CreateCompilationCache()
        {
            return CompilationCacheProperty == null ? null : Activator.CreateInstance(CompilationCacheProperty.PropertyType, 1024);
        }

        // The scripts of the engine-per-script scenario.
        private const string SetupScript =
            "if (!String.prototype.padStart2) { String.prototype.padStart2 = function (n, c) { var s = String(this); while (s.length < n) s = c + s; return s; }; }";
        private const string LibraryCall = "Lib.f3({ items: [1, 2, 3] }, 3).value + $Amount * 2";
        private static readonly string LibraryModule = CreateLibraryModule();

        /// <summary>
        /// Returns a script library of 60 exported functions (about 16 KB), wrapped in a function.
        /// </summary>
        private static string CreateLibraryModule()
        {
            var result = new StringBuilder("var Lib = {};(function(exports) { ");
            for (int i = 0; i < 60; i++)
                result.Append($@"exports.f{i} = function (o, n) {{
  var r = [];
  for (var k = 0; k < n; k++) {{ if (o && o.items) r.push(o.items[k] + {i}); else r.push(k * {i}); }}
  var s = r.join(',');
  return {{ value: s.length, text: 'f{i}:' + s, list: r.filter(function (x) {{ return x % 2 === 0; }}) }};
}};
");
            result.Append("\n})(Lib);");
            return result.ToString();
        }

        private static readonly Lazy<CompiledScript> ParallelScript = new Lazy<CompiledScript>(() =>
            CompiledScript.Compile(new StringScriptSource(@"
                (function () {
                    function makeCounter(start) { let n = start; return { inc: () => ++n, get: () => n }; }
                    class Point { constructor(x) { this.x = x; } twice() { return this.x * 2; } }
                    let s = 0;
                    for (let i = 0; i < 20000; i++) {
                        const counter = makeCounter(i);
                        counter.inc();
                        s += counter.get() + new Point(i).twice() + Math.floor(Math.random() * 0);
                    }
                    if (s !== 599990000) throw new Error('wrong result: ' + s);
                })();")));

        private static string CreateJson()
        {
            var builder = new StringBuilder("{\"count\":0,\"items\":[");
            for (int i = 0; i < 1000; i++)
            {
                if (i > 0)
                    builder.Append(',');
                builder.Append(FormattableString.Invariant($"{{\"id\":{i},\"name\":\"item {i}\",\"price\":{i * 1.5},\"tags\":[\"a\",\"b\"],\"active\":{(i % 2 == 0 ? "true" : "false")}}}"));
            }
            builder.Append("]}");
            return builder.ToString();
        }

        /// <summary>
        /// Throws if a result is not the expected value (so a broken benchmark is not measured).
        /// </summary>
        private static void Check(object actual, object expected)
        {
            if (TypeConverter.ToString(actual) != TypeConverter.ToString(expected))
                throw new InvalidOperationException($"Expected {expected} but got {actual}.");
        }

        /// <summary>
        /// An object with methods implemented in .NET.
        /// </summary>
        private sealed class HostObject : ObjectInstance
        {
            public HostObject(ScriptEngine engine)
                : base(engine)
            {
                this.PopulateFunctions();
                this.DefineProperty("version", new PropertyDescriptor(5, PropertyAttributes.Sealed), true);
            }

            [JSFunction(Name = "add")]
            public static double Add(double a, double b)
            {
                return a + b;
            }
        }

        /// <summary>
        /// A proxy object like those a host creates for its data: synchronous methods, their
        /// asynchronous variants and [JSProperty] properties.
        /// </summary>
        private sealed class ProxyObject : ObjectInstance
        {
            public ProxyObject(ScriptEngine engine)
                : base(engine)
            {
                this.PopulateFunctions();
            }

            [JSProperty(Name = "id")]
            public int Id => 1;

            [JSProperty(Name = "title")]
            public string Title { get; set; } = "title";

            [JSFunction(Name = "getName")]
            public string GetName() => "proxy";

            [JSFunction(Name = "getValue")]
            public string GetValue(string key) => key;

            [JSFunction(Name = "getValueAsync")]
            public Task<string> GetValueAsync(string key) => Task.FromResult(key);

            [JSFunction(Name = "setValue")]
            public void SetValue(string key, object value) { }

            [JSFunction(Name = "setValueAsync")]
            public Task SetValueAsync(string key, object value) => Task.CompletedTask;

            [JSFunction(Name = "load")]
            public string Load(string path, bool cached = false) => path;

            [JSFunction(Name = "loadAsync")]
            public Task<string> LoadAsync(string path, bool cached = false) => Task.FromResult(path);

            [JSFunction(Name = "count")]
            public int Count() => 0;

            [JSFunction(Name = "find")]
            public object Find(string query) => null;

            [JSFunction(Name = "find")]
            public object Find(string query, int limit) => null;

            [JSFunction(Name = "remove")]
            public bool Remove(string key) => true;

            [JSFunction(Name = "toJSON")]
            public string ToJSON() => "{}";
        }

        /// <summary>
        /// An object with several [JSFunction] methods of different signatures.
        /// </summary>
        private sealed class ApiObject : ObjectInstance
        {
            public ApiObject(ScriptEngine engine)
                : base(engine)
            {
                this.PopulateFunctions();
            }

            [JSFunction(Name = "add")]
            public static double Add(double a, double b) => a + b;

            [JSFunction(Name = "concat")]
            public static string Concat(string a, string b) => a + b;

            [JSFunction(Name = "count")]
            public static int Count(ArrayInstance array) => (int)array.Length;

            [JSFunction(Name = "scale")]
            public double Scale(double factor) => factor * 2;

            [JSFunction(Name = "flag")]
            public static int Flag(bool value) => value ? 1 : 0;

            [JSFunction(Name = "max")]
            public static double Max(params double[] values)
            {
                double result = double.NegativeInfinity;
                foreach (var value in values)
                    result = Math.Max(result, value);
                return result;
            }

            [JSFunction(Name = "text")]
            public string Text() => "hello";
        }

        public sealed class Point
        {
            public double X { get; set; }
            public double Y { get; set; }

            public double Length()
            {
                return Math.Sqrt(this.X * this.X + this.Y * this.Y);
            }
        }

        /// <summary>
        /// A loader for a chain of modules: m0 imports m1, ..., the last one exports value = n;
        /// each module adds one.
        /// </summary>
        private sealed class GraphModuleLoader : ModuleLoader
        {
            private readonly int count;

            public GraphModuleLoader(int count)
            {
                this.count = count;
            }

            public override string Resolve(string specifier, string referrerId, IReadOnlyDictionary<string, string> attributes)
            {
                return specifier;
            }

            public override ValueTask<ScriptSource> Load(string moduleId, IReadOnlyDictionary<string, string> attributes)
            {
                int index = int.Parse(moduleId.Substring(1));
                string code = index == this.count - 1
                    ? "export const value = 1; export function helper(x) { return x; }"
                    : $"import {{ value as next, helper }} from 'm{index + 1}'; export * from 'm{index + 1}'; export const value = helper(next) + 1;";
                return new ValueTask<ScriptSource>(new StringScriptSource(code, moduleId));
            }
        }
    }
}
