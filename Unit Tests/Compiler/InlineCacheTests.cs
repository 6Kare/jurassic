using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;

namespace UnitTests
{
    /// <summary>
    /// Tests that the caches of property and global variable accesses in generated code (which
    /// last across calls and engines) are invalidated when objects, prototypes and the global
    /// environment change.
    /// </summary>
    [TestClass]
    public class InlineCacheTests : TestBase
    {
        [TestMethod]
        public void OwnPropertyChanges()
        {
            // The same site sees objects of several shapes.
            Assert.AreEqual("1,2,3,4,5,undefined", Evaluate(@"
                function get(o) { return o.x; }
                var r = [get({ x: 1 }), get({ a: 0, x: 2 }), get({ b: 0, c: 0, x: 3 }), get({ d: 0, x: 4 }), get({ e: 0, f: 0, g: 0, x: 5 }), get({})];
                r.map(String).join()"));

            // Deletion, then re-creation as an accessor.
            Assert.AreEqual("1,undefined,7", Evaluate(@"
                function get(o) { return o.x; }
                var o = { x: 1 };
                var r = [get(o)];
                delete o.x;
                r.push(get(o));
                Object.defineProperty(o, 'x', { get: function () { return 7; } });
                r.push(get(o));
                r.map(String).join()"));

            // A property made read-only after a write was cached.
            Assert.AreEqual(1, Evaluate(@"
                function set(o, v) { o.x = v; }
                var o = { x: 0 };
                set(o, 1);
                Object.defineProperty(o, 'x', { writable: false });
                set(o, 2);
                o.x"));
            Assert.AreEqual("TypeError", EvaluateExceptionType(@"
                'use strict';
                function set(o, v) { o.x = v; }
                var o = { x: 0 };
                set(o, 1);
                Object.freeze(o);
                set(o, 2);"));
        }

        [TestMethod]
        public void InheritedProperties()
        {
            // A method of the prototype, then of a replaced prototype, then shadowed.
            Assert.AreEqual("a,b,c,own", Evaluate(@"
                function C() { }
                C.prototype.m = function () { return 'a'; };
                function call(o) { return o.m(); }
                var o = new C();
                var r = [call(o)];
                C.prototype.m = function () { return 'b'; };
                r.push(call(o));
                Object.setPrototypeOf(o, { m: function () { return 'c'; } });
                r.push(call(o));
                o.m = function () { return 'own'; };
                r.push(call(o));
                r.join()"));

            // A getter of the prototype of the prototype.
            Assert.AreEqual("1,2", Evaluate(@"
                class A { get v() { return this.n; } }
                class B extends A { }
                function get(o) { return o.v; }
                var b = new B();
                b.n = 1;
                var r = [get(b)];
                b.n = 2;
                r.push(get(b));
                r.join()"));
        }

        [TestMethod]
        public void PropertyCreation()
        {
            // The creation of a property is cached; a setter added to the prototype later must
            // be called.
            Assert.AreEqual("1,setter", Evaluate(@"
                function P() { }
                function make(v) { var o = new P(); o.x = v; return o; }
                var first = make(1);
                var log = [];
                Object.defineProperty(P.prototype, 'x', { set: function (v) { log.push('setter'); } });
                var second = make(2);
                [first.x, log[0]].join()"));

            // A read-only property added to Object.prototype later.
            Assert.AreEqual("true,false", Evaluate(@"
                function make() { var o = {}; o.y = 1; return o; }
                var a = make();
                Object.defineProperty(Object.prototype, 'y', { value: 0, writable: false, configurable: true });
                var b = make();
                var r = [a.hasOwnProperty('y'), b.hasOwnProperty('y')].join();
                delete Object.prototype.y;
                r"));

            // An object that is not extensible.
            Assert.AreEqual("1,false", Evaluate(@"
                function add(o) { o.z = 1; return o; }
                var a = add({});
                var b = add(Object.preventExtensions({}));
                [a.z, 'z' in b].join()"));
        }

        [TestMethod]
        public void GlobalVariables()
        {
            // A global variable read by a function, then shadowed by a global let declared by
            // another script.
            Execute("var g = 1; function readG() { return g; }");
            Assert.AreEqual(1, Evaluate("readG()"));
            Execute("let g2 = 0;");
            Assert.AreEqual(1, Evaluate("readG()"));

            // A global property deleted after a read was cached.
            Execute("globalThis.h = 5; function readH() { return typeof h === 'undefined' ? 'none' : h; }");
            Assert.AreEqual(5, Evaluate("readH()"));
            Execute("delete globalThis.h;");
            Assert.AreEqual("none", Evaluate("readH()"));
            Assert.AreEqual("ReferenceError", EvaluateExceptionType("function readH2() { return h; } readH2()"));

            // Writes in strict mode to a global that was deleted.
            Execute("globalThis.k = 1; function writeK(v) { 'use strict'; k = v; }");
            Execute("writeK(2)");
            Assert.AreEqual(2, Evaluate("k"));
            Execute("delete globalThis.k;");
            Assert.AreEqual("ReferenceError", EvaluateExceptionType("writeK(3)"));

            // A global accessor property.
            Execute("var count = 0; Object.defineProperty(globalThis, 'counter', { get: function () { return ++count; }, configurable: true });");
            Assert.AreEqual(3, Evaluate("counter; counter; counter"));
        }

        [TestMethod]
        public void GlobalLexicalShadowing()
        {
            // A global let declared by a later script shadows the property of the global object
            // for code compiled before it.
            var engine = new ScriptEngine();
            engine.Execute("globalThis.shadowed = 'property'; function readShadowed() { return shadowed; } readShadowed(); readShadowed();");
            engine.Execute("globalThis.other = 1;");
            Assert.AreEqual("property", engine.Evaluate("readShadowed()"));
            engine.Execute("let shadowed = 'let';");
            Assert.AreEqual("let", engine.Evaluate("readShadowed()"));
            Assert.AreEqual("property", engine.Evaluate("globalThis.shadowed"));
        }

        [TestMethod]
        public void CompiledScriptSharedByEngines()
        {
            // The caches of a compiled script are shared by the engines that run it, also at the
            // same time on several threads.
            var script = CompiledScript.Compile(new StringScriptSource(@"
                function Point(x, y) { this.x = x; this.y = y; }
                Point.prototype.sum = function () { return this.x + this.y; };
                var total = 0;
                for (var i = 0; i < 2000; i++)
                    total += new Point(i, 1).sum();
                result = total;"));
            Parallel.For(0, 8, i =>
            {
                for (int j = 0; j < 5; j++)
                {
                    var engine = new ScriptEngine();
                    if (j % 2 == 1)
                        engine.Execute("Object.prototype.extra = 1;");
                    script.Execute(engine);
                    Assert.AreEqual(2001000, engine.GetGlobalValue<int>("result"));
                }
            });
        }
    }
}
