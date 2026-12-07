using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents either a named data property, or a named accessor property.
    /// </summary>
    public struct PropertyDescriptor
    {
        private PropertyAttributes attributes;
        private object value;

        // The fields that were absent from the object a descriptor was created from (see
        // FromObject); zero for every other descriptor, which has all its fields.
        private AbsentFields absentFields;

        [Flags]
        private enum AbsentFields : byte
        {
            Value = 1,
            Writable = 2,
            Get = 4,
            Set = 8,
            Enumerable = 16,
            Configurable = 32,
        }

        /// <summary>
        /// Creates a new PropertyDescriptor instance.
        /// </summary>
        /// <param name="value"> The initial value for the property. </param>
        /// <param name="attributes"> The property attributes. </param>
        public PropertyDescriptor(object value, PropertyAttributes attributes)
        {
            this.attributes = attributes;
            this.value = value;

            // If the property is an accessor property, the state of the writable flag is dependant
            // whether the setter function exists. 
            if (this.value is PropertyAccessorValue)
            {
                this.attributes |= PropertyAttributes.IsAccessorProperty;
                if (this.Setter != null)
                    this.attributes |= PropertyAttributes.Writable;
                else
                    this.attributes &= ~PropertyAttributes.Writable;
            }
        }

        /// <summary>
        /// Creates a new PropertyDescriptor instance with a getter function and, optionally, a
        /// setter function.
        /// </summary>
        /// <param name="getter"> The function to call to retrieve the property value. </param>
        /// <param name="setter"> The function to call to set the property value. </param>
        /// <param name="attributes"> The property attributes (whether the property is writable or
        /// not is implied by whether there is a setter function). </param>
        public PropertyDescriptor(FunctionInstance getter, FunctionInstance setter, PropertyAttributes attributes)
            : this(new PropertyAccessorValue(getter, setter), attributes)
        {
        }

        /// <summary>
        /// Indicates that a property doesn't exist.
        /// </summary>
        internal static readonly PropertyDescriptor Missing = new PropertyDescriptor(null, PropertyAttributes.Sealed);

        /// <summary>
        /// Used to indicate that a property whose value is undefined, and is not writable,
        /// enumerable or configurable.
        /// </summary>
        internal static readonly PropertyDescriptor Undefined = new PropertyDescriptor(Jurassic.Undefined.Value, PropertyAttributes.Sealed);

        /// <summary>
        /// Gets a value that indicates whether the property exists.
        /// </summary>
        public bool Exists
        {
            get { return this.value != null; }
        }

        /// <summary>
        /// Gets the property attributes.  These attributes describe how the property can
        /// be modified.
        /// </summary>
        public PropertyAttributes Attributes
        {
            get { return this.attributes; }
        }

        /// <summary>
        /// Gets a boolean value indicating whether the property value can be set.
        /// </summary>
        public bool IsWritable
        {
            get { return (this.Attributes & PropertyAttributes.Writable) != 0; }
        }

        /// <summary>
        /// Gets a boolean value indicating whether the property value will be included during an
        /// enumeration.
        /// </summary>
        public bool IsEnumerable
        {
            get { return (this.Attributes & PropertyAttributes.Enumerable) != 0; }
        }

        /// <summary>
        /// Gets a boolean value indicating whether the property can be deleted.
        /// </summary>
        public bool IsConfigurable
        {
            get { return (this.Attributes & PropertyAttributes.Configurable) != 0; }
        }

        /// <summary>
        /// Indicates whether the descriptor specifies the writable attribute (a descriptor
        /// created by <see cref="FromObject"/> only specifies the fields of the object).
        /// </summary>
        internal bool HasWritable
        {
            get { return (this.absentFields & AbsentFields.Writable) == 0; }
        }

        /// <summary>
        /// Indicates whether the descriptor specifies the configurable attribute (a descriptor
        /// created by <see cref="FromObject"/> only specifies the fields of the object).
        /// </summary>
        internal bool HasConfigurable
        {
            get { return (this.absentFields & AbsentFields.Configurable) == 0; }
        }

        /// <summary>
        /// Gets a value that indicates whether the descriptor has an enumerable field.
        /// </summary>
        internal bool HasEnumerable
        {
            get { return (this.absentFields & AbsentFields.Enumerable) == 0; }
        }

        /// <summary>
        /// Gets a value that indicates whether the descriptor has a value field.
        /// </summary>
        internal bool HasValue
        {
            get { return (this.absentFields & AbsentFields.Value) == 0 && !this.IsAccessor; }
        }

        /// <summary>
        /// Creates the descriptor that SetIntegrityLevel passes to [[DefineOwnProperty]]:
        /// <c>{ configurable: false }</c>, or <c>{ configurable: false, writable: false }</c>.
        /// </summary>
        /// <param name="nonWritable"> <c>true</c> to include <c>writable: false</c>. </param>
        /// <returns> A descriptor that only specifies those fields. </returns>
        internal static PropertyDescriptor CreateIntegrityDescriptor(bool nonWritable)
        {
            var result = new PropertyDescriptor(Jurassic.Undefined.Value, PropertyAttributes.Sealed);
            result.absentFields = AbsentFields.Value | AbsentFields.Get | AbsentFields.Set | AbsentFields.Enumerable;
            if (!nonWritable)
                result.absentFields |= AbsentFields.Writable;
            return result;
        }

        /// <summary>
        /// Returns a descriptor that specifies all its fields: the fields this descriptor does
        /// not specify are taken from the current property, or have their default values if
        /// there is no property (as ValidateAndApplyPropertyDescriptor applies a partial
        /// descriptor).
        /// </summary>
        /// <param name="current"> The current property, or <see cref="Missing"/>. </param>
        /// <returns> A descriptor that specifies all its fields. </returns>
        internal PropertyDescriptor MergeWith(PropertyDescriptor current)
        {
            if (this.absentFields == 0 || !current.Exists)
                return Complete();

            bool isGeneric = (this.absentFields & (AbsentFields.Value | AbsentFields.Writable | AbsentFields.Get | AbsentFields.Set)) ==
                (AbsentFields.Value | AbsentFields.Writable | AbsentFields.Get | AbsentFields.Set);
            var attributes = PropertyAttributes.Sealed;
            if ((this.absentFields & AbsentFields.Enumerable) == 0 ? this.IsEnumerable : current.IsEnumerable)
                attributes |= PropertyAttributes.Enumerable;
            if ((this.absentFields & AbsentFields.Configurable) == 0 ? this.IsConfigurable : current.IsConfigurable)
                attributes |= PropertyAttributes.Configurable;

            object value;
            if (isGeneric)
            {
                // The kind of the property does not change.
                value = current.Value;
                if (!current.IsAccessor && current.IsWritable)
                    attributes |= PropertyAttributes.Writable;
            }
            else if (this.IsAccessor)
            {
                // The getter and setter that are not specified are kept, unless the property
                // was a data property.
                var getter = (this.absentFields & AbsentFields.Get) == 0 ? this.Getter : (current.IsAccessor ? current.Getter : null);
                var setter = (this.absentFields & AbsentFields.Set) == 0 ? this.Setter : (current.IsAccessor ? current.Setter : null);
                value = new PropertyAccessorValue(getter, setter);
            }
            else
            {
                // The value and writable attribute that are not specified are kept, unless the
                // property was an accessor property.
                value = (this.absentFields & AbsentFields.Value) == 0 ? this.value : (current.IsAccessor ? Jurassic.Undefined.Value : current.Value);
                if ((this.absentFields & AbsentFields.Writable) == 0 ? this.IsWritable : (!current.IsAccessor && current.IsWritable))
                    attributes |= PropertyAttributes.Writable;
            }
            return new PropertyDescriptor(value, attributes);
        }

        /// <summary>
        /// Returns a copy of this descriptor that specifies all its fields
        /// (CompletePropertyDescriptor).
        /// </summary>
        internal PropertyDescriptor Complete()
        {
            var result = this;
            result.absentFields = 0;
            return result;
        }

        /// <summary>
        /// Gets the raw property value.  Does not call the get accessor, even if one is present.
        /// </summary>
        public object Value
        {
            get { return this.value; }
        }

        /// <summary>
        /// Returns a string representing the current object.
        /// </summary>
        /// <returns> A string representing the current object. </returns>
        public override string ToString()
        {
            if (this.Value == null)
                return "null";
            return this.Value.ToString();
        }



        //     GET AND SET ACCESSORS
        //_________________________________________________________________________________________



        /// <summary>
        /// Gets a value that indicates whether the value is computed using accessor functions.
        /// </summary>
        public bool IsAccessor
        {
            get { return this.value is PropertyAccessorValue; }
        }

        /// <summary>
        /// Gets the function that is called when the property value is retrieved, assuming this
        /// property value is computed using accessor functions.  Returns <c>null</c> if the
        /// property is not a accessor property.
        /// </summary>
        public FunctionInstance Getter
        {
            get
            {
                var accessor = this.value as PropertyAccessorValue;
                if (accessor == null)
                    return null;
                return accessor.Getter;
            }
        }

        /// <summary>
        /// Gets the function that is called when the property value is modified, assuming this
        /// property value is computed using accessor functions.  Returns <c>null</c> if the
        /// property is not a accessor property.
        /// </summary>
        public FunctionInstance Setter
        {
            get
            {
                var accessor = this.value as PropertyAccessorValue;
                if (accessor == null)
                    return null;
                return accessor.Setter;
            }
        }



        //     OBJECT SERIALIZATION AND DESERIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a property descriptor from an object containing any of the following
        /// properties: configurable, writable, enumerable, value, get, set.
        /// </summary>
        /// <param name="obj"> The object to get the property values from. </param>
        /// <param name="defaults"> The values to use if the relevant value is not specified. </param>
        /// <returns> A PropertyDescriptor that corresponds to the object. </returns>
        public static PropertyDescriptor FromObject(ObjectInstance obj, PropertyDescriptor defaults)
        {
            if (obj == null)
                return Missing;

            // If the descriptor changes the kind of the property (data or accessor), the
            // attributes that are not shared by both kinds take their default values.
            bool hasDataField = obj.HasProperty("value") || obj.HasProperty("writable");
            bool hasAccessorField = obj.HasProperty("get") || obj.HasProperty("set");
            if (defaults.Exists && defaults.IsAccessor && hasDataField && !hasAccessorField)
                defaults = new PropertyDescriptor(Jurassic.Undefined.Value, defaults.Attributes & ~(PropertyAttributes.Writable | PropertyAttributes.IsAccessorProperty));
            else if (defaults.Exists && !defaults.IsAccessor && hasAccessorField)
                defaults = new PropertyDescriptor(new PropertyAccessorValue(null, null), defaults.Attributes & ~PropertyAttributes.Writable);

            // Read configurable attribute.
            bool configurable = defaults.IsConfigurable;
            if (obj.HasProperty("configurable"))
                configurable = TypeConverter.ToBoolean(obj["configurable"]);

            // Read writable attribute.
            bool writable = defaults.IsWritable;
            if (obj.HasProperty("writable"))
                writable = TypeConverter.ToBoolean(obj["writable"]);

            // Read enumerable attribute.
            bool enumerable = defaults.IsEnumerable;
            if (obj.HasProperty("enumerable"))
                enumerable = TypeConverter.ToBoolean(obj["enumerable"]);

            // Read property value.
            object value = defaults.Value;
            if (obj.HasProperty("value"))
                value = obj["value"];

            // The descriptor is an accessor if get or set is present.
            bool isAccessor = false;

            // Read get accessor.
            FunctionInstance getter = defaults.Getter;
            if (obj.HasProperty("get"))
            {
                if (obj.HasProperty("value"))
                    throw new JavaScriptException(ErrorType.TypeError, "Property descriptors cannot have both 'get' and 'value' set");
                if (obj.HasProperty("writable"))
                    throw new JavaScriptException(ErrorType.TypeError, "Property descriptors with 'get' or 'set' defined must not have 'writable' set");
                if (obj["get"] is FunctionInstance)
                    getter = (FunctionInstance)obj["get"];
                else if (TypeUtilities.IsUndefined(obj["get"]) == true)
                    getter = null;
                else
                    throw new JavaScriptException(ErrorType.TypeError, "Property descriptor 'get' must be a function");
                isAccessor = true;
            }

            // Read set accessor.
            FunctionInstance setter = defaults.Setter;
            if (obj.HasProperty("set"))
            {
                if (obj.HasProperty("value"))
                    throw new JavaScriptException(ErrorType.TypeError, "Property descriptors cannot have both 'set' and 'value' set");
                if (obj.HasProperty("writable"))
                    throw new JavaScriptException(ErrorType.TypeError, "Property descriptors with 'get' or 'set' defined must not have 'writable' set");
                if (obj["set"] is FunctionInstance)
                    setter = (FunctionInstance)obj["set"];
                else if (TypeUtilities.IsUndefined(obj["set"]) == true)
                    setter = null;
                else
                    throw new JavaScriptException(ErrorType.TypeError, "Property descriptor 'set' must be a function");
                isAccessor = true;
            }

            // Build up the attributes enum.
            PropertyAttributes attributes = PropertyAttributes.Sealed;
            if (configurable == true)
                attributes |= PropertyAttributes.Configurable;
            if (writable == true)
                attributes |= PropertyAttributes.Writable;
            if (enumerable == true)
                attributes |= PropertyAttributes.Enumerable;

            // Either a value or an accessor is possible.
            object descriptorValue = value;
            if (isAccessor == true)
                descriptorValue = new PropertyAccessorValue(getter, setter);

            // Create the new property descriptor, recording which fields the object specified.
            var result = new PropertyDescriptor(descriptorValue, attributes);
            if (!obj.HasProperty("value"))
                result.absentFields |= AbsentFields.Value;
            if (!obj.HasProperty("writable"))
                result.absentFields |= AbsentFields.Writable;
            if (!obj.HasProperty("get"))
                result.absentFields |= AbsentFields.Get;
            if (!obj.HasProperty("set"))
                result.absentFields |= AbsentFields.Set;
            if (!obj.HasProperty("enumerable"))
                result.absentFields |= AbsentFields.Enumerable;
            if (!obj.HasProperty("configurable"))
                result.absentFields |= AbsentFields.Configurable;
            return result;
        }

        /// <summary>
        /// Populates an object with the following properties: configurable, writable, enumerable,
        /// value, get, set.
        /// </summary>
        /// <param name="engine"> The script engine used to create a new object. </param>
        /// <returns> An object with the information in this property descriptor set as individual
        /// properties. </returns>
        public ObjectInstance ToObject(ScriptEngine engine)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            var result = engine.Object.Construct();
            if (this.IsAccessor == false)
            {
                if ((this.absentFields & AbsentFields.Value) == 0)
                    result["value"] = this.Value;
                if ((this.absentFields & AbsentFields.Writable) == 0)
                    result["writable"] = this.IsWritable;
            }
            else
            {
                if ((this.absentFields & AbsentFields.Get) == 0)
                    result["get"] = this.Getter;
                if ((this.absentFields & AbsentFields.Set) == 0)
                    result["set"] = this.Setter;
            }
            if ((this.absentFields & AbsentFields.Enumerable) == 0)
                result["enumerable"] = this.IsEnumerable;
            if ((this.absentFields & AbsentFields.Configurable) == 0)
                result["configurable"] = this.IsConfigurable;
            return result;
        }



        //     HELPER FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Checks whether the given descriptor is compatible with the current descriptor.
        /// </summary>
        /// <param name="descriptor"> The new descriptor. </param>
        /// <param name="current"> The descriptor corresponding to the currently existing property. </param>
        /// <returns> <c>true</c> if the new descriptor is compatible with the old one; <c>false</c> otherwise. </returns>
        internal static bool IsCompatible(PropertyDescriptor descriptor, PropertyDescriptor current)
        {
            // If the current property is configurable, then allow the modification.
            if (current.IsConfigurable)
                return true;

            // The kind of a non-configurable property cannot change (a generic descriptor, with
            // neither value, writable, get nor set, keeps the kind).
            const AbsentFields valueFields = AbsentFields.Value | AbsentFields.Writable | AbsentFields.Get | AbsentFields.Set;
            bool isGeneric = (descriptor.absentFields & valueFields) == valueFields;
            if (!isGeneric && (descriptor.value is PropertyAccessorValue) != (current.value is PropertyAccessorValue))
                return false;

            // If both properties are accessors, then they must match exactly.
            if (descriptor.value is PropertyAccessorValue descriptorAccessor)
            {
                if (current.value is PropertyAccessorValue currentAccessor)
                {
                    return TypeComparer.SameValue(descriptorAccessor.Getter, currentAccessor.Getter) &&
                        TypeComparer.SameValue(descriptorAccessor.Setter, currentAccessor.Setter) &&
                        descriptor.Attributes == current.Attributes;
                }
                return false;
            }

            // If this is a data property, and writable is false, then the properties must match exactly.
            if (current.IsWritable == false)
            {
                return TypeComparer.SameValue(descriptor.Value, current.Value) &&
                        descriptor.Attributes == current.Attributes;
            }

            // Otherwise, if the data property is writable, then IsEnumerable and IsConfigurable must match.
            // Value changes are allowed, and making the property non-writable is also allowed.
            return !descriptor.IsConfigurable && descriptor.IsEnumerable == current.IsEnumerable;
        }
    }

}
