using System;

namespace Jurassic.Library
{
    /// <summary>
    /// The ArrayBuffer object is used to represent a generic raw binary data buffer. You can not
    /// directly manipulate the contents of an ArrayBuffer; instead, you create one of the typed
    /// array objects or a DataView object which represents the buffer in a specific format, and
    /// use that to read and write the contents of the buffer.  A buffer can be fixed-length or
    /// resizable (ES2024), and it can be detached (by transfer()).
    /// </summary>
    public partial class ArrayBufferInstance : ObjectInstance
    {
        // The data; null if the buffer is detached.  For a resizable buffer the array can be
        // longer than byteLength.
        private byte[] buffer;
        private int byteLength;

        // The maximum length of a resizable buffer, or -1 for a fixed-length buffer.
        private int maxByteLength = -1;

        /// <summary>
        /// The largest buffer that can be allocated (the largest .NET byte array).
        /// </summary>
        internal const int MaxLength = 0x7FFFFFC7;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new ArrayBuffer instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="size"> The size, in bytes, of the array buffer to create. </param>
        public ArrayBufferInstance(ObjectInstance prototype, int size)
            : base(prototype)
        {
            this.buffer = new byte[size];
            this.byteLength = size;
        }

        /// <summary>
        /// Creates a new resizable ArrayBuffer instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="size"> The size, in bytes, of the array buffer to create. </param>
        /// <param name="maxByteLength"> The maximum size the buffer can be resized to. </param>
        internal ArrayBufferInstance(ObjectInstance prototype, int size, int maxByteLength)
            : this(prototype, size)
        {
            this.maxByteLength = maxByteLength;
        }

        /// <summary>
        /// Creates the ArrayBuffer prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, ArrayBufferConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "ArrayBuffer", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the internal array for this ArrayBuffer (empty if the buffer is detached).  The
        /// array can be longer than <see cref="ByteLength"/>, and it changes if the buffer is
        /// resized.
        /// </summary>
        internal byte[] Buffer
        {
            get { return this.buffer ?? Array.Empty<byte>(); }
        }

        /// <summary>
        /// Indicates whether the buffer has been detached (IsDetachedBuffer).
        /// </summary>
        public bool IsDetached
        {
            get { return this.buffer == null; }
        }

        /// <summary>
        /// Indicates whether the buffer has a fixed length (IsFixedLengthArrayBuffer).
        /// </summary>
        internal bool IsFixedLength
        {
            get { return this.maxByteLength < 0; }
        }



        //     .NET METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns a copy of the buffer data.
        /// </summary>
        /// <returns> A copy of the buffer data. </returns>
        public byte[] ToArray()
        {
            byte[] result = new byte[this.byteLength];
            if (this.buffer != null)
                Array.Copy(this.buffer, result, this.byteLength);
            return result;
        }

        /// <summary>
        /// Detaches the buffer (DetachArrayBuffer): its data is released and its length becomes
        /// zero.
        /// </summary>
        public void Detach()
        {
            this.buffer = null;
            this.byteLength = 0;
        }

        /// <summary>
        /// Implements the ToIndex abstract operation.
        /// </summary>
        /// <param name="value"> The value to convert. </param>
        /// <param name="description"> The name of the value, for the error message. </param>
        /// <returns> An integer between 0 and 2^53 - 1. </returns>
        internal static double ToIndex(object value, string description)
        {
            double integer = ArrayInstance.ToIntegerOrInfinity(value);
            if (integer < 0 || integer > 9007199254740991)
                throw new JavaScriptException(ErrorType.RangeError, $"Invalid {description}.");
            return integer;
        }

