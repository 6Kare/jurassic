using Jurassic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTests
{
    /// <summary>
    /// Test that the code of a function is generated when the function is first called, and
    /// that the errors in the code of a function are still reported when the script is compiled.
    /// </summary>
    [TestClass]
    public class LazyCompilationTests : TestBase
    {
        [TestMethod]
        public void EarlyErrorsInUncalledFunctions()
        {
            Assert.AreEqual("SyntaxError: Illegal break statement", EvaluateExceptionMessage("function f() { break; }"));
            Assert.AreEqual("SyntaxError: Illegal continue statement", EvaluateExceptionMessage("function f() { continue; }"));
            Assert.AreEqual("SyntaxError: Illegal continue statement", EvaluateExceptionMessage("function f() { switch (1) { case 1: continue; } }"));
            Assert.AreEqual("SyntaxError: The statement with label 'a' is not a loop", EvaluateExceptionMessage("function f() { a: { continue a; } }"));
            Assert.AreEqual("SyntaxError: Undefined label 'b'", EvaluateExceptionMessage("function f() { break b; }"));
            Assert.AreEqual("SyntaxError: Label 'a' has already been declared", EvaluateExceptionMessage("function f() { a: { b: { a: ; } } }"));
            Assert.AreEqual("SyntaxError: Undefined label 'a'", EvaluateExceptionMessage("a: while (true) { (function () { break a; }); }"));
            Assert.AreEqual("SyntaxError: Illegal break statement", EvaluateExceptionMessage("while (true) { (() => { break; }); }"));
            Assert.AreEqual("SyntaxError: The variable 'eval' cannot be modified in strict mode.", EvaluateExceptionMessage("function f() { 'use strict'; eval = 1; }"));
            Assert.AreEqual("SyntaxError: The variable 'arguments' cannot be modified in strict mode.", EvaluateExceptionMessage("function f() { 'use strict'; arguments++; }"));
            Assert.AreEqual("SyntaxError: The variable 'eval' cannot be modified in strict mode.", EvaluateExceptionMessage("function f() { 'use strict'; [eval] = [1]; }"));
            Assert.AreEqual("SyntaxError: Cannot delete x because deleting a variable or argument is not allowed in strict mode", EvaluateExceptionMessage("function f() { 'use strict'; var x; delete x; }"));
            Assert.AreEqual("SyntaxError: Invalid shorthand property initializer.", EvaluateExceptionMessage("function f() { ({ a = 1 }); }"));
            Assert.AreEqual("SyntaxError: Duplicate __proto__ fields are not allowed in object literals.", EvaluateExceptionMessage("function f() { ({ __proto__: 1, __proto__: 2 }); }"));
            Assert.AreEqual("SyntaxError: Arrow function parameters cannot contain yield or await expressions.", EvaluateExceptionMessage("function* g() { (x = yield) => { }; }"));
            Assert.AreEqual("SyntaxError: Arrow function parameters cannot contain yield or await expressions.", EvaluateExceptionMessage("async function g() { (x = await 1) => { }; }"));
        }

        [TestMethod]
        public void BreakAndContinueTargets()
        {
            Assert.AreEqual(11, Evaluate(@"
                function f() {
                    var r = 0;
                    a: { r++; break a; }
                    b: for (var i = 0; i < 3; i++) { c: { if (i) continue b; r += 10; } }
                    d: break d;
                    e: switch (1) { case 1: break e; }
                    f: g: for (;;) { while (true) break f; }
                    return r;
                }
                f()"));
            Assert.AreEqual(3, Evaluate("function f() { a: { var g = function () { for (var i = 0; ; i++) { if (i == 3) break; } return i; }; } return g(); } f()"));
        }

        [TestMethod]
        public void FunctionsCompiledWhenCalled()
        {
            // The properties of a function do not need its code.
            Assert.AreEqual(1, Evaluate("function g(a, b = 1, c) { return a; } g.length"));
            Assert.AreEqual("function g(a, b = 1, c) { return a; }", Evaluate("g.toString()"));
            Assert.AreEqual(5, Evaluate("g(5)"));

            // The code of a function is generated for its disassembled IL.
            var engine = new ScriptEngine { EnableILAnalysis = true };
            engine.Execute("function h() { return 2; }");
            var h = (Jurassic.Library.UserDefinedFunction)engine.GetGlobalValue("h");
            StringAssert.Contains(h.DisassembledIL, "ret");
            Assert.AreEqual(2, engine.Evaluate("h()"));
        }
    }
}
