using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;

namespace UnitTests
{
    /// <summary>
    /// Test async generator functions and the for await statement.
    /// </summary>
    [TestClass]
    public class AsyncGeneratorTests : TestBase
    {
        /// <summary>
        /// Runs the script, then returns the value of the global variable "result" (the promise
        /// jobs run at the end of Execute).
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
            Assert.AreEqual("1,2", EvaluateResult(@"
                async function* g() { yield 1; yield await Promise.resolve(2); }
                async function f() { var a = []; for await (var v of g()) a.push(v); return a.join(); }
                f().then(v => result = v)"));
            Assert.AreEqual("m", EvaluateResult("var o = { async *m() { yield 'm'; } }; o.m().next().then(r => result = r.value)"));
            Assert.AreEqual("k", EvaluateResult("class K { static async *gen() { yield 'k'; } } K.gen().next().then(r => result = r.value)"));
            Assert.AreEqual("e", EvaluateResult("var g = async function* () { yield 'e'; }; g().next().then(r => result = r.value)"));

            // Errors.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function f() { for await (var x in {}) ; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function f() { for await (;;) ; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f() { for await (var x of []) ; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function* g(a = yield) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function* g(a = await 1) { }"));
        }

        [TestMethod]
        public void Requests()
        {
            // Requests are queued and settle in order.
            Assert.AreEqual("1,false 2,false 3,true undefined,true", EvaluateResult(@"
                var log = [];
                async function* g() { yield 1; var x = await Promise.resolve(2); yield x; return 3; }
                var it = g();
                for (var i = 0; i < 4; i++)
                    it.next().then(r => log.push(r.value + ',' + r.done));
                Promise.resolve().then(() => 0).then(() => 0).then(() => 0).then(() => 0).then(() => 0).then(() => 0).then(() => 0).then(() => result = log.join(' '))"));

            // return() runs finally blocks; throw() throws at the yield.
            Assert.AreEqual("fin,9,true", EvaluateResult(@"
                var log = [];
                async function* g() { try { yield 1; yield 2; } finally { log.push('fin'); } }
                var it = g();
                it.next().then(() => it.return(9)).then(r => { log.push(r.value, r.done); result = log.join(); })"));
            Assert.AreEqual("caught E", EvaluateResult(@"
                async function* g() { try { yield 1; } catch (e) { yield 'caught ' + e; } }
                var it = g(); it.next(); it.throw('E').then(r => result = r.value)"));

            // A rejected yield operand is thrown at the yield.
            Assert.AreEqual("got rej", EvaluateResult(@"
                async function* g() { try { yield Promise.reject('rej'); } catch (e) { yield 'got ' + e; } }
                g().next().then(r => result = r.value)"));

            // An exception rejects the request and completes the generator.
            Assert.AreEqual("x,true", EvaluateResult(@"
                async function* g() { throw new Error('x'); }
                var it = g(); var log = [];
                it.next().catch(e => log.push(e.message)).then(() => it.next()).then(r => { log.push(r.done); result = log.join(); })"));

            // Methods called on other objects return a rejected promise.
            Assert.AreEqual("TypeError", EvaluateResult(@"
                async function* g() { }
                Object.getPrototypeOf(g()).next.call({}).catch(e => result = e.name)"));
        }

        [TestMethod]
        public void YieldStar()
        {
            // Delegating to an async generator and to a sync iterable.
            Assert.AreEqual("1,2,a,b,r", EvaluateResult(@"
                async function* inner() { yield 1; yield 2; return 'r'; }
                async function* outer() { var r = yield* inner(); yield* ['a', Promise.resolve('b')]; yield r; }
                async function f() { var a = []; for await (var v of outer()) a.push(v); return a.join(); }
                f().then(v => result = v)"));

            // throw() and return() are forwarded to the inner iterator.
            Assert.AreEqual("caught E", EvaluateResult(@"
                async function* inner() { try { yield 1; } catch (e) { yield 'caught ' + e; } }
                async function* outer() { yield* inner(); }
                var it = outer(); it.next().then(() => it.throw('E')).then(r => result = r.value)"));
            Assert.AreEqual("fin,7,true", EvaluateResult(@"
                var log = [];
                async function* inner() { try { yield 1; } finally { log.push('fin'); } }
                async function* outer() { yield* inner(); }
                var it = outer(); it.next().then(() => it.return(7)).then(r => { log.push(r.value, r.done); result = log.join(); })"));
        }

        [TestMethod]
        public void ForAwait()
        {
            // Sync iterables: the values are awaited.
            Assert.AreEqual("a,b", EvaluateResult(@"
                async function f() { var a = []; for await (var v of [Promise.resolve('a'), 'b']) a.push(v); return a.join(); }
                f().then(v => result = v)"));

            // A custom async iterator.
            Assert.AreEqual("0,1,2", EvaluateResult(@"
                var iterable = { [Symbol.asyncIterator]() { var i = 0; return { next() { return Promise.resolve({ value: i, done: i++ > 2 }); } }; } };
                async function f() { var a = []; for await (let v of iterable) a.push(v); return a.join(); }
                f().then(v => result = v)"));

            // break and a rejected value.
            Assert.AreEqual("1", EvaluateResult(@"
                async function* g() { yield 1; yield 2; }
                async function f() { var a = []; for await (var v of g()) { a.push(v); break; } return a.join(); }
                f().then(v => result = v)"));
            Assert.AreEqual("bad", EvaluateResult(@"
                async function f() { for await (var v of [Promise.reject('bad')]) ; }
                f().catch(e => result = e)"));

            // for await inside an async generator.
            Assert.AreEqual("2,4", EvaluateResult(@"
                async function* double(source) { for await (var v of source) yield v * 2; }
                async function f() { var a = []; for await (var v of double([1, 2])) a.push(v); return a.join(); }
                f().then(v => result = v)"));

            // An abrupt exit from the loop calls (and awaits) the iterator's return() method.
            const string asyncIterable = @"
                var log = [];
                var source = {
                    [Symbol.asyncIterator]() { return this; },
                    next() { return Promise.resolve({ value: 1, done: false }); },
                    return() { log.push('return'); return Promise.resolve({}); } };";
            Assert.AreEqual("return,after", EvaluateResult(asyncIterable + @"
                async function f() { for await (var v of source) break; log.push('after'); return log.join(); }
                f().then(v => result = v)"));
            Assert.AreEqual("T,return", EvaluateResult(asyncIterable + @"
                async function f() { try { for await (var v of source) throw 'T'; } catch (e) { return e + ',' + log.join(); } }
                f().then(v => result = v)"));
            Assert.AreEqual("finally", EvaluateResult(@"
                var log = [];
                async function* g() { try { yield 1; yield 2; } finally { log.push('finally'); } }
                async function f() { for await (var v of g()) break; return log.join(); }
                f().then(v => result = v)"));

            // A rejected return() is ignored after an exception, and thrown after a break.
            const string rejectingReturn = @"
                var source = { [Symbol.asyncIterator]() { return this; }, next() { return Promise.resolve({ value: 1, done: false }); }, return() { return Promise.reject('R'); } };";
            Assert.AreEqual("T", EvaluateResult(rejectingReturn + @"
                async function f() { for await (var v of source) throw 'T'; }
                f().catch(e => result = e)"));
            Assert.AreEqual("R", EvaluateResult(rejectingReturn + @"
                async function f() { for await (var v of source) break; }
                f().catch(e => result = e)"));
        }

        [TestMethod]
        public void Objects()
        {
            Assert.AreEqual("[object AsyncGenerator]", Evaluate("async function* g() { } Object.prototype.toString.call(g())"));
            Assert.AreEqual("[object AsyncGeneratorFunction]", Evaluate("async function* g() { } Object.prototype.toString.call(g)"));
            Assert.AreEqual(true, Evaluate("async function* g() { } var it = g(); it[Symbol.asyncIterator]() === it"));
            Assert.AreEqual(true, Evaluate("async function* g() { } Object.getPrototypeOf(g()) === g.prototype"));
            Assert.AreEqual(false, Evaluate("async function* g() { } g.prototype.hasOwnProperty('constructor')"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("async function* g() { } new g()"));
            Assert.AreEqual("symbol", Evaluate("typeof Symbol.asyncIterator"));
            Assert.AreEqual("async function* g() {\n yield 1; \n}", Evaluate("async function* g() { yield 1; } g.toString()"));

            // The AsyncGeneratorFunction constructor.
            Assert.AreEqual("AsyncGeneratorFunction,true", Evaluate("var AGF = Object.getPrototypeOf(async function* () { }).constructor; AGF.name + ',' + (AGF.prototype.constructor === AGF)"));
            Assert.AreEqual(true, Evaluate("var AGF = Object.getPrototypeOf(async function* () { }).constructor; Object.getPrototypeOf(AGF('yield 1')) === AGF.prototype"));
        }
    }
}
