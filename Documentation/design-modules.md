# Design: ES modules, dynamic `import()` and top-level await (Wave E)

Status: approved 2026-12-07 (decisions D-M1 to D-M3 below); implemented (see "Implementation
notes" at the end).

## Goal

Standards-compliant ECMAScript modules in Jurassic:

- `import` / `export` declarations in all their forms (ES2015, ES2020 `export * as ns`,
  ES2022 string export names, arbitrary module namespace names).
- Module linking and evaluation as in the spec (Cyclic Module Records, Source Text Module
  Records): live bindings, cycles, namespace objects, ambiguous star exports.
- Top-level await (ES2022), with the spec's async module evaluation order.
- Dynamic `import()` (ES2020) in scripts, functions, eval code and modules, and
  `import.meta` (ES2020).
- Import attributes and JSON modules (ES2025): `import x from "./a.json" with { type: "json" }`.
- A host-facing loader API, so an integrator decides how specifiers are resolved and
  where the source text comes from.

Out of scope: the stage 3 proposals `import defer` and source phase imports (`import source`),
`ShadowRealm`, and cross-realm tests.

test262 today: 843 runs of module tests are reported as "not supported", and 1,183 runs in
`language/expressions/dynamic-import` fail. They are what is missing from ES2015 (modules),
ES2020 (dynamic import), ES2022 (top-level await) and ES2025 (import attributes) in scope.

## Compatibility

Nothing changes for existing scripts or for the existing public API: `Execute`, `Evaluate`,
`CompiledScript`, `CompiledEval` and the global scope behave as today. Modules are opt-in: they
are only used through the new API, or by `import()` in a script.
Script text that a host wraps in a function and calls is unaffected. Without a loader,
`import()` rejects with a TypeError.

## Host API (public, proposed)

```csharp
namespace Jurassic
{
    // Implemented by the integrator.
    public abstract class ModuleLoader
    {
        // Resolves a module specifier to a module id, the key of the engine's module map.
        // referrerId is the id of the importing module, or null for a script or the host.
        // Throwing a JavaScriptException fails the import.
        public abstract string Resolve(string specifier, string referrerId,
            IReadOnlyDictionary<string, string> attributes);

        // Returns the source text of a module.  A host that loads synchronously returns a
        // completed ValueTask, which is used at once; an incomplete one is continued through
        // the event queue (HostLoadImportedModule may finish later).  For a JSON module
        // (attribute type: "json") the text is parsed as JSON.
        public abstract ValueTask<ScriptSource> Load(string moduleId,
            IReadOnlyDictionary<string, string> attributes);

        // Optional: fills import.meta for a module (e.g. a "url" property).
        public virtual void InitializeImportMeta(string moduleId, ObjectInstance importMeta) { }
    }

    public partial class ScriptEngine
    {
        public ModuleLoader ModuleLoader { get; set; }

        // Like import(specifier) run by the host: loads, links and evaluates the module and
        // its dependencies; the promise is fulfilled with the namespace object.
        public PromiseInstance ImportModule(string specifier);

        // Evaluates a module whose source the host already has (its id is moduleId); the
        // promise settles when the module (and any top-level await) has finished.
        public PromiseInstance EvaluateModule(ScriptSource source, string moduleId);

        // Blocking helpers: run ImportModule / EvaluateModule, pump the event queue until the
        // promise settles, and return the namespace object (or throw the rejection as a
        // JavaScriptException).
        public ModuleNamespaceObject ImportModuleAndWait(string specifier);
        public ModuleNamespaceObject EvaluateModuleAndWait(ScriptSource source, string moduleId);
    }

    // The [[Namespace]] object of a module: exports as properties (read-only, live).
    public sealed class ModuleNamespaceObject : ObjectInstance { ... }
}
```

Each engine has its own module map (module id + type -> module record), so a module is
loaded and evaluated once per engine. Promise reactions and top-level await settle through the
existing job queue, so the host waits as it does for any promise: pump
`ExecuteNextEventQueueAction()` until the promise is settled (or use
`PromiseInstance.CreateTask()`).

## Engine changes

### Lexer and parser

- A module goal: code is strict, `await` is a keyword at the top level (top-level await),
  HTML-like comments are not allowed, and `import`/`export` declarations are allowed at the
  top level only.
- `ImportDeclaration`: default, namespace (`* as ns`), named (`{ a, b as c, "str" as d }`),
  side-effect only (`import "m"`), with an optional `with { ... }` attributes clause.
- `ExportDeclaration`: `export var/let/const/function/class`, `export default` (expression,
  function, class; anonymous ones are named "default"), `export { a as b }`,
  `export { a } from "m"`, `export * from "m"`, `export * as ns from "m"`.
- Early errors: duplicate exports, exported names that are not declared, duplicate lexical
  names with imports, `export` inside a block, and others covered by test262.
- `ImportCall` (`import(x)`, `import(x, options)`) and `import.meta` (modules only) are new
  expressions.

### Module records (internal)

`SourceTextModuleRecord` holds what the spec's record holds: requested modules (with
attributes), import entries, local / indirect / star export entries, the compiled body, the
environment, and the evaluation state (`[[Status]]`, `[[DFSIndex]]`,
`[[DFSAncestorIndex]]`, `[[CycleRoot]]`, `[[HasTLA]]`, `[[AsyncEvaluation]]`,
`[[PendingAsyncDependencies]]`, the capability). The algorithms (LoadRequestedModules, Link,
InnerModuleLinking, ResolveExport, Evaluate, InnerModuleEvaluation, ExecuteAsyncModule,
AsyncModuleExecutionFulfilled/Rejected) are written after the spec text, with test262 as the
check. A `SyntheticModuleRecord` holds a JSON module (one `default` export).

