using System;
using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an async generator object, returned by calling an async generator function.
    /// Calls to next(), return() and throw() are queued; each returns a promise for an iterator
    /// result, which settles when the body reaches the next yield (or completes).
    /// </summary>
    internal sealed class AsyncGeneratorInstance : ObjectInstance
    {
        private enum AsyncGeneratorState
        {
            SuspendedStart,
            SuspendedYield,
            Executing,
            AwaitingReturn,
            Completed,
        }

        private sealed class Request
        {
            public ResumeMode Mode;
            public object Value;
            public PromiseInstance Promise;
        }

        private AsyncGeneratorState state;
        private readonly Queue<Request> queue = new Queue<Request>();
        private ExecutionContext context;
        private FunctionMethodGenerator.FunctionDelegate body;
        private object[] argumentValues;
        private SuspendableFrame frame;

        // For yield*: the async iterator being delegated to.
        private AsyncIteratorRecord delegateIterator;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new async generator object.  The body has run up to the start of the
        /// function body and is suspended there.
        /// </summary>
        /// <param name="prototype"> The prototype of the async generator object. </param>
        /// <param name="context"> The execution context of the async generator function call. </param>
        /// <param name="body"> The generated method of the async generator function. </param>
        /// <param name="argumentValues"> The arguments passed to the function. </param>
        internal AsyncGeneratorInstance(ObjectInstance prototype, ExecutionContext context,
            FunctionMethodGenerator.FunctionDelegate body, object[] argumentValues)
            : base(prototype)
        {
            this.state = AsyncGeneratorState.SuspendedStart;
            this.context = context;
            this.body = body;
            this.argumentValues = argumentValues;
            this.frame = context.Frame;
        }

        /// <summary>
        /// Creates the async generator prototype object (%AsyncGeneratorPrototype%).
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine)
        {
            var result = ObjectInstance.CreateRawObject(engine.AsyncIteratorPrototype);
            result.InitializeProperties(new List<PropertyNameAndValue>(4)
            {
                new PropertyNameAndValue("next", CreateMethod(engine, "next", ResumeMode.Next), PropertyAttributes.NonEnumerable),
                new PropertyNameAndValue("return", CreateMethod(engine, "return", ResumeMode.Return), PropertyAttributes.NonEnumerable),
                new PropertyNameAndValue("throw", CreateMethod(engine, "throw", ResumeMode.Throw), PropertyAttributes.NonEnumerable),
                new PropertyNameAndValue(Symbol.ToStringTag, "AsyncGenerator", PropertyAttributes.Configurable),
            });
            return result;
        }

        /// <summary>
        /// Creates the next, return or throw method.  Unlike other built-in methods, these return
        /// a rejected promise (rather than throwing) if "this" is not an async generator.
        /// </summary>
        private static FunctionInstance CreateMethod(ScriptEngine engine, string name, ResumeMode mode)
        {
            return new ClrStubFunction(engine.FunctionInstancePrototype, name, 1, (e, thisObj, args) =>
            {
                var value = args.Length >= 1 ? args[0] : Undefined.Value;
                var promise = new PromiseInstance(e.Promise.InstancePrototype);
                if (!(thisObj is AsyncGeneratorInstance generator))
                {
                    promise.Reject(e.TypeError.Construct($"The method '{name}' is not generic."));
                    return promise;
                }
                generator.queue.Enqueue(new Request { Mode = mode, Value = value, Promise = promise });
                generator.ResumeNext();
                return promise;
            });
        }



        //     IMPLEMENTATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Handles the requests in the queue until the body is running (or waiting) or the queue
        /// is empty (AsyncGeneratorResumeNext).
        /// </summary>
        private void ResumeNext()
        {
            while (this.state != AsyncGeneratorState.Executing && this.state != AsyncGeneratorState.AwaitingReturn &&
                this.queue.Count > 0)
            {
                var request = this.queue.Peek();

                // A generator that has not started completes without running its body.
                if (this.state == AsyncGeneratorState.SuspendedStart && request.Mode != ResumeMode.Next)
                    Complete();

                if (this.state == AsyncGeneratorState.Completed)
                {
                    if (request.Mode == ResumeMode.Next)
                        SettleRequest(Undefined.Value, done: true);
                    else if (request.Mode == ResumeMode.Throw)
                        RejectRequest(request.Value);
                    else
                    {
                        // return(value) awaits the value.
                        this.state = AsyncGeneratorState.AwaitingReturn;
                        Await(request.Value,
                            value =>
                            {
                                this.state = AsyncGeneratorState.Completed;
                                SettleRequest(value, done: true);
                                ResumeNext();
                            },
                            reason =>
                            {
                                this.state = AsyncGeneratorState.Completed;
                                RejectRequest(reason);
                                ResumeNext();
                            });
                    }
                    continue;
                }

                // The body is suspended at a yield (or at the start).
                if (this.delegateIterator != null)
                {
                    if (request.Mode == ResumeMode.Return)
                    {
                        // A return completion at a yield* awaits the value first
                        // (AsyncGeneratorUnwrapYieldResumption).
                        this.state = AsyncGeneratorState.Executing;
                        Await(request.Value,
                            value => ResumeDelegate(ResumeMode.Return, value),
                            reason => ResumeDelegate(ResumeMode.Throw, reason));
                    }
                    else
                        ResumeDelegate(request.Mode, request.Value);
                }
                else if (request.Mode == ResumeMode.Return)
                {
                    // A return completion at a yield awaits the value first.
                    this.state = AsyncGeneratorState.Executing;
                    Await(request.Value,
                        value => RunBody(ResumeMode.Return, value),
                        reason => RunBody(ResumeMode.Throw, reason));
                }
                else
                    RunBody(request.Mode, request.Value);
            }
        }

        /// <summary>
        /// Runs the body until it suspends at an await or yield, or completes.
        /// </summary>
        private void RunBody(ResumeMode mode, object value)
        {
            this.state = AsyncGeneratorState.Executing;
            this.frame.Mode = mode;
            this.frame.Value = value;
            this.frame.Resuming = true;
            this.frame.Suspending = false;
            this.frame.Delegating = false;
            this.frame.Awaiting = false;
            object result;
            try
            {
                result = this.body(this.context, this.argumentValues);
            }
            catch (JavaScriptException ex) when (Engine.CanCatchException(ex))
            {
                // An uncaught exception completes the generator and rejects the request.
                Complete();
                RejectRequest(ex.GetErrorObject(Engine));
                ResumeNext();
                return;
            }

            if (!this.frame.Suspending)
            {
                // The body completed.  The value of a return statement has already been awaited
                // (see Parser.ParseReturn).
                Complete();
                SettleRequest(result ?? Undefined.Value, done: true);
                ResumeNext();
                return;
            }

            var suspendValue = this.frame.Value;
            this.frame.Value = null;
            if (this.frame.Delegating)
            {
                // yield*: get the async iterator to delegate to, then get its first result.
                try
                {
                    this.delegateIterator = AsyncIteration.GetAsyncIterator(Engine, suspendValue);
                }
                catch (JavaScriptException ex) when (Engine.CanCatchException(ex))
                {
                    RunBody(ResumeMode.Throw, ex.GetErrorObject(Engine));
                    return;
                }
                ResumeDelegate(ResumeMode.Next, Undefined.Value);
                return;
            }
            if (this.frame.Awaiting)
            {
                // await: resume the body when the value settles.
                Await(suspendValue,
                    awaitedValue => RunBody(ResumeMode.Next, awaitedValue),
                    reason => RunBody(ResumeMode.Throw, reason));
                return;
            }

            // yield: the value is awaited, then the request is fulfilled.  A rejection is thrown
            // at the yield expression.
            Await(suspendValue,
                yieldedValue =>
                {
                    this.state = AsyncGeneratorState.SuspendedYield;
                    SettleRequest(yieldedValue, done: false);
                    ResumeNext();
                },
                reason => RunBody(ResumeMode.Throw, reason));
        }

        /// <summary>
        /// Forwards next(), return() or throw() to the iterator of a yield* expression, and
        /// awaits its result.  When the iterator completes, the body continues.
        /// </summary>
        private void ResumeDelegate(ResumeMode mode, object value)
        {
            this.state = AsyncGeneratorState.Executing;
            var iterator = this.delegateIterator;
            object methodResult;
            try
            {
                if (mode == ResumeMode.Next)
                    methodResult = AsyncIteration.CallMethod(iterator, iterator.NextMethod, "next", value);
                else if (mode == ResumeMode.Throw)
                {
                    var throwMethod = iterator.Iterator["throw"];
                    if (throwMethod == Undefined.Value || throwMethod == Null.Value)
                    {
                        // The iterator cannot handle the exception: close it, then throw a
                        // TypeError in the generator.
                        this.delegateIterator = null;
                        var returnMethod = iterator.Iterator["return"];
                        object closeResult = Undefined.Value;
                        if (returnMethod != Undefined.Value && returnMethod != Null.Value)
                            closeResult = AsyncIteration.CallMethod(iterator, returnMethod, "return", null);
                        var error = Engine.TypeError.Construct("The iterator does not have a 'throw' method.");
                        Await(closeResult,
                            result => RunBody(ResumeMode.Throw, error),
                            reason => RunBody(ResumeMode.Throw, reason));
                        return;
                    }
                    methodResult = AsyncIteration.CallMethod(iterator, throwMethod, "throw", value);
                }
                else
                {
                    var returnMethod = iterator.Iterator["return"];
                    if (returnMethod == Undefined.Value || returnMethod == Null.Value)
                    {
                        // The iterator has no return method: the generator returns.
                        this.delegateIterator = null;
                        Await(value,
                            returnValue => RunBody(ResumeMode.Return, returnValue),
                            reason => RunBody(ResumeMode.Throw, reason));
                        return;
                    }
                    methodResult = AsyncIteration.CallMethod(iterator, returnMethod, "return", value);
                }
            }
            catch (JavaScriptException ex) when (Engine.CanCatchException(ex))
            {
                // Exceptions are thrown at the yield* expression.
                this.delegateIterator = null;
                RunBody(ResumeMode.Throw, ex.GetErrorObject(Engine));
                return;
            }

            Await(methodResult,
                innerResult =>
                {
                    bool done;
                    object innerValue;
                    try
                    {
                        if (!(innerResult is ObjectInstance innerResultObject))
                            throw new JavaScriptException(ErrorType.TypeError, "The iterator result is not an object.");
                        done = TypeConverter.ToBoolean(innerResultObject["done"]);
                        innerValue = innerResultObject["value"];
                    }
                    catch (JavaScriptException ex) when (Engine.CanCatchException(ex))
                    {
                        this.delegateIterator = null;
                        RunBody(ResumeMode.Throw, ex.GetErrorObject(Engine));
                        return;
                    }
                    if (done)
                    {
                        // The iterator is done: the body continues (or returns) with its value.
                        this.delegateIterator = null;
                        RunBody(mode == ResumeMode.Return ? ResumeMode.Return : ResumeMode.Next, innerValue);
                    }
                    else
                    {
                        // Pass the value through to the request.
                        this.state = AsyncGeneratorState.SuspendedYield;
                        SettleRequest(innerValue, done: false);
                        ResumeNext();
                    }
                },
                reason =>
                {
                    this.delegateIterator = null;
                    RunBody(ResumeMode.Throw, reason);
                });
        }

        /// <summary>
        /// Calls one of the callbacks when the given value settles (in a later promise job).
        /// </summary>
        private void Await(object value, Action<object> onFulfilled, Action<object> onRejected)
        {
            // PromiseResolve(%Promise%, value) reads the "constructor" property of a promise.
            PromiseInstance promise;
            try
            {
                promise = (PromiseInstance)PromiseInstance.PromiseResolve(Engine, Engine.Promise, value);
            }
            catch (JavaScriptException ex) when (Engine.CanCatchException(ex))
            {
                onRejected(ex.GetErrorObject(Engine));
                return;
            }
            promise.PerformPromiseThen(
                new ClrStubFunction(Engine.FunctionInstancePrototype, "", 1, (engine, thisObj, args) =>
                {
                    onFulfilled(args.Length >= 1 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                }),
                new ClrStubFunction(Engine.FunctionInstancePrototype, "", 1, (engine, thisObj, args) =>
                {
                    onRejected(args.Length >= 1 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                }));
        }

        /// <summary>
        /// Removes the first request from the queue and fulfills its promise with an iterator
        /// result.
        /// </summary>
        private void SettleRequest(object value, bool done)
        {
            var request = this.queue.Dequeue();
            request.Promise.Resolve(AsyncIteration.CreateIterResult(Engine, value, done));
        }

        /// <summary>
        /// Removes the first request from the queue and rejects its promise.
        /// </summary>
        private void RejectRequest(object reason)
        {
            var request = this.queue.Dequeue();
            request.Promise.Reject(reason);
        }

        /// <summary>
        /// Marks the generator as completed and releases the state it no longer needs.
        /// </summary>
        private void Complete()
        {
            this.state = AsyncGeneratorState.Completed;
            this.context = null;
            this.body = null;
            this.argumentValues = null;
            this.frame = null;
            this.delegateIterator = null;
        }
    }
}
