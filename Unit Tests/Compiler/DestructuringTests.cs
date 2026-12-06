using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;

namespace UnitTests
{
    /// <summary>
    /// Test destructuring patterns in declarations, parameters, catch clauses and for heads.
    /// </summary>
    [TestClass]
    public class DestructuringTests : TestBase
    {
        [TestMethod]
        public void ArrayPatterns()
        {
            Assert.AreEqual("[1,5,[4,5]]", Evaluate("var [a, , b = 5, ...c] = [1, 2, undefined, 4, 5]; JSON.stringify([a, b, c])"));
            Assert.AreEqual("hi", Evaluate("const [p, q] = 'hi'; p + q"));
            Assert.AreEqual("1,2,3", Evaluate("let [x, [y, z]] = [1, [2, 3]]; [x, y, z].join()"));
            Assert.AreEqual(Undefined.Value, Evaluate("var [u] = []; u"));
            Assert.AreEqual(0, Evaluate("var [...r] = []; r.length"));
            Assert.AreEqual("a,b", Evaluate("var [m, n] = new Set(['a', 'b']); m + ',' + n"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("var [a] = 1"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("var [a] = undefined"));

            // The default value is only evaluated for undefined.
            Assert.AreEqual("0,1", Evaluate("var calls = 0; var [d = ++calls] = [null]; var [e = ++calls] = []; [calls - 1, calls].join()"));
        }

        [TestMethod]
        public void ArrayPatternIteratorClose()
        {
            // The iterator is closed if values are left, but not when it is done; next() is not
            // called again after it is done.
            Assert.AreEqual("n,r", Evaluate(@"
                var log = [];
                var iterable = { [Symbol.iterator]() { return {
                    next() { log.push('n'); return { done: false, value: 1 }; },
                    return() { log.push('r'); return {}; } }; } };
                var [a] = iterable;
                log.join()"));
            Assert.AreEqual("n", Evaluate(@"
                var log = [];
                var iterable = { [Symbol.iterator]() { return {
                    next() { log.push('n'); return { done: true }; },
                    return() { log.push('r'); return {}; } }; } };
                var [a, b] = iterable;
                log.join()"));

            // The iterator is closed if a default value throws.
            Assert.AreEqual("n,r,thrown", Evaluate(@"
                var log = [];
                var iterable = { [Symbol.iterator]() { return {
                    next() { log.push('n'); return { done: false, value: undefined }; },
                    return() { log.push('r'); return {}; } }; } };
                try { var [a = (() => { throw 'thrown'; })()] = iterable; } catch (e) { log.push(e); }
                log.join()"));

            // Also in an assignment that is an item of a comma list.
            Assert.AreEqual("n,r,thrown", Evaluate(@"
                var log = [], a;
                var iterable = { [Symbol.iterator]() { return {
                    next() { log.push('n'); return { done: false, value: undefined }; },
                    return() { log.push('r'); return {}; } }; } };
                try { 0, [a = (() => { throw 'thrown'; })()] = iterable; } catch (e) { log.push(e); }
                log.join()"));

            // And in an assignment that is the value of a variable assignment.
            Assert.AreEqual("n,r,thrown", Evaluate(@"
                var log = [], a, result;
                var iterable = { [Symbol.iterator]() { return {
                    next() { log.push('n'); return { done: false, value: undefined }; },
                    return() { log.push('r'); return {}; } }; } };
                try { result = [a = (() => { throw 'thrown'; })()] = iterable; } catch (e) { log.push(e); }
                log.join()"));
        }

        [TestMethod]
        public void ObjectPatterns()
        {
            Assert.AreEqual(@"[1,7,8,{""q"":2,""r"":3}]", Evaluate("let { x, y: [z, w] = [7, 8], ...rest } = { x: 1, q: 2, r: 3 }; JSON.stringify([x, z, w, rest])"));
            Assert.AreEqual(3, Evaluate("var key = 'k'; var { [key + '1']: k = 3 } = {}; k"));
            Assert.AreEqual("x3", Evaluate("var { 0: zero, length: len } = 'xyz'; zero + len"));
            Assert.AreEqual(1, Evaluate("var { a: { b } } = { a: { b: 1 } }; b"));
            Assert.AreEqual(0, Evaluate("var { } = {}; 0"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("var { a } = null"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("var { } = undefined"));

            // The rest object only gets the remaining own enumerable properties.
            Assert.AreEqual("b", Evaluate("var { a, ...others } = Object.create({ inherited: 1 }, { a: { value: 1, enumerable: true }, b: { value: 2, enumerable: true }, c: { value: 3 } }); Object.keys(others).join()"));
        }

        [TestMethod]
        public void Declarations()
        {
            // A pattern needs an initializer.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var [a];"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("let { a };"));

            // let and const declarations cannot declare a name twice.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("let [a, a] = [1, 2];"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("const { a, b: a } = {};"));
            Assert.AreEqual(2, Evaluate("var [a, a] = [1, 2]; a"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("const [c] = [1]; c = 2;"));

            // "let [" starts a declaration outside strict mode.
            Assert.AreEqual(1, Evaluate("let [l] = [1]; l"));
            Assert.AreEqual(2, Evaluate("let { m } = { m: 2 }; m"));

            // A yield in a default value.
            Assert.AreEqual(30, Evaluate("function* g() { var [a = yield 1, b = yield 2] = []; return a + b; } var it = g(); it.next(); it.next(10); it.next(20).value"));
        }

        [TestMethod]
        public void Parameters()
        {
            Assert.AreEqual("1,2,3,4,5", Evaluate("function f([a, b], { c = 3 } = {}, ...[d, e]) { return [a, b, c, d, e].join(); } f([1, 2], undefined, 4, 5)"));
            Assert.AreEqual(1, Evaluate("(function f([a, b], { c = 3 } = {}, ...[d, e]) { }).length"));
            Assert.AreEqual(6, Evaluate("var g = ([x, y] = [1, 2], { z }) => x + y + z; g(undefined, { z: 3 })"));
            Assert.AreEqual(3, Evaluate("(({ a }, [b]) => a + b)({ a: 1 }, [2])"));
            Assert.AreEqual(6, Evaluate("new Function('[a, b]', '{ c }', 'return a + b + c')([1, 2], { c: 3 })"));
            Assert.AreEqual(7, Evaluate("function* g([a] = [7]) { yield a; } g().next().value"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("function f({ a }) { } f()"));

            // The lookahead for an arrow function reads words that are only reserved in the
            // strict code of a class body.
            Assert.AreEqual("function", Evaluate("(function (x = class { static foo() { } }) { return typeof x.foo; })()"));
            Assert.AreEqual("function", Evaluate("(([x = class { static foo() { } }]) => typeof x.foo)([])"));

            // Duplicate names are never allowed with a pattern.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f([a], a) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("(([a, a]) => 1)"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f({ a }) { 'use strict'; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function* g([a = yield]) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("async function f({ a = await 1 }) { }"));
        }

        [TestMethod]
        public void UnmappedArguments()
        {
            // With a non-simple parameter list, the arguments object is not mapped to the
            // parameters, even outside strict mode.
            Assert.AreEqual(1, Evaluate("(function (a, [b]) { a = 5; return arguments[0]; })(1, [2])"));
            Assert.AreEqual(1, Evaluate("(function (a = 0) { a = 5; return arguments[0]; })(1)"));
            Assert.AreEqual(1, Evaluate("(function (a, ...r) { arguments[0] = 5; return a; })(1)"));
            Assert.AreEqual(5, Evaluate("(function (a) { a = 5; return arguments[0]; })(1)"));
        }

        [TestMethod]
        public void AssignmentPatterns()
        {
            Assert.AreEqual("2,1", Evaluate("var a = 1, b = 2; [a, b] = [b, a]; a + ',' + b"));
            Assert.AreEqual(6, Evaluate("var x, y; ({ x, y = 5 } = { x: 1 }); x + y"));
            Assert.AreEqual(3, Evaluate("var o = {}; [o.p, o['q']] = [1, 2]; o.p + o.q"));
            Assert.AreEqual("7,true", Evaluate("var a, r; r = [a] = [7]; a + ',' + Array.isArray(r)"));
            Assert.AreEqual(@"x{""c"":2}", Evaluate("var a, b, rest; [a, ...rest] = 'xyz'; ({ b, ...rest } = { b: 1, c: 2 }); a + JSON.stringify(rest)"));
            Assert.AreEqual("33", Evaluate("function f(v) { return v; } var a; f([a] = [3]) + a"));
            Assert.AreEqual(30, Evaluate("var a, b; [{ x: a = 10 }, [b] = [20]] = [{}]; a + b"));
            Assert.AreEqual(9, Evaluate("var a; [(a)] = [9]; a"));
            Assert.AreEqual("2,12", Evaluate("var out = [], k, v; for ([k, v] of [[1, 2], [3, 4]]) out.push(k * v); out.join()"));
            Assert.AreEqual(3, Evaluate("var n; for ({ length: n } in { abc: 1 }) ; n"));
            Assert.AreEqual(42, Evaluate("function* g() { var a, b; [a = yield 1, b] = [undefined, 2]; return a + b; } var it = g(); it.next(); it.next(40).value"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("var a; ({ a } = null)"));

            // Invalid targets.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("[1] = []"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var a; ([a]) = [1]"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var a, b; [...a, b] = []"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("'use strict'; [eval] = [1]"));

            // "{ a = 1 }" is only valid as a pattern.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("({ a = 1 })"));
        }

        [TestMethod]
        public void ArrayPatternCloseOnGeneratorReturn()
        {
            // generator.return() while suspended in a default value closes the iterator.
            Assert.AreEqual("closed|5|true", Evaluate(@"
                var log = [];
                var iterable = { [Symbol.iterator]() { return {
                    next() { return { done: false, value: undefined }; },
                    return() { log.push('closed'); return {}; } }; } };
                function* g() { var [a = yield 'paused', b] = iterable; log.push('after'); }
                var it = g();
                it.next();
                var r = it.return(5);
                log.join() + '|' + r.value + '|' + r.done"));
        }

        [TestMethod]
        public void CatchAndForHeads()
        {
            Assert.AreEqual("TypeError", Evaluate("try { null.x } catch ({ name, message }) { name }"));
            Assert.AreEqual(2, Evaluate("try { throw [1, 2] } catch ([, second]) { second }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("try { } catch ([a, a]) { }"));
            Assert.AreEqual("3,7", Evaluate("var r = []; for (var [k, v] of [[1, 2], [3, 4]]) r.push(k + v); r.join()"));
            Assert.AreEqual("a1,b2", Evaluate("var r = []; for (const [k, v] of new Map([['a', 1], ['b', 2]])) r.push(k + v); r.join()"));
            Assert.AreEqual("2,3", Evaluate("var r = []; for (let { length } in { ab: 1, cde: 2 }) r.push(length); r.join()"));
            Assert.AreEqual("1,2", Evaluate("var r = []; for (let [a] = [1]; a < 3; a++) r.push(a); r.join()"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("for (var [a] = [] of []) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("for (let [a]; ; ) { }"));
        }
    }
}
