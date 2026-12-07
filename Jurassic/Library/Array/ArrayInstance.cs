using System;
using System.Collections.Generic;
using System.Linq;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an instance of the JavaScript Array object.
    /// </summary>
    public partial class ArrayInstance : ObjectInstance
    {
        // The array, if it is dense.
        private object[] dense;

        // The dense array might have holes within the range 0..length-1.
        private bool denseMayContainHoles = false;

        // The array, if it is sparse.
        private SparseArray sparse;

        // The length of the array.
        private uint length;

        // Indicates whether the length property is writable.
        private bool lengthWritable = true;

        // The attributes of elements that are not plain writable, enumerable and configurable
        // data properties, or null if there are none.
        private Dictionary<uint, PropertyAttributes> elementAttributes;

        // Indicates whether the array has (or had) elements with non-default attributes, a
        // read-only length or is non-extensible.  If this is false then the fast paths, which
        // access the element storage directly, can be used.
        private bool hasSpecialElements;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new array with the given length and capacity.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="length"> The initial value of the length property. </param>
        /// <param name="capacity"> The number of elements to allocate. </param>
        internal ArrayInstance(ObjectInstance prototype, uint length, uint capacity)
            : base(prototype)
        {
            if (length > capacity)
                throw new ArgumentOutOfRangeException("length", "length must be less than or equal to capacity.");
            if (length <= 1000)
            {
                this.dense = new object[(int)capacity];
                this.denseMayContainHoles = length > 0;
            }
            else
            {
                this.sparse = new SparseArray();
            }

            // Create a fake property for length plus initialize the real length property.
            this.length = length;
            FastSetProperty("length", -1, PropertyAttributes.Writable | PropertyAttributes.IsLengthProperty);
        }

        /// <summary>
        /// Creates a new array and initializes it with the given array.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="elements"> The initial values in the array. </param>
        internal ArrayInstance(ObjectInstance prototype, object[] elements)
            : base(prototype)
        {
            if (elements == null)
                throw new ArgumentNullException(nameof(elements));
            this.dense = elements;
            
            this.denseMayContainHoles = Array.IndexOf(elements, null) >= 0;

            // Create a fake property for length plus initialize the real length property.
            this.length = (uint)elements.Length;
            FastSetProperty("length", -1, PropertyAttributes.Writable | PropertyAttributes.IsLengthProperty);
        }

        /// <summary>
        /// Creates a new array and initializes it with the given sparse array.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="sparseArray"> The sparse array to use as the backing store. </param>
        /// <param name="length"> The initial value of the length property. </param>
        private ArrayInstance(ObjectInstance prototype, SparseArray sparseArray, uint length)
            : base(prototype)
        {
            if (sparseArray == null)
                throw new ArgumentNullException(nameof(sparseArray));
            this.sparse = sparseArray;

            // Create a fake property for length plus initialize the real length property.
            this.length = length;
            FastSetProperty("length", -1, PropertyAttributes.Writable | PropertyAttributes.IsLengthProperty);
        }

        /// <summary>
        /// Creates the Array prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, ArrayConstructor constructor)
        {
            // Array.prototype is itself an (empty) array.
            var result = new ArrayInstance(engine.Object.InstancePrototype, 0, 0);
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));

            // From the spec: the initial value of the @@iterator property is the same function
            // object as the initial value of the Array.prototype.values property.
            PropertyNameAndValue valuesProperty = properties.Find(p => "values".Equals(p.Key));
            if (valuesProperty == null)
                throw new InvalidOperationException("Expected values property.");
            properties.Add(new PropertyNameAndValue(Symbol.Iterator, valuesProperty.Value, PropertyAttributes.NonEnumerable));

            // Create the @@unscopables data property.
            var unscopables = CreateRootObject(engine);
            unscopables["at"] = true;
            unscopables["copyWithin"] = true;
            unscopables["entries"] = true;
            unscopables["fill"] = true;
            unscopables["find"] = true;
            unscopables["findIndex"] = true;
            unscopables["findLast"] = true;
            unscopables["findLastIndex"] = true;
            unscopables["flat"] = true;
            unscopables["flatMap"] = true;
            unscopables["includes"] = true;
            unscopables["keys"] = true;
            unscopables["toReversed"] = true;
            unscopables["toSorted"] = true;
            unscopables["toSpliced"] = true;
            unscopables["values"] = true;
            properties.Add(new PropertyNameAndValue(Symbol.Unscopables, unscopables, PropertyAttributes.Configurable));

            // The array already has its length property.
            foreach (var property in properties)
                result.FastSetProperty(property.Key, property.Value, property.Attributes, overwriteAttributes: true);
            return result;
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets the number of elements in the array.  Equivalent to the javascript
        /// Array.prototype.length property.
        /// </summary>
        public uint Length
        {
            get { return this.length; }
            set { TrySetLength(value, throwOnError: true); }
        }

        /// <summary>
        /// Sets the length of the array, deleting any elements past the new length.
        /// </summary>
        /// <param name="value"> The new length. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the length is
        /// read-only or an element could not be deleted. </param>
        /// <returns> <c>true</c> if the length was set successfully; <c>false</c> otherwise. </returns>
        internal bool TrySetLength(uint value, bool throwOnError)
        {
            if (!this.lengthWritable)
            {
                if (throwOnError)
                    throw new JavaScriptException(ErrorType.TypeError, "The property 'length' is read-only.");
                return false;
            }
            return ResizeLength(value, throwOnError);
        }

        /// <summary>
        /// Sets the length of the array, deleting any elements past the new length.  Deletion
        /// stops at the first non-configurable element (from the end).
        /// </summary>
        /// <param name="value"> The new length. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if an element could not
        /// be deleted. </param>
        /// <returns> <c>true</c> if every element past the new length was deleted; <c>false</c> otherwise. </returns>
        private bool ResizeLength(uint value, bool throwOnError)
        {
            bool success = true;
            if (this.elementAttributes != null && value < this.length)
            {
                // Non-configurable elements cannot be deleted.
                uint minimum = value;
                foreach (var pair in this.elementAttributes)
                    if (pair.Key >= minimum && (pair.Value & PropertyAttributes.Configurable) == 0)
                        minimum = pair.Key + 1;
                if (minimum != value)
                {
                    value = minimum;
                    success = false;
                }

                // Remove the attributes of the deleted elements.
                List<uint> deleted = null;
                foreach (var index in this.elementAttributes.Keys)
                    if (index >= value)
                        (deleted ??= new List<uint>()).Add(index);
                if (deleted != null)
                    foreach (var index in deleted)
                        this.elementAttributes.Remove(index);
            }

            SetLengthUnchecked(value);

            if (!success && throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, $"The property '{value - 1}' cannot be deleted.");
            return success;
        }

        /// <summary>
        /// Sets the length of the array, deleting any elements past the new length.  Element
        /// attributes are not checked.
        /// </summary>
        /// <param name="value"> The new length. </param>
        private void SetLengthUnchecked(uint value)
        {
            uint previousLength = this.length;
            this.length = value;

            if (this.dense != null)
            {
                if (this.length < this.dense.Length / 2 && this.dense.Length > 100)
                {
                    // Shrink the array.
                    ResizeDenseArray(this.length + 10, this.length);
                }
                else if (this.length > this.dense.Length + 10)
                {
                    // Switch to a sparse array.
                    this.sparse = SparseArray.FromDenseArray(this.dense, (int)previousLength);
                    this.dense = null;
                }
                else if (this.length > this.dense.Length)
                {
                    // Enlarge the array.
                    ResizeDenseArray(this.length + 10, previousLength);
                    this.denseMayContainHoles = true;
                }
                else if (this.length > previousLength)
                {
                    // Increasing the length property creates an array with holes.
                    this.denseMayContainHoles = true;

                    // Remove all the elements with indices >= length.
                    Array.Clear(this.dense, (int)previousLength, (int)(this.length - previousLength));
                }
                else if (this.length < previousLength)
                {
                    // Remove all the elements with indices >= length.
                    Array.Clear(this.dense, (int)this.length, (int)(previousLength - this.length));
                }
            }
            else
            {
                // Remove all the elements with indices >= length.
                if (this.length < previousLength)
                    this.sparse.DeleteRange(this.length, previousLength - this.length);
            }
        }


        /// <summary>
        /// Gets an enumerable list of the defined element values stored in this array.
        /// </summary>
        public IEnumerable<object> ElementValues
        {
            get
            {
                if (this.hasSpecialElements)
                {
                    // Elements might be accessors.
                    for (uint i = 0; i < this.length; i++)
                    {
                        if (GetElementValue(i) != null)
                            yield return this[i];
                    }
                    yield break;
                }

                // Enumerate the dense values.
                if (this.dense != null)
                {
                    for (uint i = 0; i < this.dense.Length; i++)
                    {
                        object elementValue = this.dense[i];
                        if (elementValue != null)
                            yield return elementValue;
                    }
                }
                else
                {
                    // Enumerate the sparse values.
                    foreach (var range in this.sparse.Ranges)
                    {
                        for (int i = 0; i < range.Length; i++)
                        {
                            object elementValue = range.Array[i];
                            if (elementValue != null)
                                yield return elementValue;
                        }
                    }
                }
            }
        }


        private int GetLength()
        {
            return this.Properties.Where(pnv => (pnv.Key is string) && (pnv.Key as string) != "length").Count();
        }



        //     INTERNAL HELPER METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Attempts to parse a string into a valid array index.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> The array index value, or <c>uint.MaxValue</c> if the property name does not reference
        /// an array index. </returns>
        internal static uint ParseArrayIndex(object key)
        {
            if (key is Symbol)
                return uint.MaxValue;

            var propertyName = (string)key;
            if (propertyName.Length == 0)
                return uint.MaxValue;

            int digit = propertyName[0] - '0';
            if (digit < 0 || digit > 9)
                return uint.MaxValue;

            // '0' is an array index but '00[, '01', '000' are not.
            if (digit == 0 && propertyName.Length > 1)
                return uint.MaxValue;

            uint result = (uint)digit;
            for (int i = 1; i < propertyName.Length; i++)
            {
                digit = propertyName[i] - '0';
                if (digit < 0 || digit > 9)
                    return uint.MaxValue;
                if (result > 429496728)
                {
                    // Largest number 429496728 * 10 + 9 = 4294967289
                    // Largest number 429496729 * 10 + 9 = 4294967299
                    // Largest valid array index is 4294967294
                    if (result != 429496729 || digit > 4)
                        return uint.MaxValue;
                }
                result = result * 10 + (uint)digit;
            }
            return result;
        }

        /// <summary>
        /// Gets the raw value stored for the element with the given index.
        /// </summary>
        /// <param name="index"> The array index of the element. </param>
        /// <returns> The stored value (which may be a <see cref="PropertyAccessorValue"/>), or
        /// <c>null</c> if the element doesn't exist. </returns>
        private object GetElementValue(uint index)
        {
            if (index >= this.length)
                return null;
            if (this.dense != null)
                return this.dense[index];
            return this.sparse[index];
        }

        /// <summary>
        /// Gets the attributes of the element with the given index.
        /// </summary>
        /// <param name="index"> The array index of the element. </param>
        /// <returns> The attributes of the element. </returns>
        private PropertyAttributes GetElementAttributes(uint index)
        {
            if (this.elementAttributes != null && this.elementAttributes.TryGetValue(index, out var attributes))
                return attributes;
            return PropertyAttributes.FullAccess;
        }

        /// <summary>
        /// Sets the attributes of the element with the given index.  The element must exist.
        /// </summary>
        /// <param name="index"> The array index of the element. </param>
        /// <param name="attributes"> The new attributes. </param>
        private void SetElementAttributes(uint index, PropertyAttributes attributes)
        {
            attributes &= PropertyAttributes.FullAccess | PropertyAttributes.IsAccessorProperty;
            if (attributes == PropertyAttributes.FullAccess)
            {
                this.elementAttributes?.Remove(index);
                return;
            }
            if (this.elementAttributes == null)
                this.elementAttributes = new Dictionary<uint, PropertyAttributes>();
            this.elementAttributes[index] = attributes;
            this.hasSpecialElements = true;
        }

        /// <summary>
        /// Stores the value of an element, enlarging the array if necessary.  Attributes are not
        /// checked.
        /// </summary>
        /// <param name="index"> The array index of the element. </param>
        /// <param name="value"> The value to store. </param>
        private void StoreElement(uint index, object value)
        {
            if (this.dense != null)
            {
                if (index < this.length)
                {
                    // The index is inside the existing bounds of the array.
                    this.dense[index] = value;
                }
                else if (index < this.dense.Length)
                {
                    // The index is outside the bounds of the array but inside the allocated buffer.
                    this.dense[index] = value;
                    this.denseMayContainHoles = this.denseMayContainHoles || index > this.length;
                    this.length = index + 1;
                }
                else
                {
                    // The index is out of range - either enlarge the array or switch to sparse.
                    if (index < this.dense.Length + 10)
                    {
                        // Enlarge the dense array.
                        ResizeDenseArray((uint)(this.dense.Length * 2 + 10), this.length);

                        // Set the value.
                        this.dense[index] = value;
                        this.denseMayContainHoles = this.denseMayContainHoles || index > this.length;
                    }
                    else
                    {
                        // Switch to a sparse array.
                        this.sparse = SparseArray.FromDenseArray(this.dense, (int)this.length);
                        this.dense = null;
                        this.sparse[index] = value;
                    }

                    // Update the length.
                    this.length = index + 1;
                }
            }
            else
            {
                // Set the value and update the length.
                this.sparse[index] = value;
                this.length = Math.Max(this.length, index + 1);
            }
        }

        /// <summary>
        /// Handles assignment to an element that doesn't exist on this array, but which might
        /// exist in the prototype chain as an accessor or a read-only property.
        /// </summary>
        /// <param name="index"> The array index of the element. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a setter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property is read-only. </param>
        /// <param name="result"> The result of the assignment, if it was handled. </param>
        /// <returns> <c>true</c> if the assignment was handled by the prototype chain;
        /// <c>false</c> if a new element should be created. </returns>
        private bool SetInheritedElement(uint index, object value, object thisValue, bool throwOnError, out bool result)
        {
            result = true;
            for (var prototype = this.Prototype; prototype != null; prototype = prototype.Prototype)
            {
                // Proxies and typed arrays handle [[Set]] themselves, with this array as the
                // receiver.
                if (prototype is IProxyInstance || prototype is TypedArrayInstance)
                {
                    result = prototype.SetPropertyValue(index, value, thisValue, throwOnError);
                    return true;
                }
                if (!prototype.MayHaveIndexedProperties)
                    continue;
                var descriptor = prototype.GetOwnPropertyDescriptor(index);
                if (descriptor.Exists == false)
                    continue;
                if (descriptor.IsAccessor)
                {
                    ((PropertyAccessorValue)descriptor.Value).SetValue(thisValue, value);
                    return true;
                }
                if (!descriptor.IsWritable)
                {
                    if (throwOnError)
                        throw new JavaScriptException(ErrorType.TypeError, $"The property '{index}' is read-only.");
                    result = false;
                    return true;
                }
                break;
            }
            return false;
        }

        /// <summary>
        /// Redefines the length property (ArraySetLength in the spec).
        /// </summary>
        /// <param name="descriptor"> The new property value and attributes. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could
        /// not be redefined. </param>
        /// <returns> <c>true</c> if the property was successfully modified; <c>false</c> otherwise. </returns>
        private bool DefineLength(PropertyDescriptor descriptor, bool throwOnError)
        {
            uint newLength = this.length;
            if (descriptor.Value != null && !descriptor.IsAccessor)
            {
                newLength = TypeConverter.ToUint32(descriptor.Value);
                if (TypeConverter.ToNumber(descriptor.Value) != newLength)
                    throw new JavaScriptException(ErrorType.RangeError, "Invalid array length");
            }

            // The length property is non-configurable and non-enumerable.
            bool success = !descriptor.IsAccessor && !descriptor.IsConfigurable && !descriptor.IsEnumerable;
            if (success)
            {
                if (!this.lengthWritable)
                {
                    // Only a no-op redefinition is allowed.
                    success = !descriptor.IsWritable && newLength == this.length;
                }
                else
                {
                    if (newLength != this.length)
                        success = ResizeLength(newLength, throwOnError: false);
                    if (!descriptor.IsWritable)
                    {
                        this.lengthWritable = false;
                        this.hasSpecialElements = true;
                        FastSetProperty("length", -1, PropertyAttributes.IsLengthProperty, overwriteAttributes: true);
                    }
                }
            }

            if (!success && throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, "The property 'length' is non-configurable.");
            return success;
        }

        /// <summary>
        /// Converts the JS array to a .NET object array.
        /// </summary>
        /// <returns> A .NET object array. </returns>
        internal object[] ToArray()
        {
            var result = new object[this.length];
            if (this.dense != null && !this.hasSpecialElements)
            {
                Array.Copy(this.dense, result, this.length);
                if (this.denseMayContainHoles)
                {
                    for (uint i = 0; i < this.length; i++)
                        if (result[i] == null)
                            result[i] = Undefined.Value;
                }
            }
            else
            {
                for (uint i = 0; i < this.length; i++)
                    result[i] = this[i];
            }
            return result;
        }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets a descriptor for the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property. </param>
        /// <returns> A property descriptor containing the property value and attributes. </returns>
        /// <remarks> The prototype chain is not searched. </remarks>
        public override PropertyDescriptor GetOwnPropertyDescriptor(uint index)
        {
            object value = GetElementValue(index);
            if (value == null)
                return PropertyDescriptor.Missing;
            return new PropertyDescriptor(value, GetElementAttributes(index));
        }

        /// <summary>
        /// Sets the value of the property with the given array index.  If a property with the
        /// given index does not exist, or exists in the prototype chain (and is not a setter) then
        /// a new property is created.
        /// </summary>
        /// <param name="index"> The array index of the property to set. </param>
        /// <param name="value"> The value to set the property to.  This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a getter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set.  This can happen if the property is read-only or if the object is sealed. </param>
        /// <returns> <c>false</c> if <paramref name="throwOnError"/> is false and an error
        /// occurred; <c>true</c> otherwise. </returns>
        public override bool SetPropertyValue(uint index, object value, object thisValue, bool throwOnError)
        {
            if (thisValue != null && thisValue != this)
                return SetPropertyValueWithReceiver(index.ToString(), value, thisValue, throwOnError);
            value = value ?? Undefined.Value;

            // Fast path: overwrite an existing ordinary element.
            if (this.dense != null && !this.hasSpecialElements && index < this.length && this.dense[index] != null)
            {
                this.dense[index] = value;
                return true;
            }

            if (this.hasSpecialElements)
            {
                // Check if the element is an accessor or read-only.
                if (this.elementAttributes != null && this.elementAttributes.TryGetValue(index, out var attributes))
                {
                    if ((attributes & PropertyAttributes.IsAccessorProperty) != 0)
                    {
                        ((PropertyAccessorValue)GetElementValue(index)).SetValue(thisValue, value);
                        return true;
                    }
                    if ((attributes & PropertyAttributes.Writable) == 0)
                    {
                        if (throwOnError)
                            throw new JavaScriptException(ErrorType.TypeError, $"The property '{index}' is read-only.");
                        return false;
                    }
                    StoreElement(index, value);
                    return true;
                }
            }

            if (GetElementValue(index) == null)
            {
                // The element doesn't exist: an inherited setter or read-only property takes precedence.
                if (SetInheritedElement(index, value, thisValue, throwOnError, out bool result))
                    return result;

                if (this.hasSpecialElements)
                {
                    if (!this.IsExtensible)
                    {
                        if (throwOnError)
                            throw new JavaScriptException(ErrorType.TypeError, $"The property '{index}' cannot be created as the object is not extensible.");
                        return false;
                    }
                    if (index >= this.length && !this.lengthWritable)
                    {
                        if (throwOnError)
                            throw new JavaScriptException(ErrorType.TypeError, "The property 'length' is read-only.");
                        return false;
                    }
                }
            }

            StoreElement(index, value);
            return true;
        }

        /// <summary>
        /// Deletes the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property to delete. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set because the property was marked as non-configurable.  </param>
        /// <returns> <c>true</c> if the property was successfully deleted, or if the property did
        /// not exist; <c>false</c> if the property was marked as non-configurable and
        /// <paramref name="throwOnError"/> was <c>false</c>. </returns>
        public override bool Delete(uint index, bool throwOnError)
        {
            if (this.elementAttributes != null && this.elementAttributes.TryGetValue(index, out var attributes))
            {
                if ((attributes & PropertyAttributes.Configurable) == 0)
                {
                    if (throwOnError)
                        throw new JavaScriptException(ErrorType.TypeError, $"The property '{index}' cannot be deleted.");
                    return false;
                }
                this.elementAttributes.Remove(index);
            }

            if (this.dense != null)
            {
                if (index >= this.dense.Length)
                    return true;
                this.dense[index] = null;
                this.denseMayContainHoles = true;
            }
            else
                this.sparse.Delete(index);
            return true;
        }

        /// <summary>
        /// Defines or redefines the value and attributes of a property.  The prototype chain is
        /// not searched so if the property exists but only in the prototype chain a new property
        /// will be created.
        /// </summary>
        /// <param name="key"> The property key of the property to modify. </param>
        /// <param name="descriptor"> The property value and attributes. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set.  This can happen if the property is not configurable or the object is sealed. </param>
        /// <returns> <c>true</c> if the property was successfully modified; <c>false</c> otherwise. </returns>
        public override bool DefineProperty(object key, PropertyDescriptor descriptor, bool throwOnError)
        {
            // Make sure the property name isn't actually an array index.
            uint arrayIndex = ParseArrayIndex(key);
            if (arrayIndex != uint.MaxValue)
            {
                var current = GetOwnPropertyDescriptor(arrayIndex);
                if (current.Exists == false)
                {
                    if (arrayIndex >= this.length && !this.lengthWritable)
                    {
                        if (throwOnError)
                            throw new JavaScriptException(ErrorType.TypeError, $"The property '{arrayIndex}' cannot be created as the array length is read-only.");
                        return false;
                    }
                    if (!this.IsExtensible)
                    {
                        if (throwOnError)
                            throw new JavaScriptException(ErrorType.TypeError, $"The property '{arrayIndex}' cannot be created as the object is not extensible.");
                        return false;
                    }
                }
                else if (!PropertyDescriptor.IsCompatible(descriptor, current))
                {
                    if (throwOnError)
                        throw new JavaScriptException(ErrorType.TypeError, $"The property '{arrayIndex}' is non-configurable.");
                    return false;
                }

                StoreElement(arrayIndex, descriptor.Value ?? Undefined.Value);
                SetElementAttributes(arrayIndex, descriptor.Attributes);
                return true;
            }

            // The length property needs special handling.
            if ("length".Equals(key))
                return DefineLength(descriptor, throwOnError);

            // Delegate to the base class.
            return base.DefineProperty(key, descriptor, throwOnError);
        }

        /// <summary>
        /// Makes this object non-extensible, which means no new properties can be added to it.
        /// </summary>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the object could not
        /// be made non-extensible. </param>
        /// <returns> <c>true</c> if the operation was successful, <c>false</c> otherwise. </returns>
        internal override bool PreventExtensions(bool throwOnError)
        {
            this.hasSpecialElements = true;
            return base.PreventExtensions(throwOnError);
        }

        /// <summary>
        /// Indicates whether this object might have array-indexed properties.
        /// </summary>
        internal override bool MayHaveIndexedProperties
        {
            get { return this.length > 0; }
        }

        /// <summary>
        /// Gets an enumerable list of every property name associated with this object.
        /// Does not include properties in the prototype chain.
        /// </summary>
        public override IEnumerable<object> OwnKeys
        {
            get
            {
                if (this.dense != null)
                {
                    // Enumerate dense array indices.
                    for (uint i = 0; i < this.dense.Length; i++)
                    {
                        object arrayElementValue = this.dense[i];
                        if (arrayElementValue != null)
                            yield return i.ToString();
                    }
                }
                else
                {
                    // Enumerate sparse array indices.
                    foreach (var range in this.sparse.Ranges)
                        for (uint i = range.StartIndex; i < range.StartIndex + range.Array.Length; i++)
                        {
                            object arrayElementValue = this.sparse[i];
                            if (arrayElementValue != null)
                                yield return i.ToString();
                        }
                }

                // Delegate to the base implementation.
                foreach (var key in base.OwnKeys)
                    yield return key;
            }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns a new array consisting of the values of this array plus any number of
        /// additional items.  Values are appended from left to right.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="items"> Any number of items to append. </param>
        /// <returns> A new array consisting of the values of this array plus any number of
        /// additional items. </returns>
        [JSInternalFunction(Name = "concat", Flags = JSFunctionFlags.HasThisObject)]
        public static ObjectInstance Concat(ObjectInstance thisObj, params object[] items)
        {
            // Create a new items array with the thisObject at the beginning.
            var temp = new object[items.Length + 1];
            temp[0] = thisObj;
            Array.Copy(items, 0, temp, 1, items.Length);
            items = temp;

            // Determine if the resulting array should be dense or sparse and calculate the length
            // at the same time.
            bool dense = true;
            uint length = (uint)items.Length;
            foreach (object item in items)
                if (IsConcatSpreadable(thisObj.Engine, item))
                {
                    if (item is ArrayInstance)
                    {
                        length += ((ArrayInstance)item).Length - 1;
                        if (((ArrayInstance)item).dense == null || ((ArrayInstance)item).hasSpecialElements)
                            dense = false;
                    }
                    else
                    {
                        length += GetLength((ObjectInstance)item) - 1;
                        dense = false;
                    }
                }

            // This method only supports arrays of length up to 2^31-1, rather than 2^32-1.
            if (length > int.MaxValue)
                throw new JavaScriptException(ErrorType.RangeError, "The resulting array is too long");

            if (dense == true)
            {
                // Create a dense array.
                var result = new object[length];

                int index = 0;
                foreach (object item in items)
                {
                    if (IsConcatSpreadable(thisObj.Engine, item))
                    {
                        // Add the items in the array to the end of the resulting array.
                        if (item is ArrayInstance array)
                        {
                            Array.Copy(array.dense, 0, result, index, (int)array.Length);
                            if (array.denseMayContainHoles == true && array.Prototype != null)
                            {
                                // Populate holes from the prototype.
                                for (uint i = 0; i < array.length; i++)
                                    if (array.dense[i] == null)
                                        result[index + i] = array.Prototype.GetPropertyValue(i);
                            }
                            index += (int)array.Length;
                        }
                        else
                        {
                            throw new InvalidOperationException();
                        }
                    }
                    else
                    {
                        // Add the item to the end of the resulting array.
                        result[index ++] = item;
                    }
                }

                // Return the new dense array.
                return new ArrayInstanceAdapter(thisObj).ConstructArray(result);
            }
            else
            {
                // Create a new sparse array.
                var result = new SparseArray();

                int index = 0;
                foreach (object item in items)
                {
                    if (IsConcatSpreadable(thisObj.Engine, item))
                    {
                        // Add the items in the array to the end of the resulting array.
                        if (item is ArrayInstance array && !array.hasSpecialElements)
                        {
                            if (array.dense != null)
                            {
                                result.CopyTo(array.dense, (uint)index, (int)array.Length);
                                if (array.Prototype != null)
                                {
                                    // Populate holes from the prototype.
                                    for (uint i = 0; i < array.length; i++)
                                        if (array.dense[i] == null)
                                            result[(uint)index + i] = array.Prototype.GetPropertyValue(i);
                                }
                            }
                            else
                            {
                                result.CopyTo(array.sparse, (uint)index);
                                if (array.Prototype != null)
                                {
                                    // Populate holes from the prototype.
                                    for (uint i = 0; i < array.Length; i++)
                                        if (array.sparse[i] == null)
                                            result[(uint)index + i] = array.Prototype.GetPropertyValue(i);
                                }
                            }
                            index += (int)array.Length;
                        }
                        else
                        {
                            // Concat array-like elements.
                            uint itemLength = GetLength((ObjectInstance)item);
                            foreach (var indexAndValue in EnumerateArrayLikeValues(thisObj.Engine, (ObjectInstance)item, itemLength))
                                result[(uint)index + indexAndValue.Key] = indexAndValue.Value;
                            index += (int)itemLength;
                        }
                    }
                    else
                    {
                        // Add the item to the end of the resulting array.
                        result[(uint)index] = item;
                        index++;
                    }
                }

                // Return the new sparse array.
                return new ArrayInstance(thisObj.Engine.Array.InstancePrototype, result, length);
            }
        }

        /// <summary>
        /// Removes the last element from the array and returns it.
        /// </summary>
        /// <param name="thisObj"> The array to operate on. </param>
        /// <returns> The last element from the array. </returns>
        [JSInternalFunction(Name = "pop", Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject)]
        public static object Pop(ObjectInstance thisObj)
        {
            // If the "this" object is an array, use the fast version of this method.
            if (thisObj is ArrayInstance array && array.CanUseFastPath)
                return array.Pop();

            // Get the length of the array.
            double length = GetLengthOfArrayLike(thisObj);

            // Return undefined if the array is empty.
            if (length == 0)
            {
                SetLengthOrThrow(thisObj, 0);
                return Undefined.Value;
            }

            // Get and remove the last element, then update the length.
            double newLength = length - 1;
            var lastElement = GetElement(thisObj, newLength);
            DeleteElementOrThrow(thisObj, newLength);
            SetLengthOrThrow(thisObj, newLength);
            return lastElement;
        }

        /// <summary>
        /// Removes the last element from the array and returns it.
        /// </summary>
        /// <returns> The last element from the array. </returns>
        public object Pop()
        {
            if (!this.CanModifyDirectly)
                return Pop((ObjectInstance)this);

            // Return undefined if the array is empty.
            if (this.length == 0)
                return Undefined.Value;

            // Decrement the array length.
            this.length -= 1;

            if (this.dense != null)
            {
                // Get the last value.
                var result = this.dense[this.length];

                // If the element does not exist in this array, it may exist in the prototype.
                if (result == null && this.Prototype != null)
                    result = this.Prototype.GetPropertyValue(this.length);

                // Delete it from the array.
                this.dense[this.length] = null;

                // Check if the array should be shrunk.
                if (this.length < this.dense.Length / 2 && this.length > 10)
                    ResizeDenseArray((uint)(this.dense.Length / 2 + 10), this.length);

                // Return the last value.
                return result;
            }
            else
            {
                // Get the last value.
                var result = this.sparse[this.length];

                // If the element does not exist in this array, it may exist in the prototype.
                if (result == null && this.Prototype != null)
                    result = this.Prototype.GetPropertyValue(this.length);

                // Delete it from the array.
                this.sparse.Delete(this.length);

                // Return the last value.
                return result;
            }
        }

        /// <summary>
        /// Appends one or more elements to the end of the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="items"> The items to append to the array. </param>
        [JSInternalFunction(Name = "push", Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject)]
        public static double Push(ObjectInstance thisObj, params object[] items)
        {
            // If the "this" object is an array, use the fast version of this method.
            if (thisObj is ArrayInstance array && array.CanUseFastPath && items.Length == 1)
                return array.Push(items[0]);

            // Get the length of the array.
            double length = GetLengthOfArrayLike(thisObj);
            if (length + items.Length > MaxArrayLikeLength)
                throw new JavaScriptException(ErrorType.TypeError, "Array.prototype.push: the new length exceeds 2^53 - 1.");

            // Append the items, then update the length.
            for (int i = 0; i < items.Length; i++)
                SetElementOrThrow(thisObj, length++, items[i]);
            SetLengthOrThrow(thisObj, length);
            return length;
        }

        /// <summary>
        /// Appends one element to the end of the array.
        /// </summary>
        /// <param name="item"> The item to append to the array. </param>
        public int Push(object item)
        {
            if (!this.CanModifyDirectly)
                return (int)Push((ObjectInstance)this, item);

            if (this.length == uint.MaxValue)
            {
                // Even though attempting to push more items than can fit in the array raises an
                // error, the items are still pushed correctly (but the length is stuck at the
                // maximum).
                SetPropertyValue(this.length.ToString(), item, this, throwOnError: false);
                throw new JavaScriptException(ErrorType.RangeError, "Invalid array length");
            }

            if (this.dense != null)
            {
                // Check if we need to enlarge the array.
                if (this.length == this.dense.Length)
                    ResizeDenseArray(this.length * 2 + 10, this.length);

                // Append the new item to the array.
                this.dense[this.length++] = item;
            }
            else
            {
                // Append the new item to the array.
                this.sparse[this.length++] = item;
            }

            // Return the new length.
            return (int)this.length;
        }

        /// <summary>
        /// The first element in the array is removed from the array and returned.  All the other
        /// elements are shifted down in the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> The first element in the array. </returns>
        [JSInternalFunction(Name = "shift", Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject)]
        public static object Shift(ObjectInstance thisObj)
        {
            // Get the length of the array.
            double length = GetLengthOfArrayLike(thisObj);

            // Return undefined if the array is empty.
            if (length == 0)
            {
                SetLengthOrThrow(thisObj, 0);
                return Undefined.Value;
            }

            // Get the first element.
            var firstElement = GetElement(thisObj, 0);

            // Shift all the other elements down one place.
            for (double k = 1; k < length; k++)
                MoveElement(thisObj, k, k - 1);

            // Delete the last element and update the length.
            DeleteElementOrThrow(thisObj, length - 1);
            SetLengthOrThrow(thisObj, length - 1);
            return firstElement;
        }

        /// <summary>
        /// Deletes a range of elements from the array and optionally inserts new elements.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> An array containing the deleted elements, if any. </returns>
        public static ObjectInstance Splice(ObjectInstance thisObj)
        {
            return SpliceJS(thisObj);
        }

        /// <summary>
        /// Deletes a range of elements from the array and optionally inserts new elements.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="start"> The index to start deleting from. </param>
        /// <returns> An array containing the deleted elements, if any. </returns>
        public static ObjectInstance Splice(ObjectInstance thisObj, int start)
        {
            return SpliceJS(thisObj, start);
        }

        /// <summary>
        /// Deletes a range of elements from the array and optionally inserts new elements.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="start"> The index to start deleting from. </param>
        /// <param name="deleteCount"> The number of elements to delete. </param>
        /// <param name="items"> The items to insert. </param>
        /// <returns> An array containing the deleted elements, if any. </returns>
        public static ObjectInstance Splice(ObjectInstance thisObj, int start, int deleteCount, params object[] items)
        {
            var args = new object[items.Length + 2];
            args[0] = start;
            args[1] = deleteCount;
            Array.Copy(items, 0, args, 2, items.Length);
            return SpliceJS(thisObj, args);
        }

        /// <summary>
        /// Deletes a range of elements from the array and optionally inserts new elements
        /// (the JavaScript entry point: start, deleteCount, items...).
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="args"> The start index, the number of elements to delete and the items
        /// to insert; each is optional. </param>
        /// <returns> An array containing the deleted elements, if any. </returns>
        [JSInternalFunction(Name = "splice", Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject, Length = 2)]
        private static ObjectInstance SpliceJS(ObjectInstance thisObj, params object[] args)
        {
            double length = GetLengthOfArrayLike(thisObj);
            double actualStart = RelativeIndex(args.Length > 0 ? args[0] : Undefined.Value, length);
            int itemCount = Math.Max(args.Length - 2, 0);
            double actualDeleteCount;
            if (args.Length == 0)
                actualDeleteCount = 0;
            else if (args.Length == 1)
                actualDeleteCount = length - actualStart;
            else
                actualDeleteCount = Math.Min(Math.Max(ToIntegerOrInfinity(args[1]), 0), length - actualStart);
            if (length + itemCount - actualDeleteCount > MaxArrayLikeLength)
                throw new JavaScriptException(ErrorType.TypeError, "Array.prototype.splice: the new length exceeds 2^53 - 1.");

            // Copy the deleted elements to a new array.
            var deleted = ArraySpeciesCreate(thisObj, actualDeleteCount);
            double newLength = length - actualDeleteCount + itemCount;
            if (thisObj is ArrayInstance array && array.CanUseFastPath && !array.denseMayContainHoles &&
                deleted is ArrayInstance deletedArray && deletedArray.GetType() == typeof(ArrayInstance) &&
                !deletedArray.hasSpecialElements && deletedArray.IsExtensible && deletedArray.lengthWritable &&
                deletedArray != array && newLength <= int.MaxValue)
            {
                // Fast path: a dense array without holes, accessors or read-only elements.
                array.SpliceDense((int)actualStart, (int)actualDeleteCount, args, itemCount, deletedArray);
                return deleted;
            }
            for (double k = 0; k < actualDeleteCount; k++)
            {
                object element = GetElementIfPresent(thisObj, actualStart + k);
                if (element != null)
                    CreateDataPropertyOrThrow(deleted, k, element);
            }
            SetLengthOrThrow(deleted, actualDeleteCount);

            // Move the elements after the deleted ones.
            if (itemCount < actualDeleteCount)
            {
                for (double k = actualStart; k < length - actualDeleteCount; k++)
                    MoveElement(thisObj, k + actualDeleteCount, k + itemCount);
                for (double k = length; k > newLength; k--)
                    DeleteElementOrThrow(thisObj, k - 1);
            }
            else if (itemCount > actualDeleteCount)
            {
                for (double k = length - actualDeleteCount; k > actualStart; k--)
                    MoveElement(thisObj, k + actualDeleteCount - 1, k + itemCount - 1);
            }

            // Insert the new elements and update the length.
            for (int i = 0; i < itemCount; i++)
                SetElementOrThrow(thisObj, actualStart + i, args[i + 2]);
            SetLengthOrThrow(thisObj, newLength);
            return deleted;
        }

        /// <summary>
        /// Implements splice for a dense array without holes, accessors or read-only elements.
        /// </summary>
        private void SpliceDense(int start, int deleteCount, object[] args, int itemCount, ArrayInstance deleted)
        {
            int length = (int)this.length;
            for (int i = 0; i < deleteCount; i++)
                deleted.StoreElement((uint)i, this.dense[start + i]);
            deleted.TrySetLength((uint)deleteCount, throwOnError: true);

            int newLength = length - deleteCount + itemCount;
            if (newLength > this.dense.Length)
                ResizeDenseArray((uint)Math.Max((long)this.dense.Length * 2 + 10, newLength), this.length);
            Array.Copy(this.dense, start + deleteCount, this.dense, start + itemCount, length - start - deleteCount);
            for (int i = 0; i < itemCount; i++)
                this.dense[start + i] = args[i + 2];
            for (int i = newLength; i < length; i++)
                this.dense[i] = null;
            this.length = (uint)newLength;
        }

        /// <summary>
        /// Prepends the given items to the start of the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="items"> The items to prepend. </param>
        /// <returns> The new length of the array. </returns>
        public static uint Unshift(ObjectInstance thisObj, params object[] items)
        {
            return (uint)UnshiftJS(thisObj, items);
        }

        /// <summary>
        /// Prepends the given items to the start of the array (the JavaScript entry point).
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="items"> The items to prepend. </param>
        /// <returns> The new length of the array. </returns>
        [JSInternalFunction(Name = "unshift", Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject)]
        private static double UnshiftJS(ObjectInstance thisObj, params object[] items)
        {
            // If the "this" object is an array and the array is dense, use the fast version of this method.
            var array = thisObj as ArrayInstance;
            if (array != null && array.dense != null && array.CanUseFastPath)
            {
                // Dense arrays are supported up to 2^32-1.
                if (array.length + items.Length > int.MaxValue)
                    throw new JavaScriptException(ErrorType.RangeError, "Invalid array length");

                if (array.denseMayContainHoles == true && array.Prototype != null)
                {
                    // Find all the holes and populate them from the prototype.
                    for (uint i = 0; i < array.length; i++)
                        if (array.dense[i] == null)
                            array.dense[i] = array.Prototype.GetPropertyValue(i);
                }

                // Allocate some more space if required.
                if (array.length + items.Length > array.dense.Length)
                    array.ResizeDenseArray((uint)Math.Max(array.dense.Length * 2 + 10, array.length + items.Length * 10), array.length);

                // Shift all the items up.
                Array.Copy(array.dense, 0, array.dense, items.Length, (int)array.length);

                // Prepend the new items.
                for (int i = 0; i < items.Length; i++)
                    array.dense[i] = items[i];

                // Update the length property.
                array.length += (uint)items.Length;

                // Return the new length of the array.
                return array.length;
            }

            // If the array is sparse, shift the existing elements without visiting the holes.
            if (array != null && array.sparse != null && array.CanUseFastPath && items.Length > 0)
            {
                var shifted = new SparseArray();
                var overflow = new List<KeyValuePair<double, object>>();
                foreach (var range in array.sparse.Ranges)
                {
                    for (int i = 0; i < range.Length; i++)
                    {
                        var value = range.Array[i];
                        if (value == null)
                            continue;
                        double index = (double)range.StartIndex + i + items.Length;
                        if (index < uint.MaxValue)
                            shifted[(uint)index] = value;
                        else
                            overflow.Add(new KeyValuePair<double, object>(index, value));
                    }
                }
                array.sparse = shifted;
                for (int i = 0; i < items.Length; i++)
                    shifted[(uint)i] = items[i];

                // Indices of 2^32-1 and above are ordinary properties (and the length update
                // below then throws a RangeError).
                foreach (var pair in overflow)
                    array.SetPropertyValue(IndexToKey(pair.Key), pair.Value, array, throwOnError: true);

                double newArrayLength = (double)array.length + items.Length;
                SetLengthOrThrow(array, newArrayLength);
                return newArrayLength;
            }

            // Get the length of the array.
            double length = GetLengthOfArrayLike(thisObj);
            if (items.Length > 0)
            {
                if (length + items.Length > MaxArrayLikeLength)
                    throw new JavaScriptException(ErrorType.TypeError, "Array.prototype.unshift: the new length exceeds 2^53 - 1.");

                // Shift all the items up, then prepend the new items.
                for (double k = length; k > 0; k--)
                    MoveElement(thisObj, k - 1, k + items.Length - 1);
                for (int i = 0; i < items.Length; i++)
                    SetElementOrThrow(thisObj, i, items[i]);
            }

            // Update the length property.
            SetLengthOrThrow(thisObj, length + items.Length);
            return length + items.Length;
        }

        /// <summary>
        /// Creates a new array with all sub-array elements concatenated into it recursively up to
        /// the specified depth.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="depth"> The depth level specifying how deep a nested array structure
        /// should be flattened. Defaults to 1. </param>
        /// <returns> A new array with the sub-array elements concatenated into it. </returns>
        public static ObjectInstance Flat(ObjectInstance thisObj, int depth = 1)
        {
            return FlatJS(thisObj.Engine, thisObj, (double)depth);
        }

        /// <summary>
        /// Implements Array.prototype.flat.
        /// </summary>
        [JSInternalFunction(Name = "flat", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 0)]
        private static ObjectInstance FlatJS(ScriptEngine engine, object thisObj, object depth)
        {
            var source = TypeConverter.ToObject(engine, thisObj);
            double sourceLength = GetLengthOfArrayLike(source);
            double depthNumber = 1;
            if (depth != Undefined.Value)
                depthNumber = Math.Max(0, ToIntegerOrInfinity(depth));
            var result = ArraySpeciesCreate(source, 0);
            FlattenIntoArray(result, source, sourceLength, 0, depthNumber, null, null);
            return result;
        }

        /// <summary>
        /// Maps each element using a mapping function, then flattens the result into a new array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callback"> A function that produces an element of the new Array, taking
        /// three arguments: currentValue, index, array. </param>
        /// <param name="thisArg"> Value to use as this when executing callback. </param>
        /// <returns> A new array with each element being the result of the callback function and
        /// flattened to a depth of 1. </returns>
        public static ObjectInstance FlatMap(ObjectInstance thisObj, FunctionInstance callback, object thisArg)
        {
            return FlatMapJS(thisObj.Engine, thisObj, callback, thisArg);
        }

        /// <summary>
        /// Implements Array.prototype.flatMap.
        /// </summary>
        [JSInternalFunction(Name = "flatMap", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject, Length = 1)]
        private static ObjectInstance FlatMapJS(ScriptEngine engine, object thisObj, object callback, object thisArg)
        {
            var source = TypeConverter.ToObject(engine, thisObj);
            double sourceLength = GetLengthOfArrayLike(source);
            if (!(callback is FunctionInstance mapper))
                throw new JavaScriptException(ErrorType.TypeError, "The callback of flatMap is not a function.");
            var result = ArraySpeciesCreate(source, 0);
            FlattenIntoArray(result, source, sourceLength, 0, 1, mapper, thisArg ?? Undefined.Value);
            return result;
        }



        //     ARRAY ADAPTER FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Implements an adapter for regular JS arrays.
        /// </summary>
        internal class ArrayInstanceAdapter : ArrayAdapter<object>
        {
            /// <summary>
            /// Creates a new ArrayInstanceWrapper instance.
            /// </summary>
            /// <param name="wrappedInstance"> The array-like object that is being wrapped. </param>
            public ArrayInstanceAdapter(ObjectInstance wrappedInstance)
                : base(wrappedInstance, (int)GetLength(wrappedInstance))
            {
            }

            /// <summary>
            /// Gets or sets an array element within the range 0 .. Length-1 (inclusive).
            /// </summary>
            /// <param name="index"> The index to get or set. </param>
            /// <returns> The value at the given index. </returns>
            public override object this[int index]
            {
                get { return WrappedInstance.GetPropertyValue((uint)index); }
                set { WrappedInstance.SetPropertyValue((uint)index, value, WrappedInstance, throwOnError: false); }
            }

            /// <summary>
            /// Deletes the value at the given array index, throwing an exception on error.
            /// </summary>
            /// <param name="index"> The array index to delete. </param>
            public override void Delete(int index)
            {
                WrappedInstance.Delete((uint)index, true);
            }

            /// <summary>
            /// Indicates whether the array index exists (has a value).
            /// </summary>
            /// <param name="index"> The index to check. </param>
            /// <returns> <c>true</c> if the index exists, <c>false</c> otherwise. </returns>
            public override bool HasProperty(int index)
            {
                return WrappedInstance.HasProperty(index.ToString());
            }

            /// <summary>
            /// Creates a new array of the same type as this one.
            /// </summary>
            /// <param name="values"> The values in the new array. </param>
            /// <returns> A new array object. </returns>
            public override ObjectInstance ConstructArray(object[] values)
            {
                if (WrappedInstance is ArrayInstance wrappedArrayInstance)
                {
                    var constructor = wrappedArrayInstance["constructor"];
                    if (constructor is ObjectInstance constructorObjectInstance && !(constructor is FunctionInstance))
                    {
                        constructor = constructorObjectInstance[Symbol.Species];
                        if (constructor == Null.Value)
                            constructor = Undefined.Value;
                    }
                    if (constructor != Undefined.Value && constructor != Engine.Array)
                    {
                        if (constructor is FunctionInstance constructorFunction)
                        {
                            var result = constructorFunction.ConstructLateBound(constructorFunction, values.Length);
                            for (int i = 0; i < values.Length; i++)
                                if (values[i] != null)
                                    result[i] = values[i];
                            return result;
                        }
                        else
                            throw new JavaScriptException(ErrorType.TypeError, "object.constructor[Symbol.species] is not a constructor.");
                    }
                }
                return Engine.Array.New(values);
            }

            /// <summary>
            /// Convert an untyped value to a typed value.
            /// </summary>
            /// <param name="value"> The value to convert. </param>
            /// <returns> The typed value. </returns>
            public override object ConvertValue(object value)
            {
                return value;
            }
        }

        /// <summary>
        /// Concatenates all the elements of the array, using the specified separator between each
        /// element.  If no separator is provided, a comma is used for this purpose.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="separator"> The string to use as a separator. </param>
        /// <returns> A string that consists of the element values separated by the separator string. </returns>
        public static string Join(ObjectInstance thisObj, string separator = ",")
        {
            return new ArrayInstanceAdapter(thisObj).Join(separator);
        }

        /// <summary>
        /// Implements Array.prototype.join: the length is read before the separator is converted
        /// to a string.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="separator"> The separator; undefined means a comma. </param>
        /// <returns> A string that consists of the element values separated by the separator string. </returns>
        [JSInternalFunction(Name = "join", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        internal static string JoinJS(ObjectInstance thisObj, object separator)
        {
            var adapter = new ArrayInstanceAdapter(thisObj);
            return adapter.Join(separator == null || separator == Undefined.Value ? "," : TypeConverter.ToString(separator));
        }

        /// <summary>
        /// Reverses the order of the elements in the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> The array that is being operated on. </returns>
        [JSInternalFunction(Name = "reverse", Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject)]
        public static ObjectInstance Reverse(ObjectInstance thisObj)
        {
            if (thisObj is ArrayInstance)
                return new ArrayInstanceAdapter(thisObj).Reverse();

            double length = GetLengthOfArrayLike(thisObj);
            double middle = Math.Floor(length / 2);
            for (double lower = 0; lower != middle; lower++)
            {
                double upper = length - lower - 1;
                object lowerValue = GetElementIfPresent(thisObj, lower);
                object upperValue = GetElementIfPresent(thisObj, upper);
                if (lowerValue != null && upperValue != null)
                {
                    SetElementOrThrow(thisObj, lower, upperValue);
                    SetElementOrThrow(thisObj, upper, lowerValue);
                }
                else if (upperValue != null)
                {
                    SetElementOrThrow(thisObj, lower, upperValue);
                    DeleteElementOrThrow(thisObj, upper);
                }
                else if (lowerValue != null)
                {
                    DeleteElementOrThrow(thisObj, lower);
                    SetElementOrThrow(thisObj, upper, lowerValue);
                }
            }
            return thisObj;
        }

        /// <summary>
        /// Returns a section of an array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="start"> The index of the first element in the section.  If this value is
        /// negative it is treated as an offset from the end of the array. </param>
        /// <param name="end"> The index of the element just past the last element in the section.
        /// If this value is negative it is treated as an offset from the end of the array.  If
        /// <paramref name="end"/> is less than or equal to <paramref name="start"/> then an empty
        /// array is returned. </param>
        /// <returns> A section of an array. </returns>
        public static ObjectInstance Slice(ObjectInstance thisObj, int start, int end = int.MaxValue)
        {
            return SliceJS(thisObj, start, end == int.MaxValue ? Undefined.Value : end);
        }

        /// <summary>
        /// Returns a section of an array (the JavaScript entry point).
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="start"> The index of the first element in the section. </param>
        /// <param name="end"> The index of the element just past the last element in the section. </param>
        /// <returns> A section of an array. </returns>
        [JSInternalFunction(Name = "slice", Flags = JSFunctionFlags.HasThisObject, Length = 2)]
        private static ObjectInstance SliceJS(ObjectInstance thisObj, object start = null, object end = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            double k = RelativeIndex(start ?? Undefined.Value, length);
            double final = end == null || end == Undefined.Value ? length : RelativeIndex(end, length);
            double count = Math.Max(final - k, 0);
            var result = ArraySpeciesCreate(thisObj, count);
            if (thisObj is ArrayInstance array && array.CanUseFastPath && !array.denseMayContainHoles &&
                result is ArrayInstance resultArray && resultArray.GetType() == typeof(ArrayInstance) &&
                !resultArray.hasSpecialElements && resultArray.IsExtensible && resultArray.lengthWritable &&
                resultArray != array && final <= array.length)
            {
                // Fast path: a dense array without holes, accessors or read-only elements.
                for (int i = 0; i < count; i++)
                    resultArray.StoreElement((uint)i, array.dense[(int)k + i]);
                resultArray.TrySetLength((uint)count, throwOnError: true);
                return result;
            }
            double n = 0;
            for (; k < final; k++, n++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null)
                    CreateDataPropertyOrThrow(result, n, element);
            }
            SetLengthOrThrow(result, n);
            return result;
        }

        /// <summary>
        /// Sorts the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="comparisonFunction"> A function which determines the order of the
        /// elements.  This function should return a number less than zero if the first argument is
        /// less than the second argument, zero if the arguments are equal or a number greater than
        /// zero if the first argument is greater than Defaults to an ascending ASCII ordering. </param>
        /// <returns> The array that was sorted. </returns>
        [JSInternalFunction(Name = "sort", Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject, Length = 1)]
        public static ObjectInstance Sort(ObjectInstance thisObj, object comparisonFunction = null)
        {
            // The comparison function is checked before the length is read.
            var comparer = GetComparisonFunction(comparisonFunction, "sort");
            double length = GetLengthOfArrayLike(thisObj);

            // Read the elements, skipping holes.  Undefined values are sorted to the end.
            var items = new List<object>();
            int undefinedCount = 0;
            for (double k = 0; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element == null)
                    continue;
                if (element == Undefined.Value)
                    undefinedCount++;
                else
                    items.Add(element);
            }

            // Sort the defined values (the sort is stable).
            var sorted = MergeSort(items, GetSortComparison(comparer));

            // Write the sorted values back, followed by the undefined values, then delete the
            // indices that were holes.
            double index = 0;
            foreach (var item in sorted)
                SetElementOrThrow(thisObj, index++, item);
            for (int i = 0; i < undefinedCount; i++)
                SetElementOrThrow(thisObj, index++, Undefined.Value);
            for (; index < length; index++)
            {
                if (thisObj is ArrayInstance array && index < uint.MaxValue)
                    array.Delete((uint)index, throwOnError: true);
                else
                    thisObj.Delete(IndexToKey(index), throwOnError: true);
            }
            return thisObj;
        }

        /// <summary>
        /// Checks the comparison function of sort and toSorted.
        /// </summary>
        /// <param name="comparisonFunction"> The comparison function argument. </param>
        /// <param name="methodName"> The name of the method, for the error message. </param>
        /// <returns> The comparison function, or <c>null</c> if it is undefined. </returns>
        internal static FunctionInstance GetComparisonFunction(object comparisonFunction, string methodName)
        {
            if (comparisonFunction == null || comparisonFunction == Undefined.Value)
                return null;
            if (comparisonFunction is FunctionInstance function)
                return function;
            throw new JavaScriptException(ErrorType.TypeError, $"The comparison function passed to Array.prototype.{methodName} must be a function.");
        }

        /// <summary>
        /// Gets the SortCompare comparison for values that are not undefined.
        /// </summary>
        /// <param name="comparer"> The comparison function, or <c>null</c> to compare string values. </param>
        /// <returns> The comparison. </returns>
        private static Comparison<object> GetSortComparison(FunctionInstance comparer)
        {
            if (comparer == null)
                return (a, b) => string.CompareOrdinal(TypeConverter.ToString(a), TypeConverter.ToString(b));
            return (a, b) =>
            {
                double v = TypeConverter.ToNumber(comparer.CallFromNative("sort", Undefined.Value, a, b));
                return v < 0 ? -1 : (v > 0 ? 1 : 0);
            };
        }

        /// <summary>
        /// Sorts a list using a stable merge sort.
        /// </summary>
        /// <param name="items"> The items to sort. </param>
        /// <param name="comparison"> The comparison function. </param>
        /// <returns> The sorted items (which may be the same list). </returns>
        internal static List<object> MergeSort(List<object> items, Comparison<object> comparison)
        {
            int count = items.Count;
            if (count <= 1)
                return items;

            // Insertion sort small runs, then merge them bottom-up.
            const int runLength = 8;
            for (int start = 0; start < count; start += runLength)
            {
                int end = Math.Min(start + runLength, count);
                for (int i = start + 1; i < end; i++)
                {
                    object value = items[i];
                    int j = i - 1;
                    while (j >= start && comparison(items[j], value) > 0)
                    {
                        items[j + 1] = items[j];
                        j--;
                    }
                    items[j + 1] = value;
                }
            }
            var source = items;
            var target = new List<object>(items);
            for (int width = runLength; width < count; width *= 2)
            {
                for (int left = 0; left < count; left += width * 2)
                {
                    int middle = Math.Min(left + width, count);
                    int right = Math.Min(left + width * 2, count);
                    int i = left, j = middle, k = left;
                    while (i < middle && j < right)
                        target[k++] = comparison(source[i], source[j]) <= 0 ? source[i++] : source[j++];
                    while (i < middle)
                        target[k++] = source[i++];
                    while (j < right)
                        target[k++] = source[j++];
                }
                var temp = source;
                source = target;
                target = temp;
            }
            return source;
        }

        /// <summary>
        /// Implements Set(O, index, value, true) for an array index.
        /// </summary>
        /// <param name="obj"> The object to modify. </param>
        /// <param name="index"> The array index. </param>
        /// <param name="value"> The value to set. </param>
        private static void SetElementOrThrow(ObjectInstance obj, double index, object value)
        {
            if (obj is ArrayInstance && index < uint.MaxValue)
                obj.SetPropertyValue((uint)index, value, throwOnError: true);
            else
                obj.SetPropertyValue(IndexToKey(index), value, obj, throwOnError: true);
        }

        /// <summary>
        /// Returns a locale-specific string representing this object.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> A locale-specific string representing this object. </returns>
        [JSInternalFunction(Name = "toLocaleString", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToLocaleString(ObjectInstance thisObj)
        {
            return new ArrayInstanceAdapter(thisObj).ToLocaleString();
        }

        /// <summary>
        /// Returns a string representing this object.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> A string representing this object. </returns>
        [JSInternalFunction(Name = "toString", Flags = JSFunctionFlags.HasThisObject)]
        public static string ToString(ObjectInstance thisObj)
        {
            // Call join(), or Object.prototype.toString() if join is not callable.
            if (thisObj["join"] is FunctionInstance join)
                return TypeConverter.ToString(join.CallLateBound(thisObj));
            return ObjectInstance.ToStringJS(thisObj.Engine, thisObj);
        }

        /// <summary>
        /// Returns the index of the given search element in the array, starting from
        /// <paramref name="fromIndex"/>.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="searchElement"> The value to search for. </param>
        /// <param name="fromIndex"> The array index to start searching. </param>
        /// <returns> The index of the given search element in the array, or <c>-1</c> if the
        /// element wasn't found. </returns>
        [JSInternalFunction(Name = "indexOf", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static double IndexOf(ObjectInstance thisObj, object searchElement, object fromIndex = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            if (length == 0)
                return -1;
            double n = ToIntegerOrInfinity(fromIndex ?? Undefined.Value);
            if (double.IsPositiveInfinity(n))
                return -1;
            double k = n >= 0 ? n : Math.Max(length + n, 0);
            for (; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null && TypeComparer.StrictEquals(element, searchElement))
                    return k;
            }
            return -1;
        }

        /// <summary>
        /// Returns the index of the given search element in the array, searching backwards from
        /// the end of the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="searchElement"> The value to search for. </param>
        /// <returns> The index of the given search element in the array, or <c>-1</c> if the
        /// element wasn't found. </returns>
        [JSInternalFunction(Name = "lastIndexOf", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static double LastIndexOf(ObjectInstance thisObj, object searchElement)
        {
            double length = GetLengthOfArrayLike(thisObj);
            return LastIndexOf(thisObj, searchElement, length, length - 1);
        }

        /// <summary>
        /// Returns the index of the given search element in the array, searching backwards from
        /// <paramref name="fromIndex"/>.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="searchElement"> The value to search for. </param>
        /// <param name="fromIndex"> The array index to start searching. </param>
        /// <returns> The index of the given search element in the array, or <c>-1</c> if the
        /// element wasn't found. </returns>
        [JSInternalFunction(Name = "lastIndexOf", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static double LastIndexOf(ObjectInstance thisObj, object searchElement, object fromIndex)
        {
            double length = GetLengthOfArrayLike(thisObj);
            if (length == 0)
                return -1;
            return LastIndexOf(thisObj, searchElement, length, ToIntegerOrInfinity(fromIndex ?? Undefined.Value));
        }

        /// <summary>
        /// Implements the search loop of Array.prototype.lastIndexOf.
        /// </summary>
        private static double LastIndexOf(ObjectInstance thisObj, object searchElement, double length, double n)
        {
            if (length == 0 || double.IsNegativeInfinity(n))
                return -1;
            double k = n >= 0 ? Math.Min(n, length - 1) : length + n;
            for (; k >= 0; k--)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null && TypeComparer.StrictEquals(element, searchElement))
                    return k;
            }
            return -1;
        }

        /// <summary>
        /// Determines if every element of the array matches criteria defined by the given user-
        /// defined function.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element in the
        /// array.  This function is called with three arguments: the value of the element, the
        /// index of the element, and the array that is being operated on.  The function should
        /// return <c>true</c> or <c>false</c>. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> <c>true</c> if every element of the array matches criteria defined by the
        /// given user-defined function; <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "every", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool Every(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "every");
            context = context ?? Undefined.Value;
            for (double k = 0; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null && !TypeConverter.ToBoolean(callback.CallFromNative("every", context, element, IndexToValue(k), thisObj)))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Determines if at least one element of the array matches criteria defined by the given
        /// user-defined function.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element in the
        /// array.  This function is called with three arguments: the value of the element, the
        /// index of the element, and the array that is being operated on.  The function should
        /// return <c>true</c> or <c>false</c>. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> <c>true</c> if at least one element of the array matches criteria defined by
        /// the given user-defined function; <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "some", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool Some(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "some");
            context = context ?? Undefined.Value;
            for (double k = 0; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null && TypeConverter.ToBoolean(callback.CallFromNative("some", context, element, IndexToValue(k), thisObj)))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Calls the given user-defined function once per element in the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element in the
        /// array.  This function is called with three arguments: the value of the element, the
        /// index of the element, and the array that is being operated on. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        [JSInternalFunction(Name = "forEach", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static void ForEach(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "forEach");
            context = context ?? Undefined.Value;
            for (double k = 0; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null)
                    callback.CallFromNative("forEach", context, element, IndexToValue(k), thisObj);
            }
        }

        /// <summary>
        /// Creates a new array with the results of calling the given function on every element in
        /// this array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element
        /// in the array.  This function is called with three arguments: the value of the element,
        /// the index of the element, and the array that is being operated on.  The value that is
        /// returned from this function is stored in the resulting array. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> A new array with the results of calling the given function on every element
        /// in the array. </returns>
        [JSInternalFunction(Name = "map", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance Map(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "map");
            context = context ?? Undefined.Value;
            var result = ArraySpeciesCreate(thisObj, length);
            for (double k = 0; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null)
                    CreateDataPropertyOrThrow(result, k, callback.CallFromNative("map", context, element, IndexToValue(k), thisObj));
            }
            return result;
        }

        /// <summary>
        /// Returns the first element in the given array that passes the test implemented by the
        /// given function.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element in the
        /// array.  This function is called with three arguments: the value of the element, the
        /// index of the element, and the array that is being operated on.  The function should
        /// return <c>true</c> or <c>false</c>. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> The first element that results in the callback returning <c>true</c>. </returns>
        [JSInternalFunction(Name = "find", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object Find(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "find");
            context = context ?? Undefined.Value;
            for (double k = 0; k < length; k++)
            {
                object element = GetElement(thisObj, k);
                if (TypeConverter.ToBoolean(callback.CallFromNative("find", context, element, IndexToValue(k), thisObj)))
                    return element;
            }
            return Undefined.Value;
        }

        /// <summary>
        /// Creates a new array with the elements from this array that pass the test implemented by
        /// the given function.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element in the
        /// array.  This function is called with three arguments: the value of the element, the
        /// index of the element, and the array that is being operated on.  The function should
        /// return <c>true</c> or <c>false</c>. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> A copy of this array but with only those elements which produce <c>true</c>
        /// when passed to the provided function. </returns>
        [JSInternalFunction(Name = "filter", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static ObjectInstance Filter(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "filter");
            context = context ?? Undefined.Value;
            var result = ArraySpeciesCreate(thisObj, 0);
            double to = 0;
            for (double k = 0; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null && TypeConverter.ToBoolean(callback.CallFromNative("filter", context, element, IndexToValue(k), thisObj)))
                    CreateDataPropertyOrThrow(result, to++, element);
            }
            return result;
        }

        /// <summary>
        /// Accumulates a single value by calling a user-defined function for each element.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element
        /// in the array.  This function is called with four arguments: the current accumulated
        /// value, the value of the element, the index of the element, and the array that is being
        /// operated on.  The return value for this function is the new accumulated value and is
        /// passed to the next invocation of the function. </param>
        /// <param name="initialValue"> The initial accumulated value.  Pass no value (rather than
        /// <c>undefined</c>) to use the first element of the array. </param>
        /// <returns> The accumulated value returned from the last invocation of the callback
        /// function. </returns>
        [JSInternalFunction(Name = "reduce", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object Reduce(ObjectInstance thisObj, object callbackFunction, params object[] initialValue)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "reduce");
            double k = 0;
            object accumulator;
            if (initialValue.Length > 0)
                accumulator = initialValue[0] ?? Undefined.Value;
            else
            {
                accumulator = null;
                for (; accumulator == null && k < length; k++)
                    accumulator = GetElementIfPresent(thisObj, k);
                if (accumulator == null)
                    throw new JavaScriptException(ErrorType.TypeError, "Reduce of empty array with no initial value.");
            }
            for (; k < length; k++)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null)
                    accumulator = callback.CallFromNative("reduce", Undefined.Value, accumulator, element, IndexToValue(k), thisObj);
            }
            return accumulator;
        }

        /// <summary>
        /// Accumulates a single value by calling a user-defined function for each element
        /// (starting with the last element in the array).
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element
        /// in the array.  This function is called with four arguments: the current accumulated
        /// value, the value of the element, the index of the element, and the array that is being
        /// operated on.  The return value for this function is the new accumulated value and is
        /// passed to the next invocation of the function. </param>
        /// <param name="initialValue"> The initial accumulated value.  Pass no value (rather than
        /// <c>undefined</c>) to use the last element of the array. </param>
        /// <returns> The accumulated value returned from the last invocation of the callback
        /// function. </returns>
        [JSInternalFunction(Name = "reduceRight", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object ReduceRight(ObjectInstance thisObj, object callbackFunction, params object[] initialValue)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "reduceRight");
            double k = length - 1;
            object accumulator;
            if (initialValue.Length > 0)
                accumulator = initialValue[0] ?? Undefined.Value;
            else
            {
                accumulator = null;
                for (; accumulator == null && k >= 0; k--)
                    accumulator = GetElementIfPresent(thisObj, k);
                if (accumulator == null)
                    throw new JavaScriptException(ErrorType.TypeError, "Reduce of empty array with no initial value.");
            }
            for (; k >= 0; k--)
            {
                object element = GetElementIfPresent(thisObj, k);
                if (element != null)
                    accumulator = callback.CallFromNative("reduceRight", Undefined.Value, accumulator, element, IndexToValue(k), thisObj);
            }
            return accumulator;
        }

        /// <summary>
        /// Copies the sequence of array elements within the array to the position starting at
        /// target. The copy is taken from the index positions of the second and third arguments
        /// start and end. The end argument is optional and defaults to the length of the array.
        /// This method has the same algorithm as Array.prototype.copyWithin.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="target"> Target start index position where to copy the elements to. </param>
        /// <param name="start"> Source start index position where to start copying elements from. </param>
        /// <param name="end"> Optional. Source end index position where to end copying elements from. </param>
        /// <returns> The array that is being operated on. </returns>
        [JSInternalFunction(Name = "copyWithin", Length = 2, Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject)]
        public static ObjectInstance CopyWithin(ObjectInstance thisObj, int target, int start, int end = int.MaxValue)
        {
            return new ArrayInstanceAdapter(thisObj).CopyWithin(target, start, end);
        }

        /// <summary>
        /// Fills all the elements of a typed array from a start index to an end index with a
        /// static value.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="value"> The value to fill the typed array with. </param>
        /// <param name="start"> Optional. Start index. Defaults to 0. </param>
        /// <param name="end"> Optional. End index (exclusive). Defaults to the length of the array. </param>
        /// <returns> The array that is being operated on. </returns>
        [JSInternalFunction(Name = "fill", Length = 1, Flags = JSFunctionFlags.HasThisObject | JSFunctionFlags.MutatesThisObject)]
        public static ObjectInstance Fill(ObjectInstance thisObj, object value, int start = 0, int end = int.MaxValue)
        {
            return new ArrayInstanceAdapter(thisObj).Fill(value, start, end);
        }

        /// <summary>
        /// Returns an index in the typed array, if an element in the typed array satisfies the
        /// provided testing function. Otherwise -1 is returned.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element in the
        /// array.  This function is called with three arguments: the value of the element, the
        /// index of the element, and the array that is being operated on.  The function should
        /// return <c>true</c> or <c>false</c>. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> The first element that results in the callback returning <c>true</c>. </returns>
        [JSInternalFunction(Name = "findIndex", Length = 1, Flags = JSFunctionFlags.HasThisObject)]
        public static double FindIndex(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "findIndex");
            context = context ?? Undefined.Value;
            for (double k = 0; k < length; k++)
            {
                object element = GetElement(thisObj, k);
                if (TypeConverter.ToBoolean(callback.CallFromNative("findIndex", context, element, IndexToValue(k), thisObj)))
                    return k;
            }
            return -1;
        }

        /// <summary>
        /// Returns a new array iterator object that contains the key/value pairs for each index in
        /// the array.
        /// </summary>
        /// <returns> An array iterator object that contains the key/value pairs for each index in
        /// the array. </returns>
        public ObjectInstance Entries()
        {
            return Entries(this);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the key/value pairs for each index in
        /// the array-like object.
        /// </summary>
        /// <param name="thisObj"> The array-like object. </param>
        [JSInternalFunction(Name = "entries", Flags = JSFunctionFlags.HasThisObject)]
        public static ObjectInstance Entries(ObjectInstance thisObj)
        {
            return new ArrayIterator(thisObj.Engine.ArrayIteratorPrototype, thisObj, ArrayIterator.Kind.KeyAndValue);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the keys for each index in the array.
        /// </summary>
        /// <returns> An array iterator object that contains the keys for each index in the array. </returns>
        public ObjectInstance Keys()
        {
            return Keys(this);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the keys for each index in the
        /// array-like object.
        /// </summary>
        /// <param name="thisObj"> The array-like object. </param>
        [JSInternalFunction(Name = "keys", Flags = JSFunctionFlags.HasThisObject)]
        public static ObjectInstance Keys(ObjectInstance thisObj)
        {
            return new ArrayIterator(thisObj.Engine.ArrayIteratorPrototype, thisObj, ArrayIterator.Kind.Key);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the values for each index in the
        /// array.
        /// </summary>
        /// <returns> An array iterator object that contains the values for each index in the
        /// array. </returns>
        public ObjectInstance Values()
        {
            return Values(this);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the values for each index in the
        /// array-like object.
        /// </summary>
        /// <param name="thisObj"> The array-like object. </param>
        [JSInternalFunction(Name = "values", Flags = JSFunctionFlags.HasThisObject)]
        public static ObjectInstance Values(ObjectInstance thisObj)
        {
            return new ArrayIterator(thisObj.Engine.ArrayIteratorPrototype, thisObj, ArrayIterator.Kind.Value);
        }

        /// <summary>
        /// Determines whether an array includes a certain value among its entries.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="searchElement"> The value to search for. </param>
        /// <param name="fromIndex"> The array index to start searching. </param>
        /// <returns> <c>true</c> given search element in the array, or <c>false</c> if the element
        /// wasn't found. </returns>
        [JSInternalFunction(Name = "includes", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static bool Includes(ObjectInstance thisObj, object searchElement, object fromIndex = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            if (length == 0)
                return false;
            double n = ToIntegerOrInfinity(fromIndex ?? Undefined.Value);
            if (double.IsPositiveInfinity(n))
                return false;
            double k = n >= 0 ? n : Math.Max(length + n, 0);
            for (; k < length; k++)
            {
                if (TypeComparer.SameValueZero(GetElement(thisObj, k), searchElement))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Returns the element at the given index.  A negative index counts back from the end of
        /// the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="index"> The index of the element. </param>
        /// <returns> The element, or <c>undefined</c> if the index is out of range. </returns>
        [JSInternalFunction(Name = "at", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object At(ObjectInstance thisObj, object index)
        {
            double length = GetLengthOfArrayLike(thisObj);
            double relativeIndex = ToIntegerOrInfinity(index);
            double k = relativeIndex >= 0 ? relativeIndex : length + relativeIndex;
            if (k < 0 || k >= length)
                return Undefined.Value;
            return GetElement(thisObj, k);
        }

        /// <summary>
        /// Returns the last element in the array that passes the test implemented by the given
        /// function.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element
        /// in the array, starting with the last element.  This function is called with three
        /// arguments: the value of the element, the index of the element, and the array that is
        /// being operated on. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> The last element that results in the callback returning <c>true</c>. </returns>
        [JSInternalFunction(Name = "findLast", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static object FindLast(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "findLast");
            context = context ?? Undefined.Value;
            for (double k = length - 1; k >= 0; k--)
            {
                object element = GetElement(thisObj, k);
                if (TypeConverter.ToBoolean(callback.CallFromNative("findLast", context, element, IndexToValue(k), thisObj)))
                    return element;
            }
            return Undefined.Value;
        }

        /// <summary>
        /// Returns the index of the last element in the array that passes the test implemented by
        /// the given function.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="callbackFunction"> A user-defined function that is called for each element
        /// in the array, starting with the last element.  This function is called with three
        /// arguments: the value of the element, the index of the element, and the array that is
        /// being operated on. </param>
        /// <param name="context"> The value of <c>this</c> in the context of the callback function. </param>
        /// <returns> The index of the last element that results in the callback returning
        /// <c>true</c>, or <c>-1</c>. </returns>
        [JSInternalFunction(Name = "findLastIndex", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static double FindLastIndex(ObjectInstance thisObj, object callbackFunction, object context = null)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var callback = GetCallback(callbackFunction, "findLastIndex");
            context = context ?? Undefined.Value;
            for (double k = length - 1; k >= 0; k--)
            {
                object element = GetElement(thisObj, k);
                if (TypeConverter.ToBoolean(callback.CallFromNative("findLastIndex", context, element, IndexToValue(k), thisObj)))
                    return k;
            }
            return -1;
        }

        /// <summary>
        /// Returns a new array with the elements of this array in reverse order.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> A new array. </returns>
        [JSInternalFunction(Name = "toReversed", Flags = JSFunctionFlags.HasThisObject)]
        public static ArrayInstance ToReversed(ObjectInstance thisObj)
        {
            double length = GetLengthOfArrayLike(thisObj);
            var result = ArrayCreate(thisObj.Engine, length);
            for (double k = 0; k < length; k++)
                result.StoreElement((uint)k, GetElement(thisObj, length - k - 1));
            return result;
        }

        /// <summary>
        /// Returns a new array with the elements of this array in sorted order.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="comparisonFunction"> A function which determines the order of the
        /// elements, or <c>undefined</c> to sort by string value. </param>
        /// <returns> A new array. </returns>
        [JSInternalFunction(Name = "toSorted", Flags = JSFunctionFlags.HasThisObject, Length = 1)]
        public static ArrayInstance ToSorted(ObjectInstance thisObj, object comparisonFunction = null)
        {
            var comparer = GetComparisonFunction(comparisonFunction, "toSorted");
            double length = GetLengthOfArrayLike(thisObj);
            var result = ArrayCreate(thisObj.Engine, length);

            // Holes are read as undefined.
            var items = new List<object>();
            int undefinedCount = 0;
            for (double k = 0; k < length; k++)
            {
                object element = GetElement(thisObj, k);
                if (element == Undefined.Value)
                    undefinedCount++;
                else
                    items.Add(element);
            }
            uint index = 0;
            foreach (var item in MergeSort(items, GetSortComparison(comparer)))
                result.StoreElement(index++, item);
            for (int i = 0; i < undefinedCount; i++)
                result.StoreElement(index++, Undefined.Value);
            return result;
        }

        /// <summary>
        /// Returns a new array with some elements removed and/or replaced at a given index.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="arguments"> The start index, the number of elements to remove and the
        /// elements to insert. </param>
        /// <returns> A new array. </returns>
        [JSInternalFunction(Name = "toSpliced", Flags = JSFunctionFlags.HasThisObject, Length = 2)]
        public static ArrayInstance ToSpliced(ObjectInstance thisObj, params object[] arguments)
        {
            double length = GetLengthOfArrayLike(thisObj);
            double relativeStart = ToIntegerOrInfinity(arguments.Length > 0 ? arguments[0] : Undefined.Value);
            double actualStart = relativeStart < 0 ? Math.Max(length + relativeStart, 0) : Math.Min(relativeStart, length);
            int insertCount = Math.Max(arguments.Length - 2, 0);
            double skipCount;
            if (arguments.Length == 0)
                skipCount = 0;
            else if (arguments.Length == 1)
                skipCount = length - actualStart;
            else
                skipCount = Math.Min(Math.Max(ToIntegerOrInfinity(arguments[1]), 0), length - actualStart);
            double newLength = length + insertCount - skipCount;
            if (newLength > MaxArrayLikeLength)
                throw new JavaScriptException(ErrorType.TypeError, "The new array would be too long.");
            var result = ArrayCreate(thisObj.Engine, newLength);
            uint i = 0;
            double r = actualStart + skipCount;
            for (; i < actualStart; i++)
                result.StoreElement(i, GetElement(thisObj, i));
            for (int j = 0; j < insertCount; j++)
                result.StoreElement(i++, arguments[j + 2] ?? Undefined.Value);
            for (; i < newLength; i++, r++)
                result.StoreElement(i, GetElement(thisObj, r));
            return result;
        }

        /// <summary>
        /// Returns a new array with the element at the given index replaced with the given value.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="index"> The index of the element to replace.  A negative index counts
        /// back from the end of the array. </param>
        /// <param name="value"> The new value. </param>
        /// <returns> A new array. </returns>
        [JSInternalFunction(Name = "with", Flags = JSFunctionFlags.HasThisObject)]
        public static ArrayInstance With(ObjectInstance thisObj, object index, object value)
        {
            double length = GetLengthOfArrayLike(thisObj);
            double relativeIndex = ToIntegerOrInfinity(index);
            double actualIndex = relativeIndex >= 0 ? relativeIndex : length + relativeIndex;
            if (actualIndex >= length || actualIndex < 0)
                throw new JavaScriptException(ErrorType.RangeError, "Invalid index.");
            var result = ArrayCreate(thisObj.Engine, length);
            for (double k = 0; k < length; k++)
                result.StoreElement((uint)k, k == actualIndex ? value ?? Undefined.Value : GetElement(thisObj, k));
            return result;
        }



        //     PRIVATE IMPLEMENTATION METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the number of items in the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <returns> The number of items in the array. </returns>
        internal static uint GetLength(ObjectInstance thisObj)
        {
            if (thisObj is ArrayInstance)
                return ((ArrayInstance)thisObj).length;
            return TypeConverter.ToUint32(thisObj["length"]);
        }

        /// <summary>
        /// The largest length of an array-like object (2^53 - 1).
        /// </summary>
        private const double MaxArrayLikeLength = 9007199254740991;

        /// <summary>
        /// Implements the LengthOfArrayLike abstract operation.
        /// </summary>
        /// <param name="obj"> The array-like object. </param>
        /// <returns> The value of the length property, converted with ToLength. </returns>
        internal static double GetLengthOfArrayLike(ObjectInstance obj)
        {
            if (obj is ArrayInstance array)
                return array.length;
            return ToLength(obj["length"]);
        }

        /// <summary>
        /// Implements the ToLength abstract operation.
        /// </summary>
        /// <param name="value"> The value to convert. </param>
        /// <returns> An integer between 0 and 2^53 - 1. </returns>
        internal static double ToLength(object value)
        {
            double length = ToIntegerOrInfinity(value);
            if (length <= 0)
                return 0;
            return Math.Min(length, MaxArrayLikeLength);
        }

        /// <summary>
        /// Implements the ToIntegerOrInfinity abstract operation.
        /// </summary>
        /// <param name="value"> The value to convert. </param>
        /// <returns> The value truncated towards zero; <c>NaN</c> and <c>-0</c> become <c>+0</c>. </returns>
        internal static double ToIntegerOrInfinity(object value)
        {
            double number = TypeConverter.ToNumber(value);
            if (double.IsNaN(number))
                return 0;
            return Math.Truncate(number) + 0.0;
        }

        /// <summary>
        /// Converts an array index to the value passed to a callback function.
        /// </summary>
        /// <param name="index"> The array index. </param>
        /// <returns> The index as a boxed integer, if it fits, or a boxed double. </returns>
        internal static object IndexToValue(double index)
        {
            if (index <= int.MaxValue)
                return (int)index;
            return index;
        }

        /// <summary>
        /// Converts an array index to a property key.
        /// </summary>
        /// <param name="index"> The array index. </param>
        /// <returns> The property key. </returns>
        private static string IndexToKey(double index)
        {
            return TypeConverter.ToString(index);
        }

        /// <summary>
        /// Checks that the given value is callable.
        /// </summary>
        /// <param name="callbackFunction"> The value to check. </param>
        /// <param name="methodName"> The name of the method, for the error message. </param>
        /// <returns> The callback function. </returns>
        internal static FunctionInstance GetCallback(object callbackFunction, string methodName)
        {
            if (callbackFunction is FunctionInstance function)
                return function;
            throw new JavaScriptException(ErrorType.TypeError, $"The callback passed to Array.prototype.{methodName} is not a function.");
        }

        /// <summary>
        /// Gets the value of the element with the given index if the element exists (the
        /// HasProperty and Get steps of the array iteration methods).
        /// </summary>
        /// <param name="obj"> The array-like object. </param>
        /// <param name="index"> The array index. </param>
        /// <returns> The value of the element, or <c>null</c> if the element does not exist in the
        /// object or its prototype chain. </returns>
        private static object GetElementIfPresent(ObjectInstance obj, double index)
        {
            if (obj is ArrayInstance array && index < uint.MaxValue)
            {
                // Combining the two steps is not observable for an own element.  Holes take the
                // slow path, as the prototype chain may contain a proxy.
                uint i = (uint)index;
                if (!array.hasSpecialElements && array.dense != null && i < array.length)
                {
                    object value = array.dense[i];
                    if (value != null)
                        return value;
                }
                else if (array.GetElementValue(i) != null)
                    return array.GetPropertyValue(i);
            }
            string key = IndexToKey(index);
            if (!obj.HasProperty(key))
                return null;
            return obj.GetPropertyValue(key) ?? Undefined.Value;
        }

        /// <summary>
        /// Gets the value of the element with the given index.
        /// </summary>
        /// <param name="obj"> The array-like object. </param>
        /// <param name="index"> The array index. </param>
        /// <returns> The value of the element, or <c>undefined</c> if the element does not exist. </returns>
        internal static object GetElement(ObjectInstance obj, double index)
        {
            object value = obj is ArrayInstance && index < uint.MaxValue ? obj.GetPropertyValue((uint)index) : obj.GetPropertyValue(IndexToKey(index));
            return value ?? Undefined.Value;
        }

        /// <summary>
        /// Implements the CreateDataPropertyOrThrow abstract operation for an array index.
        /// </summary>
        /// <param name="obj"> The object to define the property on. </param>
        /// <param name="index"> The array index. </param>
        /// <param name="value"> The value of the new property. </param>
        internal static void CreateDataPropertyOrThrow(ObjectInstance obj, double index, object value)
        {
            if (obj is ArrayInstance array && !array.hasSpecialElements && index < uint.MaxValue && array.IsExtensible)
            {
                // No element has special attributes, so redefining any element always succeeds.
                array.StoreElement((uint)index, value ?? Undefined.Value);
                return;
            }
            obj.DefineProperty(IndexToKey(index), new PropertyDescriptor(value ?? Undefined.Value, PropertyAttributes.FullAccess), throwOnError: true);
        }

        /// <summary>
        /// Implements the ArraySpeciesCreate abstract operation.
        /// </summary>
        /// <param name="original"> The object the new array is derived from. </param>
        /// <param name="length"> The length of the new array. </param>
        /// <returns> A new array, or an object created by the species constructor. </returns>
        internal static ObjectInstance ArraySpeciesCreate(ObjectInstance original, double length)
        {
            var engine = original.Engine;
            if (!ArrayConstructor.IsArray(original))
                return ArrayCreate(engine, length);
            object constructor = original["constructor"];
            if (constructor is ObjectInstance constructorObject)
            {
                constructor = constructorObject[Symbol.Species];
                if (constructor == Null.Value)
                    constructor = Undefined.Value;
            }
            if (constructor == null || constructor == Undefined.Value)
                return ArrayCreate(engine, length);
            if (!(constructor is FunctionInstance constructorFunction) || !constructorFunction.IsConstructor)
                throw new JavaScriptException(ErrorType.TypeError, "object.constructor[Symbol.species] is not a constructor.");
            if (constructorFunction == engine.Array)
                return ArrayCreate(engine, length);
            return constructorFunction.ConstructLateBound(constructorFunction, length);
        }

        /// <summary>
        /// Implements the ArrayCreate abstract operation.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="length"> The length of the new array. </param>
        /// <returns> A new array with the given length. </returns>
        internal static ArrayInstance ArrayCreate(ScriptEngine engine, double length)
        {
            if (length > uint.MaxValue)
                throw new JavaScriptException(ErrorType.RangeError, "Invalid array length.");
            uint arrayLength = (uint)length;
            return new ArrayInstance(engine.Array.InstancePrototype, arrayLength, arrayLength);
        }

        /// <summary>
        /// Indicates whether the array methods can operate on this array directly: no element
        /// has an accessor or special attributes, the length is writable, the array is
        /// extensible and no prototype has elements (which holes would expose).
        /// </summary>
        private bool CanUseFastPath
        {
            get { return this.CanModifyDirectly && PrototypeChainHasNoElements(this.Prototype); }
        }

        /// <summary>
        /// Indicates whether the elements and length of this array can be changed directly: no
        /// element has an accessor or special attributes, the length is writable and the array
        /// is extensible. Used by the C# helpers that append to arrays (for example while
        /// building a new array), which define elements rather than assign them.
        /// </summary>
        private bool CanModifyDirectly
        {
            get { return !this.hasSpecialElements && this.lengthWritable && this.IsExtensible; }
        }

        /// <summary>
        /// Indicates whether the array has at least one element (holes do not count).
        /// </summary>
        private bool HasElements()
        {
            if (this.dense != null)
            {
                for (uint i = 0; i < this.length; i++)
                    if (this.dense[i] != null)
                        return true;
                return false;
            }
            foreach (var range in this.sparse.Ranges)
                for (int i = 0; i < range.Length; i++)
                    if (range.Array[i] != null)
                        return true;
            return false;
        }

        /// <summary>
        /// Indicates whether no object in the given prototype chain has an array index property.
        /// Returns <c>false</c> for objects that cannot be checked cheaply.
        /// </summary>
        private static bool PrototypeChainHasNoElements(ObjectInstance prototype)
        {
            for (var obj = prototype; obj != null; obj = obj.Prototype)
            {
                if (obj is ArrayInstance array)
                {
                    // Deleting elements does not shrink the length, so look for actual elements.
                    if (array.length != 0 && array.HasElements())
                        return false;
                }
                else if (obj.GetType() != typeof(ObjectInstance) || obj.HasArrayIndexNamedProperty)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Converts a relative index argument (negative values count from the end) to an index
        /// between 0 and the given length.
        /// </summary>
        private static double RelativeIndex(object value, double length)
        {
            double relative = ToIntegerOrInfinity(value);
            if (relative < 0)
                return Math.Max(length + relative, 0);
            return Math.Min(relative, length);
        }

        /// <summary>
        /// Copies the element at one index to another, or deletes the target if the source does
        /// not exist (a step of shift, unshift and splice).
        /// </summary>
        private static void MoveElement(ObjectInstance obj, double from, double to)
        {
            object value = GetElementIfPresent(obj, from);
            if (value != null)
                SetElementOrThrow(obj, to, value);
            else
                DeleteElementOrThrow(obj, to);
        }

        /// <summary>
        /// Implements DeletePropertyOrThrow for an array index.
        /// </summary>
        private static void DeleteElementOrThrow(ObjectInstance obj, double index)
        {
            if (obj is ArrayInstance && index < uint.MaxValue)
                obj.Delete((uint)index, throwOnError: true);
            else
                obj.Delete(IndexToKey(index), throwOnError: true);
        }

        /// <summary>
        /// Sets the length property of an array-like object, throwing if that fails.
        /// </summary>
        private static void SetLengthOrThrow(ObjectInstance obj, double length)
        {
            if (obj is ArrayInstance array)
            {
                if (length > uint.MaxValue)
                    throw new JavaScriptException(ErrorType.RangeError, "Invalid array length.");
                array.TrySetLength((uint)length, throwOnError: true);
            }
            else
                obj.SetPropertyValue("length", length, obj, throwOnError: true);
        }

        /// <summary>
        /// Sets the number of items in the array.
        /// </summary>
        /// <param name="thisObj"> The array that is being operated on. </param>
        /// <param name="value"> The new value of the length property. </param>
        private static void SetLength(ObjectInstance thisObj, uint value)
        {
            if (thisObj is ArrayInstance array)
                array.TrySetLength(value, throwOnError: true);
            else
                thisObj.SetPropertyValue("length", (double)value, thisObj, throwOnError: true);
        }

        /// <summary>
        /// Enlarges the size of the dense array.
        /// </summary>
        /// <param name="newCapacity"> The new capacity of the array. </param>
        /// <param name="length"> The valid number of items in the array. </param>
        private void ResizeDenseArray(uint newCapacity, uint length)
        {
            if (newCapacity < length)
                throw new InvalidOperationException("Cannot resize smaller than the length property.");
            var resizedArray = new object[(int)newCapacity];
            Array.Copy(this.dense, resizedArray, (int)length);
            this.dense = resizedArray;
        }

        /// <summary>
        /// Implements FlattenIntoArray: appends the elements of the source to the target,
        /// flattening arrays up to the given depth.
        /// </summary>
        /// <param name="target"> The object to append to. </param>
        /// <param name="source"> The array-like object whose elements are appended. </param>
        /// <param name="sourceLength"> The length of the source. </param>
        /// <param name="start"> The index in the target of the first element to append. </param>
        /// <param name="depth"> The depth to flatten to (can be infinity). </param>
        /// <param name="mapper"> A function that maps each element (flatMap), or <c>null</c>. </param>
        /// <param name="thisArg"> The this value of the mapper. </param>
        /// <returns> The index in the target after the last appended element. </returns>
        private static double FlattenIntoArray(ObjectInstance target, ObjectInstance source, double sourceLength, double start,
            double depth, FunctionInstance mapper, object thisArg)
        {
            double targetIndex = start;
            for (double sourceIndex = 0; sourceIndex < sourceLength; sourceIndex++)
            {
                // Missing elements are skipped.
                var key = IndexToKey(sourceIndex);
                if (!source.HasProperty(key))
                    continue;
                object element = source.GetPropertyValue(key) ?? Undefined.Value;
                if (mapper != null)
                    element = mapper.Call(thisArg, element, sourceIndex, source);

                // Arrays are flattened up to the given depth.
                if (depth > 0 && ArrayConstructor.IsArray(element))
                {
                    var elementObject = (ObjectInstance)element;
                    targetIndex = FlattenIntoArray(target, elementObject, GetLengthOfArrayLike(elementObject), targetIndex,
                        double.IsPositiveInfinity(depth) ? depth : depth - 1, null, null);
                }
                else
                {
                    if (targetIndex >= 9007199254740991)
                        throw new JavaScriptException(ErrorType.TypeError, "The array is too long.");
                    CreateDataPropertyOrThrow(target, targetIndex, element);
                    targetIndex++;
                }
            }
            return targetIndex;
        }

        /// <summary>
        /// Indicates whether the given object should be concatenated as if it was an array.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="o"> The value to check. </param>
        /// <returns> <c>true</c> if the value should be concatenated as if it was an array,
        /// <c>false</c> otherwise. </returns>
        private static bool IsConcatSpreadable(ScriptEngine engine, object o)
        {
            if (o is ObjectInstance objectInstance)
            {
                var result = objectInstance[Symbol.IsConcatSpreadable];
                if (result != Undefined.Value)
                    return TypeConverter.ToBoolean(result);
                return objectInstance is ArrayInstance;
            }
            else
                return false;
        }

        /// <summary>
        /// Enumerates the list of array-like properties (with numeric names).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="obj"> The object to enumerate properties of. </param>
        /// <param name="length"> The value of the length property. No indices are returned that
        /// are higher or equal to this value. </param>
        /// <returns> Enumerates the list of array-like properties (with numeric names). </returns>
        private static IEnumerable<KeyValuePair<uint, object>> EnumerateArrayLikeValues(ScriptEngine engine, ObjectInstance obj, uint length)
        {
            foreach (var property in TypeConverter.ToObject(engine, obj).Properties)
                if (property.Key is string key)
                {
                    uint arrayIndex = ArrayInstance.ParseArrayIndex(key);
                    if (arrayIndex != uint.MaxValue && arrayIndex < length)
                        yield return new KeyValuePair<uint, object>(arrayIndex, property.Value);
                }
        }
    }
}
