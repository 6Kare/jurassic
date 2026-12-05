using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;

namespace UnitTests
{
    /// <summary>
    /// Test arrow functions.
    /// </summary>
    [TestClass]
    public class ArrowFunctionTests : TestBase
    {
        [TestMethod]
        public void Syntax()
        {
            // Parameters.
            Assert.AreEqual(42, Evaluate("var f = x => x * 2; f(21)"));
            Assert.AreEqual(3, Evaluate("var f = (a, b) => a + b; f(1, 2)"));
            Assert.AreEqual(42, Evaluate("(() => 42)()"));
            Assert.AreEqual(9, Evaluate("var f = (a, b = a * 2) => a + b; f(3)"));
            Assert.AreEqual("x2y", Evaluate("var f = (s = `x${1 + 1}y`) => s; f()"));
            Assert.AreEqual("=>", Evaluate("var f = (a = /=>/.source) => a; f()"));

            // Bodies.
            Assert.AreEqual(7, Evaluate("var f = () => { return 7; }; f()"));
            Assert.AreEqual(Undefined.Value, Evaluate("var f = () => { 7; }; f()"));
            Assert.AreEqual(4, Evaluate("var f = x => ({ v: x }); f(4).v"));
            Assert.AreEqual(1, Evaluate("var f = () => () => 1; f()()"));

            // Arrow functions inside other expressions.
            Assert.AreEqual("1,4,9", Evaluate("[1, 2, 3].map(x => x * x).join()"));
            Assert.AreEqual("1,3,5", Evaluate("[1, 2, 3].map((x, i) => x + i).join()"));
            Assert.AreEqual(4, Evaluate("var o = { f: x => x + 1, g: 2 }; o.f(1) + o.g"));
            Assert.AreEqual(1, Evaluate("var c = true ? x => 1 : x => 2; c()"));
            Assert.AreEqual(3, Evaluate("var f = x => x, y = 3; f(y)"));
            Assert.AreEqual(2, Evaluate("var f = a =>\n a + 1\nf(1)"));

            // Parentheses that are not a parameter list.
            Assert.AreEqual(9, Evaluate("(function () { return (1 + 2) * 3; })()"));
            Assert.AreEqual(3, Evaluate("var a = 1; (a) + 2"));
            Assert.AreEqual(2, Evaluate("var r = (4) / 2; r"));

            // Errors.
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var f = (a, a) => 1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var f = x\n=> 1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var f = (x)\n=> 1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var o = {}; o.x => 1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("'use strict'; var f = eval => 1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("var f = (a = 0) => { 'use strict'; }"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("function f(a = 0) { 'use strict'; }"));
        }

        [TestMethod]
        public void LexicalThis()
        {
            Assert.AreEqual("6,7", Evaluate("var o = { v: 5, m: function () { return [1, 2].map(x => this.v + x).join(); } }; o.m()"));
            Assert.AreEqual(true, Evaluate("(() => this)() === this"));
            Assert.AreEqual(true, Evaluate("var o = { m: function () { return () => this; } }; var f = o.m(); f.call({}) === o"));
            Assert.AreEqual(true, Evaluate("function F() { this.f = () => this; } var x = new F(); x.f() === x"));
            Assert.AreEqual(true, Evaluate("'use strict'; function f() { return (() => this)(); } f() === undefined"));
        }

        [TestMethod]
        public void LexicalArguments()
        {
            Assert.AreEqual(9, Evaluate("function g() { return (() => arguments[0])(); } g(9)"));
            Assert.AreEqual(2, Evaluate("function g() { return (x => arguments.length)(5); } g(1, 2)"));
            Assert.AreEqual("ReferenceError", EvaluateExceptionType("(() => arguments)()"));
        }

        [TestMethod]
        public void LexicalSuperAndNewTarget()
        {
            Assert.AreEqual(3, Evaluate(@"
                class A { constructor() { this.v = 1; } }
                class B extends A { constructor() { var f = () => super(); f(); this.w = 2; } }
                var b = new B(); b.v + b.w"));
            Assert.AreEqual(true, Evaluate("function F() { return (() => new.target)(); } new F() === F"));
            Assert.AreEqual(true, Evaluate("function F() { return (() => new.target)(); } F() === undefined"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("() => new.target"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("() => () => { new.target; }"));
            Assert.AreEqual(true, Evaluate("function F() { return (() => () => new.target)()(); } new F() === F"));
        }

        [TestMethod]
        public void FunctionObject()
        {
            Assert.AreEqual("undefined", Evaluate("typeof (() => 1).prototype"));
            Assert.AreEqual(false, Evaluate("(() => 1).hasOwnProperty('prototype')"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new (() => 1)()"));
            Assert.AreEqual(3, Evaluate("(x => x).length + (() => 0).length + ((a, b) => 0).length"));
            Assert.AreEqual(true, Evaluate("Object.getPrototypeOf(() => 1) === Function.prototype"));
            Assert.AreEqual("(a) => a + 1", Evaluate("(a => a + 1).toString()"));
            Assert.AreEqual("(a, b) => { return a; }", Evaluate("((a, b) => { return a; }).toString()"));
        }

        [TestMethod]
        public void FunctionBodyText()
        {
            // The text of a function containing an arrow function or a template literal.
            Assert.AreEqual("function f() {\n return [1].map(x => x + 1); \n}", Evaluate("function f() { return [1].map(x => x + 1); } f.toString()"));
            Assert.AreEqual("function f() {\n return `a${1}b`; \n}", Evaluate("function f() { return `a${1}b`; } f.toString()"));
        }
    }
}
