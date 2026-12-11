# Changelog

Changes of the AltiKare.Jurassic fork since the last upstream release, Jurassic 3.2.9.

## 4.0.3 (2026-12-11)

- `PopulateFunctions` finds the [JSFunction] methods, [JSProperty] properties and asynchronous
  variants of a type once and shares their binders (and the methods the binders generate) by
  all the objects of the type, in all engines; each object still gets its own function
  objects. Creating a host object of a type that was populated before is about 15 times
  faster and allocates about 90% less (a type with 14 functions, three of them with
  asynchronous variants, and two properties).

## 4.0.2 (2026-12-11)

### Asynchronous .NET methods

- New `ScriptEngine.EvaluateAsync` and `ExecuteAsync` run a script without blocking
  a thread while .NET methods do I/O, with no change to the script. A `[JSFunction]` function
  has an asynchronous variant when another `[JSFunction]` function returns tasks, takes the
  same parameters and is named like it followed by `Async`, by .NET method name
  (`GetContent`/`GetContentAsync`) or by script name (`getContent`/`getContentAsync`). A call
  in the top-level code of the script (not inside a function or callback) calls the
  asynchronous variant; if its task has not completed, the script is suspended and resumes
  with the result, or the exception is thrown at the call (so `try`/`catch` works). Calls
  inside functions call the synchronous method, as `Evaluate` and `Execute` do, and script
  code can also `await` the asynchronous variant itself in async functions. The result is the
  value `Evaluate` returns. After the top-level code, the event queue is run until no promise
  of a .NET task (and no module load) is pending. `ScriptEngine.CancellationToken` also
  cancels the waits. The engine must not be used for anything else until the returned task
  completes. `Execute` and `Evaluate` are unchanged; the compilation cache keeps the two
  modes apart.
- In a test with 500 scripts running at the same time, each making three calls that wait
  50 ms for I/O, `EvaluateAsync` finished in about 0.3 s with 17 thread-pool threads, where
  `Evaluate` with synchronous methods that block on the same tasks took about 7 s (thread-pool
  starvation), or 0.36 s with 510 threads when the pool's minimum was raised to match. With
  no I/O wait the two take the same time and allocate the same memory.
- A `[JSFunction]` method can return a `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>`;
  script code receives a promise (see `PromiseConstructor.FromTask`).
- A `[JSFunction]` method can have a trailing `CancellationToken` parameter, which receives
  `ScriptEngine.CancellationToken` and is not a script parameter.
- `PromiseConstructor.FromTask` resolves the promise with the result of any `Task<T>`, including
  the tasks of async methods; before, only a `Task<object>` gave its result and other tasks gave
  `undefined`. The new overload `FromTask<T>(Task<T>)` reads the result without reflection.
  The result is converted as `ScriptEngine.SetGlobalValue` converts values: `null` becomes
  `null`, a long or decimal becomes a number, and an object that is not a script object is
  wrapped in a `ClrInstanceWrapper` (which needs `EnableExposedClrTypes`; otherwise the
  promise is rejected with a TypeError).

### Behavior changes

- `FromTask`: the result of a `Task<object>` is now converted as above (before, it was passed
  to script code as it was), and a failed or canceled task without a result now rejects the
  promise (before, the promise was resolved with `undefined`).

## 4.0.1 (2026-12-08)

- `CompilationCache` removes scripts that have not been used for its `SlidingExpiration`
  (one hour by default) in the background, so that a long-running host does not keep the code
  of scripts it no longer runs. The new constructor `CompilationCache(int, TimeSpan)` sets the
  time; `Timeout.InfiniteTimeSpan` keeps scripts until the cache is full, as in 4.0.0.

## 4.0.0 (2026-12-08)

### Platform and package

- Published as `AltiKare.Jurassic`; the assembly and namespaces are still `Jurassic`.
- Targets `net10.0` only. netstandard2.0 support was dropped, which removes the
  `System.Reflection.Emit.Lightweight` dependency; the package has no dependencies.
- SourceLink comes from the .NET SDK; deterministic CI builds and package validation are on.

### Language and library

ECMAScript 5 through ECMAScript 2025 are complete (test262 in scope 100% for every edition but
ES2021, which is at 99.7% because its remaining tests need cross-realm hooks; see the README).

- ES2015: arrow functions, destructuring, rest and spread, default parameters, generators,
  `for-of`, block-level functions, template literal details, full typed array and DataView
  support, subclassing of built-ins, Proxy and Reflect per spec, RegExp `y` and `u` flags.
