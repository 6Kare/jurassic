using System;

namespace Jurassic.Library
{
    /// <summary>
    /// The DataView view provides a low-level interface for reading and writing multiple number
    /// types in an ArrayBuffer irrespective of the platform's endianness.
    /// </summary>
    public partial class DataViewInstance : ObjectInstance
    {
        private ArrayBufferInstance buffer;
        private int byteOffset;

        // The length of the view, or -1 if it tracks the length of a resizable buffer.
        private int byteLength;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new DataView instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="buffer"> An existing ArrayBuffer to use as the storage for the new
        /// DataView object. </param>
        /// <param name="byteOffset"> The offset, in bytes, to the first byte in the specified
        /// buffer for the new view to reference. </param>
        /// <param name="byteLength"> The number of bytes in the view, or -1 if the view tracks the
        /// length of a resizable buffer. </param>
        internal DataViewInstance(ObjectInstance prototype, ArrayBufferInstance buffer, int byteOffset, int byteLength)
            : base(prototype)
        {
            this.buffer = buffer;
            this.byteOffset = byteOffset;
            this.byteLength = byteLength;
        }

        /// <summary>
        /// Creates the DataView prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, DataViewConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "DataView", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// The ArrayBuffer referenced by the DataView at construction time.
        /// </summary>
        [JSProperty(Name = "buffer")]
        public ArrayBufferInstance Buffer
        {
            get { return this.buffer; }
        }

        /// <summary>
        /// The offset (in bytes) of this view from the start of its ArrayBuffer, or zero if the
        /// buffer has been detached or resized so that the view is out of bounds.
        /// </summary>
        [JSProperty(Name = "byteOffset")]
        public int ByteOffset
        {
            get { return IsOutOfBounds ? 0 : this.byteOffset; }
        }

        /// <summary>
        /// The length (in bytes) of this view, or zero if the buffer has been detached or resized
        /// so that the view is out of bounds.
        /// </summary>
        [JSProperty(Name = "byteLength")]
        public int ByteLength
        {
            get { return IsOutOfBounds ? 0 : ViewByteLength; }
        }

        /// <summary>
        /// Indicates whether the buffer is detached or too small for the view (IsViewOutOfBounds).
        /// </summary>
        private bool IsOutOfBounds
        {
            get
            {
                if (this.buffer.IsDetached)
                    return true;
                int bufferByteLength = this.buffer.ByteLength;
                if (this.byteOffset > bufferByteLength)
                    return true;
                return this.byteLength >= 0 && (long)this.byteOffset + this.byteLength > bufferByteLength;
            }
        }

        /// <summary>
        /// The length of the view, for a view that is not out of bounds (GetViewByteLength).
        /// </summary>
        private int ViewByteLength
        {
            get { return this.byteLength >= 0 ? this.byteLength : this.buffer.ByteLength - this.byteOffset; }
        }



        //     IMPLEMENTATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Implements GetViewValue.
        /// </summary>
        private object GetViewValue(object requestIndex, object littleEndian, TypedArrayType type)
        {
            double index = ArrayBufferInstance.ToIndex(requestIndex, "offset");
            bool isLittleEndian = TypeConverter.ToBoolean(littleEndian);
            if (IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The DataView is detached or out of bounds.");
            if (index + TypedArrayElements.ElementSize(type) > ViewByteLength)
                throw new JavaScriptException(ErrorType.RangeError, "Offset is outside the bounds of the DataView.");
            return TypedArrayElements.Read(this.buffer.Buffer, this.byteOffset + (int)index, type, isLittleEndian);
        }

        /// <summary>
        /// Implements SetViewValue.
        /// </summary>
        private void SetViewValue(object requestIndex, object littleEndian, TypedArrayType type, object value)
        {
            double index = ArrayBufferInstance.ToIndex(requestIndex, "offset");
            object numericValue = TypedArrayElements.ToNumeric(type, value);
            bool isLittleEndian = TypeConverter.ToBoolean(littleEndian);
            if (IsOutOfBounds)
                throw new JavaScriptException(ErrorType.TypeError, "The DataView is detached or out of bounds.");
            if (index + TypedArrayElements.ElementSize(type) > ViewByteLength)
                throw new JavaScriptException(ErrorType.RangeError, "Offset is outside the bounds of the DataView.");
            TypedArrayElements.Write(this.buffer.Buffer, this.byteOffset + (int)index, type, numericValue, isLittleEndian);
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets a signed 8-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        [JSInternalFunction(Name = "getInt8")]
        public object GetInt8(object byteOffset)
        {
            return GetViewValue(byteOffset, false, TypedArrayType.Int8Array);
        }

        /// <summary>
        /// Gets an unsigned 8-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        [JSInternalFunction(Name = "getUint8")]
        public object GetUint8(object byteOffset)
        {
            return GetViewValue(byteOffset, false, TypedArrayType.Uint8Array);
        }

        /// <summary>
        /// Gets a signed 16-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getInt16", Length = 1)]
        public object GetInt16(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.Int16Array);
        }

