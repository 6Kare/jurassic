using System;
using System.Collections.Generic;
using System.Text;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents a typed array instance.
    /// </summary>
    public partial class TypedArrayInstance : ObjectInstance
    {
        private TypedArrayType type;
        private ArrayBufferInstance buffer;
        private int byteOffset;

        // The length in elements, or -1 if the length tracks the length of a resizable buffer.
        private int arrayLength;

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new typed array instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="type"> Defines the element type and behaviour of the typed array. </param>
        /// <param name="buffer"> An existing ArrayBuffer to use as the storage for the new
        /// TypedArray object. </param>
        /// <param name="byteOffset"> The offset, in bytes, to the first byte in the specified
        /// buffer for the new view to reference. If not specified, the TypedArray will start
        /// with the first byte. </param>
        /// <param name="length"> The length (in elements) of the typed array, or -1 if the length
        /// tracks the length of a resizable buffer. </param>
        internal TypedArrayInstance(ObjectInstance prototype, TypedArrayType type, ArrayBufferInstance buffer, int byteOffset, int length)
            : base(prototype)
        {
            UseExoticSchema();
            this.type = type;
            this.buffer = buffer;
            this.byteOffset = byteOffset;
            this.arrayLength = length;
        }

        /// <summary>
        /// Creates the %TypedArray% prototype object, shared by the prototypes of all the typed
        /// array constructors.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the %TypedArray% constructor. </param>
        /// <param name="declarativeProperties"> The result of calling <see cref="GetDeclarativeProperties(ScriptEngine)"/>. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, TypedArrayConstructor constructor, List<PropertyNameAndValue> declarativeProperties)
        {
            var result = engine.Object.Construct();

            var properties = new List<PropertyNameAndValue>(declarativeProperties.Count + 4);
            properties.AddRange(declarativeProperties);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));

            // From the spec: the initial value of the @@iterator property is the same function
            // object as the initial value of the %TypedArray%.prototype.values property.
            PropertyNameAndValue valuesProperty = properties.Find(p => "values".Equals(p.Key));
            if (valuesProperty == null)
                throw new InvalidOperationException("Expected values property.");
            properties.Add(new PropertyNameAndValue(Symbol.Iterator, valuesProperty.Value, PropertyAttributes.NonEnumerable));

            // %TypedArray%.prototype.toString is the same function object as
            // Array.prototype.toString.
            properties.Add(new PropertyNameAndValue("toString", engine.Array.InstancePrototype["toString"], PropertyAttributes.NonEnumerable));

            // get %TypedArray%.prototype [ @@toStringTag ] returns undefined, rather than
            // throwing, if the this value is not a typed array.
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, new PropertyDescriptor(
                new ClrStubFunction(engine, "get [Symbol.toStringTag]", 0,
                    (e, thisObj, args) => thisObj is TypedArrayInstance typedArray ? (object)typedArray.type.ToString() : Undefined.Value),
                null, PropertyAttributes.Configurable)));

            result.InitializeProperties(properties);
            return result;
        }

        /// <summary>
        /// Speeds up initialization by only calling GetDeclarativeProperties once.
        /// </summary>
        /// <param name="engine"></param>
        /// <returns></returns>
        internal static List<PropertyNameAndValue> ScriptEngine_GetDeclarativeProperties(ScriptEngine engine)
        {
            return GetDeclarativeProperties(engine);
        }



        //     .NET PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// The type of each element in the array.
        /// </summary>
        public TypedArrayType Type
        {
            get { return this.type; }
        }

        /// <summary>
        /// Gets or sets the item at the given index.  Out of range indices return undefined, and
        /// setting them has no effect.
        /// </summary>
        /// <param name="index"> The array index. </param>
        /// <returns> The value of the item at the given index. </returns>
        public new object this[int index]
        {
            get { return GetElement(index); }
            set { SetElement(index, value); }
        }

        /// <summary>
        /// The data storage size, in bytes, of each array element.
        /// </summary>
        internal int BytesPerElement
        {
            get { return TypedArrayElements.ElementSize(this.type); }
        }

        /// <summary>
        /// Indicates whether the buffer is detached or too small for the typed array
        /// (IsTypedArrayOutOfBounds).
        /// </summary>
        internal bool IsOutOfBounds
        {
            get
            {
                if (this.buffer.IsDetached)
                    return true;
                int bufferByteLength = this.buffer.ByteLength;
                if (this.byteOffset > bufferByteLength)
                    return true;
                if (this.arrayLength < 0)
                    return false;
                return this.byteOffset + (long)this.arrayLength * BytesPerElement > bufferByteLength;
            }
        }

        /// <summary>
        /// The current length, in elements, or zero if the typed array is out of bounds
        /// (TypedArrayLength).
        /// </summary>
        internal int CurrentLength
        {
            get
            {
                if (IsOutOfBounds)
                    return 0;
                if (this.arrayLength >= 0)
                    return this.arrayLength;
                return (this.buffer.ByteLength - this.byteOffset) / BytesPerElement;
            }
        }

        /// <summary>
        /// Indicates whether the length of the typed array cannot change
        /// (IsTypedArrayFixedLength).
        /// </summary>
        internal bool IsFixedLength
        {
            get { return this.arrayLength >= 0 && this.buffer.IsFixedLength; }
        }

        /// <summary>
        /// Indicates whether the typed array holds BigInts.
        /// </summary>
        private bool IsBigInt
        {
            get { return TypedArrayElements.IsBigInt(this.type); }
        }



        //     ELEMENT ACCESS
        //_________________________________________________________________________________________

        /// <summary>
        /// Implements IsValidIntegerIndex.
        /// </summary>
        /// <param name="index"> The numeric index. </param>
        /// <returns> <c>true</c> if the index refers to an element. </returns>
        internal bool IsValidIntegerIndex(double index)
        {
            if (this.buffer.IsDetached)
                return false;
            if (index != Math.Floor(index) || double.IsInfinity(index))
                return false;
            if (index == 0 && double.IsNegative(index))
                return false;
            return index >= 0 && index < CurrentLength;
        }

        /// <summary>
        /// Reads the element at a valid index.
        /// </summary>
        private object ReadElement(int index)
        {
            return TypedArrayElements.Read(this.buffer.Buffer, this.byteOffset + index * BytesPerElement, this.type);
        }

        /// <summary>
        /// Writes a value, already converted by <see cref="TypedArrayElements.ToNumeric"/>, to a
        /// valid index.
        /// </summary>
        private void WriteElement(int index, object numericValue)
        {
            TypedArrayElements.Write(this.buffer.Buffer, this.byteOffset + index * BytesPerElement, this.type, numericValue);
        }

        /// <summary>
        /// Implements TypedArrayGetElement.
        /// </summary>
        /// <param name="index"> The numeric index. </param>
        /// <returns> The element value, or undefined if the index is not valid. </returns>
        internal object GetElement(double index)
        {
            if (!IsValidIntegerIndex(index))
                return Undefined.Value;
            return ReadElement((int)index);
        }

        /// <summary>
        /// Implements TypedArraySetElement: the value is converted first, and then written if the
        /// index is (still) valid.
        /// </summary>
        /// <param name="index"> The numeric index. </param>
        /// <param name="value"> The value to write. </param>
        internal void SetElement(double index, object value)
        {
            object numericValue = TypedArrayElements.ToNumeric(this.type, value);
            if (IsValidIntegerIndex(index))
                WriteElement((int)index, numericValue);
        }

        /// <summary>
        /// Implements CanonicalNumericIndexString, for keys that are not array indices.
        /// </summary>
        /// <param name="key"> The property key. </param>
        /// <param name="index"> The numeric index, if the key is a canonical numeric string. </param>
        /// <returns> <c>true</c> if the key is a canonical numeric string. </returns>
        private static bool TryGetNumericIndex(object key, out double index)
        {
            index = 0;
            if (!(key is string str) || str.Length == 0)
                return false;
            char c = str[0];
            if ((c < '0' || c > '9') && c != '-' && c != 'I' && c != 'N')
                return false;
            if (str == "-0")
            {
                index = -0.0;
                return true;
            }
            double number = TypeConverter.ToNumber(str);
            if (TypeConverter.ToString(number) != str)
                return false;
            index = number;
            return true;
        }

        /// <summary>
        /// Gets the integer index that a property key refers to.
        /// </summary>
        /// <param name="key"> The property key. </param>
        /// <param name="index"> The numeric index, if the key is numeric. </param>
        /// <returns> <c>true</c> if the key is an array index or another canonical numeric
        /// string. </returns>
        private static bool TryGetIndex(object key, out double index)
        {
            uint arrayIndex = ArrayInstance.ParseArrayIndex(key);
            if (arrayIndex != uint.MaxValue)
            {
                index = arrayIndex;
                return true;
            }
            return TryGetNumericIndex(key, out index);
        }

        /// <summary>
        /// Indicates whether a property key is an array index or another canonical numeric
        /// string, which typed arrays handle as (possibly invalid) element indices.
        /// </summary>
        /// <param name="key"> The property key. </param>
        internal static bool IsNumericKey(object key)
        {
            return TryGetIndex(key, out _);
        }

        /// <summary>
        /// Validates the this value of a typed array method (ValidateTypedArray).
        /// </summary>
        /// <param name="value"> The value to validate. </param>
        /// <returns> The typed array. </returns>
        internal static TypedArrayInstance Validate(object value)
        {
            if (!(value is TypedArrayInstance typedArray))
                throw new JavaScriptException(ErrorType.TypeError, "The value is not a typed array.");
            if (typedArray.IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The typed array is detached or out of bounds.");
            return typedArray;
        }

        /// <summary>
        /// Throws a TypeError if the typed array is detached or out of bounds, and otherwise
        /// returns its length.
        /// </summary>
        private int ValidateAndGetLength()
        {
            if (IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The typed array is detached or out of bounds.");
            return CurrentLength;
        }

        /// <summary>
        /// Implements TypedArrayCreateFromConstructor.
        /// </summary>
        /// <param name="constructor"> The constructor. </param>
        /// <param name="arguments"> The constructor arguments.  A single int argument is the
        /// minimum length of the new typed array. </param>
        /// <returns> The new typed array. </returns>
        internal static TypedArrayInstance CreateFromConstructor(FunctionInstance constructor, params object[] arguments)
        {
            if (!constructor.IsConstructor)
                throw new JavaScriptException(ErrorType.TypeError, "The species value is not a constructor.");
            var result = Validate(constructor.ConstructLateBound(constructor, arguments));
            if (arguments.Length == 1 && arguments[0] is int length && result.CurrentLength < length)
                throw new JavaScriptException(ErrorType.TypeError, "The new typed array is too short.");
            return result;
        }

        /// <summary>
        /// Implements TypedArraySpeciesCreate.
        /// </summary>
        /// <param name="arguments"> The constructor arguments. </param>
        /// <returns> The new typed array. </returns>
        private TypedArrayInstance SpeciesCreate(params object[] arguments)
        {
            var defaultConstructor = Engine.GetTypedArrayConstructor(this.type);
            var constructor = TypeUtilities.GetSpeciesConstructor(this, defaultConstructor);
            var result = CreateFromConstructor(constructor, arguments);
            if (result.IsBigInt != IsBigInt)
                throw new JavaScriptException(ErrorType.TypeError, "Cannot mix BigInt and other types, use explicit conversions.");
            return result;
        }

        /// <summary>
        /// Implements TypedArrayCreateSameType.
        /// </summary>
        /// <param name="length"> The length of the new typed array. </param>
        /// <returns> The new typed array. </returns>
        private TypedArrayInstance CreateSameType(int length)
        {
            return CreateFromConstructor(Engine.GetTypedArrayConstructor(this.type), length);
        }

        /// <summary>
        /// Converts a relative index argument to an index between 0 and <paramref name="length"/>.
        /// </summary>
        private static int RelativeIndex(object value, int length, int defaultValue)
        {
            if (value == null || value == Undefined.Value)
                return defaultValue;
            double relative = ArrayInstance.ToIntegerOrInfinity(value);
            if (relative < 0)
                return (int)Math.Max(length + relative, 0);
            return (int)Math.Min(relative, length);
        }

        /// <summary>
        /// Gets the callback function argument, or throws a TypeError.
        /// </summary>
        private static FunctionInstance GetCallback(object callbackFunction, string methodName)
        {
            if (callbackFunction is FunctionInstance function)
                return function;
            throw new JavaScriptException(ErrorType.TypeError, $"The callback passed to TypedArray.prototype.{methodName} must be a function.");
        }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Indicates whether this object might have array-indexed properties.
        /// </summary>
        internal override bool MayHaveIndexedProperties
        {
            get { return true; }
        }

        /// <summary>
        /// Gets an enumerable list of every property name associated with this object: the
        /// element indices, followed by the other properties.
        /// </summary>
        public override IEnumerable<object> OwnKeys
        {
            get
            {
                int length = CurrentLength;
                for (int i = 0; i < length; i++)
                    yield return i.ToString();
                foreach (var key in base.OwnKeys)
                    yield return key;
            }
        }

        /// <summary>
        /// Makes this object non-extensible.  This fails if the length of the typed array can
        /// change.
        /// </summary>
        internal override bool PreventExtensions(bool throwOnError)
        {
            if (!IsFixedLength)
            {
                if (throwOnError)
                    throw new JavaScriptException(ErrorType.TypeError, "Cannot prevent extensions of a variable-length typed array.");
                return false;
            }
            return base.PreventExtensions(throwOnError);
        }

        /// <summary>
        /// Determines if a property with the given name exists.
        /// </summary>
        public override bool HasProperty(object key)
        {
            if (TryGetIndex(key, out double index))
                return IsValidIntegerIndex(index);
            return base.HasProperty(key);
        }

        /// <summary>
        /// Gets the value of the element with the given index.
        /// </summary>
        protected override object GetPropertyValue(uint index, object thisValue)
        {
            return GetElement(index);
        }

        /// <summary>
        /// Gets the value of the property with the given key.
        /// </summary>
        public override object GetPropertyValue(object key, object thisValue)
        {
            if (TryGetIndex(key, out double index))
                return GetElement(index);
            return base.GetPropertyValue(key, thisValue);
        }

        /// <summary>
        /// Gets the value of the property with the given name.
        /// </summary>
        public override object GetPropertyValue(PropertyReference propertyReference)
        {
            if (TryGetIndex(propertyReference.Name, out double index))
                return GetElement(index);
            return base.GetPropertyValue(propertyReference);
        }

        /// <summary>
        /// Gets the value of a named property; used when this object is in the prototype chain of
        /// another object.
        /// </summary>
        internal override object GetNamedPropertyValue(object key, object thisValue)
        {
            if (TryGetNumericIndex(key, out double index))
                return GetElement(index);
            return base.GetNamedPropertyValue(key, thisValue);
        }

        /// <summary>
        /// Gets a descriptor for the element with the given index.
        /// </summary>
        public override PropertyDescriptor GetOwnPropertyDescriptor(uint index)
        {
            if (!IsValidIntegerIndex(index))
                return PropertyDescriptor.Missing;
            return new PropertyDescriptor(ReadElement((int)index), PropertyAttributes.FullAccess);
        }

        /// <summary>
        /// Gets a descriptor for the property with the given key.
        /// </summary>
        public override PropertyDescriptor GetOwnPropertyDescriptor(object key)
        {
            if (ArrayInstance.ParseArrayIndex(key) == uint.MaxValue && TryGetNumericIndex(key, out _))
                return PropertyDescriptor.Missing;
            return base.GetOwnPropertyDescriptor(key);
        }

        /// <summary>
        /// Sets the value of the element with the given index.
        /// </summary>
        public override bool SetPropertyValue(uint index, object value, object thisValue, bool throwOnError)
        {
            return SetIndexedValue(index, index.ToString(), value, thisValue, throwOnError);
        }

        /// <summary>
        /// Sets the value of the property with the given key.
        /// </summary>
        public override bool SetPropertyValue(object key, object value, object thisValue, bool throwOnError)
        {
            if (TryGetIndex(key, out double index))
                return SetIndexedValue(index, key, value, thisValue, throwOnError);
            return base.SetPropertyValue(key, value, thisValue, throwOnError);
        }

        /// <summary>
        /// Sets the value of the property with the given name.
        /// </summary>
        public override bool SetPropertyValue(PropertyReference propertyReference, object value, object thisValue, bool throwOnError)
        {
            if (TryGetIndex(propertyReference.Name, out double index))
                return SetIndexedValue(index, propertyReference.Name, value, thisValue, throwOnError);
            return base.SetPropertyValue(propertyReference, value, thisValue, throwOnError);
        }

        /// <summary>
        /// Implements [[Set]] for numeric keys.
        /// </summary>
        private bool SetIndexedValue(double index, object key, object value, object thisValue, bool throwOnError)
        {
            if (thisValue == null || thisValue == this)
            {
                SetElement(index, value);
                return true;
            }
            if (!IsValidIntegerIndex(index))
                return true;

            // OrdinarySet with a different receiver: the element is a writable data property, so
            // the receiver gets an own data property.
            if (thisValue is ObjectInstance receiver)
            {
                var existing = receiver.GetOwnPropertyDescriptor(key);
                if (!existing.Exists)
                    return receiver.DefineProperty(key, new PropertyDescriptor(value, PropertyAttributes.FullAccess), throwOnError);
                if (!existing.IsAccessor && existing.IsWritable)
                    return receiver.DefineProperty(key, new PropertyDescriptor(value, existing.Attributes), throwOnError);
            }
            if (throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot set property '{key}'.");
            return false;
        }

        /// <summary>
        /// Deletes the element with the given index.  Elements cannot be deleted.
        /// </summary>
        public override bool Delete(uint index, bool throwOnError)
        {
            return DeleteIndexedValue(index, throwOnError);
        }

        /// <summary>
        /// Deletes the property with the given key.
        /// </summary>
        public override bool Delete(object key, bool throwOnError)
        {
            if (TryGetIndex(key, out double index))
                return DeleteIndexedValue(index, throwOnError);
            return base.Delete(key, throwOnError);
        }

        /// <summary>
        /// Implements [[Delete]] for numeric keys.
        /// </summary>
        private bool DeleteIndexedValue(double index, bool throwOnError)
        {
            if (!IsValidIntegerIndex(index))
                return true;
            if (throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, "Typed array elements cannot be deleted.");
            return false;
        }

        /// <summary>
        /// Defines or redefines the value and attributes of a property.
        /// </summary>
        public override bool DefineProperty(object key, PropertyDescriptor descriptor, bool throwOnError)
        {
            if (!TryGetIndex(key, out double index))
                return base.DefineProperty(key, descriptor, throwOnError);
            if (IsValidIntegerIndex(index) && descriptor.IsConfigurable && descriptor.IsEnumerable &&
                !descriptor.IsAccessor && descriptor.IsWritable)
            {
                SetElement(index, descriptor.Value ?? Undefined.Value);
                return true;
            }
            if (throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot redefine property: {key}");
            return false;
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// The ArrayBuffer referenced by the TypedArray at construction time.
        /// </summary>
        [JSProperty(Name = "buffer")]
        public ArrayBufferInstance Buffer
        {
            get { return this.buffer; }
        }

        /// <summary>
        /// The offset (in bytes) of the typed array from the start of its ArrayBuffer, or zero
        /// if the typed array is out of bounds.
        /// </summary>
        [JSProperty(Name = "byteOffset")]
        public int ByteOffset
        {
            get { return IsOutOfBounds ? 0 : this.byteOffset; }
        }

        /// <summary>
        /// The length (in bytes) of the typed array, or zero if the typed array is out of bounds.
        /// </summary>
        [JSProperty(Name = "byteLength")]
        public int ByteLength
        {
            get { return CurrentLength * BytesPerElement; }
        }

        /// <summary>
        /// The length (in elements) of the typed array, or zero if the typed array is out of
        /// bounds.
        /// </summary>
        [JSProperty(Name = "length")]
        public int Length
        {
            get { return CurrentLength; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns the element at the given index; negative indices count back from the end.
        /// </summary>
        /// <param name="index"> The index of the element. </param>
        /// <returns> The element, or undefined if the index is out of range. </returns>
        [JSInternalFunction(Name = "at", Length = 1)]
        public object At(object index)
        {
            int length = ValidateAndGetLength();
            double relativeIndex = ArrayInstance.ToIntegerOrInfinity(index ?? Undefined.Value);
            double k = relativeIndex >= 0 ? relativeIndex : length + relativeIndex;
            if (k < 0 || k >= length)
                return Undefined.Value;
            return GetElement(k);
        }

        /// <summary>
        /// Copies the sequence of array elements within the array to the position starting at
        /// target.
        /// </summary>
        /// <param name="target"> Target start index position where to copy the elements to. </param>
        /// <param name="start"> Source start index position where to start copying elements from. </param>
        /// <param name="end"> Optional. Source end index position where to end copying elements from. </param>
        /// <returns> The array that was operated on. </returns>
        [JSInternalFunction(Name = "copyWithin", Length = 2)]
        public ObjectInstance CopyWithin(object target, object start, object end = null)
        {
            int length = ValidateAndGetLength();
            int targetIndex = RelativeIndex(target ?? Undefined.Value, length, 0);
            int startIndex = RelativeIndex(start ?? Undefined.Value, length, 0);
            int endIndex = RelativeIndex(end, length, length);
            int count = Math.Min(endIndex - startIndex, length - targetIndex);
            if (count > 0)
            {
                length = ValidateAndGetLength();
                int elementSize = BytesPerElement;
                long bufferByteLimit = (long)length * elementSize + this.byteOffset;
                long toByteIndex = (long)targetIndex * elementSize + this.byteOffset;
                long fromByteIndex = (long)startIndex * elementSize + this.byteOffset;
                long countBytes = (long)count * elementSize;
                countBytes = Math.Min(countBytes, Math.Min(bufferByteLimit - fromByteIndex, bufferByteLimit - toByteIndex));
                if (countBytes > 0)
                    Array.Copy(this.buffer.Buffer, fromByteIndex, this.buffer.Buffer, toByteIndex, countBytes);
            }
            return this;
        }

        /// <summary>
        /// Returns a new array iterator object that contains the key/value pairs for each index in
        /// the array.
        /// </summary>
        [JSInternalFunction(Name = "entries")]
        public ObjectInstance Entries()
        {
            ValidateAndGetLength();
            return new ArrayIterator(Engine.ArrayIteratorPrototype, this, ArrayIterator.Kind.KeyAndValue);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the keys for each index in the array.
        /// </summary>
        [JSInternalFunction(Name = "keys")]
        public ObjectInstance Keys()
        {
            ValidateAndGetLength();
            return new ArrayIterator(Engine.ArrayIteratorPrototype, this, ArrayIterator.Kind.Key);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the values for each index in the
        /// array.
        /// </summary>
        [JSInternalFunction(Name = "values")]
        public ObjectInstance Values()
        {
            ValidateAndGetLength();
            return new ArrayIterator(Engine.ArrayIteratorPrototype, this, ArrayIterator.Kind.Value);
        }

        /// <summary>
        /// Determines if every element of the array matches criteria defined by the given
        /// user-defined function.
        /// </summary>
        [JSInternalFunction(Name = "every", Length = 1)]
        public bool Every(object callbackFunction, object context = null)
        {
            int length = ValidateAndGetLength();
            var callback = GetCallback(callbackFunction, "every");
            for (int k = 0; k < length; k++)
            {
                if (!TypeConverter.ToBoolean(callback.CallFromNative("every", context ?? Undefined.Value, GetElement(k), k, this)))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Determines if at least one element of the array matches criteria defined by the given
        /// user-defined function.
        /// </summary>
        [JSInternalFunction(Name = "some", Length = 1)]
        public bool Some(object callbackFunction, object context = null)
        {
            int length = ValidateAndGetLength();
            var callback = GetCallback(callbackFunction, "some");
            for (int k = 0; k < length; k++)
            {
                if (TypeConverter.ToBoolean(callback.CallFromNative("some", context ?? Undefined.Value, GetElement(k), k, this)))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Calls the given user-defined function once per element in the array.
        /// </summary>
        [JSInternalFunction(Name = "forEach", Length = 1)]
        public void ForEach(object callbackFunction, object context = null)
        {
            int length = ValidateAndGetLength();
            var callback = GetCallback(callbackFunction, "forEach");
            for (int k = 0; k < length; k++)
                callback.CallFromNative("forEach", context ?? Undefined.Value, GetElement(k), k, this);
        }

        /// <summary>
        /// Fills the elements of the array from a start index to an end index with a value.
        /// </summary>
        /// <param name="value"> The value to fill the array with. </param>
        /// <param name="start"> Optional. Start index. Defaults to 0. </param>
        /// <param name="end"> Optional. End index (exclusive). Defaults to the length of the array. </param>
        /// <returns> The array that is being operated on. </returns>
        [JSInternalFunction(Name = "fill", Length = 1)]
        public ObjectInstance Fill(object value, object start = null, object end = null)
        {
            int length = ValidateAndGetLength();
            object numericValue = TypedArrayElements.ToNumeric(this.type, value ?? Undefined.Value);
            int startIndex = RelativeIndex(start, length, 0);
            int endIndex = RelativeIndex(end, length, length);
            length = ValidateAndGetLength();
            endIndex = Math.Min(endIndex, length);
            for (int k = startIndex; k < endIndex; k++)
                WriteElement(k, numericValue);
            return this;
        }

        /// <summary>
        /// Creates a new typed array with the elements that pass the test implemented by the given
        /// function.
        /// </summary>
        [JSInternalFunction(Name = "filter", Length = 1)]
        public TypedArrayInstance Filter(object callbackFunction, object context = null)
        {
            int length = ValidateAndGetLength();
            var callback = GetCallback(callbackFunction, "filter");
            var kept = new List<object>();
            for (int k = 0; k < length; k++)
            {
                object value = GetElement(k);
                if (TypeConverter.ToBoolean(callback.CallFromNative("filter", context ?? Undefined.Value, value, k, this)))
                    kept.Add(value);
            }
            var result = SpeciesCreate(kept.Count);
            for (int n = 0; n < kept.Count; n++)
                result.SetPropertyValue((uint)n, kept[n], result, throwOnError: true);
            return result;
        }

        /// <summary>
        /// Returns the first element that satisfies the given function.
        /// </summary>
        [JSInternalFunction(Name = "find", Length = 1)]
        public object Find(object callbackFunction, object context = null)
        {
            int index = FindViaPredicate(callbackFunction, context, "find", ascending: true, out object value);
            return index >= 0 ? value : Undefined.Value;
        }

        /// <summary>
        /// Returns the index of the first element that satisfies the given function.
        /// </summary>
        [JSInternalFunction(Name = "findIndex", Length = 1)]
        public int FindIndex(object callbackFunction, object context = null)
        {
            return FindViaPredicate(callbackFunction, context, "findIndex", ascending: true, out _);
        }

        /// <summary>
        /// Returns the last element that satisfies the given function.
        /// </summary>
        [JSInternalFunction(Name = "findLast", Length = 1)]
        public object FindLast(object callbackFunction, object context = null)
        {
            int index = FindViaPredicate(callbackFunction, context, "findLast", ascending: false, out object value);
            return index >= 0 ? value : Undefined.Value;
        }

        /// <summary>
        /// Returns the index of the last element that satisfies the given function.
        /// </summary>
        [JSInternalFunction(Name = "findLastIndex", Length = 1)]
        public int FindLastIndex(object callbackFunction, object context = null)
        {
            return FindViaPredicate(callbackFunction, context, "findLastIndex", ascending: false, out _);
        }

        /// <summary>
        /// Implements FindViaPredicate.
        /// </summary>
        private int FindViaPredicate(object callbackFunction, object context, string methodName, bool ascending, out object value)
        {
            int length = ValidateAndGetLength();
            var callback = GetCallback(callbackFunction, methodName);
            for (int i = 0; i < length; i++)
            {
                int k = ascending ? i : length - 1 - i;
                value = GetElement(k);
                if (TypeConverter.ToBoolean(callback.CallFromNative(methodName, context ?? Undefined.Value, value, k, this)))
                    return k;
            }
            value = Undefined.Value;
            return -1;
        }

        /// <summary>
        /// Determines whether the array contains the given value (using SameValueZero).
        /// </summary>
        /// <param name="searchElement"> The value to search for. </param>
        /// <param name="fromIndex"> The index to start searching. </param>
        /// <returns> <c>true</c> if the value was found. </returns>
        [JSInternalFunction(Name = "includes", Length = 1)]
        public bool Includes(object searchElement, object fromIndex = null)
        {
            int length = ValidateAndGetLength();
            if (length == 0)
                return false;
            double n = ArrayInstance.ToIntegerOrInfinity(fromIndex ?? Undefined.Value);
            if (double.IsPositiveInfinity(n))
                return false;
            double k = n >= 0 ? n : Math.Max(length + n, 0);
            for (; k < length; k++)
            {
                if (TypeComparer.SameValueZero(GetElement(k), searchElement ?? Undefined.Value))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Returns the index of the given search element in the array, or <c>-1</c>.
        /// </summary>
        /// <param name="searchElement"> The value to search for. </param>
        /// <param name="fromIndex"> The array index to start searching. </param>
        [JSInternalFunction(Name = "indexOf", Length = 1)]
        public int IndexOf(object searchElement, object fromIndex = null)
        {
            int length = ValidateAndGetLength();
            if (length == 0)
                return -1;
            double n = ArrayInstance.ToIntegerOrInfinity(fromIndex ?? Undefined.Value);
            if (double.IsPositiveInfinity(n))
                return -1;
            double k = n >= 0 ? n : Math.Max(length + n, 0);
            for (; k < length; k++)
            {
                if (IsValidIntegerIndex(k) && TypeComparer.StrictEquals(ReadElement((int)k), searchElement ?? Undefined.Value))
                    return (int)k;
            }
            return -1;
        }

        /// <summary>
        /// Returns the index of the last occurrence of the given search element in the array, or
        /// <c>-1</c>.
        /// </summary>
        /// <param name="thisObj"> The typed array. </param>
        /// <param name="searchElement"> The value to search for. </param>
        /// <param name="fromIndex"> The array index to start searching backwards from, if
        /// present. </param>
        [JSInternalFunction(Name = "lastIndexOf", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static int LastIndexOf(ObjectInstance thisObj, object searchElement, params object[] fromIndex)
        {
            var typedArray = Validate(thisObj);
            int length = typedArray.CurrentLength;
            if (length == 0)
                return -1;
            double n = fromIndex.Length > 0 ? ArrayInstance.ToIntegerOrInfinity(fromIndex[0] ?? Undefined.Value) : length - 1;
            if (double.IsNegativeInfinity(n))
                return -1;
            double k = n >= 0 ? Math.Min(n, length - 1) : length + n;
            for (; k >= 0; k--)
            {
                if (typedArray.IsValidIntegerIndex(k) && TypeComparer.StrictEquals(typedArray.ReadElement((int)k), searchElement ?? Undefined.Value))
                    return (int)k;
            }
            return -1;
        }

        /// <summary>
        /// Joins the elements of the array, separated by the given separator (default ",").
        /// </summary>
        /// <param name="separator"> The string to use as a separator. </param>
        /// <returns> A string that consists of the element values separated by the separator. </returns>
        [JSInternalFunction(Name = "join", Length = 1)]
        public string Join(object separator = null)
        {
            int length = ValidateAndGetLength();
            string sep = separator == null || separator == Undefined.Value ? "," : TypeConverter.ToString(separator);
            var result = new StringBuilder();
            for (int k = 0; k < length; k++)
            {
                if (k > 0)
                    result.Append(sep);
                object element = GetElement(k);
                if (element != Undefined.Value)
                    result.Append(TypeConverter.ToString(element));
            }
            return result.ToString();
        }

        /// <summary>
        /// Creates a new typed array with the results of calling the given function on every
        /// element.
        /// </summary>
        [JSInternalFunction(Name = "map", Length = 1)]
        public TypedArrayInstance Map(object callbackFunction, object context = null)
        {
            int length = ValidateAndGetLength();
            var callback = GetCallback(callbackFunction, "map");
            var result = SpeciesCreate(length);
            for (int k = 0; k < length; k++)
            {
                object mappedValue = callback.CallFromNative("map", context ?? Undefined.Value, GetElement(k), k, this);
                result.SetPropertyValue((uint)k, mappedValue, result, throwOnError: true);
            }
            return result;
        }

        /// <summary>
        /// Accumulates a single value by calling a user-defined function for each element.
        /// </summary>
        /// <param name="thisObj"> The typed array. </param>
        /// <param name="callbackFunction"> The function to call. </param>
        /// <param name="initialValue"> The initial accumulated value, if present. </param>
        [JSInternalFunction(Name = "reduce", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object Reduce(ObjectInstance thisObj, object callbackFunction, params object[] initialValue)
        {
            return Reduce(thisObj, callbackFunction, initialValue, "reduce", ascending: true);
        }

        /// <summary>
        /// Accumulates a single value by calling a user-defined function for each element,
        /// starting with the last element.
        /// </summary>
        /// <param name="thisObj"> The typed array. </param>
        /// <param name="callbackFunction"> The function to call. </param>
        /// <param name="initialValue"> The initial accumulated value, if present. </param>
        [JSInternalFunction(Name = "reduceRight", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object ReduceRight(ObjectInstance thisObj, object callbackFunction, params object[] initialValue)
        {
            return Reduce(thisObj, callbackFunction, initialValue, "reduceRight", ascending: false);
        }

        /// <summary>
        /// Implements reduce and reduceRight.
        /// </summary>
        private static object Reduce(ObjectInstance thisObj, object callbackFunction, object[] initialValue, string methodName, bool ascending)
        {
            var typedArray = Validate(thisObj);
            int length = typedArray.CurrentLength;
            var callback = GetCallback(callbackFunction, methodName);
            if (length == 0 && initialValue.Length == 0)
                throw new JavaScriptException(ErrorType.TypeError, "Reduce of empty array with no initial value.");
            int i = 0;
            object accumulator;
            if (initialValue.Length > 0)
                accumulator = initialValue[0] ?? Undefined.Value;
            else
            {
                accumulator = typedArray.GetElement(ascending ? 0 : length - 1);
                i = 1;
            }
            for (; i < length; i++)
            {
                int k = ascending ? i : length - 1 - i;
                accumulator = callback.CallFromNative(methodName, Undefined.Value, accumulator, typedArray.GetElement(k), k, typedArray);
            }
            return accumulator;
        }

        /// <summary>
        /// Reverses the order of the elements in the array.
        /// </summary>
        /// <returns> The array that is being operated on. </returns>
        [JSInternalFunction(Name = "reverse")]
        public TypedArrayInstance Reverse()
        {
            int length = ValidateAndGetLength();
            for (int lower = 0, upper = length - 1; lower < upper; lower++, upper--)
            {
                object lowerValue = ReadElement(lower);
                WriteElement(lower, ReadElement(upper));
                WriteElement(upper, lowerValue);
            }
            return this;
        }

        /// <summary>
        /// Stores multiple values in the typed array, reading input values from a typed array or
        /// an array-like object.
        /// </summary>
        /// <param name="source"> The values to store. </param>
        /// <param name="offset"> The offset into the target array at which to begin writing values
        /// from the source array. </param>
        [JSInternalFunction(Name = "set", Length = 1)]
        public void Set(object source, object offset = null)
        {
            double targetOffset = ArrayInstance.ToIntegerOrInfinity(offset ?? Undefined.Value);
            if (targetOffset < 0)
                throw new JavaScriptException(ErrorType.RangeError, "Start offset cannot be negative");
            if (source is TypedArrayInstance typedArray)
                SetFromTypedArray(targetOffset, typedArray);
            else
                SetFromArrayLike(targetOffset, source ?? Undefined.Value);
        }

        /// <summary>
        /// Implements SetTypedArrayFromTypedArray.
        /// </summary>
        private void SetFromTypedArray(double targetOffset, TypedArrayInstance source)
        {
            int targetLength = ValidateAndGetLength();
            if (source.IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The source typed array is detached or out of bounds.");
            int sourceLength = source.CurrentLength;
            if (double.IsPositiveInfinity(targetOffset) || sourceLength + targetOffset > targetLength)
                throw new JavaScriptException(ErrorType.RangeError, "Source array is too large");
            if (IsBigInt != source.IsBigInt)
                throw new JavaScriptException(ErrorType.TypeError, "Cannot mix BigInt and other types, use explicit conversions.");

            // Copy the source data first, in case the arrays overlap.
            int sourceElementSize = source.BytesPerElement;
            var sourceData = new byte[sourceLength * sourceElementSize];
            Array.Copy(source.buffer.Buffer, source.byteOffset, sourceData, 0, sourceData.Length);
            int targetIndex = (int)targetOffset;
            if (source.type == this.type)
                Array.Copy(sourceData, 0, this.buffer.Buffer, this.byteOffset + targetIndex * BytesPerElement, sourceData.Length);
            else
            {
                for (int i = 0; i < sourceLength; i++)
                    WriteElement(targetIndex + i, TypedArrayElements.Read(sourceData, i * sourceElementSize, source.type));
            }
        }

        /// <summary>
        /// Implements SetTypedArrayFromArrayLike.
        /// </summary>
        private void SetFromArrayLike(double targetOffset, object source)
        {
            int targetLength = ValidateAndGetLength();
            var sourceObject = TypeConverter.ToObject(Engine, source);
            double sourceLength = ArrayInstance.GetLengthOfArrayLike(sourceObject);
            if (double.IsPositiveInfinity(targetOffset) || sourceLength + targetOffset > targetLength)
                throw new JavaScriptException(ErrorType.RangeError, "Source array is too large");
            for (int k = 0; k < sourceLength; k++)
                SetElement(targetOffset + k, sourceObject[(uint)k]);
        }

        /// <summary>
        /// Returns a section of the array, as a new typed array.
        /// </summary>
        /// <param name="start"> The index of the first element in the section.  If this value is
        /// negative it is treated as an offset from the end of the array. </param>
        /// <param name="end"> The index of the element just past the last element in the section.
        /// If this value is negative it is treated as an offset from the end of the array. </param>
        /// <returns> A section of the array. </returns>
        [JSInternalFunction(Name = "slice", Length = 2)]
        public TypedArrayInstance Slice(object start = null, object end = null)
        {
            int length = ValidateAndGetLength();
            int startIndex = RelativeIndex(start ?? Undefined.Value, length, 0);
            int endIndex = RelativeIndex(end, length, length);
            int count = Math.Max(endIndex - startIndex, 0);
            var result = SpeciesCreate(count);
            if (count > 0)
            {
                length = ValidateAndGetLength();
                endIndex = Math.Min(endIndex, length);
                count = Math.Max(endIndex - startIndex, 0);
                if (result.type == this.type)
                {
                    // Copy byte by byte, in ascending order, as the spec requires (the result
                    // can share the buffer).
                    int elementSize = BytesPerElement;
                    var sourceData = this.buffer.Buffer;
                    var targetData = result.buffer.Buffer;
                    int sourceByteIndex = this.byteOffset + startIndex * elementSize;
                    int targetByteIndex = result.byteOffset;
                    int endByteIndex = Math.Min(targetByteIndex + count * elementSize, targetData.Length);
                    while (targetByteIndex < endByteIndex)
                        targetData[targetByteIndex++] = sourceData[sourceByteIndex++];
                }
                else
                {
                    for (int k = startIndex, n = 0; k < endIndex; k++, n++)
                        result.SetPropertyValue((uint)n, GetElement(k), result, throwOnError: true);
                }
            }
            return result;
        }

        /// <summary>
        /// Sorts the array.
        /// </summary>
        /// <param name="comparisonFunction"> A function which determines the order of the
        /// elements.  If omitted, the elements are sorted numerically. </param>
        /// <returns> The array that was sorted. </returns>
        [JSInternalFunction(Name = "sort", Length = 1)]
        public TypedArrayInstance Sort(object comparisonFunction = null)
        {
            var comparer = GetComparer(comparisonFunction, "sort");
            int length = ValidateAndGetLength();
            var sorted = SortElements(length, comparer);
            for (int k = 0; k < sorted.Count; k++)
                SetElement(k, sorted[k]);
            return this;
        }

        /// <summary>
        /// Returns a sorted copy of the array.
        /// </summary>
        /// <param name="comparisonFunction"> A function which determines the order of the
        /// elements.  If omitted, the elements are sorted numerically. </param>
        /// <returns> A new, sorted typed array. </returns>
        [JSInternalFunction(Name = "toSorted", Length = 1)]
        public TypedArrayInstance ToSorted(object comparisonFunction = null)
        {
            var comparer = GetComparer(comparisonFunction, "toSorted");
            int length = ValidateAndGetLength();
            var result = CreateSameType(length);
            var sorted = SortElements(length, comparer);
            for (int k = 0; k < sorted.Count; k++)
                result.SetElement(k, sorted[k]);
            return result;
        }

        /// <summary>
        /// Gets the comparison function argument of sort and toSorted.
        /// </summary>
        private static FunctionInstance GetComparer(object comparisonFunction, string methodName)
        {
            if (comparisonFunction == null || comparisonFunction == Undefined.Value)
                return null;
            if (comparisonFunction is FunctionInstance function)
                return function;
            throw new JavaScriptException(ErrorType.TypeError, $"The comparison function passed to TypedArray.prototype.{methodName} must be a function.");
        }

        /// <summary>
        /// Reads and sorts the elements (SortIndexedProperties with CompareTypedArrayElements).
        /// </summary>
        private List<object> SortElements(int length, FunctionInstance comparer)
        {
            var items = new List<object>(length);
            for (int k = 0; k < length; k++)
                items.Add(GetElement(k));
            Comparison<object> comparison;
            if (comparer != null)
            {
                comparison = (x, y) =>
                {
                    double v = TypeConverter.ToNumber(comparer.CallFromNative("sort", Undefined.Value, x, y));
                    return v < 0 ? -1 : (v > 0 ? 1 : 0);
                };
            }
            else
                comparison = CompareElements;
            return ArrayInstance.MergeSort(items, comparison);
        }

        /// <summary>
        /// Compares two elements numerically, with NaN last and -0 before +0.
        /// </summary>
        private static int CompareElements(object x, object y)
        {
            if (x is BigIntValue bigX && y is BigIntValue bigY)
                return bigX.CompareTo(bigY);
            double dx = TypeConverter.ToNumber(x), dy = TypeConverter.ToNumber(y);
            if (double.IsNaN(dx))
                return double.IsNaN(dy) ? 0 : 1;
            if (double.IsNaN(dy))
                return -1;
            if (dx < dy)
                return -1;
            if (dx > dy)
                return 1;
            if (dx == 0 && dy == 0)
            {
                bool negativeX = double.IsNegative(dx), negativeY = double.IsNegative(dy);
                if (negativeX && !negativeY)
                    return -1;
                if (!negativeX && negativeY)
                    return 1;
            }
            return 0;
        }

        /// <summary>
        /// Returns a new typed array on the same ArrayBuffer store and with the same element types
        /// as for this TypedArray object. The begin offset is inclusive and the end offset is
        /// exclusive.
        /// </summary>
        /// <param name="begin"> Element to begin at. The offset is inclusive. </param>
        /// <param name="end"> Element to end at. The offset is exclusive. If not specified, all
        /// elements from the one specified by begin to the end of the array are included in the
        /// new view. </param>
        /// <returns> A new typed array that shares the same ArrayBuffer store. </returns>
        [JSInternalFunction(Name = "subarray", Length = 2)]
        public TypedArrayInstance Subarray(object begin = null, object end = null)
        {
            int sourceLength = CurrentLength;
            int startIndex = RelativeIndex(begin ?? Undefined.Value, sourceLength, 0);
            int elementSize = BytesPerElement;
            int beginByteOffset = this.byteOffset + startIndex * elementSize;
            if (this.arrayLength < 0 && (end == null || end == Undefined.Value))
                return SpeciesCreate(this.buffer, beginByteOffset);
            int endIndex = RelativeIndex(end, sourceLength, sourceLength);
            int newLength = Math.Max(endIndex - startIndex, 0);
            return SpeciesCreate(this.buffer, beginByteOffset, newLength);
        }

        /// <summary>
        /// Returns a locale-specific string representing this object.
        /// </summary>
        /// <returns> A locale-specific string representing this object. </returns>
        [JSInternalFunction(Name = "toLocaleString")]
        public new string ToLocaleString()
        {
            int length = ValidateAndGetLength();
            var listSeparator = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ListSeparator;
            var result = new StringBuilder();
            for (int k = 0; k < length; k++)
            {
                if (k > 0)
                    result.Append(listSeparator);
                object element = GetElement(k);
                if (element == Undefined.Value || element == Null.Value)
                    continue;
                if (!(TypeConverter.ToObject(Engine, element)["toLocaleString"] is FunctionInstance toLocaleString))
                    throw new JavaScriptException(ErrorType.TypeError, "toLocaleString is not a function.");
                result.Append(TypeConverter.ToString(toLocaleString.CallLateBound(element)));
            }
            return result.ToString();
        }

        /// <summary>
        /// Returns a copy of the array with the elements in reverse order.
        /// </summary>
        /// <returns> A new typed array. </returns>
        [JSInternalFunction(Name = "toReversed")]
        public TypedArrayInstance ToReversed()
        {
            int length = ValidateAndGetLength();
            var result = CreateSameType(length);
            for (int k = 0; k < length; k++)
                result.SetElement(k, GetElement(length - 1 - k));
            return result;
        }

        /// <summary>
        /// Returns a copy of the array with the element at the given index replaced.
        /// </summary>
        /// <param name="index"> The index of the element to replace; negative indices count
        /// back from the end. </param>
        /// <param name="value"> The new value. </param>
        /// <returns> A new typed array. </returns>
        [JSInternalFunction(Name = "with", Length = 2)]
        public TypedArrayInstance With(object index, object value)
        {
            int length = ValidateAndGetLength();
            double relativeIndex = ArrayInstance.ToIntegerOrInfinity(index ?? Undefined.Value);
            double actualIndex = relativeIndex >= 0 ? relativeIndex : length + relativeIndex;
            object numericValue = TypedArrayElements.ToNumeric(this.type, value ?? Undefined.Value);
            if (!IsValidIntegerIndex(actualIndex))
                throw new JavaScriptException(ErrorType.RangeError, "Invalid typed array index.");
            var result = CreateSameType(length);
            for (int k = 0; k < length; k++)
                result.SetElement(k, k == actualIndex ? numericValue : GetElement(k));
            return result;
        }

        /// <summary>
        /// Returns a string representing this object.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> A string representing this object. </returns>
        public static string ToString(ObjectInstance thisObj)
        {
            return ArrayInstance.ToString(thisObj);
        }
    }
}
