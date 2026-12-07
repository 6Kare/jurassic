using System;
using System.Collections.Generic;
using System.Linq;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents the built-in javascript Object object.
    /// </summary>
    public partial class ObjectConstructor : ClrStubFunction
    {
        
        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new Object object.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="instancePrototype"> The prototype for instances created by this function. </param>
        internal ObjectConstructor(ObjectInstance prototype, ObjectInstance instancePrototype)
            : base(prototype, __STUB__Construct, __STUB__Call)
        {
            // Initialize the constructor properties.
            var properties = GetDeclarativeProperties(Engine);
            InitializeConstructorProperties(properties, "Object", 1, instancePrototype);
            InitializeProperties(properties);
        }



        /// <summary>
        /// The constructor takes the prototype of the new object from new.target itself.
        /// </summary>
        internal override bool ConstructorUsesNewTarget
        {
            get { return true; }
        }



        //     JAVASCRIPT INTERNAL FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Implements new Object(value): a subclass gets a new object with the prototype of
        /// new.target, otherwise the value is converted to an object.
        /// </summary>
        /// <param name="newTarget"> The value of new.target. </param>
        /// <param name="value"> The value to convert. </param>
        [JSConstructorFunction]
        private ObjectInstance Construct(FunctionInstance newTarget, object value)
        {
            if (newTarget != this)
                return ObjectInstance.CreateRawObject(newTarget["prototype"] as ObjectInstance ?? this.InstancePrototype);
            return Construct(value);
        }

        /// <summary>
        /// Creates a new Object instance.
        /// </summary>
        public ObjectInstance Construct()
        {
            return ObjectInstance.CreateRawObject(this.InstancePrototype);
        }

        /// <summary>
        /// Converts the given argument to an object.
        /// </summary>
        /// <param name="obj"> The value to convert. </param>
        public ObjectInstance Construct(object obj)
        {
            if (obj == null || obj == Undefined.Value || obj == Null.Value)
                return this.Engine.Object.Construct();
            return TypeConverter.ToObject(this.Engine, obj);
        }

        /// <summary>
        /// Converts the given argument to an object.
        /// </summary>
        /// <param name="obj"> The value to convert. </param>
        [JSCallFunction]
        public ObjectInstance Call(object obj)
        {
            if (obj == null || obj == Undefined.Value || obj == Null.Value)
                return this.Construct();
            return TypeConverter.ToObject(this.Engine, obj);
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Retrieves the next object in the prototype chain for the given object.
        /// </summary>
        /// <param name="obj"> The object to retrieve the prototype from. </param>
        /// <returns> The next object in the prototype chain for the given object, or <c>null</c>
        /// if the object has no prototype chain. </returns>
        [JSInternalFunction(Name = "getPrototypeOf")]
        public static object GetPrototypeOf(ObjectInstance obj)
        {
            var result = obj.Prototype;
            if (result == null)
                return Null.Value;
            return result;
        }

        /// <summary>
        /// Sets the prototype of a specified object to another object or null.
        /// </summary>
        /// <param name="obj"> The object which is to have its prototype set. </param>
        /// <param name="prototype"> The object's new prototype (an object or <c>null</c>). </param>
        /// <returns> The specified object. </returns>
        public static ObjectInstance SetPrototypeOf(ObjectInstance obj, object prototype)
        {
            return (ObjectInstance)SetPrototypeOfJS(obj, prototype);
        }

        /// <summary>
        /// Sets the prototype of a specified object to another object or null.  A primitive
        /// value (other than undefined and null) is returned unchanged.
        /// </summary>
        /// <param name="obj"> The object which is to have its prototype set. </param>
        /// <param name="prototype"> The object's new prototype (an object or <c>null</c>). </param>
        /// <returns> The specified value. </returns>
        [JSInternalFunction(Name = "setPrototypeOf")]
        private static object SetPrototypeOfJS(object obj, object prototype)
        {
            if (obj == null || obj == Undefined.Value || obj == Null.Value)
                throw new JavaScriptException(ErrorType.TypeError, "Object.setPrototypeOf called on null or undefined.");

            // The prototype must be null or an object. Note that null in .NET is actually undefined in JS!
            var prototypeObj = prototype as ObjectInstance;
            if (prototypeObj == null && prototype != Null.Value)
                throw new JavaScriptException(ErrorType.TypeError, "Object prototype may only be an Object or null.");

            // Attempt to set the prototype.
            if (obj is ObjectInstance objectInstance)
                objectInstance.SetPrototype(prototypeObj, throwOnError: true);

            return obj;
        }

        /// <summary>
        /// Gets an object that contains details of the property with the given name.
        /// </summary>
        /// <param name="obj"> The object to retrieve property details for. </param>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> An object containing some of the following properties: configurable,
        /// writable, enumerable, value, get and set. </returns>
        [JSInternalFunction(Name = "getOwnPropertyDescriptor")]
        public static ObjectInstance GetOwnPropertyDescriptor(ObjectInstance obj, object key)
        {
            var descriptor = obj.GetOwnPropertyDescriptor(TypeConverter.ToPropertyKey(key));
            if (descriptor.Exists == false)
                return null;
            return descriptor.ToObject(obj.Engine);
        }

        /// <summary>
        /// Creates an array containing the names of all the named properties on the object (even
        /// the non-enumerable ones).
        /// </summary>
        /// <param name="obj"> The object to retrieve the property names for. </param>
        /// <returns> An array containing property names. </returns>
        [JSInternalFunction(Name = "getOwnPropertyNames")]
        public static ArrayInstance GetOwnPropertyNames(ObjectInstance obj)
        {
            // Indexes should be in numeric order.
            var indexes = new List<uint>();
            foreach (var key in obj.OwnKeys)
                if (key is string keyStr)
                {
                    uint arrayIndex = ArrayInstance.ParseArrayIndex(keyStr);
                    if (arrayIndex != uint.MaxValue)
                        indexes.Add(arrayIndex);
                }
            indexes.Sort();

            var result = obj.Engine.Array.New();
            foreach (uint index in indexes)
                result.Push(index.ToString());

            // Strings, in insertion order.
            foreach (var key in obj.OwnKeys)
                if (key is string keyStr)
                {
                    uint arrayIndex = ArrayInstance.ParseArrayIndex(keyStr);
                    if (arrayIndex == uint.MaxValue)
                        result.Push(keyStr);
                }
                    
            return result;
        }

        /// <summary>
        /// Creates an array containing the symbols of all the symbol-based properties on the
        /// object (even the non-enumerable ones).
        /// </summary>
        /// <param name="obj"> The object to retrieve the property symbols for. </param>
        /// <returns> An array containing symbols. </returns>
        [JSInternalFunction(Name = "getOwnPropertySymbols")]
        public static ArrayInstance GetOwnPropertySymbols(ObjectInstance obj)
        {
            var result = obj.Engine.Array.New();
            foreach (var key in obj.OwnKeys)
                if (key is Symbol)
                    result.Push(key);
            return result;
        }

        /// <summary>
        /// Creates an object with the given prototype and, optionally, a set of properties.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="prototype"> A reference to the next object in the prototype chain for the
        /// created object. </param>
        /// <param name="properties"> An object containing one or more property descriptors. </param>
        /// <returns> A new object instance. </returns>
        [JSInternalFunction(Name = "create", Flags = JSFunctionFlags.HasEngineParameter)]
        public static ObjectInstance Create(ScriptEngine engine, object prototype, ObjectInstance properties = null)
        {
            if ((prototype is ObjectInstance) == false && prototype != Null.Value)
                throw new JavaScriptException(ErrorType.TypeError, "object prototype must be an object or null");
            ObjectInstance result;
            if (prototype == Null.Value)
                result = ObjectInstance.CreateRootObject(engine);
            else
                result = ObjectInstance.CreateRawObject((ObjectInstance)prototype);
            if (properties != null)
                DefineProperties(result, properties);
            return result;
        }

        /// <summary>
        /// Assigns enumerable properties of one or more source objects onto a destination object.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="target"> The destination object to copy properties to. </param>
        /// <param name="sources"> One or more source objects to copy properties from. </param>
        /// <returns> A new object instance. </returns>
        [JSInternalFunction(Name = "assign", Flags = JSFunctionFlags.HasEngineParameter)]
        public static ObjectInstance Assign(ScriptEngine engine, ObjectInstance target, params object[] sources)
        {
            foreach (var rawSource in sources)
            {
                // Ignore undefined or null sources.
                if (rawSource == null || rawSource == Undefined.Value || rawSource == Null.Value)
                    continue;
                var source = TypeConverter.ToObject(engine, rawSource);

                // Copy the enumerable properties from the source object.
                foreach (var key in source.OwnKeys)
                {
                    var descriptor = source.GetOwnPropertyDescriptor(key);
                    if (descriptor.IsEnumerable)
                    {
                        // Spec says call [[Get]] instead of using the value from the descriptor.
                        target.SetPropertyValue(key, source[key], target, throwOnError: true);
                    }
                }
            }
            return target;
        }

        /// <summary>
        /// Modifies the value and attributes of a property.
        /// </summary>
        /// <param name="obj"> The object to define the property on. </param>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <param name="attributes"> A property descriptor containing some of the following
        /// properties: configurable, writable, enumerable, value, get and set. </param>
        /// <returns> The object with the property. </returns>
        public static ObjectInstance DefineProperty(ObjectInstance obj, object key, object attributes)
        {
            return (ObjectInstance)DefinePropertyJS(obj, key, attributes);
        }

        /// <summary>
        /// Modifies the value and attributes of a property.
        /// </summary>
        /// <param name="target"> The object to define the property on. </param>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <param name="attributes"> A property descriptor containing some of the following
        /// properties: configurable, writable, enumerable, value, get and set. </param>
        /// <returns> The object with the property. </returns>
        [JSInternalFunction(Name = "defineProperty")]
        internal static object DefinePropertyJS(object target, object key, object attributes)
        {
            if (!(target is ObjectInstance obj))
                throw new JavaScriptException(ErrorType.TypeError, "Object.defineProperty called on non-object.");
            key = TypeConverter.ToPropertyKey(key);
            // A proxy receives the partial descriptor (its getOwnPropertyDescriptor trap is not
            // called).
            var defaults = obj is IProxyInstance ? PropertyDescriptor.Missing : obj.GetOwnPropertyDescriptor(key);
            if (!defaults.Exists)
                defaults = PropertyDescriptor.Undefined;
            if (!(attributes is ObjectInstance))
                throw new JavaScriptException(ErrorType.TypeError, $"Invalid descriptor for property '{key}'.");
            var descriptor = PropertyDescriptor.FromObject((ObjectInstance)attributes, defaults);
            obj.DefineProperty(key, descriptor, true);
            return obj;
        }

        /// <summary>
        /// Modifies multiple properties on an object.
        /// </summary>
        /// <param name="obj"> The object to define the properties on. </param>
        /// <param name="properties"> An object containing one or more property descriptors. </param>
        /// <returns> The object with the properties. </returns>
        [JSInternalFunction(Name = "defineProperties")]
        public static ObjectInstance DefineProperties(object obj, ObjectInstance properties)
        {
            if (obj is ObjectInstance objectInstance)
            {
                // ObjectDefineProperties: read all the descriptors, then define the properties.
                var descriptors = new List<KeyValuePair<object, PropertyDescriptor>>();
                foreach (var key in properties.OwnKeys.ToList())
                {
                    var propertyDescriptor = properties.GetOwnPropertyDescriptor(key);
                    if (propertyDescriptor.Exists && propertyDescriptor.IsEnumerable)
                    {
                        // Spec says call [[Get]] instead of just using the value from the descriptor.
                        if (!(properties[key] is ObjectInstance attributes))
                            throw new JavaScriptException(ErrorType.TypeError, $"Invalid descriptor for property '{TypeConverter.ToString(key)}'.");
                        descriptors.Add(new KeyValuePair<object, PropertyDescriptor>(key, PropertyDescriptor.FromObject(attributes, PropertyDescriptor.Undefined)));
                    }
                }
                foreach (var pair in descriptors)
                {
                    // A proxy receives the partial descriptor; other objects apply it to the
                    // current property.
                    var descriptor = pair.Value;
                    if (!(objectInstance is IProxyInstance))
                        descriptor = descriptor.MergeWith(objectInstance.GetOwnPropertyDescriptor(pair.Key));
                    objectInstance.DefineProperty(pair.Key, descriptor, throwOnError: true);
                }
                return objectInstance;
            }
            throw new JavaScriptException(ErrorType.TypeError, "Object.defineProperties called on non-object.");
        }

        /// <summary>
        /// Prevents the addition or deletion of any properties on the given object.
        /// </summary>
        /// <param name="obj"> The object to modify. </param>
        /// <returns> The object that was affected. </returns>
        [JSInternalFunction(Name = "seal")]
        public static object Seal(object obj)
        {
            if (obj is ObjectInstance objectInstance)
            {
                objectInstance.PreventExtensions(throwOnError: true);
                if (objectInstance is IProxyInstance)
                {
                    // SetIntegrityLevel: the proxy traps see only { configurable: false }.
                    foreach (var key in objectInstance.OwnKeys.ToList())
                        objectInstance.DefineProperty(key, PropertyDescriptor.CreateIntegrityDescriptor(nonWritable: false), throwOnError: true);
                    return obj;
                }
                foreach (var key in objectInstance.OwnKeys)
                {
                    var descriptor = objectInstance.GetOwnPropertyDescriptor(key);
                    objectInstance.DefineProperty(key, new PropertyDescriptor(descriptor.Value, descriptor.Attributes & ~PropertyAttributes.Configurable), throwOnError: true);
                }
            }
            return obj;
        }

        /// <summary>
        /// Prevents the addition, deletion or modification of any properties on the given object.
        /// </summary>
        /// <param name="obj"> The object to modify. </param>
        /// <returns> The object that was affected. </returns>
        [JSInternalFunction(Name = "freeze")]
        public static object Freeze(object obj)
        {
            if (obj is ObjectInstance objectInstance)
            {
                objectInstance.PreventExtensions(throwOnError: true);
                if (objectInstance is IProxyInstance)
                {
                    // SetIntegrityLevel: the proxy traps see { configurable: false } for an
                    // accessor and { configurable: false, writable: false } for a data property.
                    foreach (var key in objectInstance.OwnKeys.ToList())
                    {
                        var current = objectInstance.GetOwnPropertyDescriptor(key);
                        if (current.Exists)
                            objectInstance.DefineProperty(key, PropertyDescriptor.CreateIntegrityDescriptor(nonWritable: !current.IsAccessor), throwOnError: true);
                    }
                    return obj;
                }
                foreach (var key in objectInstance.OwnKeys)
                {
                    var descriptor = objectInstance.GetOwnPropertyDescriptor(key);
                    objectInstance.DefineProperty(key, new PropertyDescriptor(descriptor.Value, descriptor.Attributes & ~PropertyAttributes.NonEnumerable), throwOnError: true);
                }
            }
            return obj;
        }

        /// <summary>
        /// Prevents the addition of any properties on the given object.
        /// </summary>
        /// <param name="obj"> The object to modify. </param>
        /// <returns> The object that was affected. </returns>
        [JSInternalFunction(Name = "preventExtensions")]
        public static object PreventExtensions(object obj)
        {
            if (obj is ObjectInstance objectInstance)
            {
                objectInstance.PreventExtensions(throwOnError: true);
            }
            return obj;
        }

        /// <summary>
        /// Determines if addition or deletion of any properties on the object is allowed.
        /// </summary>
        /// <param name="obj"> The object to check. </param>
        /// <returns> <c>true</c> if properties can be added or at least one property can be
        /// deleted; <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "isSealed")]
        public static bool IsSealed(object obj)
        {
            if (obj is ObjectInstance objectInstance)
            {
                // TestIntegrityLevel(O, sealed).
                if (objectInstance.IsExtensible)
                    return false;
                foreach (var key in objectInstance.OwnKeys)
                {
                    var descriptor = objectInstance.GetOwnPropertyDescriptor(key);
                    if (descriptor.Exists && descriptor.IsConfigurable)
                        return false;
                }
                return true;
            }
            return true;
        }

        /// <summary>
        /// Determines if addition, deletion or modification of any properties on the object is
        /// allowed.
        /// </summary>
        /// <param name="obj"> The object to check. </param>
        /// <returns> <c>true</c> if properties can be added or at least one property can be
        /// deleted or modified; <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "isFrozen")]
        public static bool IsFrozen(object obj)
        {
            if (obj is ObjectInstance objectInstance)
            {
                // TestIntegrityLevel(O, frozen).
                if (objectInstance.IsExtensible)
                    return false;
                foreach (var key in objectInstance.OwnKeys)
                {
                    var descriptor = objectInstance.GetOwnPropertyDescriptor(key);
                    if (descriptor.Exists && (descriptor.IsConfigurable || (!descriptor.IsAccessor && descriptor.IsWritable)))
                        return false;
                }
                return true;
            }
            return true;
        }

        /// <summary>
        /// Determines if addition of properties on the object is allowed.
        /// </summary>
        /// <param name="obj"> The object to check. </param>
        /// <returns> <c>true</c> if properties can be added to the object; <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "isExtensible")]
        public static new bool IsExtensible(object obj)
        {
            if (obj is ObjectInstance objectInstance)
            {
                return objectInstance.IsExtensible;
            }
            return false;
        }

        /// <summary>
        /// Creates an array containing the names of all the enumerable properties on the object.
        /// </summary>
        /// <param name="obj"> The object to retrieve the property names for. </param>
        /// <returns> An array containing the names of all the enumerable properties on the object. </returns>
        [JSInternalFunction(Name = "keys")]
        public static ArrayInstance Keys(ObjectInstance obj)
        {
            var result = obj.Engine.Array.New();
            foreach (var key in obj.OwnKeys)
            {
                if (key is string)
                {
                    var propertyDescriptor = obj.GetOwnPropertyDescriptor(key);
                    if (propertyDescriptor.Exists && propertyDescriptor.IsEnumerable)
                        result.Push(key);
                }
            }
            return result;
        }

        /// <summary>
        /// Determines whether two values are the same value.  Note that this method considers NaN
        /// to be equal with itself and negative zero is considered different from positive zero.
        /// </summary>
        /// <param name="value1"> The first value to compare. </param>
        /// <param name="value2"> The second value to compare. </param>
        /// <returns> <c>true</c> if the values are the same.  </returns>
        [JSInternalFunction(Name = "is")]
        public static bool Is(object value1, object value2)
        {
            return TypeComparer.SameValue(value1, value2);
        }

        /// <summary>
        /// Transforms a list of key-value pairs into an object.
        /// </summary>
        /// <param name="iterable"> An iterable such as Array or Map. </param>
        /// <returns> A new object whose properties are given by the entries of the iterable. </returns>
        [JSInternalFunction(Name = "fromEntries")]
        public static ObjectInstance FromEntries(ObjectInstance iterable)
        {
            var result = iterable.Engine.Object.Construct();
            var iterator = IteratorRecord.ForOf(iterable.Engine, iterable);
            while (iterator.MoveNext())
            {
                // Errors close the iterator (AddEntriesFromIterable).
                try
                {
                    if (!(iterator.Current is ObjectInstance entry))
                        throw new JavaScriptException(ErrorType.TypeError, $"Iterator value {TypeConverter.ToString(iterator.Current)} is not an entry object.");
                    var key = entry[0];
                    var value = entry[1];
                    result.DefineProperty(TypeConverter.ToPropertyKey(key), new PropertyDescriptor(value, PropertyAttributes.FullAccess), throwOnError: true);
                }
                catch
                {
                    iterator.CloseOnThrow();
                    throw;
                }
            }
            return result;
        }

        /// <summary>
        /// Creates an array containing the values of the enumerable string-keyed properties of
        /// an object.
        /// </summary>
        /// <param name="obj"> The object to retrieve the property values for. </param>
        /// <returns> An array containing the property values. </returns>
        [JSInternalFunction(Name = "values")]
        public static ArrayInstance Values(ObjectInstance obj)
        {
            var result = obj.Engine.Array.New();
            foreach (var key in GetOrderedOwnKeys(obj))
            {
                if (key is string)
                {
                    var descriptor = obj.GetOwnPropertyDescriptor(key);
                    if (descriptor.Exists && descriptor.IsEnumerable)
                        result.Push(obj.GetPropertyValue(key) ?? Undefined.Value);
                }
            }
            return result;
        }

        /// <summary>
        /// Creates an array containing the [key, value] pairs of the enumerable string-keyed
        /// properties of an object.
        /// </summary>
        /// <param name="obj"> The object to retrieve the properties for. </param>
        /// <returns> An array containing [key, value] arrays. </returns>
        [JSInternalFunction(Name = "entries")]
        public static ArrayInstance Entries(ObjectInstance obj)
        {
            var engine = obj.Engine;
            var result = engine.Array.New();
            foreach (var key in GetOrderedOwnKeys(obj))
            {
                if (key is string)
                {
                    var descriptor = obj.GetOwnPropertyDescriptor(key);
                    if (descriptor.Exists && descriptor.IsEnumerable)
                        result.Push(engine.Array.New(new object[] { key, obj.GetPropertyValue(key) ?? Undefined.Value }));
                }
            }
            return result;
        }

        /// <summary>
        /// Determines whether an object has an own property with the given key.
        /// </summary>
        /// <param name="obj"> The object to check. </param>
        /// <param name="key"> The property key. </param>
        /// <returns> <c>true</c> if the object has an own property with the given key. </returns>
        [JSInternalFunction(Name = "hasOwn")]
        public static bool HasOwn(ObjectInstance obj, object key)
        {
            return obj.GetOwnPropertyDescriptor(TypeConverter.ToPropertyKey(key)).Exists;
        }

        /// <summary>
        /// Creates an object containing the descriptors of all the own properties of an object.
        /// </summary>
        /// <param name="obj"> The object to retrieve the property descriptors for. </param>
        /// <returns> An object that maps each property key to a property descriptor object. </returns>
        [JSInternalFunction(Name = "getOwnPropertyDescriptors")]
        public static ObjectInstance GetOwnPropertyDescriptors(ObjectInstance obj)
        {
            var result = obj.Engine.Object.Construct();
            foreach (var key in GetOrderedOwnKeys(obj))
            {
                var descriptor = obj.GetOwnPropertyDescriptor(key);
                if (descriptor.Exists)
                    result.DefineProperty(key, new PropertyDescriptor(descriptor.ToObject(obj.Engine), PropertyAttributes.FullAccess), throwOnError: true);
            }
            return result;
        }

        /// <summary>
        /// Groups the values of an iterable into an object, using the property keys returned by
        /// the callback function.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="items"> The values to group. </param>
        /// <param name="callbackFunction"> A function that returns the group key of a value.  It
        /// is called with two arguments: the value and its index. </param>
        /// <returns> An object with a null prototype that maps each key to an array of values. </returns>
        [JSInternalFunction(Name = "groupBy", Flags = JSFunctionFlags.HasEngineParameter)]
        public static ObjectInstance GroupBy(ScriptEngine engine, object items, object callbackFunction)
        {
            var groups = GroupByCore(engine, items, callbackFunction, isPropertyKey: true);
            var result = CreateRootObject(engine);
            foreach (var group in groups)
                result.DefineProperty(group.Key, new PropertyDescriptor(engine.Array.New(group.Value.ToArray()), PropertyAttributes.FullAccess), throwOnError: true);
            return result;
        }

        /// <summary>
        /// Implements the GroupBy abstract operation.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="items"> The values to group. </param>
        /// <param name="callbackFunction"> A function that returns the group key of a value. </param>
        /// <param name="isPropertyKey"> <c>true</c> to convert keys with ToPropertyKey;
        /// <c>false</c> to keep them (with -0 normalized to +0). </param>
        /// <returns> The groups, in the order their keys were first seen. </returns>
        internal static List<KeyValuePair<object, List<object>>> GroupByCore(ScriptEngine engine, object items, object callbackFunction, bool isPropertyKey)
        {
            if (items == null || items == Undefined.Value || items == Null.Value)
                throw new JavaScriptException(ErrorType.TypeError, "groupBy cannot be called on null or undefined.");
            if (!(callbackFunction is FunctionInstance callback))
                throw new JavaScriptException(ErrorType.TypeError, "The callback passed to groupBy is not a function.");
            var groups = new List<KeyValuePair<object, List<object>>>();
            var iterator = IteratorRecord.ForOf(engine, items);
            double k = 0;
            while (iterator.MoveNext())
            {
                object value = iterator.Current;
                object key;
                try
                {
                    key = callback.CallFromNative("groupBy", Undefined.Value, value, k);
                    if (isPropertyKey)
                        key = TypeConverter.ToPropertyKey(key);
                    else if (key is double number && number == 0)
                        key = 0.0;
                }
                catch (JavaScriptException)
                {
                    iterator.CloseOnThrow();
                    throw;
                }
                k++;
                int index = groups.FindIndex(g => isPropertyKey ? Equals(g.Key, key) : TypeComparer.SameValueZero(g.Key, key));
                if (index < 0)
                    groups.Add(new KeyValuePair<object, List<object>>(key, new List<object> { value }));
                else
                    groups[index].Value.Add(value);
            }
            return groups;
        }

        /// <summary>
        /// Gets the own property keys of an object in the order defined by
        /// OrdinaryOwnPropertyKeys: array indices in ascending order, then strings and symbols
        /// in insertion order.  The keys of a proxy are returned in the order of its trap.
        /// </summary>
        /// <param name="obj"> The object. </param>
        /// <returns> The own property keys. </returns>
        internal static List<object> GetOrderedOwnKeys(ObjectInstance obj)
        {
            var keys = new List<object>(obj.OwnKeys);
            if (obj is IProxyInstance)
                return keys;
            var indexes = new List<uint>();
            foreach (var key in keys)
                if (key is string keyStr && ArrayInstance.ParseArrayIndex(keyStr) is uint index && index != uint.MaxValue)
                    indexes.Add(index);
            if (indexes.Count == 0)
                return OrderStringsBeforeSymbols(keys);
            indexes.Sort();
            var result = new List<object>(keys.Count);
            foreach (uint index in indexes)
                result.Add(index.ToString());
            foreach (var key in OrderStringsBeforeSymbols(keys))
                if (!(key is string keyStr) || ArrayInstance.ParseArrayIndex(keyStr) == uint.MaxValue)
                    result.Add(key);
            return result;
        }

        /// <summary>
        /// Moves symbol keys after string keys, keeping their relative order.
        /// </summary>
        private static List<object> OrderStringsBeforeSymbols(List<object> keys)
        {
            var result = new List<object>(keys.Count);
            foreach (var key in keys)
                if (!(key is Symbol))
                    result.Add(key);
            foreach (var key in keys)
                if (key is Symbol)
                    result.Add(key);
            return result;
        }
    }
}
