# Design: suspendable functions (generators, async functions, async generators)

Status: approved 2026-12-06 (option A). Arrow functions and generators are implemented; see
"Implementation notes" at the end for where the implementation differs from the proposal.

## Goal

One mechanism that lets a compiled JavaScript function stop in the middle of its body and
continue later, used by:

- generator functions (`function*`, `yield`, `yield*`) and generator methods;
- async functions (`async function`, `await`), async methods and, after arrow functions, async
  arrows;
- async generators (`async function*`) and `for await ... of`.

Async functions must settle through the existing event queue, so that a host loop
(`ExecuteNextEventQueueAction` until the returned `PromiseInstance` completes) keeps working
unchanged, and `Promise.FromTask` results can be
awaited.

## What the current engine gives us

- Each JS function is compiled to one `DynamicMethod` with the signature
  `object FunctionDelegate(ExecutionContext context, object[] arguments)`
  (`FunctionMethodGenerator.GenerateCode`).
- JS variables live in heap `RuntimeScope` objects (a dictionary per scope), except when
  `OptimizationInfo.OptimizeDeclarativeScopes` is on (no `eval`, no `arguments`, no nested
  functions): then they become IL locals (`Scope.GenerateScopeCreation`).
- Besides variables, the IL uses locals for scope references, the return value, loop and
  iterator temporaries, switch values, and cached property references.
- `try/catch/finally` maps to IL exception blocks. `break`/`continue`/`return` out of a
  `finally` use `LongJumpException` (`TryCatchFinallyStatement`, `OptimizationInfo.EmitLongJump`).
- `DynamicILGenerator` already tracks the evaluation stack (`operands`) for verification.
- Promise reactions are queued with `ScriptEngine.EnqueueEvent` (`PromiseInstance.EnqueueJob`);
  `Promise.FromTask` enqueues the settlement from the task's thread (the queue is a
  `ConcurrentQueue`), so all script code runs on the host's thread.
- The parser knows the `yield` keyword but has no generator, async or arrow support.

## Options

### A. Compiler-generated state machine in IL (recommended)

The suspendable function is compiled as a resumable method, as the C# compiler does for
iterators and async methods, but inside the existing single `DynamicMethod`:

1. A frame object (`SuspendableFrame`, held by the generator/async object and passed through
   the `ExecutionContext`) stores the resume point, the saved IL locals and the resume input
   (value sent by `next(v)`, the awaited result, or a thrown/return completion).
2. At method entry: if the resume point is not 0, restore the IL locals from the frame and
   `switch` to the label of that resume point.
3. A `yield`/`await` point: save the IL locals into the frame, store the resume point, return a
   "suspended" marker with the yielded or awaited value. After the label: read the resume input;
   on a throw completion throw it, on a return completion run `finally` blocks and return.
4. IL cannot branch into a protected region, so the entry `switch` jumps to the start of the
   outermost `try` containing the resume point, and each `try` begins with its own `switch` for
   the resume points inside it (nested as deep as the `try` statements).
5. Suspending must not run `finally` blocks: each `finally` that contains a resume point is
   guarded by a "suspending" flag.
6. The evaluation stack must be empty at a resume point. An AST pass before code generation
   rewrites expressions that contain `yield`/`await` so that operands evaluated before the
   suspension are stored in hidden temporaries (e.g. `f(a(), await b)` becomes
   `t1 = f; t2 = a(); t3 = await b; t1(t2, t3)` with the same `this` and evaluation order).
   Statement-level `await`/`yield` (the common case) needs no rewrite.

Pros: normal functions are untouched (zero cost); suspendable code keeps the existing code
generation, `RuntimeScope`s and stack traces; no threads; fast resume. Cons: the most complex
option: try/finally resumption, the spilling pass and the interaction with `LongJumpException`
need careful work and tests. Both IL generators (`DynamicILGenerator` and the
`ReflectionEmitILGenerator` used with `EnableDebugging`) must support it.

