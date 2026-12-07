using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// An iterator used by a <c>for await</c> statement: either an async iterator, or a sync
    /// iterator whose results are awaited (CreateAsyncFromSyncIterator).
    /// </summary>
    internal sealed class AsyncIteratorRecord
    {
        /// <summary>
        /// The iterator object.
        /// </summary>
        public ObjectInstance Iterator;

        /// <summary>
        /// The iterator's next() method.
        /// </summary>
        public object NextMethod;

        /// <summary>
        /// <c>true</c> if the iterator is a sync iterator.
        /// </summary>
        public bool IsSync;
    }

    /// <summary>
    /// Helper methods for async iteration, called by the code generated for <c>for await</c>.
    /// </summary>
    internal static class AsyncIteration
    {
        /// <summary>
        /// Gets the async iterator of an object (GetIterator with hint async): the result of its
        /// [Symbol.asyncIterator] method, or else its sync iterator.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="iterable"> The object to iterate over. </param>
        /// <returns> The iterator. </returns>
        public static AsyncIteratorRecord GetAsyncIterator(ScriptEngine engine, object iterable)
        {
            var obj = TypeConverter.ToObject(engine, iterable);
            var method = obj[Symbol.AsyncIterator];
            bool isSync = false;
            if (method == Undefined.Value || method == Null.Value)
            {
                method = obj[Symbol.Iterator];
                isSync = true;
            }
            if (!(method is FunctionInstance function))
                throw new JavaScriptException(ErrorType.TypeError, "The object is not async iterable.");
            if (!(function.Call(obj) is ObjectInstance iterator))
                throw new JavaScriptException(ErrorType.TypeError, "Invalid iterator.");
            return new AsyncIteratorRecord { Iterator = iterator, NextMethod = iterator["next"], IsSync = isSync };
        }

        /// <summary>
        /// Calls the next() method of the iterator.  For a sync iterator, returns a promise for
        /// the iterator result with its value awaited.
        /// </summary>
        /// <param name="record"> The iterator. </param>
        /// <returns> The value to await, which settles to the iterator result. </returns>
        public static object Next(AsyncIteratorRecord record)
        {
            return CallMethod(record, record.NextMethod, "next", null);
        }

        /// <summary>
        /// Calls a method (next, throw or return) of the iterator.  For a sync iterator, returns
        /// a promise for the iterator result with its value awaited.
        /// </summary>
        /// <param name="record"> The iterator. </param>
        /// <param name="method"> The method to call. </param>
        /// <param name="name"> The name of the method, for error messages. </param>
        /// <param name="argument"> The argument to pass, or <c>null</c> to pass none. </param>
        /// <returns> The value to await, which settles to the iterator result. </returns>
        internal static object CallMethod(AsyncIteratorRecord record, object method, string name, object argument)
        {
            if (!record.IsSync)
            {
                if (!(method is FunctionInstance function))
                    throw new JavaScriptException(ErrorType.TypeError, $"The iterator's '{name}' property is not a function.");
                return argument == null ? function.Call(record.Iterator) : function.Call(record.Iterator, argument);
            }

            // A sync iterator (CreateAsyncFromSyncIterator): errors reject the returned promise,
            // and the value is awaited (AsyncFromSyncIteratorContinuation).  If the value is a
            // rejected promise, the sync iterator is closed, except for return().
            var engine = record.Iterator.Engine;
            var promise = new PromiseInstance(engine.Promise.InstancePrototype);
            bool closeOnRejection = name != "return";
            try
            {
                if (!(method is FunctionInstance function))
                    throw new JavaScriptException(ErrorType.TypeError, $"The iterator's '{name}' property is not a function.");
                var result = argument == null ? function.Call(record.Iterator) : function.Call(record.Iterator, argument);
                if (!(result is ObjectInstance resultObject))
                    throw new JavaScriptException(ErrorType.TypeError, $"The iterator's '{name}' method did not return an object.");
                bool done = TypeConverter.ToBoolean(resultObject["done"]);
                var value = resultObject["value"];
                PromiseInstance valueWrapper;
                try
                {
                    valueWrapper = (PromiseInstance)PromiseInstance.PromiseResolve(engine, engine.Promise, value);
                }
                catch (JavaScriptException) when (!done && closeOnRejection)
                {
                    CloseSyncIteratorOnThrow(record.Iterator);
                    throw;
                }
                valueWrapper.PerformPromiseThen(
                    new ClrStubFunction(engine.FunctionInstancePrototype, "", 1, (e, thisObj, args) =>
                    {
                        promise.Resolve(CreateIterResult(e, args.Length >= 1 ? args[0] : Undefined.Value, done));
                        return Undefined.Value;
                    }),
                    new ClrStubFunction(engine.FunctionInstancePrototype, "", 1, (e, thisObj, args) =>
                    {
                        if (!done && closeOnRejection)
                            CloseSyncIteratorOnThrow(record.Iterator);
                        promise.Reject(args.Length >= 1 ? args[0] : Undefined.Value);
                        return Undefined.Value;
                    }));
            }
            catch (JavaScriptException ex) when (engine.CanCatchException(ex))
            {
                promise.Reject(ex.GetErrorObject(engine));
            }
            return promise;
        }

        /// <summary>
        /// Closes a sync iterator because of an error (IteratorClose with a throw completion):
        /// calls its return() method, if there is one, ignoring any error.
        /// </summary>
        /// <param name="iterator"> The sync iterator. </param>
        private static void CloseSyncIteratorOnThrow(ObjectInstance iterator)
        {
            try
            {
                var returnMethod = IteratorRecord.GetReturnMethod(iterator);
                returnMethod?.Call(iterator);
            }
            catch (JavaScriptException ex) when (iterator.Engine.CanCatchException(ex))
            {
            }
        }

        /// <summary>
        /// Starts closing the iterator after a break, continue or return out of a
        /// <c>for await</c> loop (AsyncIteratorClose with a normal completion): calls its return()
        /// method, if there is one.
        /// </summary>
        /// <param name="record"> The iterator. </param>
        /// <returns> The value to await, which settles to the result of return(), or
        /// <c>null</c> if the iterator has no return() method. </returns>
        public static object Return(AsyncIteratorRecord record)
        {
            var method = IteratorRecord.GetReturnMethod(record.Iterator);
            if (method == null)
                return null;
            return CallMethod(record, method, "return", null);
        }

        /// <summary>
        /// Checks the awaited result of an iterator's return() method.
        /// </summary>
        /// <param name="result"> The awaited result. </param>
        public static void CheckReturnResult(object result)
        {
            if (!(result is ObjectInstance))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator's 'return' method did not return an object.");
        }

        /// <summary>
        /// Starts closing the iterator after an exception in a <c>for await</c> loop
        /// (AsyncIteratorClose with a throw completion): calls its return() method, if there is
        /// one, ignoring any error so that the original exception is thrown.
        /// </summary>
        /// <param name="record"> The iterator. </param>
        /// <returns> A promise to await, which is fulfilled when the result of return() settles,
        /// or <c>null</c> if there is nothing to await. </returns>
        public static object ReturnOnThrow(AsyncIteratorRecord record)
        {
            try
            {
                var result = Return(record);
                if (result == null)
                    return null;

                // Await the result, but ignore a rejection.
                var engine = record.Iterator.Engine;
                var promise = new PromiseInstance(engine.Promise.InstancePrototype);
                var settle = new ClrStubFunction(engine.FunctionInstancePrototype, "", 1, (e, thisObj, args) =>
                {
                    promise.Resolve(Undefined.Value);
                    return Undefined.Value;
                });
                engine.Promise.Resolve(result).PerformPromiseThen(settle, settle);
                return promise;
            }
            catch (JavaScriptException)
            {
                return null;
            }
        }

        /// <summary>
        /// Determines whether an iterator result says the iteration is done.
        /// </summary>
        /// <param name="result"> The iterator result. </param>
        /// <returns> The value of its "done" property. </returns>
        public static bool IsDone(object result)
        {
            if (!(result is ObjectInstance resultObject))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator result is not an object.");
            return TypeConverter.ToBoolean(resultObject["done"]);
        }

        /// <summary>
        /// Gets the value of an iterator result.
        /// </summary>
        /// <param name="result"> The iterator result, an object. </param>
        /// <returns> The value of its "value" property. </returns>
        public static object GetValue(object result)
        {
            return ((ObjectInstance)result)["value"];
        }

        /// <summary>
        /// Creates an iterator result object.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="value"> The value. </param>
        /// <param name="done"> <c>true</c> if the iteration is done. </param>
        /// <returns> A new object with "value" and "done" properties. </returns>
        internal static ObjectInstance CreateIterResult(ScriptEngine engine, object value, bool done)
        {
            var result = engine.Object.Construct();
            result.InitializeProperties(new List<PropertyNameAndValue>(2)
            {
                new PropertyNameAndValue("value", value, PropertyAttributes.FullAccess),
                new PropertyNameAndValue("done", done, PropertyAttributes.FullAccess),
            });
            return result;
        }
    }
}
