using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a generated method and it's dependencies.
    /// </summary>
    internal class GeneratedMethod
    {
        /// <summary>
        /// Creates a new GeneratedMethod instance.
        /// </summary>
        /// <param name="delegateToMethod"> A delegate that refers to the generated method. </param>
        /// <param name="dependencies"> A list of dependent generated methods.  Can be <c>null</c>. </param>
        public GeneratedMethod(Delegate delegateToMethod, IList<GeneratedMethod> dependencies)
        {
            if (delegateToMethod == null)
                throw new ArgumentNullException(nameof(delegateToMethod));
            this.GeneratedDelegate = delegateToMethod;
            this.Dependencies = dependencies;
        }

        /// <summary>
        /// Gets a delegate which refers to the generated method.
        /// </summary>
        public Delegate GeneratedDelegate
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets a list of dependent generated methods.
        /// </summary>
        public IList<GeneratedMethod> Dependencies
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets or sets the value of the "length" property of a function with this body: the
        /// number of parameters before the first one with a default value.  -1 if unknown.
        /// </summary>
        public int FunctionLength
        {
            get;
            set;
        } = -1;

        /// <summary>
        /// Gets or sets the source text of the function with this body (returned by
        /// Function.prototype.toString), or <c>null</c> if it is not known.
        /// </summary>
        public string SourceText
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the names of the parameters of the function with this body (shared by
        /// all the function objects created from it, so it is read-only), or <c>null</c>.
        /// </summary>
        public IList<string> ArgumentNames
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the disassembled IL code for the method.
        /// </summary>
        public string DisassembledIL
        {
            get;
            set;
        }



        // Read without a lock (a function object is created from it each time a function
        // expression or declaration is evaluated); written under cacheLock.
        private static readonly ConcurrentDictionary<long, WeakReference> generatedMethodCache = new ConcurrentDictionary<long, WeakReference>();
        private static object cacheLock = new object();
        private static long generatedMethodID;
        private const int compactGeneratedCacheCount = 100;

        /// <summary>
        /// Retrieves the code for a generated method, given the ID.  For internal use only.
        /// </summary>
        /// <param name="id"> The ID of the generated method. </param>
        /// <returns> A <c>GeneratedMethodInfo</c> instance. </returns>
        public static GeneratedMethod Load(long id)
        {
            WeakReference generatedMethodReference;
            if (generatedMethodCache.TryGetValue(id, out generatedMethodReference) == false)
                throw new InvalidOperationException(string.Format("Internal error: generated method {0} was garbage collected.", id));
            var generatedMethod = (GeneratedMethod)generatedMethodReference.Target;
            if (generatedMethod == null)
                throw new InvalidOperationException(string.Format("Internal error: generated method {0} was garbage collected.", id));
            return generatedMethod;
        }

        /// <summary>
        /// Saves the given generated method and returns an ID.  For internal use only.
        /// </summary>
        /// <param name="generatedMethod"> The generated method to save. </param>
        /// <returns> The ID that was associated with the generated method. </returns>
        public static long Save(GeneratedMethod generatedMethod)
        {
            if (generatedMethod == null)
                throw new ArgumentNullException(nameof(generatedMethod));
            lock (cacheLock)
            {
                // Create a weak reference to the generated method and add it to the cache.
                long id = generatedMethodID;
                var weakReference = new WeakReference(generatedMethod);
                generatedMethodCache[id] = weakReference;

                // Increment the ID for next time.
                generatedMethodID++;

                // Every X calls to this method, compact the cache by removing any weak references that
                // point to objects that have been collected.
                if (generatedMethodID % compactGeneratedCacheCount == 0)
                {
                    // Remove any weak references that have expired.
                    var expiredIDs = new List<long>();
                    foreach (var pair in generatedMethodCache)
                        if (pair.Value.Target == null)
                            expiredIDs.Add(pair.Key);
                    foreach (long expiredID in expiredIDs)
                        generatedMethodCache.TryRemove(expiredID, out _);
                }

                // Return the ID that was allocated.
                return id;
            }
        }
    }
}
