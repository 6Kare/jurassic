using System;
using System.Collections.Generic;
using System.Threading;
using Jurassic.Compiler;

namespace Jurassic
{
    /// <summary>
    /// A cache of compiled scripts, shared by any number of script engines (and threads): when
    /// it is assigned to <see cref="ScriptEngine.CompilationCache"/>, the engine compiles the
    /// source code given to <see cref="ScriptEngine.Execute(ScriptSource)"/> and
    /// <see cref="ScriptEngine.Evaluate(ScriptSource)"/> (and their overloads) only if the
    /// cache does not hold it already.  The least recently used scripts are removed when the
    /// cache is full, and scripts that have not been used for <see cref="SlidingExpiration"/>
    /// (one hour by default) are removed in the background.
    /// </summary>
    /// <remarks>
    /// The key of a script is the kind of call (Execute or Evaluate, and whether it is one of
    /// their asynchronous counterparts, which compile the code differently), the source code, the
    /// path of the source and the compiler options of the engine.  Source code with a syntax
    /// error is not cached.  The compiled code does not refer to the engines that run it.
    /// </remarks>
    public sealed class CompilationCache
    {
        private readonly record struct Key(GlobalOrEvalMethodGenerator.GeneratorContext Kind, bool ImplicitAwait, string Code, string Path,
            bool ForceStrictMode, CompatibilityMode CompatibilityMode, bool EnableILAnalysis);

        private sealed class Entry
        {
            public Key Key;
            public Lazy<GlobalOrEvalMethodGenerator> Code;
            public LinkedListNode<Entry> Node;

            // The time of the last use, in milliseconds (see GetTimestamp).
            public long LastUsed;
        }

        /// <summary>
        /// The default value of <see cref="SlidingExpiration"/>: one hour.
        /// </summary>
        public static readonly TimeSpan DefaultSlidingExpiration = TimeSpan.FromHours(1);

        // The longest time between two background checks for expired scripts.
        private static readonly TimeSpan MaximumCheckInterval = TimeSpan.FromMinutes(1);

        private readonly object syncRoot = new object();
        private readonly Dictionary<Key, Entry> entries = new Dictionary<Key, Entry>();

        // The entries, the most recently used first.
        private readonly LinkedList<Entry> recentlyUsed = new LinkedList<Entry>();

        // SlidingExpiration in milliseconds, or -1 if scripts do not expire.
        private readonly long slidingExpirationMilliseconds;

        // Removes the expired scripts periodically.  The timer refers to the cache through a weak
        // reference, so that a cache that is no longer used can be collected; the timer is then
        // stopped as well.
        private readonly Timer expirationTimer;

        /// <summary>
        /// Creates a new, empty cache whose scripts expire after one hour without use.
        /// </summary>
        /// <param name="maximumCount"> The maximum number of scripts in the cache. </param>
        /// <exception cref="ArgumentOutOfRangeException"> <paramref name="maximumCount"/> is
        /// less than one. </exception>
        public CompilationCache(int maximumCount = 1024)
            : this(maximumCount, DefaultSlidingExpiration)
        {
        }

        /// <summary>
        /// Creates a new, empty cache.
        /// </summary>
        /// <param name="maximumCount"> The maximum number of scripts in the cache. </param>
        /// <param name="slidingExpiration"> How long a script stays in the cache without being
        /// used, or <see cref="Timeout.InfiniteTimeSpan"/> to keep scripts until the cache is
        /// full. </param>
        /// <exception cref="ArgumentOutOfRangeException"> <paramref name="maximumCount"/> is
        /// less than one, or <paramref name="slidingExpiration"/> is neither positive nor
        /// <see cref="Timeout.InfiniteTimeSpan"/>. </exception>
        public CompilationCache(int maximumCount, TimeSpan slidingExpiration)
        {
            if (maximumCount < 1)
                throw new ArgumentOutOfRangeException(nameof(maximumCount));
            if (slidingExpiration <= TimeSpan.Zero && slidingExpiration != Timeout.InfiniteTimeSpan)
                throw new ArgumentOutOfRangeException(nameof(slidingExpiration));
            this.MaximumCount = maximumCount;
            this.SlidingExpiration = slidingExpiration;
            if (slidingExpiration == Timeout.InfiniteTimeSpan)
            {
                this.slidingExpirationMilliseconds = -1;
            }
            else
            {
                this.slidingExpirationMilliseconds = Math.Max(1, (long)Math.Ceiling(slidingExpiration.TotalMilliseconds));
                var interval = slidingExpiration < MaximumCheckInterval ? slidingExpiration : MaximumCheckInterval;
                this.expirationTimer = new Timer(static state =>
                {
                    if (((WeakReference<CompilationCache>)state).TryGetTarget(out var cache))
                        cache.RemoveExpired();
                }, new WeakReference<CompilationCache>(this), interval, interval);
            }
        }

