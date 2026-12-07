using System;
using System.Collections.Generic;
using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The result of ResolveExport: the module and the name of the binding that an export
    /// refers to (or the namespace object of the module).
    /// </summary>
    internal sealed class ResolvedBinding
    {
        /// <summary>
        /// The result for an export name that is exported by more than one "export *"
        /// declaration with different bindings.
        /// </summary>
        public static readonly ResolvedBinding Ambiguous = new ResolvedBinding(null, null);

        public ResolvedBinding(ModuleRecord module, string bindingName)
        {
            this.Module = module;
            this.BindingName = bindingName;
        }

        /// <summary>
        /// The module that has the binding.
        /// </summary>
        public ModuleRecord Module { get; }

        /// <summary>
        /// The name of the binding in the module environment, or <c>null</c> for the namespace
        /// object of the module.
        /// </summary>
        public string BindingName { get; }

        /// <summary>
        /// Indicates whether the export is the namespace object of the module.
        /// </summary>
        public bool IsNamespace
        {
            get { return this.BindingName == null; }
        }
    }

    /// <summary>
    /// A Module Record: a module that can be imported.
    /// </summary>
    internal abstract class ModuleRecord
    {
        protected ModuleRecord(ScriptEngine engine, string id)
        {
            this.Engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.Id = id;
        }

        /// <summary>
        /// The script engine.
        /// </summary>
        public ScriptEngine Engine { get; }

        /// <summary>
        /// The id of the module (the key of the module map), as returned by
        /// <see cref="ModuleLoader.Resolve"/>.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The module environment, or <c>null</c> until the module is linked.
        /// </summary>
        public RuntimeScope Environment { get; internal set; }

        /// <summary>
        /// The namespace object, or <c>null</c> until it is needed.
        /// </summary>
        public ModuleNamespaceObject Namespace { get; internal set; }

        /// <summary>
        /// GetExportedNames: the names that the module exports.
        /// </summary>
        /// <param name="exportStarSet"> The modules visited through "export *" declarations. </param>
        /// <returns> The exported names. </returns>
        public abstract List<string> GetExportedNames(HashSet<ModuleRecord> exportStarSet = null);

        /// <summary>
        /// ResolveExport: finds the binding that an exported name refers to.
        /// </summary>
        /// <param name="exportName"> The exported name. </param>
        /// <param name="resolveSet"> The (module, name) pairs that are being resolved. </param>
        /// <returns> The binding, <c>null</c> if there is none (or it is circular), or
        /// <see cref="ResolvedBinding.Ambiguous"/>. </returns>
        public abstract ResolvedBinding ResolveExport(string exportName, List<KeyValuePair<ModuleRecord, string>> resolveSet = null);

        /// <summary>
        /// Gets the namespace object of the module (GetModuleNamespace).
        /// </summary>
        /// <returns> The namespace object. </returns>
        public ModuleNamespaceObject GetNamespace()
        {
            if (this.Namespace == null)
            {
                var names = new List<string>();
                foreach (var name in GetExportedNames())
                {
                    var resolution = ResolveExport(name);
                    if (resolution != null && resolution != ResolvedBinding.Ambiguous)
                        names.Add(name);
                }
                this.Namespace = new ModuleNamespaceObject(this.Engine, this, names);
            }
            return this.Namespace;
        }

        /// <summary>
        /// Gets the value of an export, for the namespace object.
        /// </summary>
        /// <param name="exportName"> The exported name. </param>
        /// <returns> The value of the binding. </returns>
        internal object GetExportValue(string exportName)
        {
            var binding = ResolveExport(exportName);
            if (binding == null || binding == ResolvedBinding.Ambiguous)
                throw new JavaScriptException(ErrorType.ReferenceError, $"The export '{exportName}' cannot be resolved.");
            if (binding.IsNamespace)
                return binding.Module.GetNamespace();
            var environment = binding.Module.Environment;
            if (environment == null || !environment.TryGetLocalBindingValue(binding.BindingName, out var value) || value == null)
                throw new JavaScriptException(ErrorType.ReferenceError, $"Cannot access '{exportName}' before initialization.");
            return value;
        }

        public override string ToString()
        {
            return this.Id;
        }
    }

    /// <summary>
    /// A Synthetic Module Record: a module whose exports are given by the host (a JSON module
    /// has a single export, "default").
    /// </summary>
    internal sealed class SyntheticModuleRecord : ModuleRecord
    {
        private readonly Dictionary<string, object> exports;

        /// <summary>
        /// Creates a synthetic module.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="id"> The id of the module. </param>
        /// <param name="exports"> The names and values of the exports. </param>
        public SyntheticModuleRecord(ScriptEngine engine, string id, Dictionary<string, object> exports)
            : base(engine, id)
        {
            this.exports = exports;
        }

        /// <summary>
        /// Link(): creates the environment with a binding for each export.
        /// </summary>
        public void Link()
        {
            if (this.Environment != null)
                return;
            var environment = new RuntimeScope(this.Engine, RuntimeScope.CreateGlobalScope(this.Engine), ScopeType.TopLevelFunction, null, null, null);
            environment.Module = this;
            foreach (var export in this.exports)
                environment.CreateImmutableBinding(export.Key, export.Value);
            this.Environment = environment;
        }

        public override List<string> GetExportedNames(HashSet<ModuleRecord> exportStarSet = null)
        {
            return new List<string>(this.exports.Keys);
        }

        public override ResolvedBinding ResolveExport(string exportName, List<KeyValuePair<ModuleRecord, string>> resolveSet = null)
        {
            return this.exports.ContainsKey(exportName) ? new ResolvedBinding(this, exportName) : null;
        }
    }
}
