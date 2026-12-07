using System;
using System.Collections.Generic;
using System.Threading;
using Jurassic.Compiler;
using Jurassic.Library;

namespace Jurassic
{
    public sealed partial class ScriptEngine
    {
        //     MODULES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets the object that resolves and loads the modules imported by module code,
        /// by import() calls and by <see cref="ImportModule"/>.  Without a loader, imports fail
        /// with a TypeError.
        /// </summary>
        public ModuleLoader ModuleLoader { get; set; }

        /// <summary>
        /// The path given to eval code (in stack traces).  An import call in eval code has no
        /// referrer path.
        /// </summary>
        internal const string EvalSourcePath = "eval";

        /// <summary>
        /// The module map: the module records by module id and type ("json" or <c>null</c>).
        /// </summary>
        internal readonly Dictionary<(string, string), ModuleRecord> ModuleMap = new Dictionary<(string, string), ModuleRecord>();

        /// <summary>
        /// The modules that are being loaded asynchronously, with the callbacks that wait for
        /// them.
        /// </summary>
        internal readonly Dictionary<(string, string), List<Action<ModuleRecord, object>>> PendingModuleLoads =
            new Dictionary<(string, string), List<Action<ModuleRecord, object>>>();

        /// <summary>
        /// The last [[AsyncEvaluationOrder]] given to a module.
        /// </summary>
        internal long ModuleAsyncEvaluationCount;

        // The number of module loads whose completion has not been run yet, and a signal that
        // is released when one completes (for the blocking helpers).
        private int pendingModuleLoadCount;
        private readonly SemaphoreSlim moduleLoadSignal = new SemaphoreSlim(0);

        /// <summary>
        /// Records the start of an asynchronous module load.
        /// </summary>
        internal void BeginModuleLoad()
        {
            Interlocked.Increment(ref this.pendingModuleLoadCount);
        }

        /// <summary>
        /// Queues the completion of an asynchronous module load (called from any thread).
        /// </summary>
        /// <param name="completion"> The action that continues loading. </param>
        internal void EndModuleLoad(Action completion)
        {
            EnqueueEvent(() =>
            {
                Interlocked.Decrement(ref this.pendingModuleLoadCount);
                completion();
            });
            this.moduleLoadSignal.Release();
        }

        /// <summary>
        /// Creates the options for the compiler.
        /// </summary>
        internal CompilerOptions CreateCompilerOptions()
        {
            return CreateOptions();
        }

        /// <summary>
        /// Imports a module, like import(specifier) in a script: the module and its dependencies
        /// are loaded (with <see cref="ModuleLoader"/>), linked and evaluated.
        /// </summary>
        /// <param name="specifier"> The module specifier, which is passed to
        /// <see cref="Jurassic.ModuleLoader.Resolve"/> (with a <c>null</c> referrer). </param>
        /// <returns> A promise that is fulfilled with the namespace object of the module when it
        /// (and any top-level await) has finished, or rejected with the error. </returns>
        /// <remarks> The promise settles while the event queue is run (see
        /// <see cref="ExecuteNextEventQueueAction"/>), or use <see cref="ImportModuleAndWait"/>. </remarks>
        public PromiseInstance ImportModule(string specifier)
        {
            if (specifier == null)
                throw new ArgumentNullException(nameof(specifier));
            try
            {
                var result = ModuleLinker.Import(this, null, null, specifier, Undefined.Value);
                ExecutePostExecuteSteps();
                return result;
            }
            finally
            {
                ClearPostExecuteSteps();
            }
        }

        /// <summary>
        /// Evaluates a module whose source text the host already has.  The modules it imports
        /// are loaded with <see cref="ModuleLoader"/>.
        /// </summary>
        /// <param name="source"> The source text of the module. </param>
        /// <param name="moduleId"> The id of the module (other modules import it by the specifier
        /// that <see cref="Jurassic.ModuleLoader.Resolve"/> resolves to this id).  If a module
        /// with this id was already evaluated, it is not evaluated again. </param>
        /// <returns> A promise that is fulfilled with the namespace object of the module when it
        /// (and any top-level await) has finished, or rejected with the error (for example a
        /// SyntaxError). </returns>
        public PromiseInstance EvaluateModule(ScriptSource source, string moduleId)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (moduleId == null)
                throw new ArgumentNullException(nameof(moduleId));
            try
            {
                var capability = new PromiseInstance(Promise.InstancePrototype);
                ModuleRecord module = null;
                object error = null;
                if (!ModuleMap.TryGetValue((moduleId, null), out module))
                {
                    try
                    {
                        module = ModuleLinker.ParseModule(this, source, moduleId);
                        ModuleMap.Add((moduleId, null), module);
                    }
                    catch (JavaScriptException ex) when (CanCatchException(ex))
                    {
                        error = ex.GetErrorObject(this);
                    }
                }
                ModuleLinker.ContinueDynamicImport(capability, module, error);
                ExecutePostExecuteSteps();
                return capability;
            }
            finally
            {
                ClearPostExecuteSteps();
            }
        }

        /// <summary>
        /// Imports a module (see <see cref="ImportModule"/>) and runs the event queue until it
        /// has been evaluated.
        /// </summary>
        /// <param name="specifier"> The module specifier. </param>
        /// <returns> The namespace object of the module. </returns>
        /// <exception cref="JavaScriptException"> The module could not be loaded, linked or
        /// evaluated. </exception>
        /// <exception cref="InvalidOperationException"> The module did not finish, and nothing is
        /// left to run (e.g. a top-level await waits for a promise that is never settled). </exception>
        public ModuleNamespaceObject ImportModuleAndWait(string specifier)
        {
            return WaitForModule(ImportModule(specifier));
        }

        /// <summary>
        /// Evaluates a module (see <see cref="EvaluateModule"/>) and runs
        /// the event queue until it has been evaluated.
        /// </summary>
        /// <param name="source"> The source text of the module. </param>
        /// <param name="moduleId"> The id of the module. </param>
        /// <returns> The namespace object of the module. </returns>
        /// <exception cref="JavaScriptException"> The module could not be parsed, loaded, linked
        /// or evaluated. </exception>
        /// <exception cref="InvalidOperationException"> The module did not finish, and nothing is
        /// left to run (e.g. a top-level await waits for a promise that is never settled). </exception>
        public ModuleNamespaceObject EvaluateModuleAndWait(ScriptSource source, string moduleId)
        {
            return WaitForModule(EvaluateModule(source, moduleId));
        }

        /// <summary>
        /// Runs the event queue until the promise of a module import settles.
        /// </summary>
        private ModuleNamespaceObject WaitForModule(PromiseInstance promise)
        {
            while (promise.State == PromiseInstance.PromiseState.Pending)
            {
                if (ExecuteNextEventQueueAction())
                    continue;
                if (Volatile.Read(ref this.pendingModuleLoadCount) == 0)
                    throw new InvalidOperationException("The module did not finish evaluating, and the event queue is empty.");
                this.moduleLoadSignal.Wait();
            }
            if (promise.State == PromiseInstance.PromiseState.Rejected)
                throw new JavaScriptException(promise.Result);
            return (ModuleNamespaceObject)promise.Result;
        }
    }
}
