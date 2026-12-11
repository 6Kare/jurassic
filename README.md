![Jurassic](https://raw.githubusercontent.com/wiki/paulbartrum/jurassic/logo.png)

[![Build status](https://github.com/6Kare/jurassic/actions/workflows/build.yml/badge.svg)](https://github.com/6Kare/jurassic/actions/workflows/build.yml)

Jurassic is an implementation of the ECMAScript language and runtime for .NET. It compiles
JavaScript into .NET bytecode (CIL) and runs it in your process. It is not an application for
end users: it is a library for .NET programs that need to run JavaScript.

This repository is a fork of [paulbartrum/jurassic](https://github.com/paulbartrum/jurassic)
(last upstream release 3.2.9), published on NuGet as
[AltiKare.Jurassic](https://www.nuget.org/packages/AltiKare.Jurassic/). It brings the engine up
to current ECMAScript, verified with [test262](https://github.com/tc39/test262).

* The package id is `AltiKare.Jurassic`; the assembly and namespaces are still `Jurassic`, so it
  replaces the original `Jurassic` package and cannot be used side by side with it.
* Version 4.x targets .NET 10 only and has no package dependencies.
* See [CHANGELOG.md](https://github.com/6Kare/jurassic/blob/master/CHANGELOG.md) for what changed
  since 3.2.9, including behavior changes that can affect existing hosts.

## Features

* ECMAScript 5 through ECMAScript 2025: classes, arrow functions, destructuring, spread,
  generators, async functions and async generators, BigInt, Proxy and Reflect, typed arrays,
  Map/Set/WeakMap/WeakSet/WeakRef, Iterator helpers, modern RegExp (`d`, `s`, `u`, `v`, `y`
  flags, named groups, lookbehind, property escapes), ES modules with top-level await,
  dynamic `import()` and JSON modules, Annex B (web compatibility) features.
* Some ECMAScript 2026 additions: `Map.prototype.getOrInsert`, `Math.sumPrecise`,
  `Array.fromAsync`, `Uint8Array` base64/hex, `JSON.parse` source text access, `Error.isError`.
* Compiles to CIL with light-weight code generation, so generated code is garbage collected.
* A single .NET assembly, no native code.
* Exposes .NET objects and methods to scripts, and script values to .NET code.

## Standards conformance

test262 (tc39/test262 at
[b0f0d097](https://github.com/tc39/test262/tree/b0f0d0972a66d8d35665c16edba725889faef15b)), runs
passed per edition. "In scope" leaves out tests that need features this engine does not
implement (SharedArrayBuffer, Atomics, proper tail calls) or host hooks the test runner does not
provide (cross-realm tests).

| Edition | In scope: passed / total |
|---|---:|
| ES5 and earlier | 25,746 / 25,746 (100%) |
| ES2015 | 21,848 / 21,848 (100%) |
| ES2016 | 248 / 248 (100%) |
| ES2017 | 1,081 / 1,081 (100%) |
| ES2018 | 9,506 / 9,506 (100%) |
| ES2019 | 259 / 259 (100%) |
| ES2020 | 3,664 / 3,664 (100%) |
| ES2021 | 1,176 / 1,180 (99.7%) |
| ES2022 | 10,605 / 10,605 (100%) |
| ES2023 | 531 / 531 (100%) |
| ES2024 | 1,369 / 1,369 (100%) |
| ES2025 | 1,995 / 1,995 (100%) |
| ES2026 and later | 717 / 1,870 (38%) |
| Annex B | 1,293 / 1,293 (100%) |

Not supported: Intl (ECMA-402), Temporal, SharedArrayBuffer and Atomics, proper tail calls,
ShadowRealm, and stage 3 proposals such as `import defer`, source phase imports and explicit
resource management. The [Kangax ES6 table](https://compat-table.github.io/compat-table/es6/)
passes 677 of 694 tests.

## How do I get it?

Install the [AltiKare.Jurassic NuGet package](https://www.nuget.org/packages/AltiKare.Jurassic/):

    dotnet add package AltiKare.Jurassic

## Usage

The [upstream wiki](https://github.com/paulbartrum/jurassic/wiki) describes the API in detail;
it still applies. A few examples:

```csharp
using Jurassic;
using Jurassic.Library;

var engine = new ScriptEngine();

// Run code and get a value.
engine.Execute("function add(a, b) { return a + b; }");
var sum = engine.Evaluate<int>("add(2, 3)");

// Call .NET code from JavaScript.
engine.SetGlobalFunction("log", new Action<string>(Console.WriteLine));
engine.Execute("log(`sum is ${add(2, 3)}`)");
```

### Promises and async functions

Promise jobs and the event queue run on the thread that uses the engine. `Execute` and
`Evaluate` run pending promise jobs before they return; a host that calls a script function
directly drives the queue itself with `ExecuteNextEventQueueAction`:

```csharp
engine.Execute("async function load(x) { await null; return x * 2; }");
var load = (FunctionInstance)engine.GetGlobalValue("load");
var task = ((PromiseInstance)load.Call(Undefined.Value, 21)).CreateTask();
while (!task.IsCompleted && engine.ExecuteNextEventQueueAction())
{
}
var value = task.Result; // 42
```

`engine.Promise.FromTask(task)` turns a .NET `Task` or `Task<T>` into a promise that scripts
can `await`, and `PromiseInstance.CreateTask()` turns a promise into a `Task`. A `[JSFunction]`
method that returns a task gives script code a promise.

### Asynchronous .NET methods without changing scripts

A host whose .NET methods do I/O usually exposes them as synchronous methods that block on a
task, which holds a thread for every call. `EvaluateAsync` and `ExecuteAsync` let
existing, synchronous-looking scripts wait without holding a thread: give the method an
asynchronous variant, named like it followed by `Async`.

```csharp
public class Files : ObjectInstance
{
    public Files(ScriptEngine engine) : base(engine) { PopulateFunctions(); }

    [JSFunction(Name = "read")]
    public string Read(string path) => ReadAsync(path, default).GetAwaiter().GetResult();

    [JSFunction(Name = "readAsync")]
    public Task<string> ReadAsync(string path, CancellationToken token) // receives engine.CancellationToken
        => File.ReadAllTextAsync(path, token);
}

engine.SetGlobalValue("files", new Files(engine));
var length = await engine.EvaluateAsync("var text = files.read('data.txt'); text.length");
```

A call in the top-level code of the script calls `readAsync` and suspends the script until the
task completes; calls inside functions and callbacks still call `read`. The result is the value
`Evaluate` would return, and errors are thrown at the call, so `try`/`catch` in the script works.
Do not use the engine for anything else until the returned task completes.

### Hosting many scripts

* `CompilationCache`: share one instance between engines (`engine.CompilationCache = cache`) so
  that a source that was run before is not parsed and compiled again. It holds up to 1,024
  scripts by default and drops scripts that have not been used for an hour.
* `ScriptEngine.CancellationToken` stops a running script with an `OperationCanceledException`;
  `RegexTimeout` limits a single regular expression match; `AllocationLimit` stops a script
  that allocates too much with a `ScriptLimitExceededException`. Deep recursion throws a
  RangeError instead of crashing the process.

### Modules

Modules are loaded through a `ModuleLoader` that the host implements: it resolves specifiers to
module ids and returns the source text.

```csharp
class FileModuleLoader : ModuleLoader
{
    public override string Resolve(string specifier, string referrerId,
        IReadOnlyDictionary<string, string> attributes)
        => Path.GetFullPath(specifier, Path.GetDirectoryName(referrerId) ?? Environment.CurrentDirectory);

    public override ValueTask<ScriptSource> Load(string moduleId,
        IReadOnlyDictionary<string, string> attributes)
        => new ValueTask<ScriptSource>(new FileScriptSource(moduleId));
}

engine.ModuleLoader = new FileModuleLoader();
var ns = engine.ImportModuleAndWait("./main.js");
var result = ns.GetExport("result");
```

`ImportModule` and `EvaluateModule` return a promise instead of waiting. `import()` works in
scripts too, and `import x from "./data.json" with { type: "json" }` loads JSON modules.

### Global declarations

Top-level `let`, `const` and `class` declarations are shared by all the scripts an engine runs,
as in the spec, so declaring the same name in two scripts is a SyntaxError. Set
`ScriptEngine.AllowGlobalLexicalRedeclaration = true` to let a later script replace the
binding instead, like a browser console.

## Building and testing

The SDK version is pinned by `global.json` (.NET 10).

    dotnet build Jurassic.sln -c Release
    dotnet test "Unit Tests/Unit Tests.csproj" -c Release

The test suite runner runs test262 (each test in a worker process) and the Kangax ES6 table:

    dotnet run --project "Test Suite Runner" -c Release -- test262 --current [path-prefix...]
    dotnet run --project "Test Suite Runner" -c Release -- kangax

`--current` downloads the pinned tc39/test262 commit once into
`Test Suite Runner/test262/cache/`; without it the runner uses the bundled 2017 snapshot.
`dotnet run --project Benchmarker -c Release` runs the SunSpider benchmark.

## License

MIT, like the original project; see [LICENSE](https://github.com/6Kare/jurassic/blob/master/LICENSE.txt).
