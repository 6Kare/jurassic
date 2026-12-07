using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The algorithms that load, link and evaluate modules (Cyclic Module Records), import
    /// calls and import.meta.
    /// </summary>
    internal static class ModuleLinker
    {
        //     CREATING MODULE RECORDS
        //_________________________________________________________________________________________

        /// <summary>
        /// Parses the source text of a module (ParseModule).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="source"> The source text. </param>
        /// <param name="id"> The id of the module. </param>
        /// <returns> A new module record. </returns>
        /// <exception cref="JavaScriptException"> A SyntaxError. </exception>
        internal static SourceTextModuleRecord ParseModule(ScriptEngine engine, ScriptSource source, string id)
        {
            var methodGenerator = new ModuleMethodGenerator(source, engine.CreateCompilerOptions());
            try
            {
                methodGenerator.Parse();
            }
            catch (SyntaxErrorException ex)
            {
                throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath, ex);
            }
            return new SourceTextModuleRecord(engine, id, methodGenerator);
        }

        /// <summary>
        /// Parses a JSON module: a module whose default export is the parsed value.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="source"> The JSON text. </param>
        /// <param name="id"> The id of the module. </param>
        /// <returns> A new module record. </returns>
        internal static SyntheticModuleRecord ParseJsonModule(ScriptEngine engine, ScriptSource source, string id)
        {
            string text;
            using (var reader = source.GetReader())
                text = reader.ReadToEnd();
            var value = JSONObject.Parse(engine, text);
            return new SyntheticModuleRecord(engine, id, new Dictionary<string, object> { { "default", value } });
        }

        /// <summary>
        /// Creates the record of a module loaded by the host.
        /// </summary>
        private static ModuleRecord CreateRecord(ScriptEngine engine, string id, string type, ScriptSource source)
        {
            if (source == null)
                throw new JavaScriptException(ErrorType.TypeError, $"The module '{id}' was not found.");
            if (type == "json")
                return ParseJsonModule(engine, source, id);
            return ParseModule(engine, source, id);
        }

        /// <summary>
        /// Checks the import attributes (AllImportAttributesSupported): "type" is the only
        /// supported key.
        /// </summary>
        /// <param name="request"> The module request. </param>
        /// <param name="errorType"> The type of error to throw. </param>
        private static void CheckAttributes(ModuleRequest request, ErrorType errorType)
        {
            foreach (var key in request.Attributes.Keys)
            {
                if (key != "type")
                    throw new JavaScriptException(errorType, $"The import attribute '{key}' is not supported.");
            }
        }



        //     LOADING
        //_________________________________________________________________________________________

        /// <summary>
        /// The state of LoadRequestedModules (GraphLoadingState Record).
        /// </summary>
        private sealed class GraphLoadingState
        {
            public PromiseInstance Promise;
            public bool IsLoading = true;
            public int PendingModulesCount = 1;
            public readonly HashSet<SourceTextModuleRecord> Visited = new HashSet<SourceTextModuleRecord>();
        }

        /// <summary>
        /// Loads the modules that a module depends on, directly and indirectly
        /// (LoadRequestedModules).
        /// </summary>
        /// <param name="module"> The module. </param>
        /// <returns> A promise that is fulfilled when every module is loaded. </returns>
        internal static PromiseInstance LoadRequestedModules(ModuleRecord module)
        {
            var engine = module.Engine;
            var promise = new PromiseInstance(engine.Promise.InstancePrototype);
            if (module is SourceTextModuleRecord sourceTextModule)
                InnerModuleLoading(new GraphLoadingState { Promise = promise }, sourceTextModule);
            else
                promise.Resolve(Undefined.Value);
            return promise;
        }

        private static void InnerModuleLoading(GraphLoadingState state, ModuleRecord module)
        {
            if (module is SourceTextModuleRecord m && m.Status == ModuleStatus.New && state.Visited.Add(m))
            {
                state.PendingModulesCount += m.RequestedModules.Count;
                foreach (var request in m.RequestedModules)
                {
                    try
                    {
                        CheckAttributes(request, ErrorType.SyntaxError);
                    }
                    catch (JavaScriptException ex)
                    {
                        ContinueModuleLoading(state, null, ex.GetErrorObject(m.Engine));
                        return;
                    }
                    if (m.LoadedModules.TryGetValue(request, out var loaded))
                        InnerModuleLoading(state, loaded);
                    else
                    {
                        HostLoadImportedModule(m.Engine, m.Id, request, (result, error) =>
                        {
                            FinishLoadingImportedModule(m, request, result, error);
                            ContinueModuleLoading(state, result, error);
                        });
                    }
                    if (!state.IsLoading)
                        return;
                }
            }
            state.PendingModulesCount--;
            if (state.PendingModulesCount == 0)
            {
                state.IsLoading = false;
                foreach (var visited in state.Visited)
                {
                    if (visited.Status == ModuleStatus.New)
                        visited.Status = ModuleStatus.Unlinked;
                }
                state.Promise.Resolve(Undefined.Value);
            }
        }

        private static void ContinueModuleLoading(GraphLoadingState state, ModuleRecord result, object error)
        {
            if (!state.IsLoading)
                return;
            if (error == null)
                InnerModuleLoading(state, result);
            else
            {
                state.IsLoading = false;
                state.Promise.Reject(error);
            }
        }

        /// <summary>
        /// Records the module that a request was loaded as (FinishLoadingImportedModule).
        /// </summary>
        private static void FinishLoadingImportedModule(SourceTextModuleRecord referrer, ModuleRequest request, ModuleRecord result, object error)
        {
            if (error == null && referrer != null && !referrer.LoadedModules.ContainsKey(request))
                referrer.LoadedModules.Add(request, result);
        }

        /// <summary>
        /// Gets a module from the host (HostLoadImportedModule): from the module map of the
        /// engine, or by resolving the specifier and loading the source text with the module
        /// loader.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="referrerId"> The id of the importing module, or the path of the importing
        /// script, or <c>null</c>. </param>
        /// <param name="request"> The module request. </param>
        /// <param name="finish"> Called with the module, or with the error value, once it is
        /// loaded (possibly before this method returns). </param>
        private static void HostLoadImportedModule(ScriptEngine engine, string referrerId, ModuleRequest request, Action<ModuleRecord, object> finish)
        {
            string id;
            var type = request.Type;
            (string, string) key;
            ValueTask<ScriptSource> task;
            try
            {
                var loader = engine.ModuleLoader;
                if (loader == null)
                    throw new JavaScriptException(ErrorType.TypeError, $"Cannot import '{request.Specifier}': no module loader has been set.");
                if (type != null && type != "json")
                    throw new JavaScriptException(ErrorType.TypeError, $"The module type '{type}' is not supported.");
                id = CallHost(() => loader.Resolve(request.Specifier, referrerId, request.Attributes), request.Specifier);
                if (id == null)
                    throw new JavaScriptException(ErrorType.TypeError, $"Cannot resolve module '{request.Specifier}'.");
                key = (id, type);
                if (engine.ModuleMap.TryGetValue(key, out var existing))
                {
                    finish(existing, null);
                    return;
                }
                if (engine.PendingModuleLoads.TryGetValue(key, out var waiting))
                {
                    waiting.Add(finish);
                    return;
                }
                task = CallHost(() => loader.Load(id, request.Attributes), id);
                if (task.IsCompleted)
                {
                    var source = CallHost(() => task.GetAwaiter().GetResult(), id);
                    var record = CreateRecord(engine, id, type, source);
                    engine.ModuleMap.Add(key, record);
                    finish(record, null);
                    return;
                }
            }
            catch (JavaScriptException ex) when (engine.CanCatchException(ex))
            {
                finish(null, ex.GetErrorObject(engine));
                return;
            }

            // The source text is loaded asynchronously: continue through the event queue.
            var callbacks = new List<Action<ModuleRecord, object>> { finish };
            engine.PendingModuleLoads.Add(key, callbacks);
            engine.BeginModuleLoad();
            task.AsTask().ContinueWith(completed => engine.EndModuleLoad(() =>
            {
                engine.PendingModuleLoads.Remove(key);
                ModuleRecord record = null;
                object error = null;
                try
                {
                    var source = CallHost(() => completed.GetAwaiter().GetResult(), id);
                    record = CreateRecord(engine, id, type, source);
                    engine.ModuleMap.Add(key, record);
                }
                catch (JavaScriptException ex) when (engine.CanCatchException(ex))
                {
                    error = ex.GetErrorObject(engine);
                }
                foreach (var callback in callbacks)
                    callback(record, error);
            }), TaskScheduler.Default);
        }

        /// <summary>
        /// Calls the module loader; an exception other than a JavaScriptException becomes a
        /// TypeError.
        /// </summary>
        private static T CallHost<T>(Func<T> function, string name)
        {
            try
            {
                return function();
            }
            catch (JavaScriptException)
            {
                throw;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot load module '{name}': {ex.Message}", ex);
            }
        }



        //     LINKING
        //_________________________________________________________________________________________

        /// <summary>
        /// Links a module and its dependencies (Link): the environments are created, and the
        /// imports are bound to the exports.
        /// </summary>
        /// <param name="module"> The module, which must be loaded. </param>
        /// <exception cref="JavaScriptException"> A SyntaxError if an import cannot be resolved. </exception>
        internal static void Link(ModuleRecord module)
        {
            var stack = new List<SourceTextModuleRecord>();
            try
            {
                InnerModuleLinking(module, stack, 0);
            }
            catch (JavaScriptException)
            {
                foreach (var m in stack)
                    m.Status = ModuleStatus.Unlinked;
                throw;
            }
        }

        private static int InnerModuleLinking(ModuleRecord module, List<SourceTextModuleRecord> stack, int index)
        {
            if (!(module is SourceTextModuleRecord m))
            {
                ((SyntheticModuleRecord)module).Link();
                return index;
            }
            if (m.Status == ModuleStatus.Linking || m.Status == ModuleStatus.Linked ||
                m.Status == ModuleStatus.EvaluatingAsync || m.Status == ModuleStatus.Evaluated)
                return index;
            if (m.Status != ModuleStatus.Unlinked)
                throw new InvalidOperationException($"The module '{m.Id}' cannot be linked before it is loaded.");
            m.Status = ModuleStatus.Linking;
            m.DFSIndex = index;
            m.DFSAncestorIndex = index;
            index++;
            stack.Add(m);
            foreach (var request in m.RequestedModules)
            {
                var requiredModule = m.GetImportedModule(request);
                index = InnerModuleLinking(requiredModule, stack, index);
                if (requiredModule is SourceTextModuleRecord required && required.Status == ModuleStatus.Linking)
                    m.DFSAncestorIndex = Math.Min(m.DFSAncestorIndex, required.DFSAncestorIndex);
            }
            InitializeEnvironment(m);
            if (m.DFSAncestorIndex == m.DFSIndex)
            {
                while (true)
                {
                    var required = stack[stack.Count - 1];
                    stack.RemoveAt(stack.Count - 1);
                    required.Status = ModuleStatus.Linked;
                    if (required == m)
                        break;
                }
            }
            return index;
        }

        /// <summary>
        /// Gets a description of a module request for error messages.
        /// </summary>
        private static string Describe(ModuleRequest request)
        {
            return $"The requested module '{request.Specifier}'";
        }

        /// <summary>
        /// Creates the environment of a module (InitializeEnvironment): resolves the imports,
        /// then runs the body until the declarations are instantiated.
        /// </summary>
        /// <param name="module"> The module. </param>
        private static void InitializeEnvironment(SourceTextModuleRecord module)
        {
            var engine = module.Engine;
            foreach (var entry in module.Info.IndirectExportEntries)
            {
                var resolution = module.ResolveExport(entry.ExportName);
                if (resolution == null || resolution == ResolvedBinding.Ambiguous)
                    throw new JavaScriptException(ErrorType.SyntaxError, resolution == null ?
                        $"{Describe(entry.ModuleRequest)} does not provide an export named '{entry.ImportName}'." :
                        $"{Describe(entry.ModuleRequest)} provides an ambiguous export named '{entry.ImportName}'.");
            }

            // The import bindings: a namespace object, or a binding of another module.
            var bindings = new List<KeyValuePair<ImportEntry, object>>();
            foreach (var entry in module.Info.ImportEntries)
            {
                var importedModule = module.GetImportedModule(entry.ModuleRequest);
                if (entry.IsNamespaceObject)
                {
                    bindings.Add(new KeyValuePair<ImportEntry, object>(entry, importedModule.GetNamespace()));
                    continue;
                }
                var resolution = importedModule.ResolveExport(entry.ImportName);
                if (resolution == null)
                    throw new JavaScriptException(ErrorType.SyntaxError, $"{Describe(entry.ModuleRequest)} does not provide an export named '{entry.ImportName}'.");
                if (resolution == ResolvedBinding.Ambiguous)
                    throw new JavaScriptException(ErrorType.SyntaxError, $"{Describe(entry.ModuleRequest)} provides an ambiguous export named '{entry.ImportName}'.");
                if (resolution.IsNamespace)
                    bindings.Add(new KeyValuePair<ImportEntry, object>(entry, resolution.Module.GetNamespace()));
                else
                    bindings.Add(new KeyValuePair<ImportEntry, object>(entry, resolution));
            }
            module.PendingImportBindings = bindings;

            // Compile the body, and run it until it suspends after the declarations.
            ModuleMethodGenerator.ModuleBodyDelegate body;
            try
            {
                body = module.MethodGenerator.GetBody();
            }
            catch (SyntaxErrorException ex)
            {
                throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath, ex);
            }
            var context = ExecutionContext.CreateGlobalOrEvalContext(engine, RuntimeScope.CreateGlobalScope(engine), Undefined.Value);
            context.Frame = new SuspendableFrame();
            context.Module = module;
            module.Context = context;
            RunBody(module, ResumeMode.Next, Undefined.Value, resuming: false);
        }

        /// <summary>
        /// Called by the module body after the module environment is created: creates the
        /// import bindings.
        /// </summary>
        /// <param name="context"> The execution context of the module body. </param>
        /// <param name="scope"> The module environment. </param>
        public static void InitializeEnvironment(ExecutionContext context, RuntimeScope scope)
        {
            var module = context.Module;
            scope.Module = module;
            module.Environment = scope;
            var bindings = ((SourceTextModuleRecord)module).PendingImportBindings;
            if (bindings == null)
                return;
            foreach (var binding in bindings)
            {
                if (binding.Value is ResolvedBinding resolution)
                    scope.CreateImportBinding(binding.Key.LocalName, resolution.Module, resolution.BindingName);
                else
                    scope.CreateImmutableBinding(binding.Key.LocalName, binding.Value);
            }
            ((SourceTextModuleRecord)module).PendingImportBindings = null;
        }

        /// <summary>
        /// Runs the module body until it suspends or completes.
        /// </summary>
        private static void RunBody(SourceTextModuleRecord module, ResumeMode mode, object value, bool resuming = true)
        {
            var frame = module.Context.Frame;
            frame.Mode = mode;
            frame.Value = value;
            frame.Resuming = resuming;
            frame.Suspending = false;
            frame.Delegating = false;
            module.MethodGenerator.GetBody()(module.Context);
        }



        //     EVALUATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Evaluates a linked module and its dependencies (Evaluate).
        /// </summary>
        /// <param name="module"> The module. </param>
        /// <returns> A promise that is fulfilled when the module (and any top-level await) has
        /// finished, or rejected with the error. </returns>
        internal static PromiseInstance Evaluate(ModuleRecord module)
        {
            var engine = module.Engine;
            if (!(module is SourceTextModuleRecord m))
            {
                var result = new PromiseInstance(engine.Promise.InstancePrototype);
                result.Resolve(Undefined.Value);
                return result;
            }
            // A module whose evaluation failed before it was part of a cycle has no cycle root.
            if ((m.Status == ModuleStatus.EvaluatingAsync || m.Status == ModuleStatus.Evaluated) && m.CycleRoot != null)
                m = m.CycleRoot;
            if (m.TopLevelCapability != null)
                return m.TopLevelCapability;
            var stack = new List<SourceTextModuleRecord>();
            var capability = new PromiseInstance(engine.Promise.InstancePrototype);
            m.TopLevelCapability = capability;
            try
            {
                InnerModuleEvaluation(m, stack, 0);
                if (!m.IsAsyncEvaluation)
                    capability.Resolve(Undefined.Value);
            }
            catch (JavaScriptException ex) when (engine.CanCatchException(ex))
            {
                var error = ex.GetErrorObject(engine);
                foreach (var stacked in stack)
                {
                    stacked.Status = ModuleStatus.Evaluated;
                    stacked.EvaluationError = error;
                    stacked.HasEvaluationError = true;
                }
                capability.Reject(error);
            }
            return capability;
        }

        /// <summary>
        /// Throws the error of a module whose evaluation failed.
        /// </summary>
        private static JavaScriptException EvaluationError(SourceTextModuleRecord module)
        {
            return new JavaScriptException(module.EvaluationError);
        }

        private static int InnerModuleEvaluation(ModuleRecord module, List<SourceTextModuleRecord> stack, int index)
        {
            // A synthetic module has nothing to evaluate (its bindings are set when it is linked).
            if (!(module is SourceTextModuleRecord m))
                return index;
            if (m.Status == ModuleStatus.EvaluatingAsync || m.Status == ModuleStatus.Evaluated)
            {
                if (m.HasEvaluationError)
                    throw EvaluationError(m);
                return index;
            }
            if (m.Status == ModuleStatus.Evaluating)
                return index;
            if (m.Status != ModuleStatus.Linked)
                throw new InvalidOperationException($"The module '{m.Id}' cannot be evaluated before it is linked.");
            m.Status = ModuleStatus.Evaluating;
            m.DFSIndex = index;
            m.DFSAncestorIndex = index;
            m.PendingAsyncDependencies = 0;
            index++;
            stack.Add(m);
            foreach (var request in m.RequestedModules)
            {
                var requiredModule = m.GetImportedModule(request);
                index = InnerModuleEvaluation(requiredModule, stack, index);
                if (requiredModule is SourceTextModuleRecord required)
                {
                    if (required.Status == ModuleStatus.Evaluating)
                        m.DFSAncestorIndex = Math.Min(m.DFSAncestorIndex, required.DFSAncestorIndex);
                    else
                    {
                        required = required.CycleRoot ?? required;
                        if (required.HasEvaluationError)
                            throw EvaluationError(required);
                    }
                    if (required.IsAsyncEvaluation)
                    {
                        m.PendingAsyncDependencies++;
                        required.AsyncParentModules.Add(m);
                    }
                }
            }
            if (m.PendingAsyncDependencies > 0 || m.HasTLA)
            {
                m.AsyncEvaluationOrder = ++m.Engine.ModuleAsyncEvaluationCount;
                if (m.PendingAsyncDependencies == 0)
                    ExecuteAsyncModule(m);
            }
            else
                ExecuteModule(m, null);
            if (m.DFSAncestorIndex == m.DFSIndex)
            {
                while (true)
                {
                    var required = stack[stack.Count - 1];
                    stack.RemoveAt(stack.Count - 1);
                    required.Status = required.IsAsyncEvaluation ? ModuleStatus.EvaluatingAsync : ModuleStatus.Evaluated;
                    required.CycleRoot = m;
                    if (required == m)
                        break;
                }
            }
            return index;
        }

        /// <summary>
        /// Runs the body of a module (ExecuteModule).  Without a capability the body runs
        /// synchronously (exceptions are thrown); with one, the body can await and the
        /// capability is settled when it completes.
        /// </summary>
        private static void ExecuteModule(SourceTextModuleRecord module, PromiseInstance capability)
        {
            if (capability == null)
            {
                RunBody(module, ResumeMode.Next, Undefined.Value);
                return;
            }
            new AsyncBodyDriver(module, capability).Run(ResumeMode.Next, Undefined.Value);
        }

        /// <summary>
        /// Runs the body of a module with top-level await: resumes it when an awaited value
        /// settles, like an async function.
        /// </summary>
        private sealed class AsyncBodyDriver
        {
            private readonly SourceTextModuleRecord module;
            private readonly PromiseInstance capability;
            private FunctionInstance onFulfilled;
            private FunctionInstance onRejected;

            public AsyncBodyDriver(SourceTextModuleRecord module, PromiseInstance capability)
            {
                this.module = module;
                this.capability = capability;
            }

            public void Run(ResumeMode mode, object value)
            {
                var engine = this.module.Engine;
                try
                {
                    RunBody(this.module, mode, value);
                }
                catch (JavaScriptException ex) when (engine.CanCatchException(ex))
                {
                    this.capability.Reject(ex.GetErrorObject(engine));
                    return;
                }
                var frame = this.module.Context.Frame;
                if (!frame.Suspending)
                {
                    this.capability.Resolve(Undefined.Value);
                    return;
                }

                // Suspended at an await expression.
                var awaitedValue = frame.Value;
                frame.Value = null;
                if (this.onFulfilled == null)
                {
                    this.onFulfilled = new ClrStubFunction(engine.FunctionInstancePrototype, "", 1,
                        (e, thisObj, args) =>
                        {
                            Run(ResumeMode.Next, args.Length >= 1 ? args[0] : Undefined.Value);
                            return Undefined.Value;
                        });
                    this.onRejected = new ClrStubFunction(engine.FunctionInstancePrototype, "", 1,
                        (e, thisObj, args) =>
                        {
                            Run(ResumeMode.Throw, args.Length >= 1 ? args[0] : Undefined.Value);
                            return Undefined.Value;
                        });
                }
                PromiseInstance awaitedPromise;
                try
                {
                    awaitedPromise = (PromiseInstance)PromiseInstance.PromiseResolve(engine, engine.Promise, awaitedValue);
                }
                catch (JavaScriptException ex) when (engine.CanCatchException(ex))
                {
                    Run(ResumeMode.Throw, ex.GetErrorObject(engine));
                    return;
                }
                awaitedPromise.PerformPromiseThen(this.onFulfilled, this.onRejected);
            }
        }

        /// <summary>
        /// Runs a module with top-level await (ExecuteAsyncModule).
        /// </summary>
        private static void ExecuteAsyncModule(SourceTextModuleRecord module)
        {
            var engine = module.Engine;
            var capability = new PromiseInstance(engine.Promise.InstancePrototype);
            var onFulfilled = new ClrStubFunction(engine.FunctionInstancePrototype, "", 0,
                (e, thisObj, args) =>
                {
                    AsyncModuleExecutionFulfilled(module);
                    return Undefined.Value;
                });
            var onRejected = new ClrStubFunction(engine.FunctionInstancePrototype, "", 1,
                (e, thisObj, args) =>
                {
                    AsyncModuleExecutionRejected(module, args.Length >= 1 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                });
            capability.PerformPromiseThen(onFulfilled, onRejected);
            ExecuteModule(module, capability);
        }

        private static void GatherAvailableAncestors(SourceTextModuleRecord module, List<SourceTextModuleRecord> execList)
        {
            foreach (var parent in module.AsyncParentModules)
            {
                if (!execList.Contains(parent) && !parent.CycleRoot.HasEvaluationError)
                {
                    parent.PendingAsyncDependencies--;
                    if (parent.PendingAsyncDependencies == 0)
                    {
                        execList.Add(parent);
                        if (!parent.HasTLA)
                            GatherAvailableAncestors(parent, execList);
                    }
                }
            }
        }

        private static void AsyncModuleExecutionFulfilled(SourceTextModuleRecord module)
        {
            if (module.Status == ModuleStatus.Evaluated)
                return;
            module.AsyncEvaluationOrder = -1;
            module.Status = ModuleStatus.Evaluated;
            module.TopLevelCapability?.Resolve(Undefined.Value);
            var execList = new List<SourceTextModuleRecord>();
            GatherAvailableAncestors(module, execList);
            execList.Sort((a, b) => a.AsyncEvaluationOrder.CompareTo(b.AsyncEvaluationOrder));
            foreach (var m in execList)
            {
                if (m.Status == ModuleStatus.Evaluated)
                    continue;
                if (m.HasTLA)
                    ExecuteAsyncModule(m);
                else
                {
                    try
                    {
                        ExecuteModule(m, null);
                    }
                    catch (JavaScriptException ex) when (m.Engine.CanCatchException(ex))
                    {
                        AsyncModuleExecutionRejected(m, ex.GetErrorObject(m.Engine));
                        continue;
                    }
                    m.AsyncEvaluationOrder = -1;
                    m.Status = ModuleStatus.Evaluated;
                    m.TopLevelCapability?.Resolve(Undefined.Value);
                }
            }
        }

        private static void AsyncModuleExecutionRejected(SourceTextModuleRecord module, object error)
        {
            if (module.Status == ModuleStatus.Evaluated)
                return;
            module.EvaluationError = error;
            module.HasEvaluationError = true;
            module.Status = ModuleStatus.Evaluated;
            module.AsyncEvaluationOrder = -1;
            // The promise of the module is rejected before those of its parents.
            module.TopLevelCapability?.Reject(error);
            foreach (var parent in module.AsyncParentModules)
                AsyncModuleExecutionRejected(parent, error);
        }



        //     IMPORT CALLS AND IMPORT.META
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the module that contains the running code (GetActiveScriptOrModule), or
        /// <c>null</c> for a script.
        /// </summary>
        private static SourceTextModuleRecord GetActiveModule(ExecutionContext context)
        {
            return (SourceTextModuleRecord)(context.Module ?? context.ParentScope?.FindModule());
        }

        /// <summary>
        /// Evaluates an import call (EvaluateImportCall).
        /// </summary>
        /// <param name="context"> The execution context of the code that contains the call. </param>
        /// <param name="specifier"> The module specifier. </param>
        /// <param name="options"> The options (the second argument), or undefined. </param>
        /// <param name="sourcePath"> The path of the script that contains the call. </param>
        /// <returns> A promise for the namespace object of the module. </returns>
        public static ObjectInstance ImportCall(ExecutionContext context, object specifier, object options, string sourcePath)
        {
            var referrer = GetActiveModule(context);
            if (sourcePath == ScriptEngine.EvalSourcePath)
                sourcePath = null;
            return Import(context.Engine, referrer, referrer != null ? referrer.Id : sourcePath, specifier, options);
        }

        /// <summary>
        /// Imports a module, like an import call.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="referrer"> The importing module, or <c>null</c>. </param>
        /// <param name="referrerId"> The id of the importing module or the path of the importing
        /// script, or <c>null</c>. </param>
        /// <param name="specifier"> The module specifier. </param>
        /// <param name="options"> The options (the second argument), or undefined. </param>
        /// <returns> A promise for the namespace object of the module. </returns>
        internal static PromiseInstance Import(ScriptEngine engine, SourceTextModuleRecord referrer, string referrerId, object specifier, object options)
        {
            var capability = new PromiseInstance(engine.Promise.InstancePrototype);
            ModuleRequest request;
            try
            {
                var specifierString = TypeConverter.ToString(specifier);
                Dictionary<string, string> attributes = null;
                if (options != Undefined.Value)
                {
                    if (!(options is ObjectInstance optionsObject))
                        throw new JavaScriptException(ErrorType.TypeError, "The options of import() must be an object.");
                    var attributesObject = optionsObject["with"];
                    if (attributesObject != Undefined.Value)
                    {
                        if (!(attributesObject is ObjectInstance withObject))
                            throw new JavaScriptException(ErrorType.TypeError, "The 'with' option of import() must be an object.");
                        attributes = new Dictionary<string, string>();
                        foreach (var key in withObject.OwnKeys)
                        {
                            if (!(key is string name))
                                continue;
                            var descriptor = withObject.GetOwnPropertyDescriptor(name);
                            if (!descriptor.Exists || !descriptor.IsEnumerable)
                                continue;
                            var value = withObject[name];
                            if (!TypeUtilities.IsString(value))
                                throw new JavaScriptException(ErrorType.TypeError, $"The value of the import attribute '{name}' must be a string.");
                            attributes[name] = TypeConverter.ToString(value);
                        }
                    }
                }
                request = new ModuleRequest(specifierString, attributes);
                CheckAttributes(request, ErrorType.TypeError);
            }
            catch (JavaScriptException ex) when (engine.CanCatchException(ex))
            {
                capability.Reject(ex.GetErrorObject(engine));
                return capability;
            }

            HostLoadImportedModule(engine, referrerId, request, (module, error) =>
            {
                FinishLoadingImportedModule(referrer, request, module, error);
                ContinueDynamicImport(capability, module, error);
            });
            return capability;
        }

        /// <summary>
        /// Loads, links and evaluates a module, then fulfills the promise of an import call
        /// with the namespace object (ContinueDynamicImport).
        /// </summary>
        /// <param name="capability"> The promise of the import call. </param>
        /// <param name="module"> The module. </param>
        /// <param name="error"> The error, if the module could not be loaded. </param>
        internal static void ContinueDynamicImport(PromiseInstance capability, ModuleRecord module, object error)
        {
            if (error != null)
            {
                capability.Reject(error);
                return;
            }
            var engine = module.Engine;
            var loadPromise = LoadRequestedModules(module);
            var onRejected = new ClrStubFunction(engine.FunctionInstancePrototype, "", 1,
                (e, thisObj, args) =>
                {
                    capability.Reject(args.Length >= 1 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                });
            var linkAndEvaluate = new ClrStubFunction(engine.FunctionInstancePrototype, "", 0,
                (e, thisObj, args) =>
                {
                    try
                    {
                        Link(module);
                    }
                    catch (JavaScriptException ex) when (engine.CanCatchException(ex))
                    {
                        capability.Reject(ex.GetErrorObject(engine));
                        return Undefined.Value;
                    }
                    var evaluatePromise = Evaluate(module);
                    var onFulfilled = new ClrStubFunction(engine.FunctionInstancePrototype, "", 0,
                        (e2, thisObj2, args2) =>
                        {
                            capability.Resolve(module.GetNamespace());
                            return Undefined.Value;
                        });
                    evaluatePromise.PerformPromiseThen(onFulfilled, onRejected);
                    return Undefined.Value;
                });
            loadPromise.PerformPromiseThen(linkAndEvaluate, onRejected);
        }

        /// <summary>
        /// Gets the import.meta object of the running module.
        /// </summary>
        /// <param name="context"> The execution context. </param>
        /// <returns> The import.meta object. </returns>
        public static ObjectInstance GetImportMeta(ExecutionContext context)
        {
            var module = GetActiveModule(context);
            if (module.ImportMeta == null)
            {
                var importMeta = ObjectInstance.CreateRawObject(context.Engine, null);
                module.ImportMeta = importMeta;
                context.Engine.ModuleLoader?.InitializeImportMeta(module.Id, importMeta);
            }
            return module.ImportMeta;
        }
    }
}
