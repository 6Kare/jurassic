using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the built-in javascript Array object.
    /// </summary>
    public partial class ArrayConstructor : ClrStubFunction
    {

        /// <summary>
        /// The constructor takes the prototype of the new object from new.target itself.
        /// </summary>
        internal override bool ConstructorUsesNewTarget
        {
            get { return true; }
        }



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new Array object.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal ArrayConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "Array", 1, ArrayInstance.CreatePrototype(Engine, this));
            properties.Add(CreateSpeciesProperty(Engine));
            InitializeProperties(properties);
        }


        /// <summary>
        /// Creates a new Array instance.
        /// </summary>
        public ArrayInstance New()
        {
            return new ArrayInstance(this.InstancePrototype, 0, 10);
        }

        /// <summary>
        /// Creates a new Array instance.
        /// </summary>
        /// <param name="elements"> The initial elements of the new array. </param>
        public ArrayInstance New(object[] elements)
        {
            return New(this.InstancePrototype, elements);
        }

        /// <summary>
        /// Creates a new Array instance.
        /// </summary>
        /// <param name="prototype"> The prototype of the newly created array. </param>
        /// <param name="elements"> The initial elements of the new array. </param>
        private ArrayInstance New(ObjectInstance prototype, object[] elements)
        {
            // Copy the array if it is not an object array (for example, if it is a string[]).
            if (elements.GetType() != typeof(object[]))
            {
                var temp = new object[elements.Length];
                Array.Copy(elements, temp, elements.Length);
                return new ArrayInstance(prototype, temp);
            }

            return new ArrayInstance(prototype, elements);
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



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new Array instance and initializes the contents of the array.
        /// Called when the Array object is invoked like a function, e.g. var x = Array(length).
        /// </summary>
        /// <param name="elements"> The initial elements of the new array. </param>
        [JSCallFunction]
        public ArrayInstance Call(params object[] elements)
        {
            return (ArrayInstance)ConstructLateBound(this, elements);
        }

        /// <summary>
        /// Creates a new Array instance and initializes the contents of the array.
        /// Called when the new expression is used on this object, e.g. var x = new Array(length).
        /// </summary>
        /// <param name="elements"> The initial elements of the new array. </param>
        public ArrayInstance Construct(params object[] elements)
        {
            return Construct(this, elements);
        }

        /// <summary>
        /// Creates a new Array instance and initializes the contents of the array.
        /// Called when the new expression is used on this object, e.g. var x = new Array(length).
        /// </summary>
        /// <param name="newTarget"> The value of the new.target expression. </param>
        /// <param name="elements"> The initial elements of the new array. </param>
        [JSConstructorFunction]
        private ArrayInstance Construct(FunctionInstance newTarget, params object[] elements)
        {
            var prototype = (newTarget["prototype"] as ObjectInstance) ?? this.InstancePrototype;

            if (elements.Length == 1)
            {
                if (TypeUtilities.IsNumeric(elements[0]))
                {
                    double specifiedLength = TypeConverter.ToNumber(elements[0]);
                    uint actualLength = TypeConverter.ToUint32(elements[0]);
                    if (specifiedLength != (double)actualLength)
                        throw new JavaScriptException(ErrorType.RangeError, "Invalid array length");
                    return new ArrayInstance(prototype, actualLength, actualLength);
                }
            }

            // Transform any nulls into undefined.
            for (int i = 0; i < elements.Length; i++)
                if (elements[i] == null)
                    elements[i] = Undefined.Value;

            return New(prototype, elements);
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Tests if the given value is an Array instance.
        /// </summary>
        /// <param name="value"> The value to test. </param>
        /// <returns> <c>true</c> if the given value is an Array instance, <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "isArray")]
        public static bool IsArray(object value)
        {
            if (value is ArrayInstance)
                return true;
            if (value is IProxyInstance proxy)
            {
                // A revoked proxy throws a TypeError.
                if (proxy.Target == null)
                    throw new JavaScriptException(ErrorType.TypeError, "Cannot perform 'IsArray' on a proxy that has been revoked.");
                return IsArray(proxy.Target);
            }
            return false;
        }

        /// <summary>
        /// Creates a new Array instance from a variable number of arguments.
        /// 
        /// The difference between Array.of() and the Array constructor is in the handling of
        /// integer arguments: Array.of(7) creates an array with a single element, 7, whereas
        /// Array(7) creates an empty array with a length property of 7.
        /// </summary>
        /// <param name="engine"> The script engine to use. </param>
        /// <param name="elements"> The elements of the new array. </param>
        public static ArrayInstance Of(ScriptEngine engine, params object[] elements)
        {
            return (ArrayInstance)Of(engine, engine.Array, elements);
        }

        /// <summary>
        /// Implements Array.of(): creates an object with the given elements, using the this value
        /// as the constructor if it is one (so that subclasses create instances of themselves).
        /// </summary>
        /// <param name="engine"> The script engine to use. </param>
        /// <param name="thisObject"> The constructor. </param>
        /// <param name="elements"> The elements of the new array. </param>
        [JSInternalFunction(Name = "of", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 0)]
        public static ObjectInstance Of(ScriptEngine engine, object thisObject, params object[] elements)
        {
            var result = Create(engine, thisObject, elements.Length);
            for (int i = 0; i < elements.Length; i++)
                ArrayInstance.CreateDataPropertyOrThrow(result, i, elements[i]);
            result.SetPropertyValue("length", elements.Length, result, throwOnError: true);
            return result;
        }

        /// <summary>
        /// The Array.from() method creates a new, shallow-copied Array instance from an array-like
        /// or iterable object.
        /// </summary>
        /// <param name="engine"> The script engine to use. </param>
        /// <param name="iterable"> An array-like or iterable object to convert to an array. </param>
        /// <returns> The new array. </returns>
        public static ArrayInstance From(ScriptEngine engine, ObjectInstance iterable)
        {
            return From(engine, iterable, null, null);
        }

        /// <summary>
        /// The Array.from() method creates a new, shallow-copied Array instance from an array-like
        /// or iterable object.
        /// </summary>
        /// <param name="engine"> The script engine to use. </param>
        /// <param name="iterable"> An array-like or iterable object to convert to an array. </param>
        /// <param name="mapFunction"> Map function to call on every element of the array. </param>
        /// <param name="thisArg"> Value to use as <c>this</c> when executing <paramref name="mapFunction"/>. </param>
        /// <returns> The new array. </returns>
        public static ArrayInstance From(ScriptEngine engine, ObjectInstance iterable, FunctionInstance mapFunction, object thisArg)
        {
            return (ArrayInstance)From(engine, engine.Array, iterable, (object)mapFunction ?? Undefined.Value, thisArg ?? Undefined.Value);
        }

        /// <summary>
        /// Implements Array.from(): creates an object from an iterable or array-like object,
        /// using the this value as the constructor if it is one.
        /// </summary>
        /// <param name="engine"> The script engine to use. </param>
        /// <param name="thisObject"> The constructor. </param>
        /// <param name="items"> An iterable or array-like object. </param>
        /// <param name="mapFunction"> A function to call on every element, or undefined. </param>
        /// <param name="thisArg"> The this value for <paramref name="mapFunction"/>. </param>
        /// <returns> The new object. </returns>
        [JSInternalFunction(Name = "from", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance From(ScriptEngine engine, object thisObject, object items, object mapFunction, object thisArg)
        {
            FunctionInstance mapper = null;
            if (mapFunction != Undefined.Value)
            {
                mapper = mapFunction as FunctionInstance;
                if (mapper == null)
                    throw new JavaScriptException(ErrorType.TypeError, "Array.from: the map function is not callable.");
            }

            // An iterable value (GetMethod(items, @@iterator) also applies to primitives).
            var usingIterator = items != null && items != Undefined.Value && items != Null.Value
                ? TypeConverter.ToObject(engine, items).GetPropertyValue(Symbol.Iterator, items) : Undefined.Value;
            if (usingIterator != null && usingIterator != Undefined.Value && usingIterator != Null.Value)
            {
                if (!(usingIterator is FunctionInstance iteratorMethod))
                    throw new JavaScriptException(ErrorType.TypeError, "Array.from: Symbol.iterator is not a function.");
                var result = Create(engine, thisObject, null);
                var iterator = IteratorRecord.FromMethod(items, iteratorMethod);
                double index = 0;
                while (iterator.MoveNext())
                {
                    try
                    {
                        if (index >= 9007199254740991)
                            throw new JavaScriptException(ErrorType.TypeError, "Array.from: too many elements.");
                        var value = mapper != null ? mapper.CallLateBound(thisArg, iterator.Current, index) : iterator.Current;
                        ArrayInstance.CreateDataPropertyOrThrow(result, index, value);
                    }
                    catch
                    {
                        iterator.CloseOnThrow();
                        throw;
                    }
                    index++;
                }
                result.SetPropertyValue("length", index, result, throwOnError: true);
                return result;
            }

            // An array-like object.
            var arrayLike = TypeConverter.ToObject(engine, items);
            double length = ArrayInstance.GetLengthOfArrayLike(arrayLike);
            var array = Create(engine, thisObject, length);
            for (double i = 0; i < length; i++)
            {
                var value = ArrayInstance.GetElement(arrayLike, i);
                if (mapper != null)
                    value = mapper.CallLateBound(thisArg, value, i);
                ArrayInstance.CreateDataPropertyOrThrow(array, i, value);
            }
            array.SetPropertyValue("length", length, array, throwOnError: true);
            return array;
        }

        /// <summary>
        /// Creates a new array from an async iterable, an iterable or an array-like object,
        /// awaiting each value.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The constructor to use, if it is one. </param>
        /// <param name="asyncItems"> The values. </param>
        /// <param name="mapFunction"> A function to call on each value, whose (awaited) result
        /// is stored instead. </param>
        /// <param name="thisArg"> The this value for the map function. </param>
        /// <returns> A promise for the new array. </returns>
        [JSInternalFunction(Name = "fromAsync", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static PromiseInstance FromAsync(ScriptEngine engine, object thisObject, object asyncItems, object mapFunction, object thisArg)
        {
            return ArrayFromAsyncOperation.Start(engine, thisObject, asyncItems, mapFunction, thisArg);
        }

        /// <summary>
        /// Creates the result of Array.from() or Array.of(): calls the this value if it is a
        /// constructor, with the length if it is known, or else creates an array.
        /// </summary>
        internal static ObjectInstance Create(ScriptEngine engine, object constructor, double? length)
        {
            if (constructor is FunctionInstance function && function.IsConstructor && function != engine.Array)
                return length.HasValue ? function.ConstructLateBound(function, length.Value) : function.ConstructLateBound(function);
            return ArrayInstance.ArrayCreate(engine, length ?? 0);
        }
    }
}
