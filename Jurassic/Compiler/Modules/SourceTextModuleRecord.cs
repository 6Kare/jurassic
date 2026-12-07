using System;
using System.Collections.Generic;
using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The [[Status]] of a Cyclic Module Record.
    /// </summary>
    internal enum ModuleStatus
    {
        New,
        Unlinked,
        Linking,
        Linked,
        Evaluating,
        EvaluatingAsync,
        Evaluated,
    }

    /// <summary>
    /// A Source Text Module Record: a module that was parsed from ECMAScript source text.  It
    /// holds the state of the Cyclic Module Record algorithms (see <see cref="ModuleLinker"/>).
    /// </summary>
    internal sealed class SourceTextModuleRecord : ModuleRecord
    {
        /// <summary>
        /// Creates a module record from parsed source text (ParseModule).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="id"> The id of the module. </param>
        /// <param name="methodGenerator"> The parsed module. </param>
        public SourceTextModuleRecord(ScriptEngine engine, string id, ModuleMethodGenerator methodGenerator)
            : base(engine, id)
        {
            this.MethodGenerator = methodGenerator ?? throw new ArgumentNullException(nameof(methodGenerator));
            this.Info = methodGenerator.ModuleInfo;
        }

        /// <summary>
        /// The parsed (and, once linked, compiled) module body.
        /// </summary>
        public ModuleMethodGenerator MethodGenerator { get; }

        /// <summary>
        /// The import and export entries.
        /// </summary>
        public ModuleInfo Info { get; }

        /// <summary>
        /// The modules requested by the import and export declarations.
        /// </summary>
        public List<ModuleRequest> RequestedModules
        {
            get { return this.Info.RequestedModules; }
        }

        /// <summary>
        /// [[LoadedModules]]: the module that each request was loaded as.
        /// </summary>
        public readonly Dictionary<ModuleRequest, ModuleRecord> LoadedModules = new Dictionary<ModuleRequest, ModuleRecord>();

        public ModuleStatus Status = ModuleStatus.New;

        /// <summary>
        /// [[EvaluationError]]: the value thrown by the evaluation (valid if
        /// <see cref="HasEvaluationError"/> is <c>true</c>).
        /// </summary>
        public object EvaluationError;
        public bool HasEvaluationError;

        public int DFSIndex = -1;
        public int DFSAncestorIndex = -1;
        public SourceTextModuleRecord CycleRoot;

        /// <summary>
        /// [[HasTLA]]: the module body contains an await expression.
        /// </summary>
        public bool HasTLA
        {
            get { return this.Info.HasTopLevelAwait; }
        }

        /// <summary>
        /// [[AsyncEvaluationOrder]]: 0 if unset, -1 once done, otherwise the order in which
        /// the module became async.
        /// </summary>
        public long AsyncEvaluationOrder;

        /// <summary>
        /// Indicates whether [[AsyncEvaluationOrder]] is an integer (the module is waiting for
        /// its own top-level await or for an async dependency).
        /// </summary>
        public bool IsAsyncEvaluation
        {
            get { return this.AsyncEvaluationOrder > 0; }
        }

        public PromiseInstance TopLevelCapability;
        public readonly List<SourceTextModuleRecord> AsyncParentModules = new List<SourceTextModuleRecord>();
        public int PendingAsyncDependencies;

        /// <summary>
        /// The object returned by import.meta, or <c>null</c> until it is used.
        /// </summary>
        public ObjectInstance ImportMeta;

        /// <summary>
        /// The bindings to create for the import entries when the environment is created.
        /// </summary>
        internal List<KeyValuePair<ImportEntry, object>> PendingImportBindings;

        /// <summary>
        /// The state of the module body (suspended after the declarations are instantiated).
        /// </summary>
        internal ExecutionContext Context;

        /// <summary>
        /// Gets the module that a request of this module was loaded as (GetImportedModule).
        /// </summary>
        public ModuleRecord GetImportedModule(ModuleRequest request)
        {
            return this.LoadedModules[request];
        }

        public override List<string> GetExportedNames(HashSet<ModuleRecord> exportStarSet = null)
        {
            exportStarSet = exportStarSet ?? new HashSet<ModuleRecord>();
            var exportedNames = new List<string>();
            if (!exportStarSet.Add(this))
                return exportedNames;
            foreach (var entry in this.Info.LocalExportEntries)
                exportedNames.Add(entry.ExportName);
            foreach (var entry in this.Info.IndirectExportEntries)
                exportedNames.Add(entry.ExportName);
            foreach (var entry in this.Info.StarExportEntries)
            {
                var requestedModule = GetImportedModule(entry.ModuleRequest);
                foreach (var name in requestedModule.GetExportedNames(exportStarSet))
                {
                    if (name != "default" && !exportedNames.Contains(name))
                        exportedNames.Add(name);
                }
            }
            return exportedNames;
        }

        public override ResolvedBinding ResolveExport(string exportName, List<KeyValuePair<ModuleRecord, string>> resolveSet = null)
        {
            resolveSet = resolveSet ?? new List<KeyValuePair<ModuleRecord, string>>();
            foreach (var resolved in resolveSet)
            {
                // A circular import request.
                if (resolved.Key == this && resolved.Value == exportName)
                    return null;
            }
            resolveSet.Add(new KeyValuePair<ModuleRecord, string>(this, exportName));

            foreach (var entry in this.Info.LocalExportEntries)
            {
                if (entry.ExportName == exportName)
                    return new ResolvedBinding(this, entry.LocalName);
            }
            foreach (var entry in this.Info.IndirectExportEntries)
            {
                if (entry.ExportName == exportName)
                {
                    var importedModule = GetImportedModule(entry.ModuleRequest);
                    if (entry.Kind == ExportEntryKind.IndirectNamespace)
                        return new ResolvedBinding(importedModule, null);
                    return importedModule.ResolveExport(entry.ImportName, resolveSet);
                }
            }

            // A default export cannot be provided by "export *".
            if (exportName == "default")
                return null;

            ResolvedBinding starResolution = null;
            foreach (var entry in this.Info.StarExportEntries)
            {
                var importedModule = GetImportedModule(entry.ModuleRequest);
                var resolution = importedModule.ResolveExport(exportName, resolveSet);
                if (resolution == ResolvedBinding.Ambiguous)
                    return ResolvedBinding.Ambiguous;
                if (resolution != null)
                {
                    if (starResolution == null)
                        starResolution = resolution;
                    else if (resolution.Module != starResolution.Module || resolution.BindingName != starResolution.BindingName)
                        return ResolvedBinding.Ambiguous;
                }
            }
            return starResolution;
        }
    }
}