### Environment and live bindings

The module environment is a `RuntimeScope` of a new scope type (module). Imported names are
indirect bindings: the scope entry points at the binding of the exporting module, so a read
always sees the current value (live), and a read before the exporter initialized it throws a
ReferenceError (TDZ). Writing to an import is a TypeError (it is an immutable binding). The
declarative-scope optimization (IL locals) is off for module scopes, as names can be read
by other modules.

### Namespace objects

`ModuleNamespaceObject` is an exotic object: null prototype, `@@toStringTag` "Module",
not extensible, properties are the export names in code unit order; `[[Get]]` reads the
live binding; `[[DefineOwnProperty]]`, `[[Set]]` and `[[Delete]]` follow the spec.

### Evaluation and top-level await

A module body is compiled like a function body. A body without top-level `await` runs as a
normal method. A body with top-level `await` is compiled as a suspendable function and driven
by the same machinery as async functions (`SuspendableFrame`, `AsyncFunctionDriver`-like
driver), so it settles through the job queue. The spec's async module evaluation order (a
module with TLA does not block its siblings; dependents run when all their async
dependencies have finished) is implemented in the module records.

### Dynamic import and import.meta

`import(x)` evaluates the specifier, calls ToString, and returns a promise; loading,
linking and evaluation are started from a promise job, and any error rejects the promise.
The referrer is the module (or script) that contains the call; for a script it is its
`ScriptSource.Path`. `import.meta` is created on first use and passed to
`ModuleLoader.InitializeImportMeta`.

### test262 runner

Module tests (`flags: [module]`) run as modules with a loader that resolves relative
specifiers against the test file in the pinned archive (fixtures such as
`*_FIXTURE.js`). Async module tests use the existing `$DONE` handling.

## Order of work

1. Parser (module goal, import/export, early errors), module records, linking, static
   import/export, namespace objects, the host API, the runner's module support.
2. Top-level await and the async module evaluation order; dynamic `import()`; `import.meta`.
3. Import attributes and JSON modules.

Each step: unit tests, the related test262 directories, then the full test262, the 2017
suite, Kangax, and the benchmark.

## Decisions

- D-M1: `Load` returns `ValueTask<ScriptSource>`. The spec leaves loading to the host
  (HostLoadImportedModule may finish synchronously or later, through
  FinishLoadingImportedModule); a completed `ValueTask` is used at once, an incomplete one is
  continued through the event queue.
- D-M2: blocking helpers (`ImportModuleAndWait`, `EvaluateModuleAndWait`) besides the
  promise-returning methods.
- D-M3: only the abstract `ModuleLoader` is public; the tests use an internal loader.

## Implementation notes

Where the implementation differs from or adds to the design above:

- Every module body is compiled as a suspendable method (like a generator), whether or not it
  has a top-level `await`. The body runs to an initial suspend point when the module is
  linked (InitializeEnvironment: the environment, the import bindings and the hoisted
  function declarations), and is resumed when it is evaluated: synchronously, or by a driver
  like the async function driver when it awaits. One code path for both cases; a module body
  runs once, so the cost does not matter.
- `EvaluateModule` returns a rejected promise for a syntax error in the source (it does not
  throw), like the other errors of loading, linking and evaluation. A module id that is
  already in the module map is not parsed or evaluated again.
- An exception from the loader that is not a `JavaScriptException` fails the import with a
  TypeError ("Cannot load module 'x': " and the exception's message; the exception is the
  inner exception).
- `import()` in eval code has no referrer (`Resolve` gets a null `referrerId`); in a script it
  is the script's `ScriptSource.Path`.
- Unsupported import attribute keys are a SyntaxError for a static import (an early error)
  and a TypeError for `import()`; a `type` other than `"json"` is a TypeError.
- `ModuleNamespaceObject` is in `Jurassic.Library` and has two members for hosts:
  `ExportNames` (in code unit order) and `GetExport(name)` (the current value, normalized like
  the result of `Evaluate`).
- `AsyncModuleExecutionRejected` rejects the promise of a module before those of its parents,
  as in the current spec text (test262 `top-level-await/rejection-order.js`).
- Not supported (test262 runs still fail): `import defer`, source phase imports
  (`import source`) and the `text`/`bytes` import types (stage 3 proposals).
