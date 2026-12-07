using System;
using System.Collections.Generic;
using System.Linq;

namespace Jurassic.Compiler
{
    /// <summary>
    /// A request for a module (ModuleRequest Record): the module specifier and the import
    /// attributes.
    /// </summary>
    internal sealed class ModuleRequest : IEquatable<ModuleRequest>
    {
        private static readonly IReadOnlyDictionary<string, string> NoAttributes = new Dictionary<string, string>();

        /// <summary>
        /// Creates a new module request.
        /// </summary>
        /// <param name="specifier"> The module specifier. </param>
        /// <param name="attributes"> The import attributes, or <c>null</c> if there are none. </param>
        public ModuleRequest(string specifier, IReadOnlyDictionary<string, string> attributes)
        {
            this.Specifier = specifier ?? throw new ArgumentNullException(nameof(specifier));
            this.Attributes = attributes ?? NoAttributes;
        }

        /// <summary>
        /// The module specifier, e.g. "./a.js".
        /// </summary>
        public string Specifier { get; }

        /// <summary>
        /// The import attributes, e.g. type: "json".
        /// </summary>
        public IReadOnlyDictionary<string, string> Attributes { get; }

        /// <summary>
        /// Gets the value of the "type" attribute, or <c>null</c>.
        /// </summary>
        public string Type
        {
            get { return this.Attributes.TryGetValue("type", out var type) ? type : null; }
        }

        /// <summary>
        /// ModuleRequestsEqual: the specifiers and the attributes are the same.
        /// </summary>
        public bool Equals(ModuleRequest other)
        {
            if (other == null || this.Specifier != other.Specifier || this.Attributes.Count != other.Attributes.Count)
                return false;
            foreach (var attribute in this.Attributes)
                if (!other.Attributes.TryGetValue(attribute.Key, out var value) || value != attribute.Value)
                    return false;
            return true;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ModuleRequest);
        }

        public override int GetHashCode()
        {
            int hash = this.Specifier.GetHashCode();
            foreach (var attribute in this.Attributes)
                hash ^= attribute.Key.GetHashCode() ^ (attribute.Value.GetHashCode() * 31);
            return hash;
        }

