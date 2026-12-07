using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a built-in typed array constructor (e.g. Int8Array), or the abstract
    /// %TypedArray% constructor they all inherit from.
    /// </summary>
    public partial class TypedArrayConstructor : ClrStubFunction
    {
        // The element type, or null for the abstract %TypedArray% constructor.
        private TypedArrayType? type;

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
        /// Creates the abstract %TypedArray% constructor, which holds the properties shared by
        /// all the typed array constructors and, through its prototype, by all typed arrays.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="declarativeProperties"> The result of calling <see cref="TypedArrayInstance.GetDeclarativeProperties(ScriptEngine)"/>. </param>
        internal TypedArrayConstructor(ObjectInstance prototype, List<PropertyNameAndValue> declarativeProperties)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "TypedArray", 0, TypedArrayInstance.CreatePrototype(Engine, this, declarativeProperties));

            // get %TypedArray% [ @@species ] returns the this value, whatever it is.
            properties.Add(CreateSpeciesProperty(Engine));
            InitializeProperties(properties);
        }

        /// <summary>
        /// Creates a new typed array constructor.
        /// </summary>
        /// <param name="typedArray"> The abstract %TypedArray% constructor, which is the next
        /// object in the prototype chain. </param>
        /// <param name="type"> Defines the element type and behaviour of the typed array. </param>
        internal TypedArrayConstructor(TypedArrayConstructor typedArray, TypedArrayType type)
            : base(typedArray, __STUB__Construct, __STUB__Call)
        {
            this.type = type;

            // The prototype inherits from %TypedArray%.prototype.
            var instancePrototype = CreateRawObject(typedArray.InstancePrototype);
            var prototypeProperties = new List<PropertyNameAndValue>(6)
            {
                new PropertyNameAndValue("constructor", this, PropertyAttributes.NonEnumerable),
                new PropertyNameAndValue("BYTES_PER_ELEMENT", BytesPerElement, PropertyAttributes.Sealed),
            };
            if (type == TypedArrayType.Uint8Array)
                Uint8ArrayBase64.AddPrototypeProperties(Engine, prototypeProperties);
            instancePrototype.InitializeProperties(prototypeProperties);

            // Initialize the constructor properties.  The other functions (from, of and
            // @@species) are inherited from %TypedArray%.
            var properties = new List<PropertyNameAndValue>(4);
            InitializeConstructorProperties(properties, type.ToString(), 3, instancePrototype);
            properties.Add(new PropertyNameAndValue("BYTES_PER_ELEMENT", BytesPerElement, PropertyAttributes.Sealed));
            if (type == TypedArrayType.Uint8Array)
                Uint8ArrayBase64.AddConstructorProperties(Engine, properties);
            InitializeProperties(properties);
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// The element type.  Throws a TypeError for the abstract %TypedArray% constructor.
        /// </summary>
        private TypedArrayType ElementType
        {
            get
            {
                if (this.type == null)
                    throw new JavaScriptException(ErrorType.TypeError, "Abstract class TypedArray not directly constructable");
                return this.type.Value;
            }
        }

        /// <summary>
        /// The data storage size, in bytes, of each array element.
        /// </summary>
        private int BytesPerElement
        {
            get { return TypedArrayElements.ElementSize(ElementType); }
        }



        //     .NET HELPER METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new typed array from a .NET array.
        /// </summary>
        /// <param name="source"> A .NET array </param>
        /// <returns> A new typed array instance. </returns>
        public TypedArrayInstance From(object[] source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            var result = Allocate(this, source.Length);
            for (int i = 0; i < source.Length; i ++)
                result[i] = source[i];
            return result;
        }

        /// <summary>
        /// Creates a typed array of this type with a new buffer (AllocateTypedArray).
        /// </summary>
        /// <param name="newTarget"> The constructor to get the prototype from. </param>
        /// <param name="length"> The length, in elements. </param>
        /// <returns> The new typed array. </returns>
        private TypedArrayInstance Allocate(FunctionInstance newTarget, double length)
        {
            var type = ElementType;
            var prototype = newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype;
            var buffer = AllocateBuffer(length);
            return new TypedArrayInstance(prototype, type, buffer, 0, (int)length);
        }

        /// <summary>
        /// Allocates an ArrayBuffer for the given number of elements (AllocateTypedArrayBuffer).
        /// </summary>
        private ArrayBufferInstance AllocateBuffer(double length)
        {
            return ArrayBufferInstance.Allocate(Engine, Engine.ArrayBuffer, length * BytesPerElement, null);
        }



        //     .NET PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// A reference to the constructor function that is used to create derived objects.
        /// The script-visible @@species getter is defined on %TypedArray%.
        /// </summary>
        public FunctionInstance Species
        {
            get { return this; }
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the typed array object is invoked like a function, e.g. Int8Array().
        /// Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            if (this.type == null)
                throw new JavaScriptException(ErrorType.TypeError, "Abstract class TypedArray not directly constructable");
            throw new JavaScriptException(ErrorType.TypeError, $"Constructor {this["name"]} requires 'new'");
        }

        /// <summary>
        /// Creates a new (empty) typed array instance.
        /// </summary>
        /// <returns> A new typed array instance. </returns>
        public TypedArrayInstance Construct()
        {
            return Construct(this, Undefined.Value, Undefined.Value, Undefined.Value);
        }

        /// <summary>
        /// Creates a new typed array instance.
        /// </summary>
        /// <param name="arg"> Either the length of the new array, or buffer, or an array-like
        /// object. </param>
        /// <param name="byteOffset"> The offset, in bytes, to the first byte in the specified
        /// buffer for the new view to reference. If not specified, the TypedArray will start
        /// with the first byte.  Ignored unless the first parameter is a array buffer. </param>
        /// <param name="length"> The length (in elements) of the typed array.  Ignored unless the
        /// first parameter is a array buffer. </param>
        /// <returns> A new typed array instance. </returns>
        public TypedArrayInstance Construct(object arg, int byteOffset = 0, int? length = null)
        {
            return Construct(this, arg, byteOffset, length.HasValue ? (object)length.Value : Undefined.Value);
        }

        /// <summary>
        /// Creates a new typed array, with the prototype of new.target.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="arg"> Either the length of the new array, a typed array, a buffer, or an
        /// iterable or array-like object. </param>
        /// <param name="byteOffset"> The offset into the buffer, if the first argument is a
        /// buffer. </param>
        /// <param name="length"> The length (in elements) of the typed array, if the first
        /// argument is a buffer. </param>
        /// <returns> A new typed array instance. </returns>
        [JSConstructorFunction]
        private TypedArrayInstance Construct(FunctionInstance newTarget, object arg, object byteOffset, object length)
        {
            var type = ElementType;
            if (!(arg is ObjectInstance argObject))
            {
                // new %TypedArray%(length)
                double elementLength = ArrayBufferInstance.ToIndex(arg, "typed array length");
                return Allocate(newTarget, elementLength);
            }

            var prototype = newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype;
            if (argObject is TypedArrayInstance source)
            {
                // new %TypedArray%(typedArray)
                if (source.IsOutOfBounds)
                    throw new JavaScriptException(ErrorType.TypeError, "The source typed array is detached or out of bounds.");
                int sourceLength = source.CurrentLength;
                if (TypedArrayElements.IsBigInt(source.Type) != TypedArrayElements.IsBigInt(type))
                    throw new JavaScriptException(ErrorType.TypeError, "Cannot mix BigInt and other types, use explicit conversions.");
                var result = new TypedArrayInstance(prototype, type, AllocateBuffer(sourceLength), 0, sourceLength);
                for (int i = 0; i < sourceLength; i++)
                    result[i] = source[i];
                return result;
            }

            if (argObject is ArrayBufferInstance buffer)
            {
                // new %TypedArray%(buffer[, byteOffset[, length]])
                int elementSize = BytesPerElement;
                double offset = ArrayBufferInstance.ToIndex(byteOffset, "typed array offset");
                if (offset % elementSize != 0)
                    throw new JavaScriptException(ErrorType.RangeError, $"Start offset of {type} should be a multiple of {elementSize}");
                bool bufferIsFixedLength = buffer.IsFixedLength;
                double newLength = 0;
                bool hasLength = length != Undefined.Value;
                if (hasLength)
                    newLength = ArrayBufferInstance.ToIndex(length, "typed array length");
                if (buffer.IsDetached)
                    throw new JavaScriptException(ErrorType.TypeError, "The buffer is detached.");
                int bufferByteLength = buffer.ByteLength;
                if (!hasLength && !bufferIsFixedLength)
                {
                    if (offset > bufferByteLength)
                        throw new JavaScriptException(ErrorType.RangeError, "Start offset is outside the bounds of the buffer.");
                    return new TypedArrayInstance(prototype, type, buffer, (int)offset, -1);
                }
                double newByteLength;
                if (!hasLength)
                {
                    if (bufferByteLength % elementSize != 0)
                        throw new JavaScriptException(ErrorType.RangeError, $"Byte length of {type} should be a multiple of {elementSize}");
                    newByteLength = bufferByteLength - offset;
                    if (newByteLength < 0)
                        throw new JavaScriptException(ErrorType.RangeError, "Start offset is outside the bounds of the buffer.");
                }
                else
                {
                    newByteLength = newLength * elementSize;
                    if (offset + newByteLength > bufferByteLength)
                        throw new JavaScriptException(ErrorType.RangeError, "Invalid typed array length");
                }
                return new TypedArrayInstance(prototype, type, buffer, (int)offset, (int)(newByteLength / elementSize));
            }

            // new %TypedArray%(object)
            var usingIterator = argObject.GetMethod(Symbol.Iterator);
            if (usingIterator != null)
            {
                var values = new List<object>();
                var iterator = IteratorRecord.FromMethod(argObject, usingIterator);
                while (iterator.MoveNext())
                    values.Add(iterator.Current);
                var result = new TypedArrayInstance(prototype, type, AllocateBuffer(values.Count), 0, values.Count);
                for (int k = 0; k < values.Count; k++)
                    result.SetPropertyValue((uint)k, values[k], result, throwOnError: true);
                return result;
            }
            else
            {
                double arrayLength = ArrayInstance.GetLengthOfArrayLike(argObject);
                var result = new TypedArrayInstance(prototype, type, AllocateBuffer(arrayLength), 0, (int)arrayLength);
                for (uint k = 0; k < arrayLength; k++)
                    result.SetPropertyValue(k, argObject[k], result, throwOnError: true);
                return result;
            }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new typed array from an array-like or iterable object.
        /// </summary>
        /// <param name="source"> An array-like or iterable object to convert to a typed array. </param>
        /// <param name="mapFn"> Optional. Map function to call on every element of the typed array. </param>
        /// <param name="thisArg"> Optional. Value to use as this when executing mapFn. </param>
        /// <returns> A new typed array instance. </returns>
        public TypedArrayInstance From(object source, FunctionInstance mapFn = null, object thisArg = null)
        {
            return From(Engine, this, source, (object)mapFn ?? Undefined.Value, thisArg ?? Undefined.Value);
        }

        /// <summary>
        /// Creates a new typed array from an array-like or iterable object, using the this value
        /// as the constructor.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObj"> The constructor. </param>
        /// <param name="source"> An array-like or iterable object to convert to a typed array. </param>
        /// <param name="mapFn"> Optional. Map function to call on every element of the typed array. </param>
        /// <param name="thisArg"> Optional. Value to use as this when executing mapFn. </param>
        /// <returns> A new typed array instance. </returns>
        [JSInternalFunction(Name = "from", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        public static TypedArrayInstance From(ScriptEngine engine, object thisObj, object source, object mapFn, object thisArg)
        {
            if (!(thisObj is FunctionInstance constructor) || !constructor.IsConstructor)
                throw new JavaScriptException(ErrorType.TypeError, "TypedArray.from: the this value is not a constructor.");
            FunctionInstance mapFunction = null;
            if (mapFn != Undefined.Value)
            {
                mapFunction = mapFn as FunctionInstance;
                if (mapFunction == null)
                    throw new JavaScriptException(ErrorType.TypeError, "TypedArray.from: the map function is not a function.");
            }

            if (source == Undefined.Value || source == Null.Value)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot convert {TypeConverter.ToString(source)} to an object.");
            var usingIterator = TypeConverter.ToObject(engine, source).GetMethod(Symbol.Iterator);
            if (usingIterator != null)
            {
                var values = new List<object>();
                var iterator = IteratorRecord.FromMethod(source, usingIterator);
                while (iterator.MoveNext())
                    values.Add(iterator.Current);
                var target = TypedArrayInstance.CreateFromConstructor(constructor, values.Count);
                for (int k = 0; k < values.Count; k++)
                {
                    object value = mapFunction != null ? mapFunction.CallFromNative("from", thisArg, values[k], k) : values[k];
                    target.SetPropertyValue((uint)k, value, target, throwOnError: true);
                }
                return target;
            }
            else
            {
                var arrayLike = TypeConverter.ToObject(engine, source);
                double length = ArrayInstance.GetLengthOfArrayLike(arrayLike);
                var target = TypedArrayInstance.CreateFromConstructor(constructor, (int)length);
                for (uint k = 0; k < length; k++)
                {
                    object value = arrayLike[k];
                    if (mapFunction != null)
                        value = mapFunction.CallFromNative("from", thisArg, value, (int)k);
                    target.SetPropertyValue(k, value, target, throwOnError: true);
                }
                return target;
            }
        }

        /// <summary>
        /// Creates a new typed array with a variable number of elements.
        /// </summary>
        /// <param name="elements"> Elements of which to create the typed array. </param>
        /// <returns> A new typed array with the given elements. </returns>
        public TypedArrayInstance Of(params object[] elements)
        {
            return Of(this, elements);
        }

        /// <summary>
        /// Creates a new typed array with a variable number of elements, using the this value as
        /// the constructor.
        /// </summary>
        /// <param name="thisObj"> The constructor. </param>
        /// <param name="elements"> Elements of which to create the typed array. </param>
        /// <returns> A new typed array with the given elements. </returns>
        [JSInternalFunction(Name = "of", Flags = JSFunctionFlags.HasThisObject, Length = 0)]
        public static TypedArrayInstance Of(object thisObj, params object[] elements)
        {
            if (!(thisObj is FunctionInstance constructor) || !constructor.IsConstructor)
                throw new JavaScriptException(ErrorType.TypeError, "TypedArray.of: the this value is not a constructor.");
            var result = TypedArrayInstance.CreateFromConstructor(constructor, elements.Length);
            for (int k = 0; k < elements.Length; k++)
                result.SetPropertyValue((uint)k, elements[k], result, throwOnError: true);
            return result;
        }
    }
}
