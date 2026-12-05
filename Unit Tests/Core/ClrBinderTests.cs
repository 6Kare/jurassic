using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Jurassic;

namespace UnitTests
{
    /// <summary>
    /// Test the overload resolution of CLR methods exposed to script.
    /// </summary>
    [TestClass]
    public class ClrBinderTests : TestBase
    {
        private static ScriptEngine CreateEngine()
        {
            return new ScriptEngine() { EnableExposedClrTypes = true };
        }

        public class BaseCalculator
        {
            public string Add(string a, string b) { return a + b; }
        }

        public class DerivedCalculator : BaseCalculator
        {
            public int Add(int a, int b) { return a + b; }
        }

        [TestMethod]
        public void InheritedOverload()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("calc", new DerivedCalculator());
            Assert.AreEqual(3, engine.Evaluate("calc.Add(1, 2)"));
            Assert.AreEqual("ab", engine.Evaluate("calc.Add('a', 'b')"));
        }

        public class Animal
        {
            public string Speak(string s) { return "animal " + s; }
        }

        public class Dog : Animal
        {
            public new string Speak(string s) { return "dog " + s; }
        }

        [TestMethod]
        public void HiddenMethodPrefersMostDerived()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("dog", new Dog());
            Assert.AreEqual("dog x", engine.Evaluate("dog.Speak('x')"));
        }

        public class Overloads
        {
            public string Number(int x) { return "int"; }
            public string Number(long x) { return "long"; }
            public string Describe(object x) { return "object"; }
            public string Describe(string x) { return "string"; }
            public string Sum(int x) { return "single"; }
            public string Sum(params int[] values) { return "params"; }
            public string Optional(string a) { return "one"; }
            public string Optional(string a, string b = "b") { return "two"; }
            public static string Create(int x) { return "static int"; }
            public static string Create(string x) { return "static string"; }
        }

        [TestMethod]
        public void NumericOverloads()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("o", new Overloads());
            Assert.AreEqual("long", engine.Evaluate("o.Number(5)"));
        }

        [TestMethod]
        public void ObjectVersusDerivedParameter()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("o", new Overloads());
            Assert.AreEqual("string", engine.Evaluate("o.Describe('x')"));
            Assert.AreEqual("object", engine.Evaluate("o.Describe(true)"));
        }

        [TestMethod]
        public void ParamArrayOverload()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("o", new Overloads());
            Assert.AreEqual("single", engine.Evaluate("o.Sum(1)"));
            Assert.AreEqual("params", engine.Evaluate("o.Sum(1, 2)"));
        }

        [TestMethod]
        public void ClosestParameterCount()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("o", new Overloads());
            Assert.AreEqual("one", engine.Evaluate("o.Optional('a')"));
            Assert.AreEqual("two", engine.Evaluate("o.Optional('a', 'b')"));
        }

        [TestMethod]
        public void StaticOverloads()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("Overloads", typeof(Overloads));
            Assert.AreEqual("static int", engine.Evaluate("Overloads.Create(1)"));
            Assert.AreEqual("static string", engine.Evaluate("Overloads.Create('a')"));
        }

        public class Box<T>
        {
            public string Show(T value) { return "value " + value; }
            public string Show(T value, string suffix) { return "value " + value + suffix; }
        }

        public class StringBox : Box<string>
        {
            public string Extra(string value) { return "extra " + value; }
            public string Extra(string value, int count) { return "extra " + value + count; }
        }

        [TestMethod]
        public void GenericClass()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("box", new Box<int>());
            Assert.AreEqual("value 5", engine.Evaluate("box.Show(5)"));
            Assert.AreEqual("value 5!", engine.Evaluate("box.Show(5, '!')"));
        }

        [TestMethod]
        public void ClassWithGenericBaseClass()
        {
            var engine = CreateEngine();
            engine.SetGlobalValue("box", new StringBox());
            Assert.AreEqual("value a", engine.Evaluate("box.Show('a')"));
            Assert.AreEqual("value a!", engine.Evaluate("box.Show('a', '!')"));
            Assert.AreEqual("extra a", engine.Evaluate("box.Extra('a')"));
            Assert.AreEqual("extra a2", engine.Evaluate("box.Extra('a', 2)"));
        }
    }
}