        /// <summary>
        /// Implements AllocateArrayBuffer: creates a buffer with the prototype from the given
        /// constructor.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="constructor"> The constructor (new.target). </param>
        /// <param name="byteLength"> The length of the buffer. </param>
        /// <param name="maxByteLength"> The maximum length of a resizable buffer, or <c>null</c>
        /// for a fixed-length buffer. </param>
        /// <returns> The new buffer. </returns>
        internal static ArrayBufferInstance Allocate(ScriptEngine engine, FunctionInstance constructor, double byteLength, double? maxByteLength)
        {
            if (maxByteLength.HasValue && byteLength > maxByteLength.Value)
                throw new JavaScriptException(ErrorType.RangeError, "The byte length exceeds the maximum byte length.");
            var prototype = constructor["prototype"] as ObjectInstance ?? engine.ArrayBuffer.InstancePrototype;
            if (byteLength > MaxLength)
                throw new JavaScriptException(ErrorType.RangeError, "Array buffer allocation failed.");
            if (maxByteLength.HasValue)
            {
                if (maxByteLength.Value > MaxLength)
                    throw new JavaScriptException(ErrorType.RangeError, "Invalid array buffer max length.");
                return new ArrayBufferInstance(prototype, (int)byteLength, (int)maxByteLength.Value);
            }
            return new ArrayBufferInstance(prototype, (int)byteLength);
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the length of an ArrayBuffer in bytes.  Returns 0 if this ArrayBuffer has been
        /// detached.
        /// </summary>
        [JSProperty(Name = "byteLength")]
        public int ByteLength
        {
            get { return this.byteLength; }
        }

        /// <summary>
        /// Gets the maximum length the buffer can be resized to: the length of a fixed-length
        /// buffer, or 0 if the buffer has been detached.
        /// </summary>
        [JSProperty(Name = "maxByteLength")]
        public int MaxByteLength
        {
            get
            {
                if (IsDetached)
                    return 0;
                return IsFixedLength ? this.byteLength : this.maxByteLength;
            }
        }

        /// <summary>
        /// Indicates whether the buffer can be resized.
        /// </summary>
        [JSProperty(Name = "resizable")]
        public bool Resizable
        {
            get { return !IsFixedLength; }
        }

        /// <summary>
        /// Indicates whether the buffer has been detached.
        /// </summary>
        [JSProperty(Name = "detached")]
        public bool Detached
        {
            get { return IsDetached; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns a new ArrayBuffer whose contents are a copy of this ArrayBuffer's bytes from
        /// begin, inclusive, up to the end of the buffer.
        /// </summary>
        /// <param name="begin"> Zero-based byte index at which to begin slicing. </param>
        /// <returns> A new ArrayBuffer object. </returns>
        public ArrayBufferInstance Slice(int begin)
        {
            return Slice((object)begin, Undefined.Value);
        }

        /// <summary>
        /// Returns a new ArrayBuffer whose contents are a copy of this ArrayBuffer's bytes from
        /// begin, inclusive, up to end, exclusive.
        /// </summary>
        /// <param name="begin"> Zero-based byte index at which to begin slicing. </param>
        /// <param name="end"> Byte index to end slicing. </param>
        /// <returns> A new ArrayBuffer object. </returns>
        public ArrayBufferInstance Slice(int begin, int end)
        {
            return Slice((object)begin, (object)end);
        }

        /// <summary>
        /// Returns a new ArrayBuffer whose contents are a copy of this ArrayBuffer's bytes from
        /// start, inclusive, up to end, exclusive.  The new buffer is created by the species
        /// constructor.
        /// </summary>
        /// <param name="start"> Zero-based byte index at which to begin slicing; negative values
        /// count from the end. </param>
        /// <param name="end"> Byte index to end slicing (undefined for the end of the buffer);
        /// negative values count from the end. </param>
        /// <returns> A new ArrayBuffer object. </returns>
        [JSInternalFunction(Name = "slice")]
        public ArrayBufferInstance Slice(object start, object end)
        {
            if (IsDetached)
                throw new JavaScriptException(ErrorType.TypeError, "Cannot slice a detached ArrayBuffer.");
            double length = this.byteLength;
            double first = RelativeIndex(start, length);
            double final = end == Undefined.Value ? length : RelativeIndex(end, length);
            int newLength = (int)Math.Max(final - first, 0);

            var constructor = TypeUtilities.GetSpeciesConstructor(this, Engine.ArrayBuffer);
            var result = constructor.ConstructLateBound(constructor, newLength) as ArrayBufferInstance;
            if (result == null)
                throw new JavaScriptException(ErrorType.TypeError, "The species constructor did not return an ArrayBuffer.");
            if (result.IsDetached)
                throw new JavaScriptException(ErrorType.TypeError, "The species constructor returned a detached ArrayBuffer.");
            if (result == this)
                throw new JavaScriptException(ErrorType.TypeError, "The species constructor returned the same ArrayBuffer.");
            if (result.byteLength < newLength)
                throw new JavaScriptException(ErrorType.TypeError, "The species constructor returned a buffer that is too small.");
            if (IsDetached)
                throw new JavaScriptException(ErrorType.TypeError, "The ArrayBuffer was detached.");

            // The buffer may have been resized by the species constructor.
            int firstIndex = (int)first;
            int count = Math.Max(Math.Min(newLength, this.byteLength - firstIndex), 0);
            if (count > 0)
                Array.Copy(this.buffer, firstIndex, result.buffer, 0, count);
            return result;
        }

        /// <summary>
        /// Converts a relative index (negative values count from the end) to an index between 0
        /// and the length.
        /// </summary>
        private static double RelativeIndex(object value, double length)
        {
            double relative = ArrayInstance.ToIntegerOrInfinity(value);
            if (relative < 0)
                return Math.Max(length + relative, 0);
            return Math.Min(relative, length);
        }

        /// <summary>
        /// Changes the length of a resizable buffer.  New bytes are zero.
        /// </summary>
        /// <param name="newLength"> The new length, in bytes. </param>
        [JSInternalFunction(Name = "resize")]
        public void Resize(object newLength)
        {
            if (IsFixedLength)
                throw new JavaScriptException(ErrorType.TypeError, "The ArrayBuffer is not resizable.");
            double newByteLength = ToIndex(newLength, "array buffer length");
            if (IsDetached)
                throw new JavaScriptException(ErrorType.TypeError, "Cannot resize a detached ArrayBuffer.");
            if (newByteLength > this.maxByteLength)
                throw new JavaScriptException(ErrorType.RangeError, "The new length exceeds the maximum byte length.");
            int length = (int)newByteLength;
            if (length > this.buffer.Length)
                Array.Resize(ref this.buffer, Math.Max(length, Math.Min(this.buffer.Length * 2, this.maxByteLength)));
            else if (length < this.byteLength)
                Array.Clear(this.buffer, length, this.byteLength - length);
            this.byteLength = length;
        }

        /// <summary>
        /// Moves the data to a new buffer, with the same resizability, and detaches this buffer.
        /// </summary>
        /// <param name="newLength"> The length of the new buffer (undefined for the current
        /// length). </param>
        /// <returns> The new buffer. </returns>
        [JSInternalFunction(Name = "transfer", Length = 0)]
        public ArrayBufferInstance Transfer(object newLength)
        {
            return CopyAndDetach(newLength, preserveResizability: true);
        }

        /// <summary>
        /// Moves the data to a new fixed-length buffer and detaches this buffer.
        /// </summary>
        /// <param name="newLength"> The length of the new buffer (undefined for the current
        /// length). </param>
        /// <returns> The new buffer. </returns>
        [JSInternalFunction(Name = "transferToFixedLength", Length = 0)]
        public ArrayBufferInstance TransferToFixedLength(object newLength)
        {
            return CopyAndDetach(newLength, preserveResizability: false);
        }

        /// <summary>
        /// Implements ArrayBufferCopyAndDetach.
        /// </summary>
        private ArrayBufferInstance CopyAndDetach(object newLength, bool preserveResizability)
        {
            double newByteLength = newLength == Undefined.Value ? this.byteLength : ToIndex(newLength, "array buffer length");
            if (IsDetached)
                throw new JavaScriptException(ErrorType.TypeError, "Cannot transfer a detached ArrayBuffer.");
            double? newMaxByteLength = preserveResizability && !IsFixedLength ? this.maxByteLength : (double?)null;
            var result = Allocate(Engine, Engine.ArrayBuffer, newByteLength, newMaxByteLength);
            Array.Copy(this.buffer, result.buffer, Math.Min(result.byteLength, this.byteLength));
            Detach();
            return result;
        }
    }
}
