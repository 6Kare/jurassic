using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;

namespace UnitTests
{
    /// <summary>
    /// Test spread elements, spread properties and rest parameters.
    /// </summary>
    [TestClass]
    public class SpreadAndRestTests : TestBase
    {
        [TestMethod]
        public void SpreadArguments()
        {
            Assert.AreEqual(5, Evaluate("Math.max(...[1, 5, 3])"));
            Assert.AreEqual("x-y-z", Evaluate("function f(a, b, c) { return [a, b, c].join('-'); } f(...'xy', 'z')"));
            Assert.AreEqual(5, Evaluate("new Date(...[2020, 5, 1]).getMonth()"));
            Assert.AreEqual(4, Evaluate("var o = { m(...xs) { return xs.length; } }; o.m(...[1, 2, 3], 4)"));
            Assert.AreEqual("1,2", Evaluate("class A { constructor(...a) { this.a = a; } } class B extends A { constructor() { super(...[1, 2]); } } new B().a.join()"));
            Assert.AreEqual(42, Evaluate("function* g() { return Math.max(...[1], yield 'q'); } var it = g(); it.next(); it.next(42).value"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("Math.max(...5)"));
        }

        [TestMethod]
        public void SpreadElements()
        {
            Assert.AreEqual("0,1,2,3,4,5", Evaluate("[0, ...[1, 2], ...new Set([3, 3, 4]), 5].join()"));
            Assert.AreEqual(@"[""a"",""b"",null,""c""]", Evaluate("JSON.stringify([...'ab', , 'c'])"));
            Assert.AreEqual(3, Evaluate("[...[, 1, ,]].length"));
            Assert.AreEqual(true, Evaluate("0 in [...[, 1]]"));
            Assert.AreEqual("7,8,9", Evaluate("function* g() { var r = [...(yield 1), 9]; return r.join(); } var it = g(); it.next(); it.next([7, 8]).value"));
        }

        [TestMethod]
        public void SpreadProperties()
        {
            Assert.AreEqual(@"{""a"":1,""b"":2,""c"":3,""d"":4}", Evaluate("JSON.stringify({ a: 1, ...{ b: 2, c: 3 }, ...null, ...undefined, d: 4 })"));
            Assert.AreEqual("1,2,", Evaluate(@"
                var s = Symbol('s');
                var o = { [s]: 1, x: 2 };
                Object.defineProperty(o, 'hidden', { value: 3, enumerable: false });
                var c = { ...o };
                [c[s], c.x, c.hidden].join()"));
            Assert.AreEqual(1, Evaluate("var o = { set x(v) { throw 'setter'; } }; Object.getPrototypeOf({ ...{ x: 1 } }) === Object.prototype ? 1 : 0"));
            Assert.AreEqual(2, Evaluate("({ x: 1, ...{ x: 2 } }).x"));
        }

        [TestMethod]
        public void RestParameters()
        {
            Assert.AreEqual("1|2,3|true", Evaluate("function f(a, ...rest) { return a + '|' + rest.join() + '|' + Array.isArray(rest); } f(1, 2, 3)"));
            Assert.AreEqual(0, Evaluate("function f(a, ...rest) { return rest.length; } f()"));
            Assert.AreEqual(1, Evaluate("(function (a, ...rest) { }).length"));
            Assert.AreEqual(3, Evaluate("((...args) => args.length)(1, 2, 3)"));
            Assert.AreEqual(2, Evaluate("new Function('...a', 'return a.length')(1, 2)"));

            // A rest parameter must be last, without a default value; setters cannot have one.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f(...a, b) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f(...a = 1) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f(...a,) { }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("({ set x(...a) { } })"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f(...a) { 'use strict'; }"));
        }

        [TestMethod]
        public void InvalidSpread()
        {
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var x = ...a;"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("(...a);"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("f(1 + ...a);"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("1 ... 2;"));
        }
    }
}
