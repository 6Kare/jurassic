using System.Collections.Generic;
using System.Threading.Tasks;
using Jurassic.Library;

namespace Jurassic
{
    /// <summary>
    /// Finds the modules that are imported by module code, by import() calls and by
    /// <see cref="ScriptEngine.ImportModule"/>.  Implemented by the host and assigned to
    /// <see cref="ScriptEngine.ModuleLoader"/>.
    /// </summary>
    /// <remarks>
    /// A module is identified by the id that <see cref="Resolve"/> returns: each engine loads,
    /// links and evaluates a module once per id (and type, for a JSON module), and imports of the
    /// same id share it.
    /// </remarks>
    public abstract class ModuleLoader
    {
        /// <summary>
        /// Resolves a module specifier to a module id.
        /// </summary>
        /// <param name="specifier"> The module specifier, e.g. "./utils.js". </param>
        /// <param name="referrerId"> The id of the importing module, or the path of the importing
        /// script (see <see cref="ScriptSource.Path"/>), or <c>null</c> for an import by the
        /// host. </param>
        /// <param name="attributes"> The import attributes, e.g. type: "json". </param>
        /// <returns> The module id. </returns>
        /// <remarks> Throw a <see cref="JavaScriptException"/> to make the import fail. </remarks>
        public abstract string Resolve(string specifier, string referrerId, IReadOnlyDictionary<string, string> attributes);

        /// <summary>
        /// Gets the source text of a module.
        /// </summary>
        /// <param name="moduleId"> The module id returned by <see cref="Resolve"/>. </param>
        /// <param name="attributes"> The import attributes.  For a JSON module (type: "json")
        /// the source text is parsed as JSON. </param>
        /// <returns> The source text.  A completed task is used at once; when an incomplete task
        /// completes, loading continues through the event queue of the engine (see
        /// <see cref="ScriptEngine.ExecuteNextEventQueueAction"/>). </returns>
        /// <remarks> Throw (or fail the task with) a <see cref="JavaScriptException"/> to make
        /// the import fail. </remarks>
        public abstract ValueTask<ScriptSource> Load(string moduleId, IReadOnlyDictionary<string, string> attributes);

        /// <summary>
        /// Initializes the object returned by import.meta in a module, for example by adding a
        /// "url" property.  Called the first time the module uses import.meta.
        /// </summary>
        /// <param name="moduleId"> The module id. </param>
        /// <param name="importMeta"> The object (it has no prototype and no properties). </param>
        public virtual void InitializeImportMeta(string moduleId, ObjectInstance importMeta)
        {
        }
    }
}
