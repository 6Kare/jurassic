using System;
using System.Text.RegularExpressions;
using System.Threading;
using Jurassic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTests
{
    /// <summary>
    /// Test cancellation, the limits of the ScriptEngine class and the protection against stack
    /// overflow.
    /// </summary>
    [TestClass]
    public class LimitsTests
    {
        private static ScriptEngine CreateEngine(CancellationToken token)
        {
            return new ScriptEngine { CancellationToken = token };
        }

        [TestMethod]
        [Timeout(30000)]
        public void InfiniteLoopsAreCancelled()
        {
            foreach (var script in new[]
            {
                "while (true) { }",
                "for (;;) { }",
                "do { } while (true)",
                "var o = { a: 1 }; while (true) for (var k in o) { }",
                "function* g() { while (true) yield 1; } for (var x of g()) { }",
                "function f() { return 1; } while (true) f()",
                "async function f() { while (true) await null; } f()",
                "function loop() { Promise.resolve().then(loop); } loop()",
            })
            {
                using (var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(50)))
                {
                    var engine = CreateEngine(source.Token);
                    Assert.ThrowsException<OperationCanceledException>(() => engine.Execute(script), script);
                }
            }
        }

        [TestMethod]
        public void CancelledTokenStopsExecutionImmediately()
        {
            var engine = CreateEngine(new CancellationToken(true));
            engine.SetGlobalFunction("hostFunction", new Action(() => Assert.Fail("Script code ran.")));
            Assert.ThrowsException<OperationCanceledException>(() => engine.Execute("hostFunction()"));
            Assert.ThrowsException<OperationCanceledException>(() => engine.Evaluate("hostFunction()"));

            engine = new ScriptEngine();
            engine.EnqueueEvent(() => Assert.Fail("The event ran."));
            engine.CancellationToken = new CancellationToken(true);
            Assert.ThrowsException<OperationCanceledException>(() => engine.ExecuteNextEventQueueAction());
        }

        [TestMethod]
        [Timeout(30000)]
        public void CancellationCannotBeCaughtByScript()
        {
            using (var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(50)))
            {
                var engine = CreateEngine(source.Token);
                Assert.ThrowsException<OperationCanceledException>(() => engine.Execute(@"
                    var caught = false, finallyRan = false;
                    try { while (true) { } }
                    catch (e) { caught = true; }
                    finally { finallyRan = true; }"));
                Assert.AreEqual(false, engine.GetGlobalValue("caught"));
                Assert.AreEqual(false, engine.GetGlobalValue("finallyRan"));
            }
        }

        [TestMethod]
        public void TokenDoesNotAffectNormalExecution()
        {
            using (var source = new CancellationTokenSource())
            {
                var engine = CreateEngine(source.Token);
                Assert.AreEqual(4950, engine.Evaluate("var t = 0; for (var i = 0; i < 100; i++) t += i; t"));
            }
        }

        [TestMethod]
        public void DeepRecursionThrowsRangeError()
        {
            // Run on a thread with a small stack, so that the test does not depend on the size of
            // the stack of the test runner.
            foreach (var script in new[]
            {
                // A long prototype chain is searched without recursion by some code paths.
                "var o = {}; for (var i = 0; i < 100000; i++) o = Object.create(o); o.x; 'x' in o; o[0]; throw new RangeError()",
                "function f() { f(); } f()",
                "function f() { try { f(); } finally { } } f()",
                "function f() { try { f(); } catch (e) { throw e; } } f()",
                "var o = { get x() { return this.x; } }; o.x",
                "class A { constructor() { new A(); } } new A()",
                "function* g() { yield* g(); } g().next()",
                "var a = []; for (var i = 0; i < 100000; i++) a = [a]; String(a)",
                "var o = {}; for (var i = 0; i < 100000; i++) o = { o: o }; JSON.stringify(o)",
                "JSON.parse(Array(100001).join('[') + Array(100001).join(']'))",
                "var p = {}; for (var i = 0; i < 100000; i++) p = new Proxy(p, {}); p.x",
                "eval(Array(20001).join('(') + '1' + Array(20001).join(')'))",
                "eval(Array(100001).join('{') + Array(100001).join('}'))",
                "new RegExp(Array(100001).join('(') + 'a' + Array(100001).join(')'))",
            })
            {
                object result = null;
                var thread = new Thread(() =>
                {
                    var engine = new ScriptEngine();
                    result = engine.Evaluate("try { " + script + "; 'no error' } catch (e) { e instanceof RangeError ? 'RangeError' : String(e) }");
                }, 1024 * 1024);
                thread.Start();
                thread.Join();
                Assert.AreEqual("RangeError", result, script);
            }
        }

        [TestMethod]
        public void RegexTimeout()
        {
            var engine = new ScriptEngine();
            Assert.AreEqual(Regex.InfiniteMatchTimeout, engine.RegexTimeout);
            engine.RegexTimeout = TimeSpan.FromMilliseconds(10);
            Assert.ThrowsException<RegexMatchTimeoutException>(() => engine.Execute(@"
                var caught = false;
                try { /^(a+)+$/.test(Array(40).join('a') + 'b'); } catch (e) { caught = true; }"));
            Assert.AreEqual(false, engine.GetGlobalValue("caught"));
            Assert.AreEqual(true, engine.Evaluate("/^(a+)+$/.test('aaa')"));

            Assert.ThrowsException<ArgumentOutOfRangeException>(() => engine.RegexTimeout = TimeSpan.Zero);
            engine.RegexTimeout = Regex.InfiniteMatchTimeout;
        }

        [TestMethod]
        [Timeout(30000)]
        public void AllocationLimit()
        {
            var engine = new ScriptEngine { AllocationLimit = 10_000_000 };
            Assert.AreEqual(10_000_000, engine.AllocationLimit);

            // A small script runs normally.
            Assert.AreEqual(100, engine.Evaluate("var a = []; for (var i = 0; i < 100; i++) a.push({ i: i }); a.length"));

            // A script that allocates without limit is stopped.
            Assert.ThrowsException<ScriptLimitExceededException>(() => engine.Execute(@"
                var caught = false;
                try { var a = []; while (true) a.push({ x: 'x' + a.length }); } catch (e) { caught = true; }"));
            Assert.AreEqual(false, engine.GetGlobalValue("caught"));

            // Setting the limit resets the count.
            engine.Execute("a = null");
            engine.AllocationLimit = 10_000_000;
            Assert.AreEqual(100, engine.Evaluate("var b = []; for (var i = 0; i < 100; i++) b.push({ i: i }); b.length"));

            Assert.ThrowsException<ArgumentOutOfRangeException>(() => engine.AllocationLimit = -1);
        }
    }
}