        /// <summary>
        /// Gets an unsigned 16-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getUint16", Length = 1)]
        public object GetUint16(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.Uint16Array);
        }

        /// <summary>
        /// Gets a signed 32-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getInt32", Length = 1)]
        public object GetInt32(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.Int32Array);
        }

        /// <summary>
        /// Gets an unsigned 32-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getUint32", Length = 1)]
        public object GetUint32(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.Uint32Array);
        }

        /// <summary>
        /// Gets a 16-bit floating point number at the specified byte offset from the start of the
        /// view (ES2025).
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getFloat16", Length = 1)]
        public object GetFloat16(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.Float16Array);
        }

        /// <summary>
        /// Gets a 32-bit floating point number at the specified byte offset from the start of the
        /// view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getFloat32", Length = 1)]
        public object GetFloat32(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.Float32Array);
        }

        /// <summary>
        /// Gets a 64-bit floating point number at the specified byte offset from the start of the
        /// view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getFloat64", Length = 1)]
        public object GetFloat64(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.Float64Array);
        }

        /// <summary>
        /// Gets a signed 64-bit integer (a BigInt) at the specified byte offset from the start of
        /// the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getBigInt64", Length = 1)]
        public object GetBigInt64(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.BigInt64Array);
        }

        /// <summary>
        /// Gets an unsigned 64-bit integer (a BigInt) at the specified byte offset from the start
        /// of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "getBigUint64", Length = 1)]
        public object GetBigUint64(object byteOffset, object littleEndian)
        {
            return GetViewValue(byteOffset, littleEndian, TypedArrayType.BigUint64Array);
        }

        /// <summary>
        /// Stores a signed 8-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        [JSInternalFunction(Name = "setInt8")]
        public void SetInt8(object byteOffset, object value)
        {
            SetViewValue(byteOffset, false, TypedArrayType.Int8Array, value);
        }

        /// <summary>
        /// Stores an unsigned 8-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        [JSInternalFunction(Name = "setUint8")]
        public void SetUint8(object byteOffset, object value)
        {
            SetViewValue(byteOffset, false, TypedArrayType.Uint8Array, value);
        }

        /// <summary>
        /// Stores a signed 16-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setInt16", Length = 2)]
        public void SetInt16(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.Int16Array, value);
        }

        /// <summary>
        /// Stores an unsigned 16-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setUint16", Length = 2)]
        public void SetUint16(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.Uint16Array, value);
        }

        /// <summary>
        /// Stores a signed 32-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setInt32", Length = 2)]
        public void SetInt32(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.Int32Array, value);
        }

        /// <summary>
        /// Stores an unsigned 32-bit integer at the specified byte offset from the start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setUint32", Length = 2)]
        public void SetUint32(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.Uint32Array, value);
        }

        /// <summary>
        /// Stores a 16-bit floating point number at the specified byte offset from the start of
        /// the view (ES2025).
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setFloat16", Length = 2)]
        public void SetFloat16(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.Float16Array, value);
        }

        /// <summary>
        /// Stores a 32-bit floating point number at the specified byte offset from the start of
        /// the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setFloat32", Length = 2)]
        public void SetFloat32(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.Float32Array, value);
        }

        /// <summary>
        /// Stores a 64-bit floating point number at the specified byte offset from the start of
        /// the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setFloat64", Length = 2)]
        public void SetFloat64(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.Float64Array, value);
        }

        /// <summary>
        /// Stores a signed 64-bit integer (a BigInt) at the specified byte offset from the start
        /// of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setBigInt64", Length = 2)]
        public void SetBigInt64(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.BigInt64Array, value);
        }

        /// <summary>
        /// Stores an unsigned 64-bit integer (a BigInt) at the specified byte offset from the
        /// start of the view.
        /// </summary>
        /// <param name="byteOffset"> The offset, in bytes, from the start of the view. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="littleEndian"> <c>true</c> for little-endian (the default is big-endian). </param>
        [JSInternalFunction(Name = "setBigUint64", Length = 2)]
        public void SetBigUint64(object byteOffset, object value, object littleEndian)
        {
            SetViewValue(byteOffset, littleEndian, TypedArrayType.BigUint64Array, value);
        }



        //     .NET METHODS (typed versions of the JavaScript functions)
        //_________________________________________________________________________________________

        /// <summary> Gets a 32-bit floating point number at the specified byte offset. </summary>
        public double GetFloat32(int byteOffset, bool littleEndian) => (double)GetFloat32((object)byteOffset, littleEndian);

        /// <summary> Gets a 64-bit floating point number at the specified byte offset. </summary>
        public double GetFloat64(int byteOffset, bool littleEndian) => (double)GetFloat64((object)byteOffset, littleEndian);

        /// <summary> Gets a signed 64-bit integer at the specified byte offset. </summary>
        public BigIntValue GetBigInt64(int byteOffset, bool littleEndian) => (BigIntValue)GetBigInt64((object)byteOffset, littleEndian);

        /// <summary> Gets an unsigned 64-bit integer at the specified byte offset. </summary>
        public BigIntValue GetBigUint64(int byteOffset, bool littleEndian) => (BigIntValue)GetBigUint64((object)byteOffset, littleEndian);

        /// <summary> Gets a signed 16-bit integer at the specified byte offset. </summary>
        public int GetInt16(int byteOffset, bool littleEndian) => (int)GetInt16((object)byteOffset, littleEndian);

        /// <summary> Gets a signed 32-bit integer at the specified byte offset. </summary>
        public int GetInt32(int byteOffset, bool littleEndian) => (int)GetInt32((object)byteOffset, littleEndian);

        /// <summary> Gets a signed 64-bit integer at the specified byte offset. </summary>
        public long GetInt64(int byteOffset, bool littleEndian) => (long)((BigIntValue)GetBigInt64((object)byteOffset, littleEndian)).Value;

        /// <summary> Gets a signed 8-bit integer at the specified byte offset. </summary>
        public int GetInt8(int byteOffset) => (int)GetInt8((object)byteOffset);

        /// <summary> Gets an unsigned 16-bit integer at the specified byte offset. </summary>
        public int GetUint16(int byteOffset, bool littleEndian) => (int)GetUint16((object)byteOffset, littleEndian);

        /// <summary> Gets an unsigned 32-bit integer at the specified byte offset. </summary>
        public uint GetUint32(int byteOffset, bool littleEndian) => (uint)(double)GetUint32((object)byteOffset, littleEndian);

        /// <summary> Gets an unsigned 8-bit integer at the specified byte offset. </summary>
        public int GetUint8(int byteOffset) => (int)GetUint8((object)byteOffset);

        /// <summary> Stores a 32-bit floating point number at the specified byte offset. </summary>
        public void SetFloat32(int byteOffset, double value, bool littleEndian) => SetFloat32((object)byteOffset, value, littleEndian);

        /// <summary> Stores a 64-bit floating point number at the specified byte offset. </summary>
        public void SetFloat64(int byteOffset, double value, bool littleEndian) => SetFloat64((object)byteOffset, value, littleEndian);

        /// <summary> Stores a signed 64-bit integer at the specified byte offset. </summary>
        public void SetBigInt64(int byteOffset, object value, bool littleEndian) => SetBigInt64((object)byteOffset, value, littleEndian);

        /// <summary> Stores an unsigned 64-bit integer at the specified byte offset. </summary>
        public void SetBigUint64(int byteOffset, object value, bool littleEndian) => SetBigUint64((object)byteOffset, value, littleEndian);

        /// <summary> Stores a signed 16-bit integer at the specified byte offset. </summary>
        public void SetInt16(int byteOffset, object value, bool littleEndian) => SetInt16((object)byteOffset, value, littleEndian);

        /// <summary> Stores a signed 32-bit integer at the specified byte offset. </summary>
        public void SetInt32(int byteOffset, object value, bool littleEndian) => SetInt32((object)byteOffset, value, littleEndian);

        /// <summary> Stores a signed 8-bit integer at the specified byte offset. </summary>
        public void SetInt8(int byteOffset, object value) => SetInt8((object)byteOffset, value);

        /// <summary> Stores an unsigned 16-bit integer at the specified byte offset. </summary>
        public void SetUint16(int byteOffset, object value, bool littleEndian) => SetUint16((object)byteOffset, value, littleEndian);

        /// <summary> Stores an unsigned 32-bit integer at the specified byte offset. </summary>
        public void SetUint32(int byteOffset, object value, bool littleEndian) => SetUint32((object)byteOffset, value, littleEndian);

        /// <summary> Stores an unsigned 8-bit integer at the specified byte offset. </summary>
        public void SetUint8(int byteOffset, object value) => SetUint8((object)byteOffset, value);
    }
}
