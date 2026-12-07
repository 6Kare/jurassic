using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The DataView view provides a low-level interface for reading and writing multiple number
    /// types in an ArrayBuffer irrespective of the platform's endianness.
    /// </summary>
    public partial class DataViewConstructor : ClrStubFunction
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
        /// Creates a new DataView constructor.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal DataViewConstructor(ObjectInstance prototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = new List<PropertyNameAndValue>(3);
            InitializeConstructorProperties(properties, "DataView", 1, DataViewInstance.CreatePrototype(Engine, this));
            InitializeProperties(properties);
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Called when the DataView object is invoked like a function, e.g. var x = DataView().
        /// Throws an error.
        /// </summary>
        [JSCallFunction]
        public object Call()
        {
            throw new JavaScriptException(ErrorType.TypeError, "Constructor DataView requires 'new'");
        }

        /// <summary>
        /// Creates a new DataView.
        /// </summary>
        /// <param name="buffer"> An existing ArrayBuffer to use as the storage for the new
        /// DataView object. </param>
        /// <param name="byteOffset"> The offset, in bytes, to the first byte in the specified
        /// buffer for the new view to reference. If not specified, the view of the buffer will
        /// start with the first byte. </param>
        /// <param name="byteLength"> The number of elements in the byte array. If unspecified,
        /// length of the view will match the buffer's length. </param>
        /// <returns> A new DataView object of the specified size. </returns>
        public DataViewInstance Construct(ArrayBufferInstance buffer = null, int byteOffset = 0, int? byteLength = null)
        {
            return Construct(this, (object)buffer ?? Undefined.Value, byteOffset, byteLength.HasValue ? (object)byteLength.Value : Undefined.Value);
        }

        /// <summary>
        /// Creates a new DataView, with the prototype of new.target.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="buffer"> The ArrayBuffer to view. </param>
        /// <param name="byteOffset"> The offset, in bytes, of the view. </param>
        /// <param name="byteLength"> The length of the view, in bytes.  If undefined, the view
        /// extends to the end of the buffer (and tracks the length of a resizable buffer). </param>
        /// <returns> A new DataView object. </returns>
        [JSConstructorFunction]
        private DataViewInstance Construct(FunctionInstance newTarget, object buffer, object byteOffset, object byteLength)
        {
            if (!(buffer is ArrayBufferInstance arrayBuffer))
                throw new JavaScriptException(ErrorType.TypeError, "First argument to DataView constructor must be an ArrayBuffer.");
            double offset = ArrayBufferInstance.ToIndex(byteOffset, "DataView offset");
            if (arrayBuffer.IsDetached)
                throw new JavaScriptException(ErrorType.TypeError, "The buffer is detached.");
            int bufferByteLength = arrayBuffer.ByteLength;
            if (offset > bufferByteLength)
                throw new JavaScriptException(ErrorType.RangeError, "Start offset is outside the bounds of the buffer.");
            bool hasLength = byteLength != Undefined.Value;
            double viewByteLength;
            if (!hasLength)
                viewByteLength = arrayBuffer.IsFixedLength ? bufferByteLength - offset : -1;
            else
            {
                viewByteLength = ArrayBufferInstance.ToIndex(byteLength, "DataView length");
                if (offset + viewByteLength > bufferByteLength)
                    throw new JavaScriptException(ErrorType.RangeError, "Invalid DataView length.");
            }

            // Getting the prototype can run script that detaches or resizes the buffer.
            var prototype = newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype;
            if (arrayBuffer.IsDetached)
                throw new JavaScriptException(ErrorType.TypeError, "The buffer is detached.");
            bufferByteLength = arrayBuffer.ByteLength;
            if (offset > bufferByteLength)
                throw new JavaScriptException(ErrorType.RangeError, "Start offset is outside the bounds of the buffer.");
            if (hasLength && offset + viewByteLength > bufferByteLength)
                throw new JavaScriptException(ErrorType.RangeError, "Invalid DataView length.");
            return new DataViewInstance(prototype, arrayBuffer, (int)offset, (int)viewByteLength);
        }
    }
}