        /// <summary>
        /// Gets the maximum number of scripts in the cache.
        /// </summary>
        public int MaximumCount { get; }

        /// <summary>
        /// Gets how long a script stays in the cache without being used, or
        /// <see cref="Timeout.InfiniteTimeSpan"/> if scripts are kept until the cache is full.
        /// Expired scripts are removed by a periodic check (at least once a minute), so a
        /// script can stay a little longer than this.
        /// </summary>
        public TimeSpan SlidingExpiration { get; }

        /// <summary>
        /// Gets the current time in milliseconds, from a clock that does not jump.  Tests replace
        /// it to control time.
        /// </summary>
        internal Func<long> GetTimestamp = () => Environment.TickCount64;

        /// <summary>
        /// Removes the scripts that have not been used for <see cref="SlidingExpiration"/>.
        /// </summary>
        internal void RemoveExpired()
        {
            if (this.slidingExpirationMilliseconds < 0)
                return;
            lock (this.syncRoot)
            {
                long now = this.GetTimestamp();
                // The least recently used entries are at the end of the list.
                while (this.recentlyUsed.Last is LinkedListNode<Entry> last &&
                    now - last.Value.LastUsed >= this.slidingExpirationMilliseconds)
                {
                    this.recentlyUsed.RemoveLast();
                    this.entries.Remove(last.Value.Key);
                }
            }
        }

        /// <summary>
        /// Gets the number of scripts in the cache.
        /// </summary>
        public int Count
        {
            get
            {
                lock (this.syncRoot)
                    return this.entries.Count;
            }
        }

        /// <summary>
        /// Removes all the scripts from the cache.
        /// </summary>
        public void Clear()
        {
            lock (this.syncRoot)
            {
                this.entries.Clear();
                this.recentlyUsed.Clear();
            }
        }

        /// <summary>
        /// Returns the compiled code of the given source code, compiling it if the cache does not
        /// hold it.  Concurrent requests for the same code compile it once.
        /// </summary>
        /// <param name="source"> The source code. </param>
        /// <param name="options"> The compiler options. </param>
        /// <param name="kind"> The kind of code (global code or global eval code). </param>
        /// <param name="implicitAwait"> Whether the code is compiled with implicit await. </param>
        /// <param name="compile"> Compiles the source code. </param>
        /// <returns> The compiled code. </returns>
        internal GlobalOrEvalMethodGenerator GetOrCompile(ScriptSource source, CompilerOptions options,
            GlobalOrEvalMethodGenerator.GeneratorContext kind, bool implicitAwait,
            Func<ScriptSource, CompilerOptions, GlobalOrEvalMethodGenerator> compile)
        {
            // The text of a source other than a plain string is read once, and compiled from
            // the text that was read.
            string code;
            if (source.GetType() == typeof(StringScriptSource))
                code = ((StringScriptSource)source).Code;
            else
            {
                using (var reader = source.GetReader())
                    code = reader.ReadToEnd();
                source = new StringScriptSource(code, source.Path);
            }

            var key = new Key(kind, implicitAwait, code, source.Path, options.ForceStrictMode, options.CompatibilityMode, options.EnableILAnalysis);
            Entry entry;
            lock (this.syncRoot)
            {
                if (this.entries.TryGetValue(key, out entry))
                {
                    this.recentlyUsed.Remove(entry.Node);
                    this.recentlyUsed.AddFirst(entry.Node);
                    entry.LastUsed = this.GetTimestamp();
                }
                else
                {
                    entry = new Entry { Key = key };
                    var compiledSource = source;
                    entry.Code = new Lazy<GlobalOrEvalMethodGenerator>(() => compile(compiledSource, options), LazyThreadSafetyMode.ExecutionAndPublication);
                    entry.Node = this.recentlyUsed.AddFirst(entry);
                    this.entries.Add(key, entry);
                    entry.LastUsed = this.GetTimestamp();
                    while (this.entries.Count > this.MaximumCount)
                    {
                        var leastRecentlyUsed = this.recentlyUsed.Last;
                        this.recentlyUsed.RemoveLast();
                        this.entries.Remove(leastRecentlyUsed.Value.Key);
                    }
                }
            }

            try
            {
                return entry.Code.Value;
            }
            catch
            {
                // Code that does not compile is not cached.
                lock (this.syncRoot)
                {
                    if (this.entries.TryGetValue(key, out var current) && current == entry)
                    {
                        this.entries.Remove(key);
                        this.recentlyUsed.Remove(entry.Node);
                    }
                }
                throw;
            }
        }
    }
}
