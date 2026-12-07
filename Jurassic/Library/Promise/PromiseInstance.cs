using System.Collections.Generic;
using System.Threading.Tasks;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an instance of the Promise object.
    /// </summary>
    public partial class PromiseInstance : ObjectInstance
    {
        internal enum PromiseState
        {
            Pending,
            Fulfilled,
            Rejected,
        }

        private enum ReactionType
        {
            Fulfill,
            Reject
        }

        private class Reaction
        {
            public PromiseInstance Promise { get; set; }

            // The resolve and reject functions of a promise capability whose promise is not
            // resolved directly (one created by a subclass constructor).
            public FunctionInstance ResolveFunction { get; set; }

            public FunctionInstance RejectFunction { get; set; }

            public ReactionType Type { get; set; }

            public FunctionInstance Handler { get; set; }
        }

        // Governs how a promise will react to incoming calls to its then() method.
        private PromiseState state = PromiseState.Pending;

        // The value with which the promise has been fulfilled or rejected, if any.  Only
        // meaningful if state is not Pending.
        private object result;

        // 	A list of PromiseReaction records to be processed when/if the promise transitions
        // from the Pending state to any other state.
        private List<Reaction> fulfillReactions;
        private List<Reaction> rejectReactions;

        // The function that will resolve the promise.
        private readonly FunctionInstance resolveFunction;

        // The function that will reject the promise.
        private readonly FunctionInstance rejectFunction;

        // Set when resolveFunction or rejectFunction is called: later calls are ignored, even
        // while the promise is still pending because it follows a thenable.
        private bool alreadyResolved;

        /// <summary>
        /// Creates a new Promise instance.
        /// </summary>
        /// <param name="prototype"></param>
        /// <param name="executor"></param>
        internal PromiseInstance(ObjectInstance prototype, FunctionInstance executor) : this(prototype)
        {
            try
            {
                executor.Call(Undefined.Value, resolveFunction, rejectFunction);
            }
            catch (JavaScriptException ex)
            {
                rejectFunction.Call(Undefined.Value, ex.GetErrorObject(Engine));
            }
        }

        /// <summary>
        /// Creates a new Promise instance.
        /// </summary>
        /// <param name="prototype"></param>
        internal PromiseInstance(ObjectInstance prototype) : base(prototype)
        {
            resolveFunction = new ClrStubFunction(Engine.FunctionInstancePrototype, "", 1,
                (engine, thisObj, args) =>
                {
                    if (this.alreadyResolved)
                        return Undefined.Value;
                    this.alreadyResolved = true;
                    Resolve(args.Length >= 1 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                });
            rejectFunction = new ClrStubFunction(Engine.FunctionInstancePrototype, "", 1,
                (engine, thisObj, args) =>
                {
                    if (this.alreadyResolved)
                        return Undefined.Value;
                    this.alreadyResolved = true;
                    Reject(args.Length >= 1 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                });
        }

        /// <summary>
        /// Resolves the promise with the given value.  If the value is an object with a "then"
        /// function, the returned promise will "follow" that thenable, adopting its eventual
        /// state; otherwise the returned promise will be fulfilled with the value.
        /// </summary>
        /// <param name="value"> The resolved value of the promise, or a promise or thenable to
        /// follow. </param>
        internal void Resolve(object value)
        {
            // Do nothing if the promise has already been resolved.
            if (state != PromiseState.Pending)
                return;

            if (value == this)
            {
                // Reject promise.
                Reject(Engine.TypeError.Construct("A promise cannot be resolved with itself."));
                return;
            }
            else if (value is ObjectInstance thenObject)
            {
                // Try to call a method on the object called "then".
                try
                {
                    if (thenObject.GetPropertyValue("then") is FunctionInstance thenFunction)
                    {
                        Engine.AddPostExecuteStep(() =>
                        {
                            // NewPromiseResolveThenableJob: a new pair of resolving functions,
                            // so that an exception after resolve() or reject() is ignored.
                            bool called = false;
                            var resolveThenable = new ClrStubFunction(Engine.FunctionInstancePrototype, "", 1, (e, t, args) =>
                            {
                                if (!called)
                                {
                                    called = true;
                                    Resolve(args.Length >= 1 ? args[0] : Undefined.Value);
                                }
                                return Undefined.Value;
                            });
                            var rejectThenable = new ClrStubFunction(Engine.FunctionInstancePrototype, "", 1, (e, t, args) =>
                            {
                                if (!called)
                                {
                                    called = true;
                                    Reject(args.Length >= 1 ? args[0] : Undefined.Value);
                                }
                                return Undefined.Value;
                            });
                            try
                            {
                                thenFunction.Call(thenObject, resolveThenable, rejectThenable);
                            }
                            catch (JavaScriptException ex)
                            {
                                if (!called)
                                {
                                    called = true;
                                    Reject(ex.GetErrorObject(Engine));
                                }
                            }
                        });
                        return;
                    }
                    // If 'then' doesn't exist or is not a function, then fulfill normally.
                }
                catch (JavaScriptException ex)
                {
                    // GetPropertyValue threw an exception.
                    Reject(ex.GetErrorObject(Engine));
                    return;
                }
            }

            // Fulfill promise.
            this.state = PromiseState.Fulfilled;
            this.result = value;
            var reactions = this.fulfillReactions;
            if (reactions != null)
            {
                this.fulfillReactions = null;
                foreach (var reaction in reactions)
                    EnqueueJob(reaction);
            }
        }

        /// <summary>
        /// Rejects the promise with the given reason.
        /// </summary>
        /// <param name="reason"> The reason why this promise rejected. Can be an Error instance. </param>
        internal void Reject(object reason)
        {
            // Do nothing if the promise has already been resolved.
            if (state != PromiseState.Pending)
                return;

            this.state = PromiseState.Rejected;
            this.result = reason;
            var reactions = this.rejectReactions;
            if (reactions != null)
            {
                this.rejectReactions = null;
                foreach (var reaction in reactions)
                    EnqueueJob(reaction);
            }
        }

        /// <summary>
        /// Creates the Promise prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, PromiseConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "Promise", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// When the promise is completed, i.e either fulfilled or rejected, the specified callback
        /// function is executed.
        /// </summary>
        /// <param name="onFinally"> A Function called when the Promise is completed.</param>
        /// <returns></returns>
        public PromiseInstance Finally(object onFinally)
        {
            return FinallyJS(Engine, this, onFinally) as PromiseInstance;
        }

        /// <summary>
        /// Implements Promise.prototype.finally: calls the "then" method of the given object
        /// with handlers that call onFinally and then pass on the original value or reason.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The promise (or any object with a "then" method). </param>
        /// <param name="onFinally"> The function to call when the promise is settled. </param>
        /// <returns> The result of calling "then". </returns>
        [JSInternalFunction(Name = "finally", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object FinallyJS(ScriptEngine engine, object thisObject, object onFinally)
        {
            if (!(thisObject is ObjectInstance promise))
                throw new JavaScriptException(ErrorType.TypeError, "Promise.prototype.finally called on a non-object.");
            var constructor = TypeUtilities.GetSpeciesConstructor(promise, engine.Promise);
            object thenFinally, catchFinally;
            if (onFinally is FunctionInstance onFinallyFunction)
            {
                thenFinally = new ClrStubFunction(engine.FunctionInstancePrototype, "", 1, (e, thisObj, args) =>
                {
                    var value = args.Length > 0 ? args[0] : Undefined.Value;
                    var result = onFinallyFunction.Call(Undefined.Value);
                    var resolved = PromiseResolve(e, constructor, result);
                    var valueThunk = new ClrStubFunction(e.FunctionInstancePrototype, "", 0, (e2, t2, a2) => value);
                    return InvokeThen(e, resolved, valueThunk);
                });
                catchFinally = new ClrStubFunction(engine.FunctionInstancePrototype, "", 1, (e, thisObj, args) =>
                {
                    var reason = args.Length > 0 ? args[0] : Undefined.Value;
                    var result = onFinallyFunction.Call(Undefined.Value);
                    var resolved = PromiseResolve(e, constructor, result);
                    var thrower = new ClrStubFunction(e.FunctionInstancePrototype, "", 0, (e2, t2, a2) => throw new JavaScriptException(reason));
                    return InvokeThen(e, resolved, thrower);
                });
            }
            else
            {
                thenFinally = onFinally;
                catchFinally = onFinally;
            }
            return InvokeThen(engine, promise, thenFinally, catchFinally);
        }

        /// <summary>
        /// Calls the "then" method of the given value (Invoke(value, "then", arguments)).
        /// </summary>
        private static object InvokeThen(ScriptEngine engine, object value, params object[] arguments)
        {
            var then = TypeConverter.ToObject(engine, value)["then"];
            if (!(then is FunctionInstance thenFunction))
                throw new JavaScriptException(ErrorType.TypeError, "The 'then' property is not a function.");
            return thenFunction.CallLateBound(value, arguments);
        }

        /// <summary>
        /// Implements PromiseResolve(C, x): returns x if it is a promise created by C, otherwise
        /// a new promise created by C that is resolved with x.
        /// </summary>
        internal static object PromiseResolve(ScriptEngine engine, FunctionInstance constructor, object value)
        {
            if (value is PromiseInstance valuePromise && valuePromise["constructor"] == constructor)
                return valuePromise;
            if (constructor == engine.Promise)
            {
                var result = new PromiseInstance(engine.Promise.InstancePrototype);
                result.Resolve(value);
                return result;
            }
            var promise = NewPromiseCapability(engine, constructor, out var resolveFunction, out _);
            resolveFunction.Call(Undefined.Value, value);
            return promise;
        }

        /// <summary>
        /// Implements NewPromiseCapability(C): constructs a promise using C and returns it along
        /// with its resolve and reject functions.
        /// </summary>
        internal static object NewPromiseCapability(ScriptEngine engine, FunctionInstance constructor, out FunctionInstance resolveFunction, out FunctionInstance rejectFunction)
        {
            object resolve = null, reject = null;
            var executor = new ClrStubFunction(engine.FunctionInstancePrototype, "", 2, (e, thisObj, args) =>
            {
                if ((resolve != null && resolve != Undefined.Value) || (reject != null && reject != Undefined.Value))
                    throw new JavaScriptException(ErrorType.TypeError, "The promise capability executor was already called.");
                resolve = args.Length > 0 ? args[0] : Undefined.Value;
                reject = args.Length > 1 ? args[1] : Undefined.Value;
                return Undefined.Value;
            });
            var promise = constructor.ConstructLateBound(constructor, executor);
            resolveFunction = resolve as FunctionInstance;
            rejectFunction = reject as FunctionInstance;
            if (resolveFunction == null || rejectFunction == null)
                throw new JavaScriptException(ErrorType.TypeError, "The promise constructor did not provide resolve and reject functions.");
            return promise;
        }

        /// <summary>
        /// Returns a Promise and deals with rejected cases only. It behaves the same as calling
        /// Promise.prototype.then(undefined, onRejected).
        /// </summary>
        /// <param name="onRejected"> A Function called when the Promise is rejected. This function
        /// has one argument, the rejection reason. </param>
        /// <returns></returns>
        public PromiseInstance Catch(object onRejected)
        {
            return Then(null, onRejected);
        }

        /// <summary>
        /// Implements Promise.prototype.catch: calls the "then" method of the given object with
        /// undefined and onRejected.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The promise (or any object with a "then" method). </param>
        /// <param name="onRejected"> A Function called when the Promise is rejected. </param>
        /// <returns> The result of calling "then". </returns>
        [JSInternalFunction(Name = "catch", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object CatchJS(ScriptEngine engine, object thisObject, object onRejected)
        {
            return InvokeThen(engine, thisObject, Undefined.Value, onRejected);
        }

        /// <summary>
        /// Returns a Promise. It takes two arguments: callback functions for the success and
        /// failure cases of the Promise.
        /// </summary>
        /// <param name="onFulfilled"> A Function called when the Promise is fulfilled. This
        /// function has one argument, the fulfillment value. </param>
        /// <param name="onRejected"> A Function called when the Promise is rejected. This function
        /// has one argument, the rejection reason. </param>
        /// <returns></returns>
        public PromiseInstance Then(object onFulfilled, object onRejected)
        {
            if (ThenJS(onFulfilled, onRejected) is PromiseInstance result)
                return result;
            throw new JavaScriptException(ErrorType.TypeError, "The promise constructor did not return a promise.");
        }

        /// <summary>
        /// Implements Promise.prototype.then: the result is created by the @@species constructor
        /// of the promise (NewPromiseCapability), which can return any object.
        /// </summary>
        /// <param name="onFulfilled"> A Function called when the Promise is fulfilled. </param>
        /// <param name="onRejected"> A Function called when the Promise is rejected. </param>
        /// <returns> The promise created by the constructor. </returns>
        [JSInternalFunction(Name = "then")]
        internal object ThenJS(object onFulfilled, object onRejected)
        {
            // Get the @@species constructor, if one exists.
            var constructor = TypeUtilities.GetSpeciesConstructor(this, Engine.Promise);
            if (constructor == Engine.Promise)
                return PerformPromiseThen(onFulfilled as FunctionInstance, onRejected as FunctionInstance, new PromiseInstance(Engine.Promise.InstancePrototype));

            var result = NewPromiseCapability(Engine, constructor, out var resolveFunction, out var rejectFunction);
            PerformPromiseThen(onFulfilled as FunctionInstance, onRejected as FunctionInstance, null, resolveFunction, rejectFunction);
            return result;
        }

        internal PromiseInstance PerformPromiseThen(FunctionInstance onFulfilled, FunctionInstance onRejected, PromiseInstance result = null,
            FunctionInstance resolveFunction = null, FunctionInstance rejectFunction = null)
        {
            var fulfilled = new Reaction { Promise = result, ResolveFunction = resolveFunction, RejectFunction = rejectFunction, Type = ReactionType.Fulfill, Handler = onFulfilled };
            var rejected = new Reaction { Promise = result, ResolveFunction = resolveFunction, RejectFunction = rejectFunction, Type = ReactionType.Reject, Handler = onRejected };

            if (state == PromiseState.Pending)
            {
                if (fulfillReactions == null)
                    fulfillReactions = new List<Reaction>(1);
                fulfillReactions.Add(fulfilled);
                if (rejectReactions == null)
                    rejectReactions = new List<Reaction>(1);
                rejectReactions.Add(rejected);
            }
            else if (state == PromiseState.Fulfilled)
            {
                EnqueueJob(fulfilled);
            }
            else if (state == PromiseState.Rejected)
            {
                EnqueueJob(rejected);
            }

            return result;
        }

        private void EnqueueJob(Reaction reaction)
        {
            // If handler is undefined and type is Fulfill, then the handler result should be result.
            // If handler is undefined and type is Reject, then the handler should throw result.
            Engine.AddPostExecuteStep(() =>
            {
                if (reaction.Handler != null)
                {
                    // If a handler has been provided, call it and resolve or reject depending on
                    // the return value.
                    object handlerResult;
                    try
                    {
                        handlerResult = reaction.Handler.Call(Undefined.Value, this.result);
                    }
                    catch (JavaScriptException ex)
                    {
                        RejectReaction(reaction, ex.GetErrorObject(Engine));
                        return;
                    }
                    ResolveReaction(reaction, handlerResult ?? Undefined.Value);
                }
                else if (reaction.Type == ReactionType.Fulfill)
                {
                    // The default onFulfilled action is to resolve with the passed-in value.
                    ResolveReaction(reaction, this.result ?? Undefined.Value);
                }
                else
                {
                    // The default onRejected action is to reject with the passed-in value.
                    RejectReaction(reaction, this.result);
                }
            });
        }

        /// <summary>
        /// Resolves the promise (capability) of a reaction, if it has one.
        /// </summary>
        private static void ResolveReaction(Reaction reaction, object value)
        {
            if (reaction.Promise != null)
                reaction.Promise.Resolve(value);
            else
                reaction.ResolveFunction?.Call(Undefined.Value, value);
        }

        /// <summary>
        /// Rejects the promise (capability) of a reaction, if it has one.
        /// </summary>
        private static void RejectReaction(Reaction reaction, object reason)
        {
            if (reaction.Promise != null)
                reaction.Promise.Reject(reason);
            else
                reaction.RejectFunction?.Call(Undefined.Value, reason);
        }

        /// <summary>
        /// Creates a task that completes when this promise completes.
        /// </summary>
        /// <returns>The task that completes when this promise completes.</returns>
        public Task<object> CreateTask()
        {
            if (state == PromiseState.Fulfilled)
            {
                return Task.FromResult(result);
            }
            else if (state == PromiseState.Rejected)
            {
                throw new JavaScriptException(result);
            }

            // These callbacks shouldn't deadlock on this.sync as they will not immediately fire
            // (they are added to a queue and will execute after the current Evaluate/Execute).
            var tcs = new TaskCompletionSource<object>();
            Then(new ClrStubFunction(Engine.Function.InstancePrototype, (engine, ths, arg) =>
            {
                var result = arg.Length == 0 ? Undefined.Value : arg[0];
                tcs.SetResult(result);
                return Undefined.Value;
            }),
                new ClrStubFunction(Engine.Function.InstancePrototype, (engine, ths, arg) =>
                {
                    var result = arg.Length == 0 ? Undefined.Value : arg[0];
                    tcs.SetException(new JavaScriptException(result));
                    return Undefined.Value;
                }));
            return tcs.Task;
        }


        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the promise status. Used by debugger decoration only.
        /// </summary>
        internal PromiseState State
        {
            get { return this.state; }
        }

        /// <summary>
        /// Gets the promise result. Used by debugger decoration only.
        /// </summary>
        internal object Result
        {
            get { return this.result; }
        }

        /// <summary>
        /// Gets a function that will resolve the promise.
        /// </summary>
        internal FunctionInstance ResolveFunction
        {
            get { return this.resolveFunction; }
        }

        /// <summary>
        /// Gets a function that will reject the promise.
        /// </summary>
        internal FunctionInstance RejectFunction
        {
            get { return this.rejectFunction; }
        }
    }
}