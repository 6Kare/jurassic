using Jurassic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTests
{
    /// <summary>
    /// Test BigInt literals, operators and the global BigInt function.
    /// </summary>
    [TestClass]
    public class BigIntTests : TestBase
    {
        [TestMethod]
        public void Literals()
        {
            Assert.AreEqual(new BigIntValue(10), Evaluate("10n"));
            Assert.AreEqual("bigint", Evaluate("typeof 1n"));
            Assert.AreEqual("31,15,5,0", Evaluate("[0x1Fn, 0o17n, 0b101n, 0n].join()"));
            Assert.AreEqual("123456789012345678901234567890", Evaluate("String(123456789012345678901234567890n)"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("1.5n"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("1e3n"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("01n"));
            Assert.AreEqual(true, Evaluate("({ 1n: 'a' })[1] === 'a'"));

            // Numeric separators.
            Assert.AreEqual(1000000, Evaluate("1_000_000"));
            Assert.AreEqual(255, Evaluate("0xF_F"));
            Assert.AreEqual(10.01, Evaluate("1_0.0_1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("1__0"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("1_"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("0_1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("0x_1"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("1._5"));
        }

        [TestMethod]
        public void Operators()
        {
            Assert.AreEqual("3,-2,42,3,-3,-1,1,18446744073709551616", Evaluate("[1n + 2n, 5n - 7n, 6n * 7n, 7n / 2n, -7n / 2n, -7n % 2n, 7n % -2n, 2n ** 64n].join()"));
            Assert.AreEqual("1,7,6,-6,-3,-3,1180591620717411303424,2", Evaluate("[5n & 3n, 5n | 3n, 5n ^ 3n, ~5n, -(3n), -5n >> 1n, 1n << 70n, 8n >> 2n].join()"));
            Assert.AreEqual("15,16,16", Evaluate("var a = 10n; a++; a += 5n; var b = a--; [a, b, ++a].join()"));
            Assert.AreEqual("x5", Evaluate("'x' + 5n"));
            Assert.AreEqual(true, Evaluate("var o = { valueOf() { return 3n; } }; o * 2n === 6n"));

            // Mixing BigInts and numbers is an error.
            Assert.AreEqual("TypeError", EvaluateExceptionType("1n + 1"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("var x = 1; 1n * x"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("+1n"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("1n >>> 0n"));
            Assert.AreEqual("RangeError", EvaluateExceptionType("1n / 0n"));
            Assert.AreEqual("RangeError", EvaluateExceptionType("1n % 0n"));
            Assert.AreEqual("RangeError", EvaluateExceptionType("2n ** -1n"));

            // Numbers still work when the operands could be BigInts.
            Assert.AreEqual(6, Evaluate("var x = 3, y = 2; x * y"));
            Assert.AreEqual(4, Evaluate("var x = 5, y = 6; x & y"));
            Assert.AreEqual(4294967295.0, Evaluate("var x = -1; x >>> 0"));
            Assert.AreEqual(-3, Evaluate("var x = 3; -x"));
        }

        [TestMethod]
        public void Comparison()
        {
            Assert.AreEqual("true,true,false,true,true,true,true,true", Evaluate("[1n == 1, 1n == '1', 1n === 1, 1n < 2, 2n > 1.5, 1n < 1.5, '10' > 9n, 1n == true].join()"));
            Assert.AreEqual("false,false,true,false,true", Evaluate("[NaN < 1n, 1n == 1.5, 1n === 1n, 1n == 'x', Object(1n) == 1n].join()"));
            Assert.AreEqual("true,true", Evaluate("[2n ** 64n > Number.MAX_SAFE_INTEGER, -1n < -Infinity === false].join()"));
            Assert.AreEqual("false,true", Evaluate("[!!0n, !!1n].join()"));
            Assert.AreEqual("a,2", Evaluate("var m = new Map([[1n, 'a']]); [m.get(1n), new Set([1n, 1n, 1]).size].join()"));
        }

        [TestMethod]
        public void Constructor()
        {
            Assert.AreEqual("10,16,12,-5,1,0", Evaluate("[BigInt(10), BigInt('0x10'), BigInt(' 12 '), BigInt('-5'), BigInt(true), BigInt('')].join()"));
            Assert.AreEqual("RangeError", EvaluateExceptionType("BigInt(1.5)"));
            Assert.AreEqual("SyntaxError", EvaluateExceptionType("BigInt('1.5')"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("BigInt(undefined)"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new BigInt(1)"));
            Assert.AreEqual("-1,255,127,0", Evaluate("[BigInt.asIntN(8, 255n), BigInt.asUintN(8, -1n), BigInt.asIntN(8, 127n), BigInt.asUintN(0, 5n)].join()"));
            Assert.AreEqual(5, Evaluate("Number(5n)"));

            // Prototype.
            Assert.AreEqual("ff,-11111111,255", Evaluate("[(255n).toString(16), (-255n).toString(2), (255n).toLocaleString()].join()"));
            Assert.AreEqual("RangeError", EvaluateExceptionType("(1n).toString(1)"));
            Assert.AreEqual("[object BigInt]", Evaluate("Object.prototype.toString.call(1n)"));
            Assert.AreEqual("object", Evaluate("typeof Object(1n)"));
            Assert.AreEqual(true, Evaluate("Object(1n).valueOf() === 1n"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("BigInt.prototype.valueOf.call(1)"));

            // JSON.
            Assert.AreEqual("TypeError", EvaluateExceptionType("JSON.stringify(1n)"));
            Assert.AreEqual("\"1\"", Evaluate("BigInt.prototype.toJSON = function () { return this.toString(); }; JSON.stringify(1n)"));
        }

        [TestMethod]
        public void TypedArrays()
        {
            Assert.AreEqual("-1,-9223372036854775808,8", Evaluate("var a = new BigInt64Array(2); a[0] = -1n; a[1] = 2n ** 63n; [a[0], a[1], BigInt64Array.BYTES_PER_ELEMENT].join()"));
            Assert.AreEqual("1,18446744073709551615", Evaluate("new BigUint64Array([1n, -1n]).join()"));
            Assert.AreEqual("1,2,3", Evaluate("new BigInt64Array([3n, 1n, 2n]).sort().join()"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new BigInt64Array([1])"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new BigInt64Array(new Int8Array(1))"));
            Assert.AreEqual("TypeError", EvaluateExceptionType("new Int8Array(1).set(new BigInt64Array(1))"));
            Assert.AreEqual("-2,18446744073709551614", Evaluate("var dv = new DataView(new ArrayBuffer(8)); dv.setBigInt64(0, -2n); [dv.getBigInt64(0), dv.getBigUint64(0)].join()"));
        }
    }
}
