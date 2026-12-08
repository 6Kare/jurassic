using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Jurassic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTests
{
    /// <summary>
    /// Test the CompilationCache class.
    /// </summary>
    [TestClass]
    public class CompilationCacheTests
    {
        private static int compilations;

        private static ScriptEngine CreateEngine(CompilationCache cache, bool forceStrictMode = false)
        {
            var engine = new ScriptEngine { CompilationCache = cache, ForceStrictMode = forceStrictMode };
            engine.ParsingStarted += (sender, e) => Interlocked.Increment(ref compilations);
            return engine;
        }

        [TestMethod]
        public void SharedByEngines()
        {
            var cache = new CompilationCache();
            compilations = 0;
            const string script = "var n = (typeof n === 'number' ? n : 0) + 1;";
            var engine1 = CreateEngine(cache);
            var engine2 = CreateEngine(cache);
            engine1.Execute(script);
            engine1.Execute(script);
            engine2.Execute(script);
            Assert.AreEqual(1, compilations);
            Assert.AreEqual(2, engine1.GetGlobalValue<int>("n"));
            Assert.AreEqual(1, engine2.GetGlobalValue<int>("n"));

            // Evaluate generates different code (it returns the completion value).
            Assert.AreEqual(3, engine1.Evaluate(script + " n"));
            Assert.AreEqual(2, engine2.Evaluate(new StringScriptSource(script + " n")));
            Assert.AreEqual(2, compilations);
            Assert.AreEqual(2, cache.Count);

            // Without a cache, the code is compiled every time.
            var engine3 = CreateEngine(null);
            engine3.Execute(script);
            engine3.Execute(script);
            Assert.AreEqual(4, compilations);
        }

        [TestMethod]
        public void KeyIncludesPathAndOptions()
        {
            var cache = new CompilationCache();
            compilations = 0;

            // The path appears in error messages.
            var engine = CreateEngine(cache);
            var error1 = Assert.ThrowsException<JavaScriptException>(() => engine.Execute(new StringScriptSource("throw new Error('x')", "a.js")));
            var error2 = Assert.ThrowsException<JavaScriptException>(() => engine.Execute(new StringScriptSource("throw new Error('x')", "b.js")));
            Assert.AreEqual("a.js", error1.SourcePath);
            Assert.AreEqual("b.js", error2.SourcePath);
            Assert.AreEqual(2, compilations);

            // Strict mode code is compiled differently.
            Assert.AreEqual("set", CreateEngine(cache).Evaluate("undeclared = 'set'"));
            Assert.ThrowsException<JavaScriptException>(() => CreateEngine(cache, forceStrictMode: true).Evaluate("undeclared = 'set'"));
            Assert.AreEqual(4, compilations);
        }

        [TestMethod]
        public void SyntaxErrorsNotCached()
        {
            var cache = new CompilationCache();
            compilations = 0;
            var engine = CreateEngine(cache);
            for (int i = 0; i < 2; i++)
            {
                var error = Assert.ThrowsException<JavaScriptException>(() => engine.Execute("var = 1;"));
                Assert.AreEqual(Jurassic.Library.ErrorType.SyntaxError, error.ErrorType);
            }
            Assert.AreEqual(2, compilations);
            Assert.AreEqual(0, cache.Count);
        }

        [TestMethod]
        public void LeastRecentlyUsedRemoved()
        {
            var cache = new CompilationCache(maximumCount: 2);
            compilations = 0;
            var engine = CreateEngine(cache);
            engine.Evaluate("1");
            engine.Evaluate("2");
            engine.Evaluate("1");
            engine.Evaluate("3");
            Assert.AreEqual(2, cache.Count);
            Assert.AreEqual(3, compilations);
            engine.Evaluate("1");
            Assert.AreEqual(3, compilations);
            engine.Evaluate("2");
            Assert.AreEqual(4, compilations);
            cache.Clear();
            Assert.AreEqual(0, cache.Count);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new CompilationCache(0));
        }

        [TestMethod]
        public void UnusedScriptsExpire()
        {
            long now = 0;
            var cache = new CompilationCache(10, TimeSpan.FromMinutes(10)) { GetTimestamp = () => now };
            compilations = 0;
            var engine = CreateEngine(cache);
            engine.Evaluate("1");
            now = TimeSpan.FromMinutes(5).Ticks / TimeSpan.TicksPerMillisecond;
            engine.Evaluate("2");

            // "1" was last used 10 minutes ago.
            now = TimeSpan.FromMinutes(10).Ticks / TimeSpan.TicksPerMillisecond;
            cache.RemoveExpired();
            Assert.AreEqual(1, cache.Count);

            // A use restarts the time of "2".
            now = TimeSpan.FromMinutes(12).Ticks / TimeSpan.TicksPerMillisecond;
            engine.Evaluate("2");
            Assert.AreEqual(2, compilations);
            now = TimeSpan.FromMinutes(21).Ticks / TimeSpan.TicksPerMillisecond;
            cache.RemoveExpired();
            Assert.AreEqual(1, cache.Count);
            now = TimeSpan.FromMinutes(22).Ticks / TimeSpan.TicksPerMillisecond;
            cache.RemoveExpired();
            Assert.AreEqual(0, cache.Count);
            engine.Evaluate("1");
            Assert.AreEqual(3, compilations);
        }

        [TestMethod]
        public void ExpirationSettings()
        {
            Assert.AreEqual(TimeSpan.FromHours(1), new CompilationCache().SlidingExpiration);
            Assert.AreEqual(TimeSpan.FromHours(1), CompilationCache.DefaultSlidingExpiration);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new CompilationCache(10, TimeSpan.Zero));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new CompilationCache(10, TimeSpan.FromSeconds(-1)));

            // Without expiration, scripts stay until the cache is full.
            long now = 0;
            var cache = new CompilationCache(10, Timeout.InfiniteTimeSpan) { GetTimestamp = () => now };
            Assert.AreEqual(Timeout.InfiniteTimeSpan, cache.SlidingExpiration);
            CreateEngine(cache).Evaluate("1");
            now = long.MaxValue / 2;
            cache.RemoveExpired();
            Assert.AreEqual(1, cache.Count);
        }

        [TestMethod]
        public void ExpiredScriptsRemovedInBackground()
        {
            var cache = new CompilationCache(10, TimeSpan.FromMilliseconds(50));
            CreateEngine(cache).Evaluate("1");
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (cache.Count > 0 && DateTime.UtcNow < deadline)
                Thread.Sleep(20);
            Assert.AreEqual(0, cache.Count);
        }

        [TestMethod]
        public void CacheNotKeptAliveByTimer()
        {
            var cache = CreateUnusedCache();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.IsFalse(cache.IsAlive);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference CreateUnusedCache()
        {
            var cache = new CompilationCache(10, TimeSpan.FromMilliseconds(10));
            new ScriptEngine { CompilationCache = cache }.Evaluate("1");
            return new WeakReference(cache);
        }

        [TestMethod]
        public void ConcurrentEngines()
        {
            // The code is compiled once and run by engines on several threads at the same time.
            var cache = new CompilationCache();
            compilations = 0;
            const string library = @"
                var Lib = {};
                (function (exports) {
                    exports.sum = function (list) { var t = 0; for (let i = 0; i < list.length; i++) t += list[i]; return t; };
                    exports.make = n => Array.from({ length: n }, (_, i) => i);
                })(Lib);";
            Parallel.For(0, 8, i =>
            {
                for (int j = 0; j < 10; j++)
                {
                    var engine = CreateEngine(cache);
                    engine.Execute(library);
                    Assert.AreEqual(4950, engine.Evaluate<int>("Lib.sum(Lib.make(100))"));
                }
            });
            Assert.AreEqual(2, compilations);
        }

        [TestMethod]
        public void EnginesNotKeptAlive()
        {
            var cache = new CompilationCache();
            var engines = new List<WeakReference>();
            for (int i = 0; i < 20; i++)
                RunInNewEngine(cache, engines);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            foreach (var engine in engines)
                Assert.IsFalse(engine.IsAlive);
            GC.KeepAlive(cache);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RunInNewEngine(CompilationCache cache, List<WeakReference> engines)
        {
            var engine = new ScriptEngine { CompilationCache = cache };
            engine.Execute("class P { m() { return 1; } } var r = 0; for (var i = 0; i < 10; i++) r += new P().m() + [1, 2].indexOf(2);");
            Assert.AreEqual(20, engine.Evaluate<int>("r"));
            engines.Add(new WeakReference(engine));
        }
    }
}
