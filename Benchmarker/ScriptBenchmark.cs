using System;
using Jurassic;
using Jurassic.Library;

namespace Benchmarker
{
    /// <summary>
    /// Runs a script file in three phases:
    /// <list type="bullet">
    /// <item>"compile": parse and generate the code (<see cref="CompiledScript.Compile"/>);</item>
    /// <item>"first": run it in a new engine (includes the JIT compilation of the generated
    /// methods);</item>
    /// <item>"run": run the same compiled script again in another new engine (the generated
    /// methods are compiled already).</item>
    /// </list>
    /// Engine creation is not part of any phase.  If the script defines a global function
    /// "benchmarkCheck", it is called after each run (once the event queue is empty).
    /// </summary>
    internal sealed class ScriptBenchmark : Benchmark
    {
        private readonly string path;
        private readonly string code;

        public ScriptBenchmark(string suite, string name, string path, string code)
            : base(suite, name)
        {
            this.path = path;
            this.code = code;
        }

        public override void RunIteration(Action<string, Measurement> record)
        {
            CompiledScript compiled = null;
            record("compile", Measure(() => compiled = CompiledScript.Compile(new StringScriptSource(this.code, this.path))));
            var engine = new ScriptEngine();
            record("first", Measure(() => Execute(compiled, engine)));
            engine = new ScriptEngine();
            record("run", Measure(() => Execute(compiled, engine)));
        }

        private static void Execute(CompiledScript compiled, ScriptEngine engine)
        {
            compiled.Execute(engine);

            // Run any promise jobs that are left.
            while (engine.ExecuteNextEventQueueAction())
            {
            }

            // A script can check its result (after its promise jobs have run).
            if (engine.GetGlobalValue("benchmarkCheck") is FunctionInstance check)
                check.Call(Undefined.Value);
        }
    }
}