### B. Thread or fiber per suspended call (rejected)

Run the body on its own thread and block it at each `yield`/`await`. Little compiler work, but:
a blocked thread per pending generator or async call on a server; continuations on other threads
break a host's thread-bound state (e.g. a culture set per thread); generators
that are never finished leak threads; context switches make every `yield` expensive. .NET has
no fibers.

### C. AST desugaring, regenerator style (fallback)

Rewrite the function body into a JS-level loop over a `switch (context.next)`, with all locals
moved to the scope and `try` statements turned into runtime tables (as Babel's regenerator does).
Reuses the code generator without IL changes, but every expression with a suspension must be
"exploded", performance and stack traces are worse, and the transform is large. Keep as a
fallback if A turns out too risky.

### D. Separate interpreter for suspendable functions (rejected)

A second execution engine to maintain; slow; diverging semantics.

## Proposed design (option A)

### Parser and AST

- Parse `function*`, generator methods (`*name() {}`), `yield`, `yield expr`, `yield* expr`;
  `async function`, async methods, `await expr`; later `async` arrows and `async function*`.
- Context flags in the parser: `yield` is an identifier outside generators in non-strict code,
  `await` is an identifier outside async functions (and in scripts), with the early errors
  test262 checks (e.g. `yield` in parameters, `await` in async parameters).
- `FunctionExpression`/`FunctionMethodGenerator` get a `FunctionKind`
  (`Normal`, `Generator`, `Async`, `AsyncGenerator`, later `Arrow`/`AsyncArrow`).
- New expressions: `YieldExpression` (with a delegate flag for `yield*`), `AwaitExpression`.

### Code generation

- Only functions whose kind is not `Normal` use the resumable code path.
- First version: disable `OptimizeDeclarativeScopes` in suspendable functions, so JS variables
  stay in `RuntimeScope`s and the frame only saves IL temporaries. Saving is generic (all
  declared IL locals), so the optimization can be turned back on later.
- `yield*` and `for await` are lowered to loops over the iterator protocol that contain
  ordinary resume points.

### Runtime

- `GeneratorInstance` with `%GeneratorPrototype%` (`next`, `return`, `throw`,
  `@@toStringTag`), `GeneratorFunction` constructor and prototype chain, states
  suspendedStart / suspendedYield / executing / completed (re-entry throws `TypeError`).
- Async functions: the call creates a `PromiseInstance`, runs the body synchronously until the
  first `await`, then each `await v` does `PromiseResolve(v)` plus `then(resume, resumeThrow)`;
  resumption runs as an event-queue job. A return resolves the promise, an uncaught exception
  rejects it.
- Async generators: a request queue (`next`/`return`/`throw` each return a promise), plus the
  async-from-sync iterator for `for await` over sync iterables.

### Order of work (each its own commit with unit tests and a test262 subset)

1. Arrow functions (prerequisite for async arrows; lexical `this`, `arguments`, `super`,
   `new.target`).
2. Generators: parser, resumable code generation, `GeneratorInstance`, `yield*`.
3. Async functions and async methods on top of the same machinery; then async arrows.
4. Async generators and `for await`.

### Tests

- Unit tests per feature, including try/catch/finally around `yield`/`await`, `return()` and
  `throw()` on suspended generators, `await` inside loops, nested functions and closures.
- test262 directories: `language/statements/generators`, `language/expressions/generators`,
  `language/expressions/yield`, `built-ins/GeneratorPrototype`, `built-ins/GeneratorFunction`,
  `language/statements/async-function`, `language/expressions/async-function`,
  `language/expressions/await`, `built-ins/AsyncFunction`, async generator and `for-await-of`
  directories. Generators alone are about 6,600 failing runs in the baseline, async about 3,600.
- A host-style test: an async function that awaits `Promise.FromTask(...)`, driven by
  `ExecuteNextEventQueueAction` until the returned promise completes.
- Benchmarker: no change expected (no suspendable code in SunSpider); checked anyway.

## Open questions

1. Option A (IL state machine) vs. C (AST desugaring): A is recommended.
2. Arrow functions first (recommended, small and needed for async arrows), or generators first.
3. First version without the declarative-scope optimization in suspendable functions
   (recommended; simpler, slower only for these functions).

## Implementation notes (generators)

- Code generation: `SuspendableCodeGen` (`Compiler/Emit`), used from `FunctionMethodGenerator`,
  `TryCatchFinallyStatement` and `YieldExpression`. The frame is `SuspendableFrame`
  (`ExecutionContext.Frame`); the runtime object is `GeneratorInstance`.
- No AST spilling pass: generator functions are always compiled with `VerifyingILGenerator`,
  which tracks the exact type of each value on the evaluation stack. At a suspend point the
  values on the stack are moved into new IL locals, which are saved with all other locals, and
  pushed back after resuming. Evaluation order is unchanged.
- Locals are saved and restored by two shared blocks emitted after the end of the body (all
  locals are known by then); a suspend point jumps (or leaves) to the save block.
- A catch block that contains `yield` runs after the try/catch block (the exception is stored in
  a local), because IL cannot resume inside a handler. A finally block that contains `yield`
  or `await` is rewritten the same way: the try (and catch) blocks run inside a catch-all
  exception block, the finally block runs after it, and the completion is routed explicitly.
  A throw is stored in a local and rethrown after the finally block; `break`, `continue` and
  `return` out of the try block record a jump index (through the long jump callback) and are
  dispatched after the finally block. A completion from the finally block itself replaces the
  stored one.
- `yield*` is not lowered to a loop in IL: the body suspends once with the iterable, and
  `GeneratorInstance` forwards `next`/`throw`/`return` to the inner iterator, resuming the body
  when the inner iterator completes. Exceptions from the inner iterator are thrown into the body
  at the `yield*`.
- Calling a generator function runs the generated method up to an implicit suspend point after
  parameter binding and hoisted declarations, so parameter errors are thrown by the call.

## Implementation notes (async functions)

- An async function is compiled like a generator (`FunctionMethodGenerator.IsAsync`; async
  arrows are arrow functions with `IsAsync`), but without the initial suspend point: the call
  runs the body until the first `await`, and errors in the parameters reject the promise.
- `await` is a prefix operator (`AwaitExpression`, unary precedence) recognized only in async
  function bodies; elsewhere `await` and `async` are identifiers. A catch block that contains
  `await` is lowered like one that contains `yield`.
- `AsyncFunctionDriver` (`Library/Function`) owns the frame and the result promise. When the body
  suspends, it resolves the awaited value with `Promise.resolve` and attaches two reactions
  (`PerformPromiseThen`) that resume the body with a normal or throw completion. Promise
  reactions run as post-execute steps (the job queue), which `Evaluate`, `Execute` and
  `ExecuteNextEventQueueAction` drain; `ExecuteNextEventQueueAction` runs pending jobs before
  taking the next event, so a host that calls a script function directly and then pumps the
  event queue sees the promise settle.

## Implementation notes (async generators and for await)

- An async generator is compiled like a generator (initial suspend point after parameter
  binding) and can suspend at both `yield` and `await`; `SuspendableFrame.Awaiting` tells them
  apart. `AsyncGeneratorInstance` keeps the queue of `next`/`return`/`throw` requests
  (AsyncGeneratorResumeNext): each request returns a promise, settled when the body reaches the
  next `yield`, completes or throws. Yielded values, return values and `return(value)` arguments
  are awaited; a rejected yield operand is thrown at the `yield`.
- `yield*` in an async generator is forwarded in C# like in sync generators, awaiting each
  result of the inner async iterator (sync iterables are adapted by awaiting their values).
- `for await` (`ForOfStatement.IsAwait`) gets the iterator with `AsyncIteration.GetAsyncIterator`
  (`[Symbol.asyncIterator]`, else the sync iterator), and awaits the result of each `next()` at a
  suspend point inside the loop.
