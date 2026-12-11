using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jurassic;
using Jurassic.Library;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTests
{
    /// <summary>
    /// Tests ScriptEngine.EvaluateAsync and ExecuteAsync, which call the asynchronous variants
    /// of [JSFunction] methods (named like them, followed by "Async") from the top-level code
    /// of a script.
    /// </summary>
    [TestClass]
    public class ImplicitAwaitTests
    {
        /// <summary>
        /// A host object whose methods have asynchronous variants.  The asynchronous variants
        /// complete synchronously if <see cref="Complete"/> is set, otherwise after a short delay.
        /// </summary>
        public class Host : ObjectInstance
        {
            public Host(ScriptEngine engine)
                : base(engine)
            {
                this.PopulateFunctions();
            }

            public readonly List<string> Log = new List<string>();
            public bool Complete;
            public CancellationToken LastToken;
            public TaskCompletionSource<string> Gate;

            private async Task Pause(CancellationToken token = default)
            {
                if (!this.Complete)
                    await Task.Delay(5, token);
            }

            [JSFunction(Name = "get")]
            public string Get(string key)
            {
                Log.Add("sync:" + key);
                return "v:" + key;
            }

            [JSFunction(Name = "getAsync")]
            public async Task<string> GetAsync(string key, CancellationToken token)
            {
                Log.Add("async:" + key);
                LastToken = token;
                await Pause(token);
                return "v:" + key;
            }

            [JSFunction(Name = "count")]
            public int Count()
            {
                Log.Add("sync:count");
                return Log.Count;
            }

            [JSFunction(Name = "countAsync")]
            public async ValueTask<int> CountAsync()
            {
                Log.Add("async:count");
                await Pause();
                return Log.Count;
            }

            [JSFunction(Name = "save")]
            public void Save(object value)
            {
                Log.Add("sync:save:" + TypeConverter.ToString(value));
            }

            [JSFunction(Name = "saveAsync")]
            public async Task SaveAsync(object value)
            {
                Log.Add("async:save:" + TypeConverter.ToString(value));
                await Pause();
            }

            [JSFunction(Name = "fail")]
            public string Fail(string message)
            {
                throw new JavaScriptException(ErrorType.Error, message);
            }

            [JSFunction(Name = "failAsync")]
            public async Task<string> FailAsync(string message)
            {
                await Pause();
                throw new JavaScriptException(ErrorType.Error, message);
            }

            [JSFunction(Name = "crash")]
            public string Crash()
            {
                throw new InvalidOperationException("crash");
            }

            [JSFunction(Name = "crashAsync")]
            public async Task<string> CrashAsync()
            {
                await Pause();
                throw new InvalidOperationException("crash");
            }

            [JSFunction(Name = "list")]
            public ArrayInstance List(int count)
            {
                Log.Add("sync:list");
                return MakeList(count);
            }

            [JSFunction(Name = "listAsync")]
            public async Task<ArrayInstance> ListAsync(int count)
            {
                Log.Add("async:list");
                await Pause();
                return MakeList(count);
            }

            private ArrayInstance MakeList(int count)
            {
                var items = new object[count];
                for (int i = 0; i < count; i++)
                    items[i] = i * 10;
                return Engine.Array.New(items);
            }

            [JSFunction(Name = "big")]
            public double Big()
            {
                return 5000000000;
            }

            [JSFunction(Name = "bigAsync")]
            public Task<long> BigAsync()
            {
                return Complete ? Task.FromResult(5000000000L) : Task.Delay(5).ContinueWith(t => 5000000000L);
            }

            [JSFunction(Name = "wait")]
            public string Wait()
            {
                throw new InvalidOperationException("The synchronous method should not be called.");
            }

            [JSFunction(Name = "waitAsync")]
            public Task<string> WaitAsync()
            {
                return Gate.Task;
            }

            [JSFunction(Name = "plain")]
            public string Plain(string value)
            {
                Log.Add("plain:" + value);
                return "p:" + value;
            }

            // Paired by script name: load and loadAsync.
            [JSFunction(Name = "load")]
            public string Fetch(string key)
            {
                Log.Add("sync:load:" + key);
                return "l:" + key;
            }

            [JSFunction(Name = "loadAsync")]
            public async Task<string> RetrieveAsync(string key)
            {
                Log.Add("async:load:" + key);
                await Pause();
                return "l:" + key;
            }

            // Not paired: the "Async" method does not return a task.
            [JSFunction(Name = "legacy")]
            public string Legacy()
            {
                Log.Add("sync:legacy");
                return "legacy";
            }

            [JSFunction(Name = "legacyAsync")]
            public string LegacyAsync()
            {
                Log.Add("legacyAsync");
                return "legacyAsync";
            }
        }

        private static (ScriptEngine, Host) CreateEngine(bool complete = false)
        {
            var engine = new ScriptEngine();
            var host = new Host(engine) { Complete = complete };
            engine.SetGlobalValue("host", host);
            return (engine, host);
        }

        // Runs a script with Evaluate and with EvaluateAsync (with tasks that complete
        // synchronously and with tasks that do not), and checks the results are the same.
        private static async Task<object> AssertSameResult(string script)
        {
            var (syncEngine, _) = CreateEngine();
            object expected;
            try
            {
                expected = syncEngine.Evaluate(script);
            }
            catch (JavaScriptException ex)
            {
                expected = "error:" + ex.Message;
            }
            foreach (bool complete in new[] { true, false })
            {
                var (engine, _) = CreateEngine(complete);
                object actual;
                try
                {
                    actual = await engine.EvaluateAsync(script);
                }
                catch (JavaScriptException ex)
                {
                    actual = "error:" + ex.Message;
                }
                Assert.AreEqual(expected, actual, $"{script} (complete: {complete})");
            }
            return expected;
        }

        [TestMethod]
        public async Task SameResultAsEvaluate()
        {
            Assert.AreEqual("v:a", await AssertSameResult("host.get('a')"));
            Assert.AreEqual(4, await AssertSameResult("host.get('a').length + 1"));
            Assert.AreEqual("v:1v:2v:3", await AssertSameResult("var s = ''; for (var i = 1; i <= 3; i++) s += host.get(i); s"));
            Assert.AreEqual("v:yes", await AssertSameResult("if (host.get('x') === 'v:x') host.get('yes'); else host.get('no')"));
            Assert.AreEqual("v:w,v:w", await AssertSameResult("var r = []; while (r.length < 2) { r.push(host.get('w')) } r.join()"));
            Assert.AreEqual("v:a-v:b", await AssertSameResult("[host.get('a'), host.get('b')].join('-')"));
            Assert.AreEqual("v:v:a", await AssertSameResult("host.get(host.get('a'))"));
            Assert.AreEqual(1, await AssertSameResult("host.count()"));
            Assert.AreEqual(Undefined.Value, await AssertSameResult("host.save(1)"));
            Assert.AreEqual("0,10,20", await AssertSameResult("host.list(3).join()"));
            Assert.AreEqual(5000000000.0, await AssertSameResult("host.big()"));
            Assert.AreEqual("v:t", await AssertSameResult("var o = { k: host.get('t') }; o.k"));
            Assert.AreEqual("v:c", await AssertSameResult("try { throw new Error('x') } catch (e) { host.get('c') }"));
            Assert.AreEqual("v:f", await AssertSameResult("var f; try { f = 1 } finally { f = host.get('f') } f"));
            Assert.AreEqual("v:s", await AssertSameResult("switch (host.get('s')) { case 'v:s': host.get('s'); break; default: 'no' }"));
            Assert.AreEqual("v:o", await AssertSameResult("var n = null; n?.get('x'); host?.get('o')"));
            Assert.AreEqual("v:l", await AssertSameResult("{ let l = host.get('l'); l }"));
            Assert.AreEqual("v:k", await AssertSameResult("for (const k of ['k']) { host.get(k) }"));
            Assert.AreEqual("p:x", await AssertSameResult("host.plain('x')"));
            Assert.AreEqual("v:1", await AssertSameResult("var get = host.get; get.call(host, 1)"));
        }

        [TestMethod]
        public async Task TopLevelCallsUseAsyncVariant()
        {
            var (engine, host) = CreateEngine();
            await engine.EvaluateAsync("host.get('a'); if (true) { host.count() } try { host.save(1) } catch (e) { }");
            CollectionAssert.AreEqual(new[] { "async:a", "async:count", "async:save:1" }, host.Log);
        }

        [TestMethod]
        public async Task PairingRules()
        {
            var (engine, host) = CreateEngine();
            Assert.AreEqual("l:a|legacy", await engine.EvaluateAsync("host.load('a') + '|' + host.legacy()"));
            CollectionAssert.AreEqual(new[] { "async:load:a", "sync:legacy" }, host.Log);

            // A [JSFunction] method that returns a task returns a promise to script code.
            Assert.AreEqual(true, engine.Evaluate("host.getAsync('a') instanceof Promise"));
            Assert.AreEqual(true, engine.Evaluate("host.saveAsync(1) instanceof Promise"));
        }

        [TestMethod]
        public async Task ScriptCanAwaitAsyncVariants()
        {
            foreach (bool complete in new[] { true, false })
            {
                var (engine, host) = CreateEngine(complete);

                // The asynchronous variant returns a promise; EvaluateAsync runs the event queue
                // after the top-level code, until the promises have settled.
                Assert.AreEqual("top", await engine.EvaluateAsync(@"
                    var r = [];
                    async function f() {
                        r.push(await host.getAsync('a'));
                        r.push(await host.countAsync());
                        try { await host.failAsync('boom') } catch (e) { r.push(e.message) }
                        r.push(await host.loadAsync('b'));
                    }
                    f();
                    host.getAsync('p').then(v => r.push('then:' + v));
                    'top'"));
                Assert.AreEqual("v:a,3,boom,l:b", engine.Evaluate<string>("r.filter(x => x !== 'then:v:p').join()"), $"complete: {complete}");
                Assert.IsTrue(engine.Evaluate<bool>("r.includes('then:v:p')"));
                Assert.AreEqual(0, engine.EventQueueCount);
            }
        }

        [TestMethod]
        public async Task NestedCallsUseSynchronousMethod()
        {
            var (engine, host) = CreateEngine();
            await engine.EvaluateAsync(@"
                function f() { return host.get('function') }
                f();
                [1].forEach(function () { host.get('callback') });
                [1].map(() => host.get('arrow'));
                (function () { host.get('iife') })();
                class C { m() { return host.get('method') } get p() { return host.get('getter') } }
                new C().m();
                new C().p;
                host.get('top');");
            CollectionAssert.AreEqual(new[] { "sync:function", "sync:callback", "sync:arrow", "sync:iife", "sync:method", "sync:getter", "async:top" }, host.Log);
        }

        [TestMethod]
        public async Task ReleasesThread()
        {
            var (engine, host) = CreateEngine();
            host.Gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var task = engine.EvaluateAsync("var before = 1; var result = host.wait() + '!'; result");

            // The script is suspended: EvaluateAsync returned without waiting.
            Assert.IsFalse(task.IsCompleted);
            Assert.AreEqual(1, engine.GetGlobalValue("before"));
            Assert.AreEqual(Undefined.Value, engine.GetGlobalValue("result"));

            // The script resumes when the task completes.
            host.Gate.SetResult("done");
            Assert.AreEqual("done!", await task);
            Assert.AreEqual("done!", engine.GetGlobalValue("result"));
        }

        [TestMethod]
        public void CompletedTasksDoNotSuspend()
        {
            var (engine, host) = CreateEngine(complete: true);
            var task = engine.EvaluateAsync("var s = ''; for (var i = 0; i < 3; i++) s += host.get(i) + host.count(); s");
            Assert.IsTrue(task.IsCompletedSuccessfully);
            Assert.AreEqual("v:02v:14v:26", task.Result);
        }

        [TestMethod]
        public async Task Exceptions()
        {
            foreach (bool complete in new[] { true, false })
            {
                var (engine, host) = CreateEngine(complete);

                // A JavaScriptException can be caught by the script, at the call.
                Assert.AreEqual("caught:boom", await engine.EvaluateAsync("try { host.fail('boom'); 'not caught' } catch (e) { 'caught:' + e.message }"));
                Assert.AreEqual("v:finally", await engine.EvaluateAsync("var r; try { try { host.fail('boom') } finally { r = host.get('finally') } } catch (e) { } r"));

                // An uncaught exception fails the task.
                var ex = await Assert.ThrowsExceptionAsync<JavaScriptException>(() => engine.EvaluateAsync("host.get('a');\nhost.fail('uncaught')"));
                var syncEx = Assert.ThrowsException<JavaScriptException>(() => engine.Evaluate("host.get('a');\nhost.fail('uncaught')"));
                Assert.AreEqual(syncEx.Message, ex.Message);
                Assert.AreEqual("Error: uncaught", ex.Message);
                Assert.AreEqual(syncEx.LineNumber, ex.LineNumber);

                // Other exceptions cannot be caught by the script, as with Evaluate.
                await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => engine.EvaluateAsync("try { host.crash() } catch (e) { 'caught' }"));
                Assert.ThrowsException<InvalidOperationException>(() => engine.Evaluate("try { host.crash() } catch (e) { 'caught' }"));
            }
        }

        [TestMethod]
        public async Task CompletionValue()
        {
            var (engine, _) = CreateEngine();
            Assert.AreEqual("v:a!", await engine.EvaluateAsync("var x = host.get('a'); x + '!'"));
            Assert.AreEqual("v:b", await engine.EvaluateAsync("host.get('a'); if (true) { host.get('b') }"));
            Assert.AreEqual(Undefined.Value, await engine.EvaluateAsync("var y = host.get('a')"));
            Assert.AreEqual(3, await engine.EvaluateAsync<int>(new StringScriptSource("host.get('a'); 3")));

            // ExecuteAsync has no result.
            await engine.ExecuteAsync("var z = host.get('z')");
            Assert.AreEqual("v:z", engine.GetGlobalValue("z"));
        }

        [TestMethod]
        public async Task GlobalDeclarations()
        {
            var (engine, _) = CreateEngine();
            await engine.ExecuteAsync("var g = host.get('g'); function h() { return g } let l = host.get('l'); const c = 1;");
            Assert.AreEqual("v:g", engine.GetGlobalValue("g"));
            Assert.AreEqual("v:g", engine.Evaluate("h()"));
            Assert.AreEqual("v:l", engine.Evaluate("l"));
            Assert.IsFalse(engine.Global.HasProperty("l"));

            // Redeclaring a let throws, unless AllowGlobalLexicalRedeclaration is set.
            await Assert.ThrowsExceptionAsync<JavaScriptException>(() => engine.ExecuteAsync("let l = host.get('l2')"));
            engine.AllowGlobalLexicalRedeclaration = true;
            await engine.ExecuteAsync("let l = host.get('l2')");
            Assert.AreEqual("v:l2", engine.Evaluate("l"));
        }

        [TestMethod]
        public async Task Cancellation()
        {
            var (engine, host) = CreateEngine();
            using (var source = new CancellationTokenSource())
            {
                engine.CancellationToken = source.Token;

                // The token is passed to the asynchronous variant.
                await engine.EvaluateAsync("host.get('a')");
                Assert.AreEqual(source.Token, host.LastToken);

                // Cancelling while the script waits cancels the script.
                host.Gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                var task = engine.EvaluateAsync("var r = host.wait(); 'finished'");
                Assert.IsFalse(task.IsCompleted);
                source.Cancel();
                await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await task);
                Assert.AreEqual(Undefined.Value, engine.GetGlobalValue("r"));
            }
        }

        [TestMethod]
        public async Task Limits()
        {
            // The script resumes on other threads; the allocation limit still applies.
            var (engine, _) = CreateEngine();
            engine.AllocationLimit = 50_000_000;
            Assert.AreEqual(20, await engine.EvaluateAsync("var n = 0; for (var i = 0; i < 20; i++) { host.get(i); n++ } n"));
            await Assert.ThrowsExceptionAsync<ScriptLimitExceededException>(() =>
                engine.EvaluateAsync("host.get('a'); var a = []; while (true) a.push('x'.repeat(1000) + a.length)"));

            // The recursion depth limit applies to the code that runs after a suspension.
            (engine, _) = CreateEngine();
            engine.RecursionDepthLimit = 50;
            Assert.AreEqual("v:a", await engine.EvaluateAsync("host.get('a')"));
            await Assert.ThrowsExceptionAsync<StackOverflowException>(() =>
                engine.EvaluateAsync("host.get('a'); function f(n) { return n == 0 ? 0 : f(n - 1) } f(100)"));
        }

        [TestMethod]
        public async Task CompilationCache()
        {
            var cache = new CompilationCache();
            var (engine, host) = CreateEngine();
            engine.CompilationCache = cache;
            const string script = "host.get('x')";
            Assert.AreEqual("v:x", engine.Evaluate(script));
            Assert.AreEqual("v:x", await engine.EvaluateAsync(script));
            Assert.AreEqual("v:x", engine.Evaluate(script));
            Assert.AreEqual("v:x", await engine.EvaluateAsync(script));
            Assert.AreEqual(2, cache.Count);
            CollectionAssert.AreEqual(new[] { "sync:x", "async:x", "sync:x", "async:x" }, host.Log);
        }

        public class MismatchedHost : ObjectInstance
        {
            public MismatchedHost(ScriptEngine engine)
                : base(engine)
            {
                this.PopulateFunctions();
            }

            [JSFunction(Name = "get")]
            public string Get(string key) => key;

            [JSFunction(Name = "getAsync")]
            public Task<string> GetAsync(int key) => Task.FromResult(key.ToString());
        }

        [TestMethod]
        public void MismatchedAsyncVariant()
        {
            // The definition of a type that fails is not cached: every object fails the same way.
            var engine = new ScriptEngine();
            var first = Assert.ThrowsException<InvalidOperationException>(() => new MismatchedHost(engine));
            StringAssert.StartsWith(first.Message, "The asynchronous variant of");
            for (int i = 0; i < 2; i++)
                Assert.AreEqual(first.Message, Assert.ThrowsException<InvalidOperationException>(() => new MismatchedHost(new ScriptEngine())).Message);
        }

        public class SharedHost : ObjectInstance
        {
            public SharedHost(ScriptEngine engine)
                : base(engine)
            {
                this.PopulateFunctions();
            }

            [JSProperty(Name = "title")]
            public string Title { get; set; } = "t";

            [JSFunction(Name = "get")]
            public string Get(string key) => "sync:" + key;

            [JSFunction(Name = "getAsync")]
            public async Task<string> GetAsync(string key)
            {
                await Task.Yield();
                return "async:" + key;
            }

            [JSFunction(Name = "add", Length = 2)]
            public static int Add(int a, int b) => a + b;
        }

        private static object GetCallBinder(ClrFunction function)
        {
            return typeof(ClrFunction).GetField("callBinder", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(function);
        }

        [TestMethod]
        public async Task PopulatedObjectsShareBinders()
        {
            // Two objects of a type in one engine and one in another engine: each object has its
            // own function objects, which share the binders.
            var engine1 = new ScriptEngine();
            var engine2 = new ScriptEngine();
            var a = new SharedHost(engine1);
            var b = new SharedHost(engine1);
            var c = new SharedHost(engine2);
            var getA = (ClrFunction)a["get"];
            var getB = (ClrFunction)b["get"];
            var getC = (ClrFunction)c["get"];
            Assert.AreNotSame(getA, getB);
            Assert.AreNotSame(getA, getC);
            Assert.AreSame(engine1.Function.InstancePrototype, getA.Prototype);
            Assert.AreSame(engine2.Function.InstancePrototype, getC.Prototype);
            Assert.AreSame(GetCallBinder(getA), GetCallBinder(getB));
            Assert.AreSame(GetCallBinder(getA), GetCallBinder(getC));
            Assert.IsNotNull(getA.AsyncCallBinder);
            Assert.AreSame(getA.AsyncCallBinder, getC.AsyncCallBinder);

            // The names, lengths and attributes of the functions and properties do not change.
            engine1.SetGlobalValue("a", a);
            engine1.SetGlobalValue("b", b);
            engine2.SetGlobalValue("c", c);
            Assert.AreEqual("get,1,add,2", engine1.Evaluate("[a.get.name, a.get.length, a.add.name, a.add.length].join()"));
            Assert.AreEqual("false,true,true", engine1.Evaluate("var d = Object.getOwnPropertyDescriptor(a, 'get'); [d.enumerable, d.writable, d.configurable].join()"));
            Assert.AreEqual("title,0,title,1,false,true", engine1.Evaluate(
                "var p = Object.getOwnPropertyDescriptor(a, 'title'); [p.get.name, p.get.length, p.set.name, p.set.length, p.enumerable, p.configurable].join()"));
            Assert.AreNotSame(engine1.Evaluate("Object.getOwnPropertyDescriptor(a, 'title').get"), engine1.Evaluate("Object.getOwnPropertyDescriptor(b, 'title').get"));

            // The functions call the methods of their own object.
            b.Title = "b";
            Assert.AreEqual("sync:x,5,t,b", engine1.Evaluate("[a.get('x'), b.add(2, 3), a.title, b.title].join()"));
            Assert.AreEqual("sync:y", engine2.Evaluate("c.get('y')"));
            engine2.Execute("c.title = 'c'");
            Assert.AreEqual("c", c.Title);
            Assert.AreEqual("t", a.Title);

            // The asynchronous variant is found from the cached definition.
            Assert.AreEqual("async:z", await engine2.EvaluateAsync("c.get('z')"));
            Assert.AreEqual("async:w", await engine1.EvaluateAsync("b.get('w')"));
        }

        public class ConcurrentHost : ObjectInstance
        {
            public ConcurrentHost(ScriptEngine engine)
                : base(engine)
            {
                this.PopulateFunctions();
            }

            [JSProperty(Name = "id")]
            public int Id => 7;

            [JSFunction(Name = "twice")]
            public static int Twice(int value) => value * 2;

            [JSFunction(Name = "join")]
            public static string Join(string a, string b) => a + b;

            [JSFunction(Name = "join")]
            public static string Join(string a, string b, string c) => a + b + c;

            [JSFunction(Name = "load")]
            public string Load(string key) => "sync:" + key;

            [JSFunction(Name = "loadAsync")]
            public Task<string> LoadAsync(string key) => Task.FromResult("async:" + key);
        }

        [TestMethod]
        public void ConcurrentFirstPopulation()
        {
            // Objects of a type that has not been populated yet, created and called on several
            // threads at the same time.
            var results = new string[64];
            Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
            {
                var engine = new ScriptEngine();
                engine.SetGlobalValue("o", new ConcurrentHost(engine));
                var sync = engine.Evaluate<string>("[o.twice(" + i + "), o.join('a', 'b'), o.join('a', 'b', 'c'), o.id, o.load('k')].join()");
                var async = (string)engine.EvaluateAsync("o.load('k')").GetAwaiter().GetResult();
                results[i] = sync + "|" + async;
            });
            for (int i = 0; i < results.Length; i++)
                Assert.AreEqual((i * 2) + ",ab,abc,7,sync:k|async:k", results[i]);
        }
    }
}