        public override string ToString()
        {
            if (this.Attributes.Count == 0)
                return this.Specifier;
            return this.Specifier + " with { " + string.Join(", ", this.Attributes.Select(a => $"{a.Key}: \"{a.Value}\"")) + " }";
        }
    }

    /// <summary>
    /// An ImportEntry Record: one name bound by an import declaration.
    /// </summary>
    internal sealed class ImportEntry
    {
        /// <summary>
        /// The module the name is imported from.
        /// </summary>
        public ModuleRequest ModuleRequest;

        /// <summary>
        /// The name of the export, or <c>null</c> for "import * as ns" (namespace-object).
        /// </summary>
        public string ImportName;

        /// <summary>
        /// The name of the binding in the importing module.
        /// </summary>
        public string LocalName;

        /// <summary>
        /// Indicates whether the namespace object is imported ("import * as ns").
        /// </summary>
        public bool IsNamespaceObject
        {
            get { return this.ImportName == null; }
        }
    }

    /// <summary>
    /// The kind of an export entry.
    /// </summary>
    internal enum ExportEntryKind
    {
        /// <summary>
        /// A binding of the module itself, e.g. "export let a" or "export { a as b }".
        /// </summary>
        Local,

        /// <summary>
        /// A binding of another module, e.g. "export { a } from 'm'".
        /// </summary>
        Indirect,

        /// <summary>
        /// The namespace object of another module: "export * as ns from 'm'".
        /// </summary>
        IndirectNamespace,

        /// <summary>
        /// Every export of another module but "default": "export * from 'm'".
        /// </summary>
        Star,
    }

    /// <summary>
    /// An ExportEntry Record.
    /// </summary>
    internal sealed class ExportEntry
    {
        public ExportEntryKind Kind;

        /// <summary>
        /// The exported name, or <c>null</c> for "export * from 'm'".
        /// </summary>
        public string ExportName;

        /// <summary>
        /// The module the binding comes from, or <c>null</c> for a local export.
        /// </summary>
        public ModuleRequest ModuleRequest;

        /// <summary>
        /// For an indirect export: the name exported by the other module.
        /// </summary>
        public string ImportName;

        /// <summary>
        /// For a local export: the name of the binding in the module.
        /// </summary>
        public string LocalName;
    }

    /// <summary>
    /// What the parser finds out about the import and export declarations of a module.
    /// </summary>
    internal sealed class ModuleInfo
    {
        /// <summary>
        /// The name of the binding of "export default expression" and of an anonymous default
        /// function or class.
        /// </summary>
        public const string DefaultBindingName = "*default*";

        /// <summary>
        /// The modules requested by the import and export declarations, in source order,
        /// without duplicates.
        /// </summary>
        public readonly List<ModuleRequest> RequestedModules = new List<ModuleRequest>();

        public readonly List<ImportEntry> ImportEntries = new List<ImportEntry>();
        public readonly List<ExportEntry> LocalExportEntries = new List<ExportEntry>();
        public readonly List<ExportEntry> IndirectExportEntries = new List<ExportEntry>();
        public readonly List<ExportEntry> StarExportEntries = new List<ExportEntry>();

        /// <summary>
        /// The export entries as they were parsed (before imported bindings that are exported
        /// again are converted to indirect exports).
        /// </summary>
        internal readonly List<ExportEntry> ParsedExportEntries = new List<ExportEntry>();

        /// <summary>
        /// The local names of "export { a }" declarations (without "from"), with the line
        /// number, which must be declared in the module.
        /// </summary>
        internal readonly List<KeyValuePair<string, int>> ExportedBindings = new List<KeyValuePair<string, int>>();

        /// <summary>
        /// Indicates whether the module body contains an await expression (top-level await).
        /// </summary>
        public bool HasTopLevelAwait;

        /// <summary>
        /// Adds a module request, unless it is already in the list.
        /// </summary>
        /// <param name="request"> The module request. </param>
        /// <returns> The request in the list. </returns>
        internal ModuleRequest AddRequest(ModuleRequest request)
        {
            foreach (var existing in this.RequestedModules)
                if (existing.Equals(request))
                    return existing;
            this.RequestedModules.Add(request);
            return request;
        }

        /// <summary>
        /// Sorts the parsed export entries into the local, indirect and star export entries
        /// (step 10 of ParseModule).
        /// </summary>
        internal void ClassifyExportEntries()
        {
            foreach (var entry in this.ParsedExportEntries)
            {
                if (entry.Kind == ExportEntryKind.Local)
                {
                    var importEntry = this.ImportEntries.FirstOrDefault(e => e.LocalName == entry.LocalName);
                    if (importEntry == null)
                        this.LocalExportEntries.Add(entry);
                    else if (importEntry.IsNamespaceObject)
                    {
                        // An imported namespace object that is exported again.
                        this.IndirectExportEntries.Add(new ExportEntry
                        {
                            Kind = ExportEntryKind.IndirectNamespace,
                            ExportName = entry.ExportName,
                            ModuleRequest = importEntry.ModuleRequest,
                        });
                    }
                    else
                    {
                        // An imported binding that is exported again is an indirect export.
                        this.IndirectExportEntries.Add(new ExportEntry
                        {
                            Kind = ExportEntryKind.Indirect,
                            ExportName = entry.ExportName,
                            ModuleRequest = importEntry.ModuleRequest,
                            ImportName = importEntry.ImportName,
                        });
                    }
                }
                else if (entry.Kind == ExportEntryKind.Star)
                    this.StarExportEntries.Add(entry);
                else
                    this.IndirectExportEntries.Add(entry);
            }
        }
    }
}