- ES2016-ES2019: `**`, `Array.prototype.includes`, async functions, `Object.values`/`entries`,
  `Object.getOwnPropertyDescriptors`, string padding, async iteration and async generators,
  `for await`, object rest/spread, `Promise.prototype.finally`, RegExp `s` flag, lookbehind,
  named groups and Unicode property escapes, `Array.prototype.flat`/`flatMap`,
  `Object.fromEntries`, `trimStart`/`trimEnd`, `Symbol.prototype.description`, a stable
  `Array.prototype.sort`.
- ES2020-ES2022: BigInt (with `BigInt64Array`/`BigUint64Array`), optional chaining, nullish
  coalescing, `globalThis`, `Promise.allSettled`, `String.prototype.matchAll`, logical
  assignment, numeric separators, `Promise.any`, `AggregateError`, `replaceAll`, `WeakRef`,
  `FinalizationRegistry`, class fields, private members and static blocks, `.at()`,
  `Object.hasOwn`, Error `cause`, RegExp `d` flag.
- ES2023-ES2025: `findLast`/`findLastIndex`, change-array-by-copy methods, hashbang comments,
  symbols as weak keys, `Object.groupBy`/`Map.groupBy`, `Promise.withResolvers`, resizable
  ArrayBuffers and `transfer`, `isWellFormed`/`toWellFormed`, RegExp `v` flag, Iterator helpers,
  Set methods, `Promise.try`, `RegExp.escape`, RegExp modifiers, duplicate named groups,
  `Float16Array` and `Math.f16round`.
- Modules: `import`/`export` in all forms, top-level await, dynamic `import()`, `import.meta`,
  import attributes and JSON modules, loaded through a host-provided `ModuleLoader`.
- Newer additions: `Map`/`WeakMap` `getOrInsert`/`getOrInsertComputed`, `Math.sumPrecise`,
  `Array.fromAsync`, `Uint8Array` base64 and hex methods, `JSON.parse` source text access and
  `JSON.rawJSON`, `Error.isError`.
- Annex B: HTML-like comments, legacy RegExp static properties, block-level function semantics
  in non-strict code, `__proto__` and the other web compatibility features.
- Identifiers and Unicode property escapes follow Unicode 17.0.
- Many conformance fixes in ES5 behavior (Date on the spec's time value algorithms, binding
  resolution through `with`, evaluation order of assignments, property enumeration order, eval
  and global declaration checks).

### New public API

- Modules: the abstract `ModuleLoader` class (`Resolve`, `Load` returning
  `ValueTask<ScriptSource>`, `InitializeImportMeta`), `ScriptEngine.ModuleLoader`,
  `ImportModule`, `EvaluateModule` (both return a `PromiseInstance`), `ImportModuleAndWait`,
  `EvaluateModuleAndWait`, and `Jurassic.Library.ModuleNamespaceObject` (`ExportNames`,
  `GetExport`).
- `ScriptEngine.AllowGlobalLexicalRedeclaration` (see "Behavior changes").
- `CompilationCache` and `ScriptEngine.CompilationCache`: a thread-safe, size-limited cache of
  the scripts compiled by `Execute` and `Evaluate`, keyed by source text, path and compiler
  options, that any number of engines can share. A host that creates an engine for each script
  and runs the same sources again no longer parses and compiles them every time. Without a
  cache (the default) nothing changes.
- Cancellation and limits: `ScriptEngine.CancellationToken` stops script code (it is polled at
  function entry, at loop iterations and between promise jobs and events, and throws an
  `OperationCanceledException`); `ScriptEngine.RegexTimeout` limits the time of a single
  regular expression match; `ScriptEngine.AllocationLimit` and `ScriptLimitExceededException`
  stop a script that allocates more than a given number of bytes (approximately). None of these
  exceptions can be caught by script code.
- `BigIntValue` (the value of a BigInt), `BigIntConstructor`, `BigIntInstance`,
  `ScriptEngine.BigInt`, `BigInt64Array`, `BigUint64Array` and two `TypedArrayType` values.
- `ScriptEngine.WeakRef`, `FinalizationRegistry`, `Iterator`; `IteratorConstructor`.
- `SetInstance.Union`, `Intersection`, `Difference`, `SymmetricDifference`, `IsSubsetOf`,
  `IsSupersetOf`, `IsDisjointFrom`.
- `RuntimeScope.GetValueStrict`, `ResolveBinding`, `GetBindingValue`, `SetBindingValue`,
  `GetImplicitThis`.
- `TypedArrayInstance.Type` is public; `TypedArrayInstance` and `ArrayBufferInstance` have the
  members of the newer typed array and ArrayBuffer methods.
