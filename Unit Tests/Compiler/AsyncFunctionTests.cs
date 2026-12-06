using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;
using Jurassic.Library;

namespace UnitTests
{
    /// <summary>
    /// Test async functions, async methods and async arrow functions.
    /// </summary>
    [TestClass]
    public class AsyncFunctionTests : TestBase
    {
        /// <summary>
        /// Runs the script, then returns the value of the global variable "result" (the promise
        /// jobs run at the end of Evaluate).
        /// </summary>
        private object EvaluateResult(string script)
        {
            Execute("var result;");
            Execute(script);
            return Evaluate("result");
        }

        [TestMethod]
        public void Syntax()
        {
            Assert.AreEqual(10, EvaluateResult("async function f(x) { return (await x) * 2; } f(5).then(v => result = v)"));
            Assert.AreEqual(10, EvaluateResult("var f = async function (x) { return (await x) * 2; }; f(5).then(v => result = v)"));
            Assert.AreEqual(3, EvaluateResult("var f = async (a, b) => (await a) + (await b); f(1, 2).then(v => result = v)"));
            Assert.AreEqual(9, EvaluateResult("var f = async x => x * 3; f(3).then(v => result = v)"));
            Assert.AreEqual(4, EvaluateResult("var f = async () => { return 4; }; f().then(v => result = v)"));
            Assert.AreEqual(42, EvaluateResult("var o = { async m(a) { return (await a) + 1; } }; o.m(Promise.resolve(41)).then(v => result = v)"));
            Assert.AreEqual(6, EvaluateResult("var o = { async ['c' + 1]() { return 6; } }; o.c1().then(v => result = v)"));
            Assert.AreEqual("cv,s", EvaluateResult(@"
                class C { async m() { return this.v; } static async s() { return 's'; } }
                var c = new C(); c.v = 'cv';
                Promise.all([c.m(), C.s()]).then(v => result = v.join())"));
            Assert.AreEqual(3, EvaluateResult("async function f() { var s = 0; for (var i = 0; i < 3; i++) s += await i; return s; } f().then(v => result = v)"));
            Assert.AreEqual(2, EvaluateResult("async function f() { var g = async () => (await 1) + 1; return await g(); } f().then(v => result = v)"));
            Assert.AreEqual(-5, EvaluateResult("async function f() { return -await 5; } f().then(v => result = v)"));
            Assert.AreEqual("number", EvaluateResult("async function f() { return typeof await 5; } f().then(v => result = v)"));

            // "async" and "await" are identifiers outside async functions.
            Assert.AreEqual(2, Evaluate("var async = 1; async + 1"));
            Assert.AreEqual(3, Evaluate("function f() { var await = 3; return await; } f()"));
            Assert.AreEqual(4, Evaluate("function async(x) { return x; } async(4)"));
            Assert.AreEqual(5, Evaluate("var o = { async: 5 }; o.async"));
            Assert.AreEqual(6, Evaluate("var o = { async() { return 6; } }; o.async()"));
            Assert.AreEqual(7, Evaluate("var f = async => async + 1; f(6)"));
            Assert.AreEqual(8, Evaluate("var o = { await: 8 }; (async function () { return o.await; })(); o.await"));

            // A line terminator after "async" ends the expression.
            Assert.AreEqual("function", Evaluate("var async = 1; async\nfunction f() {} typeof f"));

            // Errors.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function f() { var await = 1; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function f(await) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function f(a = await 1) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var f = async (await) => 1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var f = async await => 1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("(async function await() { })"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("if (true) async function f() { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("l: async function f() { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("class C { async constructor() { } }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var o = { async\nm() { } }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f() { await 1; }"));
        }

        [TestMethod]
        public void Ordering()
        {
            // The body runs synchronously until the first await.
            Assert.AreEqual("a,sync,b", EvaluateResult(@"
                var log = [];
                async function f() { log.push('a'); await null; log.push('b'); }
                f().then(() => result = log.join());
                log.push('sync');"));

            // Awaiting a value takes one promise job.
            Assert.AreEqual("1,2,3", EvaluateResult(@"
                var log = [];
                async function f() { await undefined; log.push(2); }
                Promise.resolve().then(() => log.push(1));
                f();
                Promise.resolve().then(() => log.push(3)).then(() => result = log.join());"));
        }

        [TestMethod]
        public void Exceptions()
        {
            Assert.AreEqual("caught boom", EvaluateResult(@"
                async function f() { try { await Promise.reject(new Error('boom')); } catch (e) { return 'caught ' + e.message; } }
                f().then(v => result = v)"));
            Assert.AreEqual("TypeError", EvaluateResult("async function f() { throw new TypeError('bad'); } f().catch(e => result = e.name)"));
            Assert.AreEqual(5, EvaluateResult("async function f() { await Promise.reject(5); } f().catch(e => result = e)"));
            Assert.AreEqual("finally", EvaluateResult(@"
                var log = [];
                async function f() { try { await 1; throw 'x'; } finally { log.push('finally'); } }
                f().catch(() => result = log.join())"));

            // Errors in the parameters reject the promise.
            Assert.AreEqual("ReferenceError", EvaluateResult("async function f(a = missing) { } f().catch(e => result = e.name)"));

            // "await" in a finally block: the completion of the try block resumes afterwards.
            Assert.AreEqual("t,f1,f2|ret", EvaluateResult(@"
                var log = [];
                async function f() { try { log.push('t'); await 1; return 'ret'; } finally { log.push('f1'); await null; log.push('f2'); } }
                f().then(v => result = log.join() + '|' + v)"));
            Assert.AreEqual("rejected x", EvaluateResult("async function f() { try { throw 'x'; } finally { await 1; } } f().catch(e => result = 'rejected ' + e)"));
            Assert.AreEqual("c,fin|done", EvaluateResult(@"
                var log = [];
                async function f() { try { throw new Error('E'); } catch (e) { log.push('c'); } finally { await 1; log.push('fin'); } return 'done'; }
                f().then(v => result = log.join() + '|' + v)"));
            Assert.AreEqual(2, EvaluateResult("async function f() { try { return 1; } finally { await 0; return 2; } } f().then(v => result = v)"));
            Assert.AreEqual("0,f0,f1,f2", EvaluateResult(@"
                var log = [];
                async function f() { for (var i = 0; i < 3; i++) { try { if (i == 1) continue; if (i == 2) break; log.push(i); } finally { await 0; log.push('f' + i); } } return log.join(); }
                f().then(v => result = v)"));
            Assert.AreEqual("inner,outer", EvaluateResult(@"
                var log = [];
                async function f() { outer: for (;;) { try { try { break outer; } finally { log.push('inner'); } } finally { await 0; log.push('outer'); } } return log.join(); }
                f().then(v => result = v)"));
            Assert.AreEqual("inner", EvaluateResult("async function f() { try { try { return 'inner'; } finally { await 0; } } finally { await 0; } } f().then(v => result = v)"));
            Assert.AreEqual("q,after", EvaluateResult(@"
                var log = [];
                async function f() { try { await 0; } finally { try { await Promise.reject('q'); } catch (e) { log.push(e); } } log.push('after'); return log.join(); }
                f().then(v => result = v)"));
        }

        [TestMethod]
        public void FunctionObject()
        {
            Assert.AreEqual(true, Evaluate("(async function () { })() instanceof Promise"));
            Assert.AreEqual(true, Evaluate("Object.getPrototypeOf(async function () { }) === Object.getPrototypeOf(async () => 1)"));
            Assert.AreEqual(true, Evaluate("Object.getPrototypeOf(Object.getPrototypeOf(async function () { })) === Function.prototype"));
            Assert.AreEqual("[object AsyncFunction]", Evaluate("Object.prototype.toString.call(async function () { })"));
            Assert.AreEqual(false, Evaluate("(async function () { }).hasOwnProperty('prototype')"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new (async function () { })()"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new (async () => 1)()"));
            Assert.AreEqual(2, Evaluate("(async function (a, b) { }).length"));
            Assert.AreEqual("f", Evaluate("(async function f() { }).name"));
            Assert.AreEqual("async (a) => a", Evaluate("(async (a) => a).toString()"));
            Assert.AreEqual("async function f() {\n return 1; \n}", Evaluate("async function f() { return 1; } f.toString()"));
        }

        [TestMethod]
        public void Constructor()
        {
            Assert.AreEqual("AsyncFunction,1,true", Evaluate("var AF = Object.getPrototypeOf(async function () { }).constructor; [AF.name, AF.length, AF.prototype.constructor === AF].join()"));
            Assert.AreEqual(42, EvaluateResult("var AF = Object.getPrototypeOf(async function () { }).constructor; AF('x', 'return await x + 1;')(41).then(v => result = v)"));
            Assert.AreEqual(false, Evaluate("Object.getPrototypeOf(async function () { }).constructor('').hasOwnProperty('prototype')"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("Object.getPrototypeOf(async function () { }).constructor('await', '')"));
        }

        [TestMethod]
        public void LexicalThisInAsyncArrow()
        {
            Assert.AreEqual(5, EvaluateResult(@"
                var o = { v: 5, m: function () { return (async () => { await 1; return this.v; })(); } };
                o.m().then(v => result = v)"));
            Assert.AreEqual(2, EvaluateResult("function g() { return (async () => { await 1; return arguments.length; })(); } g(1, 2).then(v => result = v)"));
        }

        [TestMethod]
        public void CalledFromDotNet()
        {
            // A host calls script functions directly and then runs the event queue until the
            // returned promise settles.
            var tcs = new TaskCompletionSource<object>();
            ScriptEngine.SetGlobalFunction("fetchValue", new Func<PromiseInstance>(() => ScriptEngine.Promise.FromTask(tcs.Task)));
            Execute("async function run(a) { var v = await fetchValue(); await null; return v + a; }");
            var run = (FunctionInstance)ScriptEngine.GetGlobalValue("run");
            var promise = (PromiseInstance)run.Call(Undefined.Value, 1);

            Task.Run(() => tcs.SetResult(41));
            var task = promise.CreateTask();
            var stopwatch = Stopwatch.StartNew();
            while (!task.IsCompleted && stopwatch.Elapsed < TimeSpan.FromSeconds(10))
                ScriptEngine.ExecuteNextEventQueueAction();
            Assert.IsTrue(task.IsCompleted);
            Assert.AreEqual(42.0, task.Result);
        }

        [TestMethod]
        public void PendingJobsAfterDirectCall()
        {
            // Without any events, ExecuteNextEventQueueAction() runs the pending promise jobs.
            Execute("async function run() { await null; await null; return 'done'; }");
            var run = (FunctionInstance)ScriptEngine.GetGlobalValue("run");
            var promise = (PromiseInstance)run.Call(Undefined.Value);
            var task = promise.CreateTask();
            while (ScriptEngine.ExecuteNextEventQueueAction()) { }
            Assert.IsTrue(task.IsCompleted);
            Assert.AreEqual("done", task.Result);
        }
    }
}
