namespace Jurassic.Library
{
    /// <summary>
    /// An iterator used by a <c>for-of</c> statement or an array destructuring pattern (an
    /// Iterator Record).
    /// </summary>
    internal sealed class IteratorRecord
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
        /// The value of the latest iterator result.
        /// </summary>
        public object Current;

        /// <summary>
        /// <c>true</c> if the iteration is done, or the iterator threw an exception (used by
        /// destructuring patterns).
        /// </summary>
        public bool Done;

        /// <summary>
        /// Gets the iterator of an object, for a <c>for-of</c> statement.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="iterable"> The object to iterate over. </param>
        /// <returns> The iterator. </returns>
        public static IteratorRecord ForOf(ScriptEngine engine, object iterable)
        {
            var iterator = TypeUtilities.RequireIterator(engine, iterable);
            return new IteratorRecord { Iterator = iterator, NextMethod = iterator["next"] };
        }

        /// <summary>
        /// Adds the values of an iterable to a new Map, Set, WeakMap or WeakSet by calling its
        /// adder method (AddEntriesFromIterable), closing the iterator if anything throws.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="target"> The new collection. </param>
        /// <param name="iterable"> The values to add; nothing is added if it is undefined or
        /// null. </param>
        /// <param name="adderName"> The name of the adder method: "set" or "add". </param>
        /// <param name="keyValuePairs"> <c>true</c> if each value is a [key, value] pair. </param>
        internal static void AddEntriesFromIterable(ScriptEngine engine, ObjectInstance target, object iterable, string adderName, bool keyValuePairs)
        {
            if (iterable == Undefined.Value || iterable == Null.Value)
                return;
            if (!(target[adderName] is FunctionInstance adder))
                throw new JavaScriptException(ErrorType.TypeError, $"'{adderName}' is not a function.");
            var iterator = ForOf(engine, iterable);
            while (iterator.MoveNext())
            {
                try
                {
                    var value = iterator.Current;
                    if (keyValuePairs)
                    {
                        if (!(value is ObjectInstance entry))
                            throw new JavaScriptException(ErrorType.TypeError, $"Iterator value {TypeConverter.ToString(value)} is not an entry object.");
                        var key = entry[0];
                        adder.CallLateBound(target, key, entry[1]);
                    }
                    else
                        adder.CallLateBound(target, value);
                }
                catch
                {
                    iterator.CloseOnThrow();
                    throw;
                }
            }
        }

        /// <summary>
        /// Gets an iterator by calling the given @@iterator method (GetIteratorFromMethod).
        /// </summary>
        /// <param name="obj"> The object to iterate over. </param>
        /// <param name="method"> The @@iterator method of the object. </param>
        /// <returns> The iterator. </returns>
        public static IteratorRecord FromMethod(object obj, FunctionInstance method)
        {
            if (!(method.CallLateBound(obj) is ObjectInstance iterator))
                throw new JavaScriptException(ErrorType.TypeError, "The result of the Symbol.iterator method is not an object.");
            return new IteratorRecord { Iterator = iterator, NextMethod = iterator["next"] };
        }

        /// <summary>
        /// Calls the next() method of the iterator (IteratorStep), and stores the value in
        /// <see cref="Current"/>.  The iterator is not closed if this throws.
        /// </summary>
        /// <returns> <c>false</c> if the iteration is done. </returns>
        public bool MoveNext()
        {
            if (!(this.NextMethod is FunctionInstance nextFunction))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator's 'next' property is not a function.");
            if (!(nextFunction.Call(this.Iterator) is ObjectInstance result))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator result is not an object.");
            if (TypeConverter.ToBoolean(result["done"]))
                return false;
            this.Current = result["value"];
            return true;
        }

        /// <summary>
        /// Gets the next value for an element of an array destructuring pattern: the value of
        /// the next iterator result, or undefined once the iteration is done.
        /// </summary>
        /// <returns> The next value. </returns>
        public object StepValue()
        {
            if (this.Done)
                return Undefined.Value;
            bool hasValue;
            try
            {
                hasValue = MoveNext();
            }
            catch
            {
                this.Done = true;
                throw;
            }
            if (!hasValue)
            {
                this.Done = true;
                return Undefined.Value;
            }
            return this.Current;
        }

        /// <summary>
        /// Gets the remaining values, for the rest element of an array destructuring pattern.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <returns> A new array containing the remaining values. </returns>
        public ArrayInstance RestToArray(ScriptEngine engine)
        {
            var values = new System.Collections.Generic.List<object>();
            while (true)
            {
                var value = StepValue();
                if (this.Done)
                    break;
                values.Add(value);
            }
            return engine.Array.New(values.ToArray());
        }

        /// <summary>
        /// Closes the iterator at the end of an array destructuring pattern, unless the
        /// iteration is done.
        /// </summary>
        public void CloseIfNotDone()
        {
            if (!this.Done)
                Close();
        }

        /// <summary>
        /// Closes the iterator after an exception in an array destructuring pattern, unless the
        /// iteration is done or the exception came from the iterator itself.
        /// </summary>
        public void CloseOnThrowIfNotDone()
        {
            if (!this.Done)
                CloseOnThrow();
        }

        /// <summary>
        /// Closes the iterator after a break, continue or return out of the loop (IteratorClose
        /// with a normal completion): calls its return() method, if there is one.
        /// </summary>
        public void Close()
        {
            var method = GetReturnMethod(this.Iterator);
            if (method == null)
                return;
            if (!(method.Call(this.Iterator) is ObjectInstance))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator's 'return' method did not return an object.");
        }

        /// <summary>
        /// Closes the iterator after an exception in the loop (IteratorClose with a throw
        /// completion): calls its return() method, if there is one, ignoring any error so that
        /// the original exception is thrown.
        /// </summary>
        public void CloseOnThrow()
        {
            try
            {
                GetReturnMethod(this.Iterator)?.Call(this.Iterator);
            }
            catch (JavaScriptException)
            {
            }
        }

        /// <summary>
        /// Gets the return() method of an iterator (GetMethod).
        /// </summary>
        /// <param name="iterator"> The iterator. </param>
        /// <returns> The method, or <c>null</c> if it is undefined or null. </returns>
        internal static FunctionInstance GetReturnMethod(ObjectInstance iterator)
        {
            var method = iterator["return"];
            if (method == Undefined.Value || method == Null.Value)
                return null;
            if (!(method is FunctionInstance function))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator's 'return' property is not a function.");
            return function;
        }
    }
}
