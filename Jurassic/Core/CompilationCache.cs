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
    /// cache is full.
    /// </summary>
    /// <remarks>
    /// The key of a script is the kind of call (Execute or Evaluate), the source code, the
    /// path of the source and the compiler options of the engine.  Source code with a syntax
    /// error is not cached.  The compiled code does not refer to the engines that run it.
    /// </remarks>
    public sealed class CompilationCache
    {
        private readonly record struct Key(GlobalOrEvalMethodGenerator.GeneratorContext Kind, string Code, string Path,
            bool ForceStrictMode, CompatibilityMode CompatibilityMode, bool EnableILAnalysis);

        private sealed class Entry
        {
            public Key Key;
            public Lazy<GlobalOrEvalMethodGenerator> Code;
            public LinkedListNode<Entry> Node;
        }

        private readonly object syncRoot = new object();
        private readonly Dictionary<Key, Entry> entries = new Dictionary<Key, Entry>();

        // The entries, the most recently used first.
        private readonly LinkedList<Entry> recentlyUsed = new LinkedList<Entry>();

        /// <summary>
        /// Creates a new, empty cache.
        /// </summary>
        /// <param name="maximumCount"> The maximum number of scripts in the cache. </param>
        /// <exception cref="ArgumentOutOfRangeException"> <paramref name="maximumCount"/> is
        /// less than one. </exception>
        public CompilationCache(int maximumCount = 1024)
        {
            if (maximumCount < 1)
                throw new ArgumentOutOfRangeException(nameof(maximumCount));
            this.MaximumCount = maximumCount;
        }

        /// <summary>
        /// Gets the maximum number of scripts in the cache.
        /// </summary>
        public int MaximumCount { get; }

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
        /// <param name="compile"> Compiles the source code. </param>
        /// <returns> The compiled code. </returns>
        internal GlobalOrEvalMethodGenerator GetOrCompile(ScriptSource source, CompilerOptions options,
            GlobalOrEvalMethodGenerator.GeneratorContext kind,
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

            var key = new Key(kind, code, source.Path, options.ForceStrictMode, options.CompatibilityMode, options.EnableILAnalysis);
            Entry entry;
            lock (this.syncRoot)
            {
                if (this.entries.TryGetValue(key, out entry))
                {
                    this.recentlyUsed.Remove(entry.Node);
                    this.recentlyUsed.AddFirst(entry.Node);
                }
                else
                {
                    entry = new Entry { Key = key };
                    var compiledSource = source;
                    entry.Code = new Lazy<GlobalOrEvalMethodGenerator>(() => compile(compiledSource, options), LazyThreadSafetyMode.ExecutionAndPublication);
                    entry.Node = this.recentlyUsed.AddFirst(entry);
                    this.entries.Add(key, entry);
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
