using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;

namespace UnitTests
{
    /// <summary>
    /// Test generator functions.
    /// </summary>
    [TestClass]
    public class GeneratorTests : TestBase
    {
        [TestMethod]
        public void Basics()
        {
            Assert.AreEqual("1,false|2,false|3,true|undefined,true", Evaluate(@"
                function* g() { yield 1; yield 2; return 3; }
                var it = g(), r = [];
                for (var i = 0; i < 4; i++) { var x = it.next(); r.push(x.value + ',' + x.done); }
                r.join('|')"));
            Assert.AreEqual("0,1,4,9", Evaluate("function* g(n) { for (var i = 0; i < n; i++) yield i * i; } Array.from(g(4)).join()"));
            Assert.AreEqual("a,b", Evaluate("var g = function* () { yield 'a'; yield 'b'; }; var r = []; for (var x of g()) r.push(x); r.join()"));
            Assert.AreEqual(Undefined.Value, Evaluate("function* g() { yield; } g().next().value"));

            // The body does not run until next() is called, but the parameters are bound.
            Assert.AreEqual("0,2", Evaluate("var c = 0; function* g(a, b = a + 1) { c++; yield b; } var it = g(1); c + ',' + it.next().value"));

            // this and arguments.
            Assert.AreEqual("7,3", Evaluate("function* g() { yield this.v; yield arguments.length; } var it = g.call({ v: 7 }, 1, 2, 3); it.next().value + ',' + it.next().value"));
        }

        [TestMethod]
        public void SendValues()
        {
            Assert.AreEqual(17, Evaluate("function* g(a) { var x = yield a; var y = yield x * 2; return x + y; } var it = g(5); it.next(); it.next(10); it.next(7).value"));
            Assert.AreEqual("done", Evaluate("function* g() { var i = 0; while ((yield i++) !== 'stop') { } return 'done'; } var it = g(); it.next(); it.next(); it.next('stop').value"));

            // Values on the evaluation stack are kept across yields.
            Assert.AreEqual(31, Evaluate("function* g() { yield 1 + (yield 2) + (yield 3); } var it = g(); it.next(); it.next(10); it.next(20).value"));
            Assert.AreEqual("x+y8", Evaluate("function* g() { var a = [yield 1, yield 2]; return a.join('+') + (yield 3) * 2; } var it = g(); it.next(); it.next('x'); it.next('y'); it.next(4).value"));
            Assert.AreEqual(@"{""a"":""A"",""b"":[""B""]}", Evaluate("function* g() { var o = { a: yield 1, b: [yield 2] }; return JSON.stringify(o); } var it = g(); it.next(); it.next('A'); it.next('B').value"));
            Assert.AreEqual("3:a", Evaluate("function f(a, b) { return a + ':' + b; } function* g() { return f(1 + 2, yield); } var it = g(); it.next(); it.next('a').value"));
        }

        [TestMethod]
        public void ReturnAndThrow()
        {
            // return() runs finally blocks and completes the generator.
            Assert.AreEqual("9,true|undefined,true|f", Evaluate(@"
                var log = [];
                function* g() { try { yield 1; yield 2; } finally { log.push('f'); } }
                var it = g(); it.next();
                var a = it.return(9), b = it.next();
                a.value + ',' + a.done + '|' + b.value + ',' + b.done + '|' + log.join()"));

            // throw() throws at the yield.
            Assert.AreEqual("caught boom,false", Evaluate("function* g() { try { yield 1; } catch (e) { yield 'caught ' + e; } } var it = g(); it.next(); var r = it.throw('boom'); r.value + ',' + r.done"));
            Assert.AreEqual("t", Evaluate("function* g() { yield 1; } var it = g(); it.next(); try { it.throw(new Error('t')); } catch (e) { e.message }"));

            // A generator that has not started completes without running its body.
            Assert.AreEqual("5,true,0", Evaluate("var c = 0; function* g() { c++; yield 1; } var it = g(); var r = it.return(5); r.value + ',' + r.done + ',' + c"));
            Assert.AreEqual("x,true", Evaluate("function* g() { yield 1; } var it = g(); try { it.throw('x'); } catch (e) { e + ',' + it.next().done }"));

            // An exception thrown by the body completes the generator.
            Assert.AreEqual("in body,true", Evaluate("function* g() { throw new Error('in body'); } var it = g(); try { it.next(); } catch (e) { e.message + ',' + it.next().done }"));

            // A running generator cannot be resumed.
            Assert.AreEqual("TypeError", EvaluateExceptionType("function* g() { it.next(); yield 1; } var it = g(); it.next()"));
        }

        [TestMethod]
        public void TryCatchFinally()
        {
            Assert.AreEqual("1,2,3|inner,x,outer", Evaluate(@"
                var log = [];
                function* g() {
                    try {
                        try { yield 1; throw new Error('x'); }
                        finally { log.push('inner'); }
                    }
                    catch (e) { log.push(e.message); yield 2; }
                    finally { log.push('outer'); }
                    yield 3;
                }
                Array.from(g()).join() + '|' + log.join()"));
            Assert.AreEqual("1,2,3", Evaluate("function* g() { for (var x of [1, 2, 3]) { try { yield x; } finally { } } } Array.from(g()).join()"));
            Assert.AreEqual("00,10", Evaluate("function* g() { outer: for (var i = 0; i < 3; i++) { for (var j = 0; j < 3; j++) { if (j == 1) continue outer; if (i == 2) break outer; yield i + '' + j; } } } Array.from(g()).join()"));
            Assert.AreEqual("one,two/other", Evaluate("function* g(x) { switch (x) { case 1: yield 'one'; case 2: yield 'two'; break; default: yield 'other'; } } Array.from(g(1)).join() + '/' + Array.from(g(3)).join()"));

            // "yield" in a finally block.
            Assert.AreEqual("1,2,3", Evaluate("function* g() { try { yield 1; } finally { yield 2; yield 3; } } Array.from(g()).join()"));
            Assert.AreEqual("1 cleanup {\"value\":5,\"done\":true} {\"done\":true}", Evaluate("function* g() { try { yield 1; } finally { yield 'cleanup'; } } var it = g(); [it.next().value, it.return(5).value, JSON.stringify(it.next()), JSON.stringify(it.next())].join(' ')"));
            Assert.AreEqual("1,f|E", Evaluate("var log = []; function* g() { try { throw 'E'; } finally { yield 1; log.push('f'); } } var it = g(); log.push(it.next().value); try { it.next(); } catch (e) { log.push(e); } log.slice(0, 2).join() + '|' + log[2]"));
            Assert.AreEqual("0,f0,f1", Evaluate("function* g() { for (var i = 0; i < 3; i++) { try { if (i == 1) continue; if (i == 2) break; yield i; } finally { if (i < 2) yield 'f' + i; } } } Array.from(g()).join()"));
        }

        [TestMethod]
        public void Delegate()
        {
            Assert.AreEqual("1,2,a,b,ret", Evaluate("function* h() { yield 'a'; yield 'b'; return 'ret'; } function* g() { yield* [1, 2]; var r = yield* h(); yield r; } Array.from(g()).join()"));
            Assert.AreEqual(42, Evaluate("function* h() { var x = yield 'a'; return x * 2; } function* g() { return yield* h(); } var it = g(); it.next(); it.next(21).value"));
            Assert.AreEqual("9,true|fin", Evaluate("var log = []; function* g() { try { yield* [1, 2, 3]; } finally { log.push('fin'); } } var it = g(); it.next(); var r = it.return(9); r.value + ',' + r.done + '|' + log.join()"));
            Assert.AreEqual("caught x", Evaluate("function* h() { try { yield 1; } catch (e) { return 'caught ' + e; } } function* g() { return yield* h(); } var it = g(); it.next(); it.throw('x').value"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("function* g() { yield* 5; } g().next()"));
            Assert.AreEqual("a,b,c", Evaluate("function* g() { yield* 'abc'; } Array.from(g()).join()"));
        }

        [TestMethod]
        public void Methods()
        {
            Assert.AreEqual("0,1,4", Evaluate("var o = { *m(n) { for (var i = 0; i < n; i++) yield i * i; } }; Array.from(o.m(3)).join()"));
            Assert.AreEqual("a,b|1", Evaluate("class C { *[Symbol.iterator]() { yield 'a'; yield 'b'; } static *s() { yield 1; } } Array.from(new C()).join() + '|' + Array.from(C.s()).join()"));
            Assert.AreEqual("[Symbol.iterator]", Evaluate("({ *[Symbol.iterator]() { } })[Symbol.iterator].name"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("class C { *constructor() { } }"));
        }

        [TestMethod]
        public void FunctionObject()
        {
            Assert.AreEqual("[object Generator]", Evaluate("function* g() { } Object.prototype.toString.call(g())"));
            Assert.AreEqual(true, Evaluate("function* g() { } Object.getPrototypeOf(g()) === g.prototype"));
            Assert.AreEqual(true, Evaluate("function* g() { } Object.getPrototypeOf(Object.getPrototypeOf(g.prototype)) === Object.getPrototypeOf(Object.getPrototypeOf([][Symbol.iterator]()))"));
            Assert.AreEqual(false, Evaluate("function* g() { } g.prototype.hasOwnProperty('constructor')"));
            Assert.AreEqual("GeneratorFunction", Evaluate("function* g() { } Object.getPrototypeOf(g)[Symbol.toStringTag]"));
            Assert.AreEqual(true, Evaluate("function* g() { } Object.getPrototypeOf(Object.getPrototypeOf(g)) === Function.prototype"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("function* g() { } new g()"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("function* g() { } g().next.call({})"));
            Assert.AreEqual("function* g(a) {\n yield a; \n}", Evaluate("function* g(a) { yield a; } g.toString()"));
        }

        [TestMethod]
        public void Constructor()
        {
            // GeneratorFunction is not a global; it is reached through the prototype.
            Assert.AreEqual("undefined", Evaluate("typeof GeneratorFunction"));
            Assert.AreEqual("GeneratorFunction,1", Evaluate("var GF = Object.getPrototypeOf(function* () { }).constructor; GF.name + ',' + GF.length"));
            Assert.AreEqual(true, Evaluate("var GF = Object.getPrototypeOf(function* () { }).constructor; Object.getPrototypeOf(GF) === Function"));
            Assert.AreEqual("1,2", Evaluate("var GF = Object.getPrototypeOf(function* () { }).constructor; Array.from(GF('a', 'b', 'yield a; yield b;')(1, 2)).join()"));
            Assert.AreEqual("10,anonymous,1,true", Evaluate(@"
                var GF = Object.getPrototypeOf(function* () { }).constructor;
                var g = new GF('a', 'yield a * 2');
                [Array.from(g(5)).join(), g.name, g.length, Object.getPrototypeOf(g) === GF.prototype].join()"));
            Assert.AreEqual("function* anonymous(a) {\nyield a\n}", Evaluate("Object.getPrototypeOf(function* () { }).constructor('a', 'yield a').toString()"));
            Assert.AreEqual(true, Evaluate("var GF = Object.getPrototypeOf(function* () { }).constructor; class MyGF extends GF { } Object.getPrototypeOf(new MyGF('yield 1')) === MyGF.prototype"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("Object.getPrototypeOf(function* () { }).constructor('yield', '')"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new (Object.getPrototypeOf(function* () { }).constructor('yield 1'))()"));
        }

        [TestMethod]
        public void Closures()
        {
            Assert.AreEqual(6, Evaluate("function* g() { var total = 0; var add = function (x) { total += x; }; add(yield); add(yield); return total; } var it = g(); it.next(); it.next(2); it.next(4).value"));
            Assert.AreEqual(3, Evaluate("function* g() { var x = 1; yield () => x; x = 3; yield 0; } var it = g(); var f = it.next().value; it.next(); f()"));
        }

        [TestMethod]
        public void SyntaxErrors()
        {
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function* g() { void yield; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function* g() { var yield; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function* g(x = yield) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var f = function* yield() { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f(x = 0, x) { }"));

            // Outside generators "yield" is an identifier in non-strict code.
            Assert.AreEqual(5, Evaluate("var yield = 5; yield"));
            Assert.AreEqual(2, Evaluate("function* g() { var f = function yield() { return 2; }; return f(); } g().next().value"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function* g() { function yield() { } }"));
        }
    }
}
