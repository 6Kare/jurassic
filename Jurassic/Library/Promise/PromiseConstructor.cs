using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        /// If the task is a <see cref="Task{TResult}"/>, its result is converted as
        /// <see cref="ScriptEngine.SetGlobalValue(string, object)"/> converts values (for example
        /// a long becomes a number and an object that is not an <see cref="ObjectInstance"/>
        /// becomes a <see cref="ClrInstanceWrapper"/>) and resolves the promise.  Otherwise, the
        /// promise is resolved with "undefined" as the value.  The promise is resolved by an event
        /// queue action, see <see cref="ScriptEngine.ExecuteNextEventQueueAction"/>.
        /// </remarks>
        public PromiseInstance FromTask(Task task)
        {
            if (task == null)
                throw new ArgumentNullException(nameof(task));
            return FromTask(task, GetResultGetter(task.GetType()));
        }

        /// <summary>
        /// Creates a new Promise instance from a task.
        /// </summary>
        /// <typeparam name="T"> The type of the result of the task. </typeparam>
        /// <param name="task"> A task to wait on. </param>
        /// <returns> The Promise instance. </returns>
        /// <remarks>
        /// The result of the task is converted as
        /// <see cref="ScriptEngine.SetGlobalValue(string, object)"/> converts values (for example
        /// a long becomes a number and an object that is not an <see cref="ObjectInstance"/>
        /// becomes a <see cref="ClrInstanceWrapper"/>) and resolves the promise.  The promise is
        /// resolved by an event queue action, see
        /// <see cref="ScriptEngine.ExecuteNextEventQueueAction"/>.
        /// </remarks>
        public PromiseInstance FromTask<T>(Task<T> task)
        {
            if (task == null)
                throw new ArgumentNullException(nameof(task));
            return FromTask(task, GetResult<T>);
        }

        // The functions that read the result of a Task<T>, by task type (null for a task without
        // a result).
        private static readonly ConcurrentDictionary<Type, Func<Task, object>> resultGetters = new ConcurrentDictionary<Type, Func<Task, object>>();

        /// <summary>
        /// Returns a function that reads the result of a task of the given type, or <c>null</c>
        /// if the task has no result.
        /// </summary>
        private static Func<Task, object> GetResultGetter(Type taskType)
        {
            return resultGetters.GetOrAdd(taskType, static type =>
            {
                // The task can be of a type derived from Task<T>, as the tasks of async methods are.
                for (; type != null && type != typeof(Task); type = type.BaseType)
                {
                    if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
                    {
                        var resultType = type.GetGenericArguments()[0];

                        // The tasks of async methods without a result are Task<VoidTaskResult>.
                        if (resultType.FullName == "System.Threading.Tasks.VoidTaskResult")
                            return null;
                        return typeof(PromiseConstructor)
                            .GetMethod(nameof(GetResult), BindingFlags.NonPublic | BindingFlags.Static)
                            .MakeGenericMethod(resultType)
                            .CreateDelegate<Func<Task, object>>();
                    }
                }
                return null;
            });
        }

        private static object GetResult<T>(Task task)
        {
            return ((Task<T>)task).Result;
        }

        /// <summary>
        /// Creates a new Promise instance from a task.
        /// </summary>
        /// <param name="task"> A task to wait on. </param>
        /// <param name="getResult"> Reads the result of the task, or <c>null</c> to resolve the
        /// promise with undefined. </param>
        /// <returns> The Promise instance. </returns>
        private PromiseInstance FromTask(Task task, Func<Task, object> getResult)
        {
            // Create a new promise.
            var promise = new PromiseInstance(this.InstancePrototype);

            // Execute some code after the task completes.  The task is pending until the event
            // that resolves the promise is queued (see ScriptEngine.EvaluateAsync).
            Engine.BeginHostTask();
            task.ConfigureAwait(continueOnCapturedContext: false).GetAwaiter().OnCompleted(() =>
            {
                // Enqueue an event which resolves the promise.
                Engine.EnqueueEvent(() =>
                {
                    try
                    {
                        if (getResult != null)
                            promise.Resolve(Engine.ToJavaScriptValue(getResult(task)));
                        else
                        {
                            // Observe the exception of a failed task.
                            if (task.IsFaulted || task.IsCanceled)
                                task.Wait();
                            promise.Resolve(Undefined.Value);
                        }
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
                Engine.EndHostTask();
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
        public PromiseInstance Race(object iterable)
        {
            return (PromiseInstance)PerformCombinator(Engine, this, iterable, CombinatorKind.Race);
        }

        /// <summary>
        /// Returns a promise that is fulfilled with an array of the values of the promises in the
        /// iterable once all of them are fulfilled, or rejected as soon as one of them is rejected.
        /// </summary>
        /// <param name="iterable"> An iterable object such as an Array. </param>
        /// <returns> A new promise. </returns>
        public PromiseInstance All(object iterable)
        {
            return (PromiseInstance)PerformCombinator(Engine, this, iterable, CombinatorKind.All);
        }

        /// <summary>
        /// Returns a promise that is fulfilled, once every promise in the iterable has settled,
        /// with an array of objects that describe the outcome of each promise.
        /// </summary>
        /// <param name="iterable"> An iterable of promises or values. </param>
        /// <returns> A new promise. </returns>
        public PromiseInstance AllSettled(object iterable)
        {
            return (PromiseInstance)PerformCombinator(Engine, this, iterable, CombinatorKind.AllSettled);
        }

        /// <summary>
        /// Returns a promise that is fulfilled with the value of the first promise in the
        /// iterable to fulfil, or rejected with an AggregateError if all of them are rejected.
        /// </summary>
        /// <param name="iterable"> An iterable of promises or values. </param>
        /// <returns> A new promise. </returns>
        public PromiseInstance Any(object iterable)
        {
            return (PromiseInstance)PerformCombinator(Engine, this, iterable, CombinatorKind.Any);
        }

        /// <summary>
        /// Implements Promise.race, with the this value as the constructor.
        /// </summary>
        [JSInternalFunction(Name = "race", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object RaceJS(ScriptEngine engine, object thisObject, object iterable)
        {
            return PerformCombinator(engine, thisObject, iterable, CombinatorKind.Race);
        }

        /// <summary>
        /// Implements Promise.all, with the this value as the constructor.
        /// </summary>
        [JSInternalFunction(Name = "all", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object AllJS(ScriptEngine engine, object thisObject, object iterable)
        {
            return PerformCombinator(engine, thisObject, iterable, CombinatorKind.All);
        }

        /// <summary>
        /// Implements Promise.allSettled, with the this value as the constructor.
        /// </summary>
        [JSInternalFunction(Name = "allSettled", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object AllSettledJS(ScriptEngine engine, object thisObject, object iterable)
        {
            return PerformCombinator(engine, thisObject, iterable, CombinatorKind.AllSettled);
        }

        /// <summary>
        /// Implements Promise.any, with the this value as the constructor.
        /// </summary>
        [JSInternalFunction(Name = "any", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object AnyJS(ScriptEngine engine, object thisObject, object iterable)
        {
            return PerformCombinator(engine, thisObject, iterable, CombinatorKind.Any);
        }

        /// <summary>
        /// Creates a new promise and returns it with its resolve and reject functions.
        /// </summary>
        /// <returns> An object with the properties promise, resolve and reject. </returns>
        public ObjectInstance WithResolvers()
        {
            return (ObjectInstance)WithResolversJS(Engine, this);
        }

        /// <summary>
        /// Implements Promise.withResolvers, with the this value as the constructor.
        /// </summary>
        [JSInternalFunction(Name = "withResolvers", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object WithResolversJS(ScriptEngine engine, object thisObject)
        {
            var promise = CreateCapability(engine, thisObject, out var resolve, out var reject);
            var result = engine.Object.Construct();
            result.DefineProperty("promise", new PropertyDescriptor(promise, PropertyAttributes.FullAccess), throwOnError: true);
            result.DefineProperty("resolve", new PropertyDescriptor(resolve, PropertyAttributes.FullAccess), throwOnError: true);
            result.DefineProperty("reject", new PropertyDescriptor(reject, PropertyAttributes.FullAccess), throwOnError: true);
            return result;
        }

        /// <summary>
        /// Calls a function and returns a promise that is resolved with its result, or rejected
        /// with the exception it throws.
        /// </summary>
        /// <param name="callbackFunction"> The function to call. </param>
        /// <param name="arguments"> The arguments to pass to the function. </param>
        /// <returns> A new promise, or the promise returned by the function if it was created
        /// by this constructor. </returns>
        public PromiseInstance Try(object callbackFunction, params object[] arguments)
        {
            return (PromiseInstance)TryJS(Engine, this, callbackFunction, arguments);
        }

        /// <summary>
        /// Implements Promise.try, with the this value as the constructor.  As in
        /// PromiseResolve(C, x), a promise created by C that the callback returns is returned
        /// as is (ECMA-262 2026: the promise capability is only created when needed).
        /// </summary>
        [JSInternalFunction(Name = "try", Length = 1, Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object TryJS(ScriptEngine engine, object thisObject, object callbackFunction, params object[] arguments)
        {
            if (!(thisObject is ObjectInstance))
                throw new JavaScriptException(ErrorType.TypeError, "Promise.try called on a non-object.");
            object result;
            try
            {
                if (!(callbackFunction is FunctionInstance function))
                    throw new JavaScriptException(ErrorType.TypeError, "The argument of Promise.try is not a function.");
                result = function.CallLateBound(Undefined.Value, arguments);
            }
            catch (JavaScriptException ex) when (engine.CanCatchException(ex))
            {
                var rejected = CreateCapability(engine, thisObject, out _, out var reject);
                reject.Call(Undefined.Value, ex.GetErrorObject(engine));
                return rejected;
            }
            if (result is PromiseInstance resultPromise && resultPromise["constructor"] == thisObject)
                return resultPromise;
            var promise = CreateCapability(engine, thisObject, out var resolve, out _);
            resolve.Call(Undefined.Value, result);
            return promise;
        }

        /// <summary>
        /// Implements NewPromiseCapability(C) for the this value of a Promise static method.  For
        /// %Promise% the promise is created directly.
        /// </summary>
        private static object CreateCapability(ScriptEngine engine, object thisObject, out FunctionInstance resolve, out FunctionInstance reject)
        {
            if (thisObject == engine.Promise)
            {
                var promise = new PromiseInstance(engine.Promise.InstancePrototype);
                resolve = promise.ResolveFunction;
                reject = promise.RejectFunction;
                return promise;
            }
            if (!(thisObject is FunctionInstance constructor))
                throw new JavaScriptException(ErrorType.TypeError, "The this value is not a constructor.");
            return PromiseInstance.NewPromiseCapability(engine, constructor, out resolve, out reject);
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
        /// (PerformPromiseAll, PerformPromiseAllSettled, PerformPromiseAny and PerformPromiseRace),
        /// with the this value as the constructor. The iterator is stepped one value at a time,
        /// so an infinite iterator does not hang if resolving or subscribing to a value throws.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The constructor. </param>
        /// <param name="iterable"> An iterable of promises or values. </param>
        /// <param name="kind"> The function to implement. </param>
        /// <returns> A new promise. </returns>
        private static object PerformCombinator(ScriptEngine engine, object thisObject, object iterable, CombinatorKind kind)
        {
            var promise = CreateCapability(engine, thisObject, out var resolveCapability, out var rejectCapability);
            var constructor = (FunctionInstance)thisObject;
            IteratorRecord iterator = null;
            bool iteratorDone = false;
            var values = new List<object>();
            int remaining = 1;

            // Settles the promise once every element has been fulfilled (all), settled
            // (allSettled) or rejected (any).
            void Finish()
            {
                if (kind == CombinatorKind.Any)
                    rejectCapability.Call(Undefined.Value, engine.AggregateError.Create(values, "All promises were rejected"));
                else
                    resolveCapability.Call(Undefined.Value, engine.Array.New(values.ToArray()));
            }

            try
            {
                if (!(constructor["resolve"] is FunctionInstance resolveFunction))
                    throw new JavaScriptException(ErrorType.TypeError, "Promise resolve is not a function.");
                iterator = IteratorRecord.ForOf(engine, iterable);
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
                        return new ClrStubFunction(engine.FunctionInstancePrototype, "", 1, (e, thisObj, args) =>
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
                    var nextPromise = resolveFunction.CallLateBound(constructor, iterator.Current);
                    FunctionInstance onFulfilled, onRejected;
                    switch (kind)
                    {
                        case CombinatorKind.All:
                            onFulfilled = CreateElementFunction(value => value);
                            onRejected = rejectCapability;
                            break;
                        case CombinatorKind.AllSettled:
                            onFulfilled = CreateElementFunction(value => CreateSettledResult(engine, "fulfilled", "value", value));
                            onRejected = CreateElementFunction(reason => CreateSettledResult(engine, "rejected", "reason", reason));
                            break;
                        case CombinatorKind.Any:
                            onFulfilled = resolveCapability;
                            onRejected = CreateElementFunction(reason => reason);
                            break;
                        default:
                            onFulfilled = resolveCapability;
                            onRejected = rejectCapability;
                            break;
                    }
                    if (kind != CombinatorKind.Race)
                        remaining++;
                    if (!(TypeConverter.ToObject(engine, nextPromise)["then"] is FunctionInstance then))
                        throw new JavaScriptException(ErrorType.TypeError, "The 'then' property is not a function.");
                    then.CallLateBound(nextPromise, onFulfilled, onRejected);
                }

                if (kind != CombinatorKind.Race && --remaining == 0)
                    Finish();
            }
            catch (JavaScriptException ex) when (engine.CanCatchException(ex))
            {
                if (iterator != null && !iteratorDone)
                    iterator.CloseOnThrow();
                rejectCapability.Call(Undefined.Value, ex.GetErrorObject(engine));
            }
            return promise;
        }

        /// <summary>
        /// Creates an element of the array that Promise.allSettled is fulfilled with.
        /// </summary>
        private static ObjectInstance CreateSettledResult(ScriptEngine engine, string status, string valueKey, object value)
        {
            var result = engine.Object.Construct();
            result.DefineProperty("status", new PropertyDescriptor(status, PropertyAttributes.FullAccess), throwOnError: true);
            result.DefineProperty(valueKey, new PropertyDescriptor(value, PropertyAttributes.FullAccess), throwOnError: true);
            return result;
        }
    }
}