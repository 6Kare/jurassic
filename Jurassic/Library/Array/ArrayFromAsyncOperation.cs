using System;

namespace Jurassic.Library
{
    /// <summary>
    /// Implements Array.fromAsync(): the steps of its async closure, resumed by promise
    /// reactions after each Await.
    /// </summary>
    internal sealed class ArrayFromAsyncOperation
    {
        private readonly ScriptEngine engine;
        private readonly object constructor;
        private readonly object items;
        private readonly object mapFunction;
        private readonly object thisArg;
        private readonly PromiseInstance promise;
        private FunctionInstance mapper;
        private AsyncIteratorRecord iterator;
        private ObjectInstance arrayLike;
        private double length;
        private ObjectInstance result;
        private double index;

        private ArrayFromAsyncOperation(ScriptEngine engine, object constructor, object items, object mapFunction, object thisArg)
        {
            this.engine = engine;
            this.constructor = constructor;
            this.items = items;
            this.mapFunction = mapFunction;
            this.thisArg = thisArg;
            this.promise = new PromiseInstance(engine.Promise.InstancePrototype);
        }

        /// <summary>
        /// Starts Array.fromAsync(): runs its steps up to the first Await.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="constructor"> The this value. </param>
        /// <param name="items"> The async iterable, iterable or array-like object. </param>
        /// <param name="mapFunction"> The map function, or undefined. </param>
        /// <param name="thisArg"> The this value for the map function. </param>
        /// <returns> A promise for the new array. </returns>
        public static PromiseInstance Start(ScriptEngine engine, object constructor, object items, object mapFunction, object thisArg)
        {
            var operation = new ArrayFromAsyncOperation(engine, constructor, items, mapFunction, thisArg);
            operation.Run(operation.Begin);
            return operation.promise;
        }

        private void Begin()
        {
            if (this.mapFunction != Undefined.Value)
            {
                this.mapper = this.mapFunction as FunctionInstance;
                if (this.mapper == null)
                    throw new JavaScriptException(ErrorType.TypeError, "Array.fromAsync: the map function is not callable.");
            }

            // GetMethod(asyncItems, @@asyncIterator), then GetMethod(asyncItems, @@iterator).
            var obj = TypeConverter.ToObject(this.engine, this.items);
            bool isSync = false;
            var method = GetMethod(obj, Symbol.AsyncIterator);
            if (method == null)
            {
                method = GetMethod(obj, Symbol.Iterator);
                isSync = true;
            }

            if (method != null)
            {
                if (!(method.CallLateBound(this.items) is ObjectInstance iteratorObject))
                    throw new JavaScriptException(ErrorType.TypeError, "Array.fromAsync: invalid iterator.");
                this.iterator = new AsyncIteratorRecord { Iterator = iteratorObject, NextMethod = iteratorObject["next"], IsSync = isSync };
                this.result = ArrayConstructor.Create(this.engine, this.constructor, null);
                IteratorStep();
            }
            else
            {
                this.arrayLike = obj;
                this.length = ArrayInstance.GetLengthOfArrayLike(obj);
                this.result = ArrayConstructor.Create(this.engine, this.constructor, this.length);
                ArrayLikeStep();
            }
        }

        private FunctionInstance GetMethod(ObjectInstance obj, Symbol symbol)
        {
            var method = obj.GetPropertyValue(symbol, this.items);
            if (method == null || method == Undefined.Value || method == Null.Value)
                return null;
            if (!(method is FunctionInstance function))
                throw new JavaScriptException(ErrorType.TypeError, $"Array.fromAsync: {symbol} is not a function.");
            return function;
        }

        // The iterable path.

        private void IteratorStep()
        {
            if (this.index >= 9007199254740991)
            {
                CloseAndReject(new JavaScriptException(ErrorType.TypeError, "Array.fromAsync: too many elements.").GetErrorObject(this.engine));
                return;
            }
            Await(AsyncIteration.Next(this.iterator), OnIteratorResult, this.promise.Reject);
        }

