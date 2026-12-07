using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Jurassic.Library.PromiseInstance;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the built-in javascript Promise object.
    /// </summary>
    public partial class PromiseConstructor : ClrStubFunction
    {
        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new promise constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal PromiseConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "Promise", 1, PromiseInstance.CreatePrototype(Engine, this));
            properties.Add(CreateSpeciesProperty(Engine));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the Promise object is invoked like a function, e.g. var x = Promise().
        /// Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor Promise requires 'new'");
        }

        /// <summary>
        /// Creates a new Promise instance.
        /// </summary>
        /// <param name="executor">The function that the promise executes.</param>
        /// <returns>The Promise instance.</returns>
        [JSConstructorFunction]
        public PromiseInstance Construct(FunctionInstance executor)
        {
            return new PromiseInstance(this.InstancePrototype, executor);
        }

        /// <summary>
        /// Creates a new Promise instance from a task.
        /// </summary>
        /// <param name="task"> A task to wait on. </param>
        /// <returns> The Promise instance. </returns>
        /// <remarks>
        /// If the task is of type Task&lt;object&gt; then the result of the task will be used to
        /// resolve the promise. Otherwise, the promise is resolved with "undefined" as the value.
        /// </remarks>
        public PromiseInstance FromTask(Task task)
        {
            if (task == null)
                throw new ArgumentNullException(nameof(task));

            // Create a new promise.
            var promise = new PromiseInstance(this.InstancePrototype);

            // Execute some code after the task completes.
            task.ConfigureAwait(continueOnCapturedContext: false).GetAwaiter().OnCompleted(() =>
            {
                // Enqueue an event which resolves the promise.
                Engine.EnqueueEvent(() =>
                {
                    try
                    {
                        if (task is Task<object> objectTask)
                            promise.Resolve(objectTask.Result);
                        else
                            promise.Resolve(Undefined.Value);
                    }
                    catch (AggregateException ex)
                    {
                        if (ex.InnerExceptions.Count == 1)
                        {
                            var innerException = ex.InnerExceptions[0];
                            if (innerException is JavaScriptException innerJSException)
                                promise.Reject(innerJSException.GetErrorObject(Engine));
                            else
                                promise.Reject(innerException.Message);
                        }
                        else
                            promise.Reject(ex.Message);
                    }
                    catch (JavaScriptException ex)
                    {
                        promise.Reject(ex.GetErrorObject(Engine));
                    }
                    catch (Exception ex)
                    {
                        promise.Reject(ex.Message);
                    }
                });
            });

            return promise;
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// A reference to the constructor function that is used to create derived objects.
        /// The script-visible get [Symbol.species] accessor returns the this value, whatever it is.
        /// </summary>
        public FunctionInstance Species
        {
            get { return this; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________



        /// <summary>
        /// Returns a Promise that is rejected for the specified reason.
        /// </summary>
        /// <param name="result"> The reason. Can be an Error instance. </param>
        /// <returns></returns>
        public PromiseInstance Reject(object result)
        {
            var promise = new PromiseInstance(this.InstancePrototype);
            promise.Reject(result);
            return promise;
        }

        /// <summary>
        /// Returns either a new promise resolved with the passed argument, or the argument itself
        /// if the argument is a promise produced by this constructor.
        /// </summary>
        /// <param name="value"> Argument to be resolved by this Promise. Can also be a Promise or
        /// a thenable to resolve. </param>
        /// <returns></returns>
        public PromiseInstance Resolve(object value)
        {
            // If the constructor of value === this, then return as is.
            if (value is PromiseInstance promise)
                return promise;

            var result = new PromiseInstance(this.InstancePrototype);
            result.Resolve(value);
            return result;
        }

        /// <summary>
        /// Implements Promise.reject: returns a promise created by the this value (a
        /// constructor) that is rejected for the specified reason.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The constructor. </param>
        /// <param name="result"> The reason. </param>
        /// <returns> The rejected promise. </returns>
        [JSInternalFunction(Name = "reject", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object RejectJS(ScriptEngine engine, object thisObject, object result)
        {
            if (thisObject == engine.Promise)
                return engine.Promise.Reject(result);
            if (!(thisObject is FunctionInstance constructor))
                throw new JavaScriptException(ErrorType.TypeError, "Promise.reject called on a non-object.");
            var promise = PromiseInstance.NewPromiseCapability(engine, constructor, out _, out var rejectFunction);
            rejectFunction.Call(Undefined.Value, result);
            return promise;
        }

        /// <summary>
        /// Implements Promise.resolve: returns the value if it is a promise created by the this
        /// value (a constructor), otherwise a new promise created by it and resolved with the value.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The constructor. </param>
        /// <param name="value"> The value to resolve. </param>
        /// <returns> The resolved promise. </returns>
        [JSInternalFunction(Name = "resolve", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object ResolveJS(ScriptEngine engine, object thisObject, object value)
        {
            if (!(thisObject is FunctionInstance constructor))
                throw new JavaScriptException(ErrorType.TypeError, "Promise.resolve called on a non-object.");
            return PromiseInstance.PromiseResolve(engine, constructor, value);
        }

        /// <summary>
        /// Returns a new promise which is settled in the same way as the first passed promise to
        /// settle. All elements of the passed iterable are resolved to promises.
        /// </summary>
        /// <param name="iterable"> An iterable object such as an Array. </param>
        /// <returns> A new promise. </returns>
        [JSInternalFunction(Name = "race")]
        public PromiseInstance Race(object iterable)
        {
            return PerformCombinator(iterable, CombinatorKind.Race);
        }

        /// <summary>
        /// Returns a promise that is fulfilled with an array of the values of the promises in the
        /// iterable once all of them are fulfilled, or rejected as soon as one of them is rejected.
        /// </summary>
        /// <param name="iterable"> An iterable object such as an Array. </param>
        /// <returns> A new promise. </returns>
        [JSInternalFunction(Name = "all")]
        public PromiseInstance All(object iterable)
        {
            return PerformCombinator(iterable, CombinatorKind.All);
        }

        /// <summary>
        /// Returns a promise that is fulfilled, once every promise in the iterable has settled,
        /// with an array of objects that describe the outcome of each promise.
        /// </summary>
        /// <param name="iterable"> An iterable of promises or values. </param>
        /// <returns> A new promise. </returns>
        [JSInternalFunction(Name = "allSettled")]
        public PromiseInstance AllSettled(object iterable)
        {
            return PerformCombinator(iterable, CombinatorKind.AllSettled);
        }

        /// <summary>
        /// Returns a promise that is fulfilled with the value of the first promise in the
        /// iterable to fulfil, or rejected with an AggregateError if all of them are rejected.
        /// </summary>
        /// <param name="iterable"> An iterable of promises or values. </param>
        /// <returns> A new promise. </returns>
        [JSInternalFunction(Name = "any")]
        public PromiseInstance Any(object iterable)
        {
            return PerformCombinator(iterable, CombinatorKind.Any);
        }

        /// <summary>
        /// Creates a new promise and returns it with its resolve and reject functions.
        /// </summary>
        /// <returns> An object with the properties promise, resolve and reject. </returns>
        [JSInternalFunction(Name = "withResolvers")]
        public ObjectInstance WithResolvers()
        {
            var promise = new PromiseInstance(this.InstancePrototype);
            var result = Engine.Object.Construct();
            result["promise"] = promise;
            result["resolve"] = promise.ResolveFunction;
            result["reject"] = promise.RejectFunction;
            return result;
        }

        /// <summary>
        /// Calls a function and returns a promise that is resolved with its result, or rejected
        /// with the exception it throws.
        /// </summary>
        /// <param name="callbackFunction"> The function to call. </param>
        /// <param name="arguments"> The arguments to pass to the function. </param>
        /// <returns> A new promise. </returns>
        [JSInternalFunction(Name = "try", Length = 1)]
        public PromiseInstance Try(object callbackFunction, params object[] arguments)
        {
            var promise = new PromiseInstance(this.InstancePrototype);
            try
            {
                if (!(callbackFunction is FunctionInstance function))
                    throw new JavaScriptException(ErrorType.TypeError, "The argument of Promise.try is not a function.");
                promise.Resolve(function.CallLateBound(Undefined.Value, arguments));
            }
            catch (JavaScriptException ex)
            {
                promise.Reject(ex.GetErrorObject(Engine));
            }
            return promise;
        }

        /// <summary>
        /// The Promise functions implemented by <see cref="PerformCombinator"/>.
        /// </summary>
        private enum CombinatorKind
        {
            All,
            AllSettled,
            Any,
            Race,
        }

        /// <summary>
        /// Implements Promise.all, Promise.allSettled, Promise.any and Promise.race
        /// (PerformPromiseAll, PerformPromiseAllSettled, PerformPromiseAny and PerformPromiseRace).
        /// The iterator is stepped one value at a time, so an infinite iterator does not hang if
        /// resolving or subscribing to a value throws.
        /// </summary>
        /// <param name="iterable"> An iterable of promises or values. </param>
        /// <param name="kind"> The function to implement. </param>
        /// <returns> A new promise. </returns>
        private PromiseInstance PerformCombinator(object iterable, CombinatorKind kind)
        {
            var promise = new PromiseInstance(this.InstancePrototype);
            IteratorRecord iterator = null;
            bool iteratorDone = false;
            var values = new List<object>();
            int remaining = 1;

            // Settles the promise once every element has been fulfilled (all), settled
            // (allSettled) or rejected (any).
            void Finish()
            {
                if (kind == CombinatorKind.Any)
                    promise.Reject(Engine.AggregateError.Create(values, "All promises were rejected"));
                else
                    promise.Resolve(Engine.Array.New(values.ToArray()));
            }

            try
            {
                if (!(this["resolve"] is FunctionInstance resolveFunction))
                    throw new JavaScriptException(ErrorType.TypeError, "Promise resolve is not a function.");
                iterator = IteratorRecord.ForOf(Engine, iterable);
                while (true)
                {
                    bool hasNext;
                    try
                    {
                        hasNext = iterator.MoveNext();
                    }
                    catch (JavaScriptException)
                    {
                        iteratorDone = true;
                        throw;
                    }
                    if (!hasNext)
                    {
                        iteratorDone = true;
                        break;
                    }

                    // The element functions of one element share these variables.
                    int index = values.Count;
                    bool alreadyCalled = false;
                    FunctionInstance CreateElementFunction(Func<object, object> toValue)
                    {
                        return new ClrStubFunction(Engine.FunctionInstancePrototype, "", 1, (engine, thisObj, args) =>
                        {
                            if (alreadyCalled)
                                return Undefined.Value;
                            alreadyCalled = true;
                            values[index] = toValue(args.Length > 0 ? args[0] : Undefined.Value);
                            if (--remaining == 0)
                                Finish();
                            return Undefined.Value;
                        });
                    }

                    if (kind != CombinatorKind.Race)
                        values.Add(Undefined.Value);
                    var nextPromise = TypeConverter.ToObject(Engine, resolveFunction.CallLateBound(this, iterator.Current));
                    FunctionInstance onFulfilled, onRejected;
                    switch (kind)
                    {
                        case CombinatorKind.All:
                            onFulfilled = CreateElementFunction(value => value);
                            onRejected = promise.RejectFunction;
                            break;
                        case CombinatorKind.AllSettled:
                            onFulfilled = CreateElementFunction(value => CreateSettledResult("fulfilled", "value", value));
                            onRejected = CreateElementFunction(reason => CreateSettledResult("rejected", "reason", reason));
                            break;
                        case CombinatorKind.Any:
                            onFulfilled = promise.ResolveFunction;
                            onRejected = CreateElementFunction(reason => reason);
                            break;
                        default:
                            onFulfilled = promise.ResolveFunction;
                            onRejected = promise.RejectFunction;
                            break;
                    }
                    if (kind != CombinatorKind.Race)
                        remaining++;
                    if (!(nextPromise["then"] is FunctionInstance then))
                        throw new JavaScriptException(ErrorType.TypeError, "The 'then' property is not a function.");
                    then.CallLateBound(nextPromise, onFulfilled, onRejected);
                }
            }
            catch (JavaScriptException ex)
            {
                if (iterator != null && !iteratorDone)
                    iterator.CloseOnThrow();
                promise.Reject(ex.GetErrorObject(Engine));
                return promise;
            }

            if (kind != CombinatorKind.Race && --remaining == 0)
                Finish();
            return promise;
        }

        /// <summary>
        /// Creates an element of the array that Promise.allSettled is fulfilled with.
        /// </summary>
        private ObjectInstance CreateSettledResult(string status, string valueKey, object value)
        {
            var result = Engine.Object.Construct();
            result["status"] = status;
            result[valueKey] = value;
            return result;
        }
    }
}