using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;
using Jurassic.Library;

namespace UnitTests
{
    /// <summary>
    /// Test ES modules: import and export declarations, top-level await, import(), import.meta,
    /// JSON modules and the module API of the script engine.
    /// </summary>
    [TestClass]
    public class ModuleTests : TestBase
    {
        /// <summary>
        /// A module loader that serves source text from a dictionary.
        /// </summary>
        private sealed class TestModuleLoader : ModuleLoader
        {
            public readonly Dictionary<string, string> Modules = new Dictionary<string, string>();
            public readonly List<string> Loaded = new List<string>();
            public bool Asynchronous;

            public override string Resolve(string specifier, string referrerId, IReadOnlyDictionary<string, string> attributes)
            {
                // "./a.js" -> "a.js".
                return specifier.StartsWith("./") ? specifier.Substring(2) : specifier;
            }

            public override ValueTask<ScriptSource> Load(string moduleId, IReadOnlyDictionary<string, string> attributes)
            {
                this.Loaded.Add(moduleId);
                if (!this.Modules.TryGetValue(moduleId, out var code))
                    throw new JavaScriptException(ErrorType.TypeError, $"Cannot find module '{moduleId}'.");
                ScriptSource source = new StringScriptSource(code, moduleId);
                if (!this.Asynchronous)
                    return new ValueTask<ScriptSource>(source);
                return new ValueTask<ScriptSource>(Task.Run(async () =>
                {
                    await Task.Delay(1);
                    return source;
                }));
            }

            public override void InitializeImportMeta(string moduleId, ObjectInstance importMeta)
            {
                importMeta["url"] = "test:///" + moduleId;
            }
        }

        private TestModuleLoader CreateLoader(params string[] idsAndSources)
        {
            var loader = new TestModuleLoader();
            for (int i = 0; i < idsAndSources.Length; i += 2)
                loader.Modules.Add(idsAndSources[i], idsAndSources[i + 1]);
            ScriptEngine.ModuleLoader = loader;
            return loader;
        }

        private ModuleNamespaceObject EvaluateModule(string code, string moduleId = "main.js")
        {
            return ScriptEngine.EvaluateModuleAndWait(new StringScriptSource(code, moduleId), moduleId);
        }

        private string EvaluateModuleExceptionType(string code, string moduleId = "main.js")
        {
            try
            {
                EvaluateModule(code, moduleId);
            }
            catch (JavaScriptException ex)
            {
                return ex.ErrorType.ToString();
            }
            return "No error was thrown";
        }

        [TestMethod]
        public void ImportAndExport()
        {
            CreateLoader(
                "math.js", "export const pi = 3; export function double(x) { return x * 2; } export default 'm';",
                "reexport.js", "export { pi as PI, double } from './math.js'; export * from './math.js'; export * as math from './math.js';");
            var ns = EvaluateModule(@"
                import m, { pi, double as twice } from './math.js';
                import * as all from './math.js';
                import { PI, math } from './reexport.js';
                export const result = [m, pi, twice(pi), all.pi, PI, math === all, typeof all].join();");
            Assert.AreEqual("m,3,6,3,3,true,object", ns.GetExport("result"));
            CollectionAssert.AreEqual(new[] { "result" }, new List<string>(ns.ExportNames));

            // Export forms.
            CreateLoader();
            ns = EvaluateModule(@"
                export let a = 1, b = 2;
                export var [c, d] = [3, 4];
                export class K { }
                export function* g() { }
                const e = 5;
                export { e as 'string name', e as default };", "exports.js");
            CollectionAssert.AreEqual(new[] { "K", "a", "b", "c", "d", "default", "g", "string name" }, new List<string>(ns.ExportNames));
            Assert.AreEqual(5, ns.GetExport("string name"));
            Assert.AreEqual(5, ns.GetExport("default"));

            // Anonymous default exports.
            ns = EvaluateModule("export default function () { return 1; }", "f.js");
            Assert.AreEqual("default", ((FunctionInstance)ns.GetExport("default")).Name);
            ns = EvaluateModule("export default class { }", "c.js");
            Assert.AreEqual("default", ((FunctionInstance)ns.GetExport("default")).Name);
            ns = EvaluateModule("export default (function () { });", "e.js");
            Assert.AreEqual("default", ((FunctionInstance)ns.GetExport("default")).Name);
        }

        [TestMethod]
        public void LiveBindings()
        {
            CreateLoader("counter.js", "export let count = 0; export function increment() { count++; }");
            var ns = EvaluateModule(@"
                import { count, increment } from './counter.js';
                import * as counter from './counter.js';
                const before = count;
                increment();
                export const result = [before, count, counter.count].join();");
            Assert.AreEqual("0,1,1", ns.GetExport("result"));

            // Imported bindings are read-only.
            Assert.AreEqual("TypeError", EvaluateModuleExceptionType("import { count } from './counter.js'; count = 5;", "assign.js"));
        }

        [TestMethod]
        public void Cycles()
        {
            CreateLoader(
                "a.js", "import { b } from './b.js'; export function a() { return 'a' + b(); }",
                "b.js", "import { a } from './a.js'; export function b() { return 'b'; } export function callA() { return a(); }");
            var ns = EvaluateModule("import { a } from './a.js'; import { callA } from './b.js'; export const result = a() + callA();");
            Assert.AreEqual("abab", ns.GetExport("result"));

            // Accessing a binding before it is initialized.
            CreateLoader(
                "x.js", "import { y } from './y.js'; export const x = 1; export const seen = y;",
                "y.js", "import { x } from './x.js'; export const y = x;");
            Assert.AreEqual("ReferenceError", EvaluateModuleExceptionType("import './x.js';", "tdz.js"));
        }

        [TestMethod]
        public void EvaluationOrder()
        {
            CreateLoader(
                "log.js", "export const log = [];",
                "first.js", "import { log } from './log.js'; log.push('first');",
                "second.js", "import { log } from './log.js'; import './first.js'; log.push('second');");
            var ns = EvaluateModule(@"
                import { log } from './log.js';
                import './second.js';
                import './first.js';
                log.push('main');
                export const result = log.join();");
            Assert.AreEqual("first,second,main", ns.GetExport("result"));

            // Each module is evaluated once per id.
            var loader = CreateLoader("once.js", "globalThis.onceCount = (globalThis.onceCount || 0) + 1;");
            EvaluateModule("import './once.js'; import './once.js';", "once1.js");
            EvaluateModule("import './once.js';", "once2.js");
            Assert.AreEqual(1, Evaluate("onceCount"));
            CollectionAssert.AreEqual(new[] { "once.js" }, loader.Loaded);
        }

        [TestMethod]
        public void TopLevelAwait()
        {
            CreateLoader(
                "slow.js", "export let value = 1; await null; value = await Promise.resolve(2);",
                "user.js", "import { value } from './slow.js'; export const seen = value;");
            var ns = EvaluateModule("import { seen } from './user.js'; export const result = seen * (await 10);");
            Assert.AreEqual(20, ns.GetExport("result"));

            // Rejections.
            Assert.AreEqual("RangeError", EvaluateModuleExceptionType("await Promise.reject(new RangeError('x'));", "reject.js"));
            try
            {
                EvaluateModule("await Promise.reject(Symbol('s'));", "symbol.js");
                Assert.Fail("No error was thrown");
            }
            catch (JavaScriptException ex)
            {
                Assert.IsInstanceOfType(ex.GetErrorObject(ScriptEngine), typeof(Symbol));
            }

            // A promise that is never settled.
            Assert.ThrowsException<InvalidOperationException>(() => EvaluateModule("await new Promise(() => { });", "never.js"));

            // "await" is reserved in modules.
            Assert.AreEqual("SyntaxError", EvaluateModuleExceptionType("var await = 1;", "reserved.js"));
        }

        [TestMethod]
        public void AsynchronousLoader()
        {
            var loader = CreateLoader(
                "a.js", "import { b } from './b.js'; export const a = 'a' + b;",
                "b.js", "export const b = 'b';");
            loader.Asynchronous = true;
            var ns = EvaluateModule("import { a } from './a.js'; export const result = a;");
            Assert.AreEqual("ab", ns.GetExport("result"));
            ns = ScriptEngine.ImportModuleAndWait("./a.js");
            Assert.AreEqual("ab", ns.GetExport("a"));
        }

        [TestMethod]
        public void DynamicImport()
        {
            CreateLoader("dyn.js", "export const value = 42;");

            // From a script.
            Execute("var result; import('./dyn.js').then(ns => result = ns.value);");
            Assert.AreEqual(42, Evaluate("result"));

            // From a module.
            var ns = EvaluateModule("const m = await import('./dyn.js'); export const result = m.value;");
            Assert.AreEqual(42, ns.GetExport("result"));

            // Failures reject the promise.
            Execute("var error; import('./missing.js').catch(e => error = e.name);");
            Assert.AreEqual("TypeError", Evaluate("error"));
            Execute("var error2; import('./dyn.js', { with: { type: 'css' } }).catch(e => error2 = e.name);");
            Assert.AreEqual("TypeError", Evaluate("error2"));

            // The namespace object.
            Execute("var desc; import('./dyn.js').then(ns => desc = [Object.getPrototypeOf(ns), Object.isExtensible(ns), ns[Symbol.toStringTag], Object.keys(ns)].join());");
            Assert.AreEqual(",false,Module,value", Evaluate("desc"));
        }

        [TestMethod]
        public void ImportMeta()
        {
            CreateLoader();
            var ns = EvaluateModule("export const url = import.meta.url; export const same = import.meta === import.meta; export const proto = Object.getPrototypeOf(import.meta);", "meta.js");
            Assert.AreEqual("test:///meta.js", ns.GetExport("url"));
            Assert.AreEqual(true, ns.GetExport("same"));
            Assert.AreEqual(Null.Value, ns.GetExport("proto"));

            // import.meta is only valid in modules.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("import.meta"));
        }

        [TestMethod]
        public void JsonModules()
        {
            CreateLoader("data.json", "{ \"name\": \"jurassic\", \"list\": [1, 2] }");
            var ns = EvaluateModule("import data from './data.json' with { type: 'json' }; export const result = data.name + data.list.length;");
            Assert.AreEqual("jurassic2", ns.GetExport("result"));

            // Unsupported attributes.
            Assert.AreEqual("SyntaxError", EvaluateModuleExceptionType("import data from './data.json' with { other: 'x' };", "attr.js"));
            Assert.AreEqual("TypeError", EvaluateModuleExceptionType("import data from './data.json' with { type: 'css' };", "css.js"));
        }

        [TestMethod]
        public void Errors()
        {
            // No loader.
            Assert.AreEqual("TypeError", EvaluateModuleExceptionType("import './a.js';", "noloader.js"));

            CreateLoader("m.js", "export const a = 1;", "throws.js", "throw new RangeError('boom');");

            // Syntax errors.
            Assert.AreEqual("SyntaxError", EvaluateModuleExceptionType("import { b } from './m.js';", "missing.js"));
            Assert.AreEqual("SyntaxError", EvaluateModuleExceptionType("export const a = 1; export { a };", "duplicate.js"));
            Assert.AreEqual("SyntaxError", EvaluateModuleExceptionType("export { undeclared };", "undeclared.js"));
            Assert.AreEqual("SyntaxError", EvaluateModuleExceptionType("with ({}) { }", "strict.js"));
            Assert.AreEqual("SyntaxError", EvaluateModuleExceptionType("<!-- comment", "htmlcomment.js"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("import { a } from './m.js';"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("export const a = 1;"));

            // Evaluation errors are remembered.
            Assert.AreEqual("RangeError", EvaluateModuleExceptionType("import './throws.js';", "throw1.js"));
            Assert.AreEqual("RangeError", EvaluateModuleExceptionType("import './throws.js';", "throw2.js"));
        }
    }
}
