using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The prototype of all built-in iterators (%Iterator.prototype%), with the iterator helper
    /// methods.  The methods work on any object that has a next() method.
    /// </summary>
    internal partial class IteratorPrototype : ObjectInstance
    {

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates the %Iterator.prototype% object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        internal IteratorPrototype(ScriptEngine engine)
            : base(engine.Object.InstancePrototype)
        {
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue(Symbol.Iterator, new ClrStubFunction(engine.FunctionInstancePrototype, "[Symbol.iterator]", 0,
                (e, thisObj, args) => thisObj), PropertyAttributes.NonEnumerable));

            // Symbol.toStringTag is an accessor (so that assigning to it on an object that
            // inherits from the prototype creates an own property).
            var home = this;
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, new PropertyDescriptor(
                new ClrStubFunction(engine, "get [Symbol.toStringTag]", 0, (e, thisObj, args) => "Iterator"),
                new ClrStubFunction(engine, "set [Symbol.toStringTag]", 1, (e, thisObj, args) =>
                {
                    SetterThatIgnoresPrototypeProperties(thisObj, home, Symbol.ToStringTag, args.Length > 0 ? args[0] : Undefined.Value);
                    return Undefined.Value;
                }),
                PropertyAttributes.Configurable)));
            InitializeProperties(properties);
        }



        //     HELPER METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Implements SetterThatIgnoresPrototypeProperties: the setter of an accessor on a
        /// prototype that defines or sets an own property of the this value.
        /// </summary>
        /// <param name="thisValue"> The this value of the setter. </param>
        /// <param name="home"> The object that has the accessor. </param>
        /// <param name="key"> The property key. </param>
        /// <param name="value"> The value to set. </param>
        internal static void SetterThatIgnoresPrototypeProperties(object thisValue, ObjectInstance home, object key, object value)
        {
            if (!(thisValue is ObjectInstance obj))
                throw new JavaScriptException(ErrorType.TypeError, "The this value is not an object.");
            if (obj == home)
                throw new JavaScriptException(ErrorType.TypeError, "Cannot assign to this property of Iterator.prototype.");
            if (!obj.GetOwnPropertyDescriptor(key).Exists)
                obj.DefineProperty(key, new PropertyDescriptor(value, PropertyAttributes.FullAccess), throwOnError: true);
            else
                obj.SetPropertyValue(key, value, obj, throwOnError: true);
        }

        /// <summary>
        /// Creates an iterator result object (CreateIterResultObject).
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="value"> The value. </param>
        /// <param name="done"> <c>true</c> if the iteration is done. </param>
        /// <returns> An object with value and done properties. </returns>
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

        /// <summary>
        /// Gets an iterator from an iterable or an iterator (GetIteratorFlattenable).
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="value"> The iterable or iterator. </param>
        /// <param name="allowStrings"> <c>true</c> to iterate over string primitives;
        /// <c>false</c> to reject all primitives. </param>
        /// <returns> The iterator record. </returns>
        internal static IteratorRecord GetIteratorFlattenable(ScriptEngine engine, object value, bool allowStrings)
        {
            if (!(value is ObjectInstance) && !(allowStrings && TypeUtilities.IsString(value)))
                throw new JavaScriptException(ErrorType.TypeError, "The value is not an iterable or an iterator.");
            var method = TypeConverter.ToObject(engine, value).GetPropertyValue(Symbol.Iterator, value);
            object iterator;
            if (method == null || method == Undefined.Value || method == Null.Value)
                iterator = value;
            else if (method is FunctionInstance function)
                iterator = function.Call(value);
            else
                throw new JavaScriptException(ErrorType.TypeError, "The Symbol.iterator property is not a function.");
            if (!(iterator is ObjectInstance iteratorObject))
                throw new JavaScriptException(ErrorType.TypeError, "The iterator is not an object.");
            return GetIteratorDirect(iteratorObject);
        }

        /// <summary>
        /// Creates an iterator record for an iterator (GetIteratorDirect).
        /// </summary>
        /// <param name="iterator"> The iterator. </param>
        /// <returns> The iterator record. </returns>
        internal static IteratorRecord GetIteratorDirect(ObjectInstance iterator)
        {
            return new IteratorRecord { Iterator = iterator, NextMethod = iterator["next"] };
        }

        /// <summary>
        /// Checks that the this value of an iterator helper method is an object.
        /// </summary>
        private static ObjectInstance GetThisIterator(object thisObject, string methodName)
        {
            if (!(thisObject is ObjectInstance iterator))
                throw new JavaScriptException(ErrorType.TypeError, $"Iterator.prototype.{methodName} called on a non-object.");
            return iterator;
        }

        /// <summary>
        /// Checks that an argument is a function; otherwise closes the iterator and throws a
        /// TypeError.
        /// </summary>
        private static FunctionInstance RequireCallable(ObjectInstance iterator, object value, string methodName)
        {
            if (value is FunctionInstance function)
                return function;
            new IteratorRecord { Iterator = iterator }.CloseOnThrow();
            throw new JavaScriptException(ErrorType.TypeError, $"The argument of Iterator.prototype.{methodName} is not a function.");
        }

        /// <summary>
        /// Converts the limit argument of take() or drop() to an integer; on failure closes the
        /// iterator and throws.
        /// </summary>
        private static double GetLimit(ObjectInstance iterator, object limit, string methodName)
        {
            var record = new IteratorRecord { Iterator = iterator };
            double number;
            try
            {
                number = TypeConverter.ToNumber(limit);
            }
            catch (JavaScriptException)
            {
                record.CloseOnThrow();
                throw;
            }
            if (double.IsNaN(number))
            {
                record.CloseOnThrow();
                throw new JavaScriptException(ErrorType.RangeError, $"The limit of Iterator.prototype.{methodName} is not a number.");
            }
            if (!double.IsInfinity(number) && number > 9007199254740991)
            {
                record.CloseOnThrow();
                throw new JavaScriptException(ErrorType.RangeError, $"The limit of Iterator.prototype.{methodName} is too large.");
            }
            double integer = ArrayInstance.ToIntegerOrInfinity(number);
            if (integer < 0)
            {
                record.CloseOnThrow();
                throw new JavaScriptException(ErrorType.RangeError, $"The limit of Iterator.prototype.{methodName} is negative.");
            }
            return integer;
        }

        /// <summary>
        /// Calls a callback; if it throws, closes the iterator and rethrows.
        /// </summary>
        private static object CallOrClose(IteratorRecord iterated, FunctionInstance function, params object[] arguments)
        {
            try
            {
                return function.CallLateBound(Undefined.Value, arguments);
            }
            catch (JavaScriptException)
            {
                iterated.CloseOnThrow();
                throw;
            }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns an iterator helper that yields the results of calling a function on each
        /// value.
        /// </summary>
        [JSInternalFunction(Name = "map", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance Map(ScriptEngine engine, object thisObj, object mapper)
        {
            var iterator = GetThisIterator(thisObj, "map");
            var function = RequireCallable(iterator, mapper, "map");
            return new IteratorHelper(engine.IteratorHelperPrototype, GetIteratorDirect(iterator), IteratorHelper.Kind.Map, function, 0);
        }

        /// <summary>
        /// Returns an iterator helper that yields the values for which a function returns a
        /// truthy value.
        /// </summary>
        [JSInternalFunction(Name = "filter", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance Filter(ScriptEngine engine, object thisObj, object predicate)
        {
            var iterator = GetThisIterator(thisObj, "filter");
            var function = RequireCallable(iterator, predicate, "filter");
            return new IteratorHelper(engine.IteratorHelperPrototype, GetIteratorDirect(iterator), IteratorHelper.Kind.Filter, function, 0);
        }

        /// <summary>
        /// Returns an iterator helper that yields at most the given number of values.
        /// </summary>
        [JSInternalFunction(Name = "take", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance Take(ScriptEngine engine, object thisObj, object limit)
        {
            var iterator = GetThisIterator(thisObj, "take");
            double remaining = GetLimit(iterator, limit, "take");
            return new IteratorHelper(engine.IteratorHelperPrototype, GetIteratorDirect(iterator), IteratorHelper.Kind.Take, null, remaining);
        }

        /// <summary>
        /// Returns an iterator helper that skips the given number of values.
        /// </summary>
        [JSInternalFunction(Name = "drop", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance Drop(ScriptEngine engine, object thisObj, object limit)
        {
            var iterator = GetThisIterator(thisObj, "drop");
            double remaining = GetLimit(iterator, limit, "drop");
            return new IteratorHelper(engine.IteratorHelperPrototype, GetIteratorDirect(iterator), IteratorHelper.Kind.Drop, null, remaining);
        }

        /// <summary>
        /// Returns an iterator helper that yields the values of the iterators (or iterables)
        /// returned by a function.
        /// </summary>
        [JSInternalFunction(Name = "flatMap", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance FlatMap(ScriptEngine engine, object thisObj, object mapper)
        {
            var iterator = GetThisIterator(thisObj, "flatMap");
            var function = RequireCallable(iterator, mapper, "flatMap");
            return new IteratorHelper(engine.IteratorHelperPrototype, GetIteratorDirect(iterator), IteratorHelper.Kind.FlatMap, function, 0);
        }

        /// <summary>
        /// Calls a reducer function on each value, and returns the accumulated result.
        /// </summary>
        [JSInternalFunction(Name = "reduce", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object Reduce(object thisObj, object reducer, params object[] initialValue)
        {
            var iterator = GetThisIterator(thisObj, "reduce");
            var function = RequireCallable(iterator, reducer, "reduce");
            var iterated = GetIteratorDirect(iterator);
            object accumulator;
            double counter;
            if (initialValue.Length == 0)
            {
                if (!iterated.MoveNext())
                    throw new JavaScriptException(ErrorType.TypeError, "Reduce of empty iterator with no initial value.");
                accumulator = iterated.Current;
                counter = 1;
            }
            else
            {
                accumulator = initialValue[0];
                counter = 0;
            }
            while (iterated.MoveNext())
            {
                accumulator = CallOrClose(iterated, function, accumulator, iterated.Current, counter);
                counter++;
            }
            return accumulator;
        }

        /// <summary>
        /// Returns an array with the values of the iterator.
        /// </summary>
        [JSInternalFunction(Name = "toArray", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static ArrayInstance ToArray(ScriptEngine engine, object thisObj)
        {
            var iterated = GetIteratorDirect(GetThisIterator(thisObj, "toArray"));
            var values = new List<object>();
            while (iterated.MoveNext())
                values.Add(iterated.Current);
            return engine.Array.New(values.ToArray());
        }

        /// <summary>
        /// Calls a function on each value.
        /// </summary>
        [JSInternalFunction(Name = "forEach", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static void ForEach(object thisObj, object fn)
        {
            var iterator = GetThisIterator(thisObj, "forEach");
            var function = RequireCallable(iterator, fn, "forEach");
            var iterated = GetIteratorDirect(iterator);
            double counter = 0;
            while (iterated.MoveNext())
            {
                CallOrClose(iterated, function, iterated.Current, counter);
                counter++;
            }
        }

        /// <summary>
        /// Determines whether a function returns a truthy value for any value.
        /// </summary>
        [JSInternalFunction(Name = "some", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool Some(object thisObj, object predicate)
        {
            var iterator = GetThisIterator(thisObj, "some");
            var function = RequireCallable(iterator, predicate, "some");
            var iterated = GetIteratorDirect(iterator);
            double counter = 0;
            while (iterated.MoveNext())
            {
                if (TypeConverter.ToBoolean(CallOrClose(iterated, function, iterated.Current, counter)))
                {
                    iterated.Close();
                    return true;
                }
                counter++;
            }
            return false;
        }

        /// <summary>
        /// Determines whether a function returns a truthy value for every value.
        /// </summary>
        [JSInternalFunction(Name = "every", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool Every(object thisObj, object predicate)
        {
            var iterator = GetThisIterator(thisObj, "every");
            var function = RequireCallable(iterator, predicate, "every");
            var iterated = GetIteratorDirect(iterator);
            double counter = 0;
            while (iterated.MoveNext())
            {
                if (!TypeConverter.ToBoolean(CallOrClose(iterated, function, iterated.Current, counter)))
                {
                    iterated.Close();
                    return false;
                }
                counter++;
            }
            return true;
        }

        /// <summary>
        /// Returns the first value for which a function returns a truthy value.
        /// </summary>
        [JSInternalFunction(Name = "find", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object Find(object thisObj, object predicate)
        {
            var iterator = GetThisIterator(thisObj, "find");
            var function = RequireCallable(iterator, predicate, "find");
            var iterated = GetIteratorDirect(iterator);
            double counter = 0;
            while (iterated.MoveNext())
            {
                var value = iterated.Current;
                if (TypeConverter.ToBoolean(CallOrClose(iterated, function, value, counter)))
                {
                    iterated.Close();
                    return value;
                }
                counter++;
            }
            return Undefined.Value;
        }
    }
}