- From upstream pull requests: CLR overload resolution across the inheritance tree with ranked
  numeric parameter types (#154), methods of generic classes can be called (#153),
  `TypeConverter.ToString` returns `ToString()` for unknown CLR types instead of throwing (#222).

### Behavior changes

These can affect existing hosts and scripts.

- Top-level `let`, `const` and `class` declarations are shared by all the scripts an engine
  runs (one global scope per engine, as in the spec); before, each script's declarations were
  lost when it returned. A script that declares such a name again throws a SyntaxError unless
  `ScriptEngine.AllowGlobalLexicalRedeclaration` is set, in which case the later declaration
  replaces the earlier one.
- Recursion that would exhaust the stack (in script functions, and in recursive built-in code
  such as nested arrays converted to strings, `JSON`, proxy chains, the parser and RegExp
  patterns) throws a `RangeError` that scripts can catch; before, it terminated the process.
  `RecursionDepthLimit` is unchanged.
- Nested functions are compiled to IL when they are first called, not when the script is
  compiled, so scripts whose functions are not all called compile and start faster. Early
  errors are still reported when the script is compiled; only code generation failures that are
  not early errors (none are known) would now surface at the first call.
- `ExecuteNextEventQueueAction` runs pending promise jobs before it takes the next event (and
  returns `true` if it ran any), so a host that calls a script function directly and then
  pumps the queue sees promises and async functions settle.
- `ScriptEngine.Evaluate` returns the spec's completion value: `if`, loops, `switch`, `try` and
  `with` give `undefined` where they returned the value of an earlier statement.
- A built-in function implemented in C# that returns `null` gives `undefined` to scripts.
- Anonymous functions and classes take the name of the binding or property they are assigned
  to (`f = function () {}` gives `f.name === "f"`).
- `Function.prototype.toString` returns the source text.
- `import(...)` in a script returns a promise (it was a SyntaxError); without a
  `ModuleLoader` the promise is rejected with a TypeError.
- RegExp: patterns are translated by a JavaScript-aware parser and invalid patterns are early
  errors; the `source` of an empty pattern is `"(?:)"`; a global `replace` finds all matches
  before calling the replacer; the legacy static properties (`RegExp.$1` etc.) are not
  enumerable.
- `Date.prototype.toString` throws a TypeError for a non-Date `this`; `DateInstance.Value`
  returns local time, or `DateTime.MinValue` for an invalid date or one outside `DateTime`'s
  range.
- `unshift()` without arguments no longer copies inherited elements into the array; `-x ** y`
  without parentheses is a SyntaxError; `Array.prototype` is an array.

### Source and binary compatibility

Most public methods of the built-in classes keep their signatures; where the JavaScript-facing
function had to change, it moved to a new non-public method. The exceptions:

- The array iteration methods (`Every`, `Some`, `ForEach`, `Map`, `Filter`, `Reduce`,
  `ReduceRight`, `IndexOf`, `LastIndexOf`, `Find`, `FindIndex`, `Includes`) take the callback,
  `thisArg` and `fromIndex` as `object` and return indices as `double`; `Reduce`/`ReduceRight`
  take the initial value as `params object[]`. `ArrayInstance.Sort` takes the comparison
  function as `object`. Source compatible for C# callers, binary breaking.
- DataView getters and setters take and return `object` (the `int byteOffset`/`bool
  littleEndian` overloads remain). `TypedArrayInstance.Subarray`, `Entries`, `Keys` and
  `Values` changed signatures.
- `Reflect.Apply`, `Construct` and `Set` take `object` (and `params object[]` for the optional
  arguments); `NumberConstructor.Call`/`Construct` take `object` (the `double` overloads
  remain).
- The prototypes of `Number`, `Boolean` and `String` are `NumberInstance`, `BooleanInstance`
  and `StringInstance`; `BoundFunction` has no `prototype` property.
- `ArrayInstance.Length`'s setter throws a TypeError if `length` is read-only or an element
  cannot be deleted.
- `DateParser` is internal.
- `ScriptEngine` is a partial class (no API change).

### Fixes

- Strict-mode `delete arguments[0]` threw a NullReferenceException (upstream #234).
- `yield` and `await` inside `finally` blocks.
- Many internal errors (NullReferenceException, InvalidProgramException) in edge cases found by
  test262 are now proper JavaScript errors or correct results.

### Not supported

Intl (ECMA-402), Temporal, SharedArrayBuffer and Atomics, proper tail calls, ShadowRealm and
cross-realm features, and stage 3 proposals such as `import defer`, source phase imports and
explicit resource management.