        private void OnIteratorResult(object iteratorResult)
        {
            if (AsyncIteration.IsDone(iteratorResult))
            {
                this.result.SetPropertyValue("length", this.index, this.result, throwOnError: true);
                this.promise.Resolve(this.result);
                return;
            }
            var value = AsyncIteration.GetValue(iteratorResult);
            if (this.mapper == null)
            {
                AddIteratorValue(value);
                return;
            }
            try
            {
                var mapped = this.mapper.CallLateBound(this.thisArg, value, this.index);
                Await(mapped, AddIteratorValue, CloseAndReject);
            }
            catch (JavaScriptException ex) when (this.engine.CanCatchException(ex))
            {
                CloseAndReject(ex.GetErrorObject(this.engine));
            }
        }

        private void AddIteratorValue(object value)
        {
            try
            {
                ArrayInstance.CreateDataPropertyOrThrow(this.result, this.index, value);
            }
            catch (JavaScriptException ex) when (this.engine.CanCatchException(ex))
            {
                CloseAndReject(ex.GetErrorObject(this.engine));
                return;
            }
            this.index++;
            IteratorStep();
        }

        /// <summary>
        /// Closes the iterator because of an error (AsyncIteratorClose with a throw completion),
        /// then rejects the promise with the error.
        /// </summary>
        private void CloseAndReject(object error)
        {
            var pending = AsyncIteration.ReturnOnThrow(this.iterator) as PromiseInstance;
            if (pending == null)
            {
                this.promise.Reject(error);
                return;
            }
            var reject = Stub(_ => this.promise.Reject(error));
            pending.PerformPromiseThen(reject, reject);
        }

        // The array-like path.

        private void ArrayLikeStep()
        {
            if (this.index >= this.length)
            {
                this.result.SetPropertyValue("length", this.length, this.result, throwOnError: true);
                this.promise.Resolve(this.result);
                return;
            }
            var value = ArrayInstance.GetElement(this.arrayLike, this.index);
            Await(value, OnArrayLikeValue, this.promise.Reject);
        }

        private void OnArrayLikeValue(object value)
        {
            if (this.mapper == null)
            {
                AddArrayLikeValue(value);
                return;
            }
            var mapped = this.mapper.CallLateBound(this.thisArg, value, this.index);
            Await(mapped, AddArrayLikeValue, this.promise.Reject);
        }

        private void AddArrayLikeValue(object value)
        {
            ArrayInstance.CreateDataPropertyOrThrow(this.result, this.index, value);
            this.index++;
            ArrayLikeStep();
        }

        // Helpers.

        /// <summary>
        /// Awaits a value: continues with one of the given steps once it settles.
        /// </summary>
        private void Await(object value, Action<object> onFulfilled, Action<object> onRejected)
        {
            var awaited = (PromiseInstance)PromiseInstance.PromiseResolve(this.engine, this.engine.Promise, value);
            awaited.PerformPromiseThen(Stub(onFulfilled), Stub(onRejected));
        }

        /// <summary>
        /// Creates a promise reaction that runs a step, rejecting the promise if it throws.
        /// </summary>
        private FunctionInstance Stub(Action<object> step)
        {
            return new ClrStubFunction(this.engine.FunctionInstancePrototype, "", 1, (e, thisObj, args) =>
            {
                Run(() => step(args.Length >= 1 ? args[0] : Undefined.Value));
                return Undefined.Value;
            });
        }

        /// <summary>
        /// Runs a step, rejecting the promise if it throws.
        /// </summary>
        private void Run(Action step)
        {
            try
            {
                step();
            }
            catch (JavaScriptException ex) when (this.engine.CanCatchException(ex))
            {
                this.promise.Reject(ex.GetErrorObject(this.engine));
            }
        }
    }
}
