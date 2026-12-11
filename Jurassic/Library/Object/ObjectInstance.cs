using System;
using System.Collections.Generic;
using System.Reflection;
using Jurassic.Compiler;
using System.Linq;

namespace Jurassic.Library
{
    /// <summary>
    /// Provides functionality common to all JavaScript objects.
    /// </summary>
    public partial class ObjectInstance
    {
        // The script engine associated with this object.
        private readonly ScriptEngine engine;

        // Internal prototype chain.
        private ObjectInstance prototype;

        // Stores the property names and attributes for this object.
        private HiddenClassSchema schema;

        // Stores the property values for this object.
        private object[] propertyValues = new object[4];

        [Flags]
        private enum ObjectFlags
        {
            /// <summary>
            /// Indicates whether properties can be added to this object.
            /// </summary>
            Extensible = 1,

            /// <summary>
            /// Indicates whether a property with an array index key was ever added to this object.
            /// </summary>
            HasIndexedProperties = 2,

            /// <summary>
            /// Indicates that this object is a wrapper that was created to access a property of a
            /// primitive value (GetValue/PutValue with a primitive base).  Getters and setters
            /// receive the primitive as their "this" value, and assignments use the primitive as
            /// the receiver (so they cannot create properties).
            /// </summary>
            ImplicitWrapper = 4,
        }

        // Stores flags related to this object.
        private ObjectFlags flags = ObjectFlags.Extensible;

        // The private fields, methods and accessors of this object, or null if it has none.
        internal Dictionary<PrivateName, PrivateElement> PrivateElements;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates an Object with the default prototype.
        /// </summary>
        /// <param name="engine"> The script engine associated with this object. </param>
        protected ObjectInstance(ScriptEngine engine)
            : this(engine, engine.Object.InstancePrototype)
        {
        }

        /// <summary>
        /// Called by derived classes to create a new object instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. Cannot be <c>null</c>. </param>
        protected ObjectInstance(ObjectInstance prototype)
        {
            if (prototype == null)
                throw new ArgumentNullException(nameof(prototype));
            this.prototype = prototype;
            this.engine = prototype.Engine;
            this.schema = HiddenClassSchema.Empty;
        }

        /// <summary>
        /// Called by derived classes to create a new object instance.
        /// </summary>
        /// <param name="engine"> The script engine associated with this object. </param>
        /// <param name="prototype"> The next object in the prototype chain. Can be <c>null</c>. </param>
        protected ObjectInstance(ScriptEngine engine, ObjectInstance prototype)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            this.engine = engine;
            this.prototype = prototype;
            this.schema = HiddenClassSchema.Empty;
        }

        /// <summary>
        /// Gives this object, which has no properties yet, the schema of exotic objects: called
        /// by the constructors of objects whose named properties are not only in their schema
        /// (proxies, typed arrays, module namespaces), so that a schema of an ordinary object
        /// never applies to them.
        /// </summary>
        private protected void UseExoticSchema()
        {
            if (this.schema.NextValueIndex != 0)
                throw new InvalidOperationException("The object already has properties.");
            this.schema = HiddenClassSchema.ExoticEmpty;
        }

        /// <summary>
        /// Creates an Object with no prototype to serve as the base prototype of all objects.
        /// </summary>
        /// <param name="engine"> The script engine associated with this object. </param>
        /// <returns> An Object with no prototype. </returns>
        internal static ObjectInstance CreateRootObject(ScriptEngine engine)
        {
            return new ObjectInstance(engine, null);
        }

        /// <summary>
        /// Creates an Object instance (use ObjectConstructor.Construct rather than this).
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <returns> An Object instance. </returns>
        internal static ObjectInstance CreateRawObject(ObjectInstance prototype)
        {
            return new ObjectInstance(prototype);
        }

        /// <summary>
        /// Creates an Object instance whose prototype can be <c>null</c>.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="prototype"> The next object in the prototype chain, or <c>null</c>. </param>
        /// <returns> An Object instance. </returns>
        internal static ObjectInstance CreateRawObject(ScriptEngine engine, ObjectInstance prototype)
        {
            return new ObjectInstance(engine, prototype);
        }

        /// <summary>
        /// Initializes the prototype properties.
        /// </summary>
        /// <param name="obj"> The object to set the properties on. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static void InitializePrototypeProperties(ObjectInstance obj, ObjectConstructor constructor)
        {
            var engine = obj.Engine;
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue("__proto__", new PropertyDescriptor(
                new ClrStubFunction(engine, "get __proto__", 0, GetProto),
                new ClrStubFunction(engine, "set __proto__", 1, SetProto),
                PropertyAttributes.Configurable)));
            obj.InitializeProperties(properties);
        }

        /// <summary>
        /// Implements the getter of Object.prototype.__proto__ (Annex B.2.2.1): returns the
        /// prototype of the object.
        /// </summary>
        private static object GetProto(ScriptEngine engine, object thisObject, object[] arguments)
        {
            var obj = TypeConverter.ToObject(engine, thisObject);
            return (object)obj.Prototype ?? Null.Value;
        }

        /// <summary>
        /// Implements the setter of Object.prototype.__proto__ (Annex B.2.2.1): sets the
        /// prototype of the object, if the value is an object or null.
        /// </summary>
        private static object SetProto(ScriptEngine engine, object thisObject, object[] arguments)
        {
            if (thisObject == null || thisObject == Undefined.Value || thisObject == Null.Value)
                throw new JavaScriptException(ErrorType.TypeError, "Object.prototype.__proto__ called on null or undefined.");
            var prototype = arguments.Length > 0 ? arguments[0] : Undefined.Value;
            if (!(prototype is ObjectInstance) && prototype != Null.Value)
                return Undefined.Value;
            if (!(thisObject is ObjectInstance obj))
                return Undefined.Value;
            if (!obj.SetPrototype(prototype as ObjectInstance, throwOnError: false))
                throw new JavaScriptException(ErrorType.TypeError, "Object.prototype.__proto__ setter failed.");
            return Undefined.Value;
        }



        //     .NET ACCESSOR PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets a reference to the script engine associated with this object.
        /// </summary>
        public ScriptEngine Engine
        {
            get { return this.engine; }
        }

        /// <summary>
        /// Gets the next object in the prototype chain.  There is no corresponding property in
        /// javascript (it is is *not* the same as the prototype property), instead use
        /// Object.getPrototypeOf(). Returns <c>null</c> for the root object in the prototype
        /// chain. Use <see cref="SetPrototype(ObjectInstance, bool)"/> to set this value.
        /// </summary>
        public virtual ObjectInstance Prototype
        {
            get { return this.prototype; }
        }

        /// <summary>
        /// Adds a private field, method or accessor to this object (PrivateFieldAdd,
        /// PrivateMethodOrAccessorAdd).
        /// </summary>
        /// <param name="name"> The private name. </param>
        /// <param name="element"> The private element. </param>
        internal void AddPrivateElement(PrivateName name, PrivateElement element)
        {
            if (this.PrivateElements == null)
                this.PrivateElements = new Dictionary<PrivateName, PrivateElement>();
            else if (this.PrivateElements.ContainsKey(name))
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot initialize {name} twice on the same object.");
            this.PrivateElements.Add(name, element);
        }

        /// <summary>
        /// Gets a value that indicates whether the object can have new properties added to it.
        /// Called by Object.isExtensible(). Use <see cref="PreventExtensions"/> to set this value.
        /// </summary>
        internal virtual bool IsExtensible
        {
            get { return (this.flags & ObjectFlags.Extensible) != 0; }
        }

        /// <summary>
        /// Indicates whether this object might have array-indexed properties.  Used to avoid
        /// searching the prototype chain when an array element is created.
        /// </summary>
        internal virtual bool MayHaveIndexedProperties
        {
            get { return (this.flags & ObjectFlags.HasIndexedProperties) != 0; }
        }

        /// <summary>
        /// Gets or sets the value of a named property.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> The property value, or <see cref="Undefined.Value"/> if the property doesn't
        /// exist. </returns>
        public object this[object key]
        {
            get { return GetPropertyValue(key, this) ?? Undefined.Value; }
            set { SetPropertyValue(key, value, this, throwOnError: false); }
        }

        /// <summary>
        /// Gets or sets the value of an array-indexed property.
        /// </summary>
        /// <param name="index"> The index of the property to retrieve. </param>
        /// <returns> The property value, or <see cref="Undefined.Value"/> if the property doesn't
        /// exist. </returns>
        public object this[uint index]
        {
            get { return GetPropertyValue(index) ?? Undefined.Value; }
            set { SetPropertyValue(index, value, this, throwOnError: false); }
        }

        /// <summary>
        /// Gets or sets the value of an array-indexed property.
        /// </summary>
        /// <param name="index"> The index of the property to retrieve. </param>
        /// <returns> The property value, or <see cref="Undefined.Value"/> if the property doesn't
        /// exist. </returns>
        public object this[int index]
        {
            get
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException("index");
                return GetPropertyValue((uint)index) ?? Undefined.Value;
            }
            set
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException("index");
                SetPropertyValue((uint)index, value, this, throwOnError: false);
            }
        }

        /// <summary>
        /// Gets an enumerable list of every property name and value associated with this object.
        /// Does not include properties in the prototype chain.
        /// </summary>
        public IEnumerable<PropertyNameAndValue> Properties
        {
            get
            {
                foreach (var key in OwnKeys)
                    yield return new PropertyNameAndValue(key, GetOwnPropertyDescriptor(key));
            }
        }

        /// <summary>
        /// Indicates whether this object has a named (non-element) property whose key is an
        /// array index.
        /// </summary>
        internal bool HasArrayIndexNamedProperty
        {
            get
            {
                // Array indices are ordered before every other key.
                var keys = this.schema.GetOrderedPropertyNames();
                return keys.Length > 0 && ArrayInstance.ParseArrayIndex(keys[0]) != uint.MaxValue;
            }
        }

        /// <summary>
        /// Gets an enumerable list of every property name associated with this object.
        /// Does not include properties in the prototype chain.
        /// </summary>
        public virtual IEnumerable<object> OwnKeys
        {
            get
            {
                // Enumerate named properties: array indices in ascending order, then strings,
                // then symbols, in the order they were added (OrdinaryOwnPropertyKeys).
                return this.schema.GetOrderedPropertyNames();
            }
        }

        /// <summary>
        /// Orders property keys that are in creation order as OrdinaryOwnPropertyKeys does: array
        /// indices in ascending numeric order, then strings, then symbols.
        /// </summary>
        /// <param name="keys"> The property keys, in creation order. </param>
        /// <returns> The ordered keys. </returns>
        internal static List<object> OrderPropertyKeys(IEnumerable<object> keys)
        {
            var result = new List<object>(keys);

            // Usually the keys are already in order.
            bool seenSymbol = false, ordered = true;
            foreach (var key in result)
            {
                if (key is Symbol)
                    seenSymbol = true;
                else if (seenSymbol || ArrayInstance.ParseArrayIndex(key) != uint.MaxValue)
                {
                    ordered = false;
                    break;
                }
            }
            if (ordered)
                return result;

            var indices = new List<KeyValuePair<uint, object>>();
            var strings = new List<object>();
            var symbols = new List<object>();
            foreach (var key in result)
            {
                if (key is Symbol)
                    symbols.Add(key);
                else
                {
                    uint index = ArrayInstance.ParseArrayIndex(key);
                    if (index != uint.MaxValue)
                        indices.Add(new KeyValuePair<uint, object>(index, key));
                    else
                        strings.Add(key);
                }
            }
            indices.Sort((a, b) => a.Key.CompareTo(b.Key));
            result.Clear();
            foreach (var index in indices)
                result.Add(index.Value);
            result.AddRange(strings);
            result.AddRange(symbols);
            return result;
        }



        //     PROPERTY MANAGEMENT
        //_________________________________________________________________________________________

        /// <summary>
        /// Sets the next object in the prototype chain. Can be <c>null</c>, which indicates there
        /// are no further objects in the chain.
        /// </summary>
        /// <param name="prototype"> The new prototype. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the prototype could not
        /// be set.  This can happen if the object is non-extensible or if setting the prototype
        /// would introduce a cyclic dependency. </param>
        /// <returns> <c>true</c> if the prototype was successfully applied; <c>false</c> otherwise. </returns>
        internal virtual bool SetPrototype(ObjectInstance prototype, bool throwOnError)
        {
            // If the new prototype is the same as the existing one, return success.
            if (this.prototype == prototype)
                return true;

            // The prototype of Object.prototype cannot be changed (an immutable prototype
            // exotic object).
            if (this.Engine.Object != null && this == this.Engine.Object.InstancePrototype)
            {
                if (throwOnError)
                    throw new JavaScriptException(ErrorType.TypeError, "The prototype of Object.prototype cannot be changed.");
                return false;
            }

            // Can only set the prototype on extensible objects.
            if (!IsExtensible)
            {
                if (throwOnError)
                    throw new JavaScriptException(ErrorType.TypeError, "Object is not extensible.");
                return false;
            }

            // Check there are no circular references in the prototype chain (up to a proxy,
            // whose prototype is not known).
            var ancestor = prototype;
            while (ancestor != null && !(ancestor is IProxyInstance))
            {
                if (ancestor == this)
                {
                    if (throwOnError)
                        throw new JavaScriptException(ErrorType.TypeError, "Prototype chain contains a cyclic reference.");
                    return false;
                }
                ancestor = ancestor.Prototype;
            }

            // Set the new prototype.
            this.prototype = prototype;
            return true;
        }

        /// <summary>
        /// Makes this object non-extensible, which means no new properties can be added to it.
        /// </summary>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the object could not
        /// be made non-extensible. </param>
        /// <returns> <c>true</c> if the operation was successful, <c>false</c> otherwise. The
        /// default implementation always returns <c>true</c>. </returns>
        internal virtual bool PreventExtensions(bool throwOnError)
        {
            this.flags &= ~ObjectFlags.Extensible;
            return true;
        }

        /// <summary>
        /// Determines if a property with the given name exists.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> <c>true</c> if the property exists on this object or in the prototype chain;
        /// <c>false</c> otherwise. </returns>
        public virtual bool HasProperty(object key)
        {
            // Check if the name of the property qualifies it as an indexed property.
            uint arrayIndex = ArrayInstance.ParseArrayIndex(key);

            if (arrayIndex == uint.MaxValue)
            {
                // Named property.
                var property = this.schema.GetPropertyIndexAndAttributes(key);
                if (property.Exists == true)
                    return true;
            }
            else
            {
                // Indexed property.
                var property = this.GetOwnPropertyDescriptor(arrayIndex);
                if (property.Exists == true)
                    return true;
            }

            // Check the prototype chain (it can be arbitrarily long).
            if (this.Prototype != null)
            {
                ScriptEngine.EnsureSufficientStack();
                return this.Prototype.HasProperty(key);
            }

            return false;
        }

        /// <summary>
        /// Gets the value of the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property. </param>
        /// <returns> The value of the property, or <c>null</c> if the property doesn't exist. </returns>
        /// <remarks> The prototype chain is searched if the property does not exist directly on
        /// this object. </remarks>
        public object GetPropertyValue(uint index)
        {
            return GetPropertyValue(index, this);
        }

        /// <summary>
        /// Gets the value of the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a getter. </param>
        /// <returns> The value of the property, or <c>null</c> if the property doesn't exist. </returns>
        /// <remarks> The prototype chain is searched if the property does not exist directly on
        /// this object. </remarks>
        protected virtual object GetPropertyValue(uint index, object thisValue)
        {
            // Get the descriptor for the property.
            var property = this.GetOwnPropertyDescriptor(index);
            if (property.Exists == true)
            {
                // The property was found!  Call the getter if there is one.
                object value = property.Value;
                var accessor = value as PropertyAccessorValue;
                if (accessor != null)
                    return accessor.GetValue(thisValue);
                return value;
            }

            // The property might exist in the prototype.
            if (this.prototype == null)
                return null;
            ScriptEngine.EnsureSufficientStack();
            return this.prototype.GetPropertyValue(index, thisValue);
        }

        /// <summary>
        /// Gets the value of the property with the given name.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> The value of the property, or <c>null</c> if the property doesn't exist. </returns>
        /// <remarks> The prototype chain is searched if the property does not exist directly on
        /// this object. </remarks>
        public object GetPropertyValue(object key)
        {
            return GetPropertyValue(key, this);
        }

        /// <summary>
        /// Gets the value of the property with the given name.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a getter. </param>
        /// <returns> The value of the property, or <c>null</c> if the property doesn't exist. </returns>
        /// <remarks> The prototype chain is searched if the property does not exist directly on
        /// this object. </remarks>
        public virtual object GetPropertyValue(object key, object thisValue)
        {
            // Check if the property is an indexed property.
            uint arrayIndex = ArrayInstance.ParseArrayIndex(key);
            if (arrayIndex != uint.MaxValue)
                return GetPropertyValue(arrayIndex, thisValue);

            // Otherwise, the property is a name.
            return GetNamedPropertyValue(key, thisValue);
        }

        /// <summary>
        /// Gets the value of the property with the given name.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <param name="value"> Receives the value of the property, or <c>null</c> if the property
        /// doesn't exist. </param>
        /// <returns> <c>true</c> if the value exists, <c>false</c> otherwise. </returns>
        public bool TryGetPropertyValue(object key, out object value)
        {
            value = GetPropertyValue(key);
            return value != null;
        }

        /// <summary>
        /// Gets the value of the property with the given name.
        /// </summary>
        /// <param name="propertyReference"> The name of the property. </param>
        /// <returns> The value of the property, or <see cref="Undefined.Value"/> if the property
        /// doesn't exist. </returns>
        /// <remarks> The prototype chain is searched if the property does not exist directly on
        /// this object. </remarks>
        public virtual object GetPropertyValue(PropertyReference propertyReference)
        {
            if (TryGetCachedPropertyValue(propertyReference, out object value))
                return value;
            return GetPropertyValueSlow(propertyReference) ?? Undefined.Value;
        }

        /// <summary>
        /// The schema of this object (it changes whenever a property is added or deleted or the
        /// attributes of a property change).
        /// </summary>
        internal HiddenClassSchema Schema
        {
            get { return this.schema; }
        }

        /// <summary>
        /// Gets the value of a property from where the given reference found it for objects of
        /// the same schema, if it is still there (the prototypes have the same schemas).
        /// </summary>
        /// <param name="propertyReference"> The property reference. </param>
        /// <param name="value"> The value of the property (a getter is called). </param>
        /// <returns> <c>false</c> if the cache of the reference does not apply to this object. </returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal bool TryGetCachedPropertyValue(PropertyReference propertyReference, out object value)
        {
            var entries = propertyReference.Entries;
            if (entries != null)
            {
                var schema = this.schema;
                foreach (var entry in entries)
                {
                    if (entry.Schema != schema || entry.NewSchema != null)
                        continue;
                    var holder = GetCachedHolder(entry);
                    if (holder == null)
                        continue;
                    value = holder.propertyValues[entry.Index];
                    if (entry.IsAccessor)
                        value = ((PropertyAccessorValue)value).GetValue(this);
                    return true;
                }
            }
            value = null;
            return false;
        }

        /// <summary>
        /// Indicates whether the given reference knows where the property is for this object
        /// (without reading it).
        /// </summary>
        /// <param name="propertyReference"> The property reference. </param>
        internal bool HasCachedProperty(PropertyReference propertyReference)
        {
            var entries = propertyReference.Entries;
            if (entries != null)
            {
                foreach (var entry in entries)
                    if (entry.Schema == this.schema && entry.NewSchema == null && GetCachedHolder(entry) != null)
                        return true;
            }
            return false;
        }

        /// <summary>
        /// Returns the object that holds the property described by a cache entry for an object
        /// of this schema (this object or one of its next two prototypes), or <c>null</c> if the
        /// prototypes do not have the schemas of the entry.
        /// </summary>
        /// <param name="entry"> A cache entry for the schema of this object. </param>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private ObjectInstance GetCachedHolder(PropertyReference.CacheEntry entry)
        {
            if (entry.Depth == 0)
                return this;
            var holder = this.prototype;
            if (holder == null || holder.schema != entry.Prototype1Schema)
                return null;
            if (entry.Depth > 1)
            {
                holder = holder.prototype;
                if (holder == null || holder.schema != entry.Prototype2Schema)
                    return null;
            }
            return holder;
        }

        /// <summary>
        /// Sets the value of a property using the cache of the given reference: a writable data
        /// property of this object, or the creation of a property (if the prototypes have the
        /// same schemas as when it was cached).
        /// </summary>
        /// <param name="propertyReference"> The property reference. </param>
        /// <param name="value"> The new value. </param>
        /// <returns> <c>false</c> if the cache of the reference does not apply to this object. </returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal bool TrySetCachedPropertyValue(PropertyReference propertyReference, object value)
        {
            var entries = propertyReference.Entries;
            if (entries != null)
            {
                var schema = this.schema;
                foreach (var entry in entries)
                {
                    if (entry.Schema != schema)
                        continue;
                    if (entry.IsWritableOwnData)
                    {
                        this.propertyValues[entry.Index] = value ?? Undefined.Value;
                        return true;
                    }
                    if (entry.NewSchema != null && TryAddCachedProperty(entry, value))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Creates a property as described by a cache entry, if the object is extensible and its
        /// prototype chain has the schemas the entry was created for.
        /// </summary>
        private bool TryAddCachedProperty(PropertyReference.CacheEntry entry, object value)
        {
            if ((this.flags & ObjectFlags.Extensible) == 0)
                return false;
            var prototype1 = this.prototype;
            if (prototype1 == null)
            {
                if (entry.Prototype1Schema != null)
                    return false;
            }
            else
            {
                if (prototype1.schema != entry.Prototype1Schema)
                    return false;
                var prototype2 = prototype1.prototype;
                if (prototype2 == null)
                {
                    if (entry.Prototype2Schema != null)
                        return false;
                }
                else if (prototype2.schema != entry.Prototype2Schema || prototype2.prototype != null)
                    return false;
            }
            this.schema = entry.NewSchema;
            if (entry.Index >= this.propertyValues.Length)
                Array.Resize(ref this.propertyValues, Math.Max(this.propertyValues.Length * 2, entry.Index + 1));
            this.propertyValues[entry.Index] = value ?? Undefined.Value;
            return true;
        }

        /// <summary>
        /// Caches the location of a property of this object in the given reference, if it is
        /// a writable data property.
        /// </summary>
        /// <param name="propertyReference"> The property reference. </param>
        internal void CacheWritableOwnProperty(PropertyReference propertyReference)
        {
            var propertyInfo = this.schema.GetPropertyIndexAndAttributes(propertyReference.Name);
            if (propertyInfo.Exists &&
                (propertyInfo.Attributes & (PropertyAttributes.Writable | PropertyAttributes.IsAccessorProperty | PropertyAttributes.IsLengthProperty)) == PropertyAttributes.Writable)
                propertyReference.CacheOwnProperty(this.schema, propertyInfo.Index, isAccessor: false, isWritable: true);
        }

        /// <summary>
        /// Gets the value of a property by name, and caches where it was found.
        /// </summary>
        /// <param name="propertyReference"> The property reference. </param>
        /// <returns> The value of the property, or <c>null</c> if it does not exist. </returns>
        internal object GetPropertyValueSlow(PropertyReference propertyReference)
        {
            var propertyInfo = this.schema.GetPropertyIndexAndAttributes(propertyReference.Name);
            if (propertyInfo.Exists == true)
            {
                // The "magic" length property of an array cannot be cached.
                if ((propertyInfo.Attributes & PropertyAttributes.IsLengthProperty) != 0)
                    return ((ArrayInstance)this).Length;

                // The property (a value or a getter) can be cached for next time.
                propertyReference.CacheOwnProperty(this.schema, propertyInfo.Index, propertyInfo.IsAccessor,
                    (propertyInfo.Attributes & PropertyAttributes.Writable) != 0);
                object value = this.propertyValues[propertyInfo.Index];
                return propertyInfo.IsAccessor ? ((PropertyAccessorValue)value).GetValue(this) : value;
            }

            // The property is in the prototype chain or does not exist.  A property of one of the
            // next two (ordinary) prototypes is cached too.
            var prototype1 = this.prototype;
            if (prototype1 == null)
                return null;
            if (HasOrdinaryNamedProperties(prototype1))
            {
                var info1 = prototype1.schema.GetPropertyIndexAndAttributes(propertyReference.Name);
                if (info1.Exists)
                {
                    if ((info1.Attributes & PropertyAttributes.IsLengthProperty) == 0)
                    {
                        propertyReference.AddEntry(PropertyReference.CacheEntry.Inherited(this.schema, info1.Index, info1.IsAccessor, prototype1.schema, null));
                        object value = prototype1.propertyValues[info1.Index];
                        return info1.IsAccessor ? ((PropertyAccessorValue)value).GetValue(this) : value;
                    }
                }
                else
                {
                    var prototype2 = prototype1.prototype;
                    if (prototype2 != null && HasOrdinaryNamedProperties(prototype2))
                    {
                        var info2 = prototype2.schema.GetPropertyIndexAndAttributes(propertyReference.Name);
                        if (info2.Exists && (info2.Attributes & PropertyAttributes.IsLengthProperty) == 0)
                        {
                            propertyReference.AddEntry(PropertyReference.CacheEntry.Inherited(this.schema, info2.Index, info2.IsAccessor, prototype1.schema, prototype2.schema));
                            object value = prototype2.propertyValues[info2.Index];
                            return info2.IsAccessor ? ((PropertyAccessorValue)value).GetValue(this) : value;
                        }
                    }
                }
            }
            return prototype1.GetNamedPropertyValue(propertyReference.Name, this);
        }

        /// <summary>
        /// Indicates whether an assignment to a property of an object that inherits from the
        /// given prototype creates a property without calling a setter: the prototype does not
        /// have the property, or has it as a writable data property.
        /// </summary>
        private static bool IsWritableOrMissing(ObjectInstance prototype, string name)
        {
            var info = prototype.schema.GetPropertyIndexAndAttributes(name);
            return !info.Exists ||
                (info.Attributes & (PropertyAttributes.Writable | PropertyAttributes.IsAccessorProperty | PropertyAttributes.IsLengthProperty)) == PropertyAttributes.Writable;
        }

        /// <summary>
        /// Indicates whether the named properties of an object are only in its schema (it is not
        /// a proxy or another object with its own way of looking up named properties), so that
        /// their location can be cached.
        /// </summary>
        private static bool HasOrdinaryNamedProperties(ObjectInstance obj)
        {
            return !(obj is ProxyObject || obj is ProxyFunction || obj is TypedArrayInstance || obj is ModuleNamespaceObject);
        }

        /// <summary>
        /// Gets the value of the property with the given name.  The name cannot be an array index.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol).  Cannot be an array index. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a getter. </param>
        /// <returns> The value of the property, or <c>null</c> if the property doesn't exist. </returns>
        /// <remarks> The prototype chain is searched if the property does not exist directly on
        /// this object. </remarks>
        internal virtual object GetNamedPropertyValue(object key, object thisValue)
        {
            // Retrieve information about the property.
            var property = this.schema.GetPropertyIndexAndAttributes(key);
            if (property.Exists == true)
            {
                // The property was found!
                object value = this.propertyValues[property.Index];
                if ((property.Attributes & (PropertyAttributes.IsAccessorProperty | PropertyAttributes.IsLengthProperty)) == 0)
                    return value;

                // Call the getter if there is one.
                if (property.IsAccessor == true)
                    return ((PropertyAccessorValue)value).GetValue(thisValue);

                // Otherwise, the property is the "magic" length property.
                return ((ArrayInstance)this).Length;
            }

            // Traverse the prototype chain (it can be arbitrarily long).
            if (Prototype != null)
            {
                ScriptEngine.EnsureSufficientStack();
                return Prototype.GetNamedPropertyValue(key, thisValue);
            }

            // The property doesn't exist.
            return null;
        }

        /// <summary>
        /// Gets a descriptor for the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property. </param>
        /// <returns> A property descriptor containing the property value and attributes. </returns>
        /// <remarks> The prototype chain is not searched. </remarks>
        public virtual PropertyDescriptor GetOwnPropertyDescriptor(uint index)
        {
            var property = this.schema.GetPropertyIndexAndAttributes(index.ToString());
            if (property.Exists == true)
                return new PropertyDescriptor(this.propertyValues[property.Index], property.Attributes);
            return PropertyDescriptor.Missing;
        }

        /// <summary>
        /// Gets a descriptor for the property with the given name.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> A property descriptor containing the property value and attributes. </returns>
        /// <remarks> The prototype chain is not searched. </remarks>
        public virtual PropertyDescriptor GetOwnPropertyDescriptor(object key)
        {
            // Check if the property is an indexed property.
            uint arrayIndex = ArrayInstance.ParseArrayIndex(key);
            if (arrayIndex != uint.MaxValue)
                return GetOwnPropertyDescriptor(arrayIndex);

            // Retrieve information about the property.
            var property = this.schema.GetPropertyIndexAndAttributes(key);
            if (property.Exists == true)
            {
                if (property.IsLength == false)
                    return new PropertyDescriptor(this.propertyValues[property.Index], property.Attributes);

                // The property is the "magic" length property.
                return new PropertyDescriptor(((ArrayInstance)this).Length, property.Attributes);
            }

            // The property doesn't exist.
            return PropertyDescriptor.Missing;
        }

        /// <summary>
        /// Returns the function with the given name, if it exists.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). Cannot be a number. </param>
        /// <returns> The method with the given name, if it exists; otherwise <c>null</c>. </returns>
        /// <exception cref="JavaScriptException"> A property exists with the given name, but it's not callable. </exception>
        public FunctionInstance GetMethod(object key)
        {
            var value = GetNamedPropertyValue(key, this);
            if (value == null || value == Undefined.Value || value == Null.Value)
                return null;
            if (value is FunctionInstance f)
                return f;
            throw new JavaScriptException(ErrorType.TypeError, $"'{TypeConverter.ToString(value)}' returned for property '{TypeConverter.ToString(key)}' of object '{TypeConverter.ToString(this)}' is not a function.");
        }

        /// <summary>
        /// Sets the value of the property with the given array index.  If a property with the
        /// given index does not exist, or exists in the prototype chain (and is not a setter) then
        /// a new property is created.
        /// </summary>
        /// <param name="index"> The array index of the property to set. </param>
        /// <param name="value"> The value to set the property to.  This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set.  This can happen if the property is read-only or if the object is sealed. </param>
        /// <returns> <c>false</c> if an error occurred. </returns>
        public bool SetPropertyValue(uint index, object value, bool throwOnError)
        {
            return SetPropertyValue(index, value, this, throwOnError);
        }

        /// <summary>
        /// Sets the value of the property with the given array index.  If a property with the
        /// given index does not exist, or exists in the prototype chain (and is not a setter) then
        /// a new property is created.
        /// </summary>
        /// <param name="index"> The array index of the property to set. </param>
        /// <param name="value"> The value to set the property to.  This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a setter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set.  This can happen if the property is read-only or if the object is sealed. </param>
        /// <returns> <c>false</c> if an error occurred. </returns>
        public virtual bool SetPropertyValue(uint index, object value, object thisValue, bool throwOnError)
        {
            string indexStr = index.ToString();
            if ((thisValue != null && thisValue != this) || (this.flags & ObjectFlags.ImplicitWrapper) != 0)
                return SetPropertyValueWithReceiver(indexStr, value, UnwrapReceiver(thisValue ?? this), throwOnError);
            if (!SetPropertyValueIfExists(indexStr, value, thisValue, throwOnError, out bool exists))
                return false;
            if (exists == false)
            {
                // The property doesn't exist - add it.
                return AddProperty(indexStr, value, PropertyAttributes.FullAccess, throwOnError);
            }
            return true;
        }

        /// <summary>
        /// Sets the value of the property with the given name.  If a property with the given name
        /// does not exist, or exists in the prototype chain (and is not a setter) then a new
        /// property is created.
        /// </summary>
        /// <param name="key"> The property key of the property to set. </param>
        /// <param name="value"> The value to set the property to.  This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set (i.e. if the property is read-only or if the object is not extensible and a new
        /// property needs to be created). </param>
        /// <returns> <c>false</c> if <paramref name="throwOnError"/> is false and an error
        /// occurred; <c>true</c> otherwise. </returns>
        public bool SetPropertyValue(object key, object value, bool throwOnError)
        {
            return SetPropertyValue(key, value, this, throwOnError);
        }

        /// <summary>
        /// Sets the value of the property with the given name.  If a property with the given name
        /// does not exist, or exists in the prototype chain (and is not a setter) then a new
        /// property is created.
        /// </summary>
        /// <param name="key"> The property key of the property to set. </param>
        /// <param name="value"> The value to set the property to.  This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a setter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set (i.e. if the property is read-only or if the object is not extensible and a new
        /// property needs to be created). </param>
        /// <returns> <c>false</c> if <paramref name="throwOnError"/> is false and an error
        /// occurred; <c>true</c> otherwise. </returns>
        public virtual bool SetPropertyValue(object key, object value, object thisValue, bool throwOnError)
        {
            // Check if the property is an indexed property.
            uint arrayIndex = ArrayInstance.ParseArrayIndex(key);
            if (arrayIndex != uint.MaxValue)
                return SetPropertyValue(arrayIndex, value, thisValue, throwOnError);

            if ((thisValue != null && thisValue != this) || (this.flags & ObjectFlags.ImplicitWrapper) != 0)
                return SetPropertyValueWithReceiver(key, value, UnwrapReceiver(thisValue ?? this), throwOnError);
            if (!SetPropertyValueIfExists(key, value, thisValue, throwOnError, out bool exists))
                return false;
            if (exists == false)
            {
                // The property doesn't exist - add it.
                return AddProperty(key, value, PropertyAttributes.FullAccess, throwOnError);
            }
            return true;
        }

        /// <summary>
        /// Sets the value of the property with the given name.  If a property with the given name
        /// does not exist, or exists in the prototype chain (and is not a setter) then a new
        /// property is created.
        /// </summary>
        /// <param name="propertyReference"> The name of the property to set. </param>
        /// <param name="value"> The value to set the property to.  This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set (i.e. if the property is read-only or if the object is not extensible and a new
        /// property needs to be created). </param>
        /// <returns> <c>false</c> if <paramref name="throwOnError"/> is false and an error
        /// occurred; <c>true</c> otherwise. </returns>
        public bool SetPropertyValue(PropertyReference propertyReference, object value, bool throwOnError)
        {
            return SetPropertyValue(propertyReference, value, this, throwOnError);
        }

        /// <summary>
        /// Sets the value of the property with the given name.  If a property with the given name
        /// does not exist, or exists in the prototype chain (and is not a setter) then a new
        /// property is created.
        /// </summary>
        /// <param name="propertyReference"> The name of the property to set. </param>
        /// <param name="value"> The value to set the property to.  This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a setter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set (i.e. if the property is read-only or if the object is not extensible and a new
        /// property needs to be created). </param>
        /// <returns> <c>false</c> if <paramref name="throwOnError"/> is false and an error
        /// occurred; <c>true</c> otherwise. </returns>
        public virtual bool SetPropertyValue(PropertyReference propertyReference, object value, object thisValue, bool throwOnError)
        {
            if ((thisValue != null && thisValue != this) || (this.flags & ObjectFlags.ImplicitWrapper) != 0)
                return SetPropertyValueWithReceiver(propertyReference.Name, value, UnwrapReceiver(thisValue ?? this), throwOnError);

            // Fast path: a writable data property of this object, or the creation of a property,
            // as it was the last time for an object of this schema.
            if (TrySetCachedPropertyValue(propertyReference, value))
                return true;

            var propertyInfo = this.schema.GetPropertyIndexAndAttributes(propertyReference.Name);
            if (propertyInfo.Exists == true)
            {
                // The property exists; it can be cached as long as it is not read-only or an accessor property.
                if ((propertyInfo.Attributes & (PropertyAttributes.Writable | PropertyAttributes.IsAccessorProperty | PropertyAttributes.IsLengthProperty)) != PropertyAttributes.Writable)
                    return this.SetPropertyValue(propertyReference.Name, value, thisValue, throwOnError);

                // The property can be cached.
                propertyReference.CacheOwnProperty(this.schema, propertyInfo.Index, isAccessor: false, isWritable: true);
                this.propertyValues[propertyInfo.Index] = value ?? Undefined.Value;
                return true;
            }

            // The property is in the prototype chain or does not exist.  If the assignment creates
            // a property of this object, the change of schema is cached, as long as the prototype
            // chain has at most two (ordinary) objects, and the new schema is shared (a schema of a
            // single object must not be given to others).
            var oldSchema = this.schema;
            var prototype1 = this.prototype;
            var prototype2 = prototype1?.prototype;
            bool result = this.SetPropertyValue(propertyReference.Name, value, thisValue, throwOnError);
            if (this.schema != oldSchema && this.schema.IsShared && oldSchema.IsShared && this.prototype == prototype1 &&
                (prototype1 == null || (HasOrdinaryNamedProperties(prototype1) && prototype1.prototype == prototype2 &&
                    IsWritableOrMissing(prototype1, propertyReference.Name) &&
                    (prototype2 == null || (HasOrdinaryNamedProperties(prototype2) && prototype2.prototype == null &&
                        IsWritableOrMissing(prototype2, propertyReference.Name))))))
            {
                var addedInfo = this.schema.GetPropertyIndexAndAttributes(propertyReference.Name);
                if (addedInfo.Exists && addedInfo.Attributes == PropertyAttributes.FullAccess && addedInfo.Index == this.schema.NextValueIndex - 1)
                    propertyReference.AddEntry(PropertyReference.CacheEntry.Add(oldSchema, this.schema, addedInfo.Index, prototype1?.schema, prototype2?.schema));
            }
            return result;
        }

        /// <summary>
        /// Sets the value of the given property.  If a property with the given name exists, but
        /// only in the prototype chain, then a new property is created (unless the property is a
        /// setter, in which case the setter is called and no property is created).  If the
        /// property does not exist at all, then no property is created and the method returns
        /// <c>false</c>.  This method is used to set the value of a variable reference within a
        /// with statement.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). Cannot be an array index. </param>
        /// <param name="value"> The desired value of the property. This must be a javascript
        /// primitive (double, string, etc) or a class derived from <see cref="ObjectInstance"/>. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a setter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set (i.e. if the property is read-only or if the object is not extensible and a new
        /// property needs to be created). </param>
        /// <param name="exists"> Set to <c>true</c> if the property value exists; <c>false</c> otherwise. </param>
        /// <returns> <c>false</c> if <paramref name="throwOnError"/> is false and an error
        /// occurred; <c>true</c> otherwise. </returns>
        internal bool SetPropertyValueIfExists(object key, object value, object thisValue, bool throwOnError, out bool exists)
        {
            // Do not store nulls - null represents a non-existant value.
            value = value ?? Undefined.Value;

            // Retrieve information about the property.
            var property = this.schema.GetPropertyIndexAndAttributes(key);
            if (property.Exists == true)
            {
                exists = true;

                // Check if the property is read-only.
                if (property.IsWritable == false)
                {
                    // The property is read-only.
                    if (throwOnError == true)
                        throw new JavaScriptException(ErrorType.TypeError, string.Format("The property '{0}' is read-only.", key));
                    return false;
                }

                if ((property.Attributes & (PropertyAttributes.IsAccessorProperty | PropertyAttributes.IsLengthProperty)) == 0)
                {
                    // The property contains a simple value.  Set the property value.
                    this.propertyValues[property.Index] = value;
                }
                else if (property.IsAccessor == true)
                {
                    // The property contains an accessor function.  Set the property value by calling the accessor.
                    ((PropertyAccessorValue)this.propertyValues[property.Index]).SetValue(thisValue, value);
                }
                else
                {
                    // Otherwise, the property is the "magic" length property.  The value is
                    // converted twice (ArraySetLength), and the conversions can make the length
                    // read-only.
                    uint lengthUint32 = TypeConverter.ToUint32(value);
                    double length = TypeConverter.ToNumber(value);
                    if (length != (double)lengthUint32)
                        throw new JavaScriptException(ErrorType.RangeError, "Invalid array length");
                    return ((ArrayInstance)this).TrySetLength(lengthUint32, throwOnError);
                }
                return true;
            }

            // Search the prototype chain for a accessor function.  If one is found, it will
            // prevent the creation of a new property.
            bool propertyExistsInPrototype = false;
            ObjectInstance prototypeObject = this.prototype;
            while (prototypeObject != null)
            {
                // A typed array handles numeric keys itself (its [[Set]] is called with this
                // object as the receiver).
                if (prototypeObject is TypedArrayInstance typedArray && TypedArrayInstance.IsNumericKey(key))
                {
                    exists = true;
                    return typedArray.SetPropertyValue(key, value, thisValue, throwOnError);
                }

                // A proxy handles [[Set]] itself (its set trap is called).
                if (prototypeObject is IProxyInstance)
                {
                    exists = true;
                    return prototypeObject.SetPropertyValue(key, value, thisValue, throwOnError);
                }

                var descriptor = prototypeObject.GetOwnPropertyDescriptor(key);
                if (descriptor.Exists == true)
                {
                    if (descriptor.IsAccessor == true)
                    {
                        // The property contains an accessor function.  Set the property value by calling the accessor.
                        ((PropertyAccessorValue)descriptor.Value).SetValue(thisValue, value);
                        exists = true;
                        return true;
                    }
                    if (descriptor.IsWritable == false)
                    {
                        // An inherited read-only property prevents the creation of a new property.
                        exists = true;
                        if (throwOnError == true)
                            throw new JavaScriptException(ErrorType.TypeError, string.Format("The property '{0}' is read-only.", key));
                        return false;
                    }
                    propertyExistsInPrototype = true;
                    break;
                }
                prototypeObject = prototypeObject.prototype;
            }

            // If the property exists in the prototype, create a new property.
            if (propertyExistsInPrototype == true)
            {
                AddProperty(key, value, PropertyAttributes.FullAccess, throwOnError);
                exists = true;
                return true;
            }

            // The property does not exist.
            exists = false;
            return true;
        }
        
        /// <summary>
        /// Implements OrdinarySet for a receiver that is not this object (e.g. from Reflect.set,
        /// a proxy without a set trap, or a property set through the prototype chain).
        /// </summary>
        /// <param name="key"> The property key. </param>
        /// <param name="value"> The value to set. </param>
        /// <param name="receiver"> The receiver (the this value of a setter). </param>
        /// <param name="throwOnError"> <c>true</c> to throw a TypeError if the property cannot
        /// be set. </param>
        /// <returns> <c>false</c> if the property could not be set. </returns>
        internal bool SetPropertyValueWithReceiver(object key, object value, object receiver, bool throwOnError)
        {
            value = value ?? Undefined.Value;
            var ownDescriptor = GetOwnPropertyDescriptor(key);
            if (!ownDescriptor.Exists)
            {
                var parent = this.Prototype;
                if (parent != null)
                    return parent.SetPropertyValue(key, value, receiver, throwOnError);
                ownDescriptor = new PropertyDescriptor(Undefined.Value, PropertyAttributes.FullAccess);
            }
            if (ownDescriptor.IsAccessor)
            {
                var setter = ((PropertyAccessorValue)ownDescriptor.Value).Setter;
                if (setter == null)
                    return SetFailed(key, throwOnError);
                setter.CallLateBound(receiver, value);
                return true;
            }
            if (!ownDescriptor.IsWritable || !(receiver is ObjectInstance receiverObject))
                return SetFailed(key, throwOnError);
            var existingDescriptor = receiverObject.GetOwnPropertyDescriptor(key);
            if (existingDescriptor.Exists)
            {
                if (existingDescriptor.IsAccessor || !existingDescriptor.IsWritable)
                    return SetFailed(key, throwOnError);
                return receiverObject.DefineProperty(key, new PropertyDescriptor(value, existingDescriptor.Attributes), throwOnError);
            }
            return receiverObject.DefineProperty(key, new PropertyDescriptor(value, PropertyAttributes.FullAccess), throwOnError);
        }

        /// <summary>
        /// Marks this object as a wrapper that was created to access a property of a primitive
        /// value.
        /// </summary>
        internal void MarkAsImplicitWrapper()
        {
            this.flags |= ObjectFlags.ImplicitWrapper;
        }

        /// <summary>
        /// Returns the primitive value of a wrapper that was created to access a property of a
        /// primitive value, or the given value unchanged otherwise.  This is the receiver
        /// (GetThisValue) of the property access.
        /// </summary>
        /// <param name="thisValue"> The receiver of a property access. </param>
        /// <returns> The receiver to pass to getters, setters and proxy traps. </returns>
        internal static object UnwrapReceiver(object thisValue)
        {
            if (thisValue is ObjectInstance obj && (obj.flags & ObjectFlags.ImplicitWrapper) != 0)
            {
                switch (obj)
                {
                    case NumberInstance number: return number.Value;
                    case StringInstance str: return str.Value;
                    case BooleanInstance boolean: return boolean.Value;
                    case SymbolInstance symbol: return symbol.SymbolValue;
                    case BigIntInstance bigInt: return bigInt.Value;
                }
            }
            return thisValue;
        }

        /// <summary>
        /// Throws a TypeError if <paramref name="throwOnError"/> is <c>true</c>, and otherwise
        /// returns <c>false</c>.
        /// </summary>
        private static bool SetFailed(object key, bool throwOnError)
        {
            if (throwOnError)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot assign to property '{TypeConverter.ToString(key)}'.");
            return false;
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
        public virtual bool Delete(uint index, bool throwOnError)
        {
            string indexStr = index.ToString();

            // Retrieve the attributes for the property.
            var propertyInfo = this.schema.GetPropertyIndexAndAttributes(indexStr);
            if (propertyInfo.Exists == false)
                return true;    // Property doesn't exist - delete succeeded!

            // Check if the property can be deleted.
            if (propertyInfo.IsConfigurable == false)
            {
                if (throwOnError == true)
                    throw new JavaScriptException(ErrorType.TypeError, string.Format("The property '{0}' cannot be deleted.", indexStr));
                return false;
            }

            // Delete the property.
            this.schema = this.schema.DeleteProperty(indexStr);
            return true;
        }

        /// <summary>
        /// Deletes the property with the given name.
        /// </summary>
        /// <param name="key"> The property key of the property to delete. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set because the property was marked as non-configurable.  </param>
        /// <returns> <c>true</c> if the property was successfully deleted, or if the property did
        /// not exist; <c>false</c> if the property was marked as non-configurable and
        /// <paramref name="throwOnError"/> was <c>false</c>. </returns>
        public virtual bool Delete(object key, bool throwOnError)
        {
            // Check if the property is an indexed property.
            uint arrayIndex = ArrayInstance.ParseArrayIndex(key);
            if (arrayIndex != uint.MaxValue)
                return Delete(arrayIndex, throwOnError);

            // Retrieve the attributes for the property.
            var propertyInfo = this.schema.GetPropertyIndexAndAttributes(key);
            if (propertyInfo.Exists == false)
                return true;    // Property doesn't exist - delete succeeded!

            // Check if the property can be deleted.
            if (propertyInfo.IsConfigurable == false)
            {
                if (throwOnError == true)
                    throw new JavaScriptException(ErrorType.TypeError, string.Format("The property '{0}' cannot be deleted.", key));
                return false;
            }

            // Delete the property.
            this.schema = this.schema.DeleteProperty(key);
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
        public virtual bool DefineProperty(object key, PropertyDescriptor descriptor, bool throwOnError)
        {
            // Retrieve info on the property.
            var current = this.schema.GetPropertyIndexAndAttributes(key);

            if (current.Exists == false)
            {
                // Create a new property.
                return AddProperty(key, descriptor.Value, descriptor.Attributes, throwOnError);
            }

            // If the current property is not configurable, then the only change that is allowed is
            // a change from one simple value to another (i.e. accessor changes are not allowed) and
            // only if the writable attribute is currently set.
            if (!PropertyDescriptor.IsCompatible(descriptor, new PropertyDescriptor(this.propertyValues[current.Index], current.Attributes)))
            {
                if (throwOnError == true)
                    throw new JavaScriptException(ErrorType.TypeError, string.Format("The property '{0}' is non-configurable.", key));
                return false;
            }

            // Set the property attributes.
            if (descriptor.Attributes != current.Attributes)
                this.schema = this.schema.SetPropertyAttributes(key, descriptor.Attributes);

            // Set the property value.
            this.propertyValues[current.Index] = descriptor.Value;

            return true;
        }

        /// <summary>
        /// Checks whether the given descriptor is compatible with the current descriptor.
        /// </summary>
        /// <param name="isExtensible"> Indicates whether the target object is extensible. </param>
        /// <param name="descriptor"> The new descriptor. </param>
        /// <param name="current"> The descriptor corresponding to the currently existing property. </param>
        /// <returns> <c>true</c> if the new descriptor is compatible with the old one; <c>false</c> otherwise. </returns>
        internal static bool IsCompatiblePropertyDescriptor(bool isExtensible, PropertyDescriptor descriptor, PropertyDescriptor current)
        {
            // If the current property doesn't exist, then the new descriptor is always compatible,
            // unless isExtensible is false.
            if (!current.Exists)
                return isExtensible;

            // If the current property is not configurable, then the only change that is allowed is
            // a change from one simple value to another (i.e. accessor changes are not allowed) and
            // only if the writable attribute is currently set.
            return PropertyDescriptor.IsCompatible(descriptor, current);
        }

        /// <summary>
        /// Adds a property to this object.  The property must not already exist.
        /// </summary>
        /// <param name="key"> The property key of the property to add. </param>
        /// <param name="value"> The desired value of the property.  This can be a
        /// <see cref="PropertyAccessorValue"/>. </param>
        /// <param name="attributes"> Attributes describing how the property may be modified. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be added (i.e. if the object is not extensible). </param>
        /// <returns> <c>true</c> if the property was successfully added; <c>false</c> otherwise. </returns>
        private bool AddProperty(object key, object value, PropertyAttributes attributes, bool throwOnError)
        {
            // Make sure adding a property is allowed.
            if (this.IsExtensible == false)
            {
                if (throwOnError == true)
                    throw new JavaScriptException(ErrorType.TypeError, string.Format("The property '{0}' cannot be created as the object is not extensible.", key));
                return false;
            }

            // To avoid running out of memory, restrict the number of properties.
            if (this.schema.PropertyCount == 16384)
                throw new JavaScriptException(ErrorType.Error, "Maximum number of named properties reached.");

            // Do not store nulls - null represents a non-existant value.
            value = value ?? Undefined.Value;

            // Remember if an array index property was added (see MayHaveIndexedProperties).
            if (key is string keyString && keyString.Length > 0 && keyString[0] >= '0' && keyString[0] <= '9' &&
                ArrayInstance.ParseArrayIndex(keyString) != uint.MaxValue)
                this.flags |= ObjectFlags.HasIndexedProperties;

            // Add a new property to the schema.
            this.schema = this.schema.AddProperty(key, attributes, keepShared: this is GlobalObject);

            // Check if the value array needs to be resized.
            int propertyIndex = this.schema.NextValueIndex - 1;
            if (propertyIndex >= this.propertyValues.Length)
                Array.Resize(ref this.propertyValues, this.propertyValues.Length * 2);

            // Set the value of the property.
            this.propertyValues[propertyIndex] = value;

            // Success.
            return true;
        }

        /// <summary>
        /// Sets a property value and attributes, or adds a new property if it doesn't already
        /// exist.  Any existing attributes are ignored (and not modified).
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <param name="value"> The intended value of the property. </param>
        /// <param name="attributes"> Attributes that indicate whether the property is writable,
        /// configurable and enumerable. </param>
        /// <param name="overwriteAttributes"> Indicates whether to overwrite any existing attributes. </param>
        internal void FastSetProperty(object key, object value, PropertyAttributes attributes = PropertyAttributes.Sealed, bool overwriteAttributes = false)
        {
            int index = this.schema.GetPropertyIndex(key);
            if (index < 0)
            {
                // The property is doesn't exist - add a new property.
                AddProperty(key, value, attributes, false);
                return;
            }
            if (overwriteAttributes == true)
                this.schema = this.schema.SetPropertyAttributes(key, attributes);
            this.propertyValues[index] = value;
        }

        /// <summary>
        /// Sets up multiple properties at once. Can only be called on an empty object.
        /// </summary>
        /// <param name="properties"> The list of properties to set. </param>
        public void InitializeProperties(IEnumerable<PropertyNameAndValue> properties)
        {
            if (this.schema.NextValueIndex != 0)
                throw new InvalidOperationException("This method can only be called on an empty object (one with no properties).");

            if (this.propertyValues.Length < properties.Count())
                this.propertyValues = new object[properties.Count()];
            // The schema is found (or created) by following the transitions of the shared
            // schemas, so that the built-in objects of all engines have the same schemas.
            var schema = this.schema;
            int nextValueIndex = 0;
            foreach (var property in properties)
            {
                this.propertyValues[nextValueIndex++] = property.Value;
                schema = schema.AddProperty(property.Key, property.Attributes, keepShared: true);
            }
            this.schema = schema;
        }

        /// <summary>
        /// Initializes a property to be <c>undefined</c>, if the property doesn't exist.
        /// If it does exist, then this method does nothing.
        /// </summary>
        /// <param name="key"> The property key of the property. </param>
        /// <param name="attributes"> The attributes of the new property, if it doesn't exist. </param>
        public void InitializeMissingProperty(object key, PropertyAttributes attributes)
        {
            // Retrieve info on the property.
            var current = this.schema.GetPropertyIndexAndAttributes(key);

            if (current.Exists == false)
            {
                // Create a new property.
                AddProperty(key, Undefined.Value, attributes, false);
            }
        }


        //     OTHERS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns a primitive value that represents the current object.  Used by the addition and
        /// equality operators.
        /// </summary>
        /// <param name="typeHint"> Indicates the preferred type of the result. </param>
        /// <returns> A primitive value that represents the current object. </returns>
        internal object GetPrimitiveValue(PrimitiveTypeHint typeHint)
        {
            // The first step is to try calling the @@toPrimitive symbol.
            string hintStr;
            switch (typeHint)
            {
                case PrimitiveTypeHint.None:
                    hintStr = "default";
                    break;
                case PrimitiveTypeHint.Number:
                    hintStr = "number";
                    break;
                case PrimitiveTypeHint.String:
                    hintStr = "string";
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported PrimitiveTypeHint value '{typeHint}'.");
            }
            // GetMethod: undefined and null are skipped, other non-callable values throw.
            var toPrimitive = GetPropertyValue(Symbol.ToPrimitive);
            if (toPrimitive != null && toPrimitive != Undefined.Value && toPrimitive != Null.Value)
            {
                if (!(toPrimitive is FunctionInstance toPrimitiveFunction))
                    throw new JavaScriptException(ErrorType.TypeError, "Symbol.toPrimitive is not a function.");
                object toPrimitiveResult = toPrimitiveFunction.CallLateBound(this, hintStr);
                // Return value must be primitive.
                if (TypeUtilities.IsPrimitive(toPrimitiveResult) == false)
                    throw new JavaScriptException(ErrorType.TypeError, "Cannot convert object to primitive value.");
                return toPrimitiveResult;
            }

            // If that didn't work.
            return GetPrimitiveValuePreES6(typeHint);
        }

        /// <summary>
        /// Returns a primitive value that represents the current object, without using the
        /// @@toPrimitive symbol.
        /// </summary>
        /// <param name="typeHint"> Indicates the preferred type of the result. </param>
        /// <returns> A primitive value that represents the current object. </returns>
        internal object GetPrimitiveValuePreES6(PrimitiveTypeHint typeHint)
        {
            if (typeHint == PrimitiveTypeHint.None || typeHint == PrimitiveTypeHint.Number)
            {

                // Try calling valueOf().
                object valueOfResult;
                if (TryCallMemberFunction(out valueOfResult, "valueOf") == true)
                {
                    // Return value must be primitive.
                    if (valueOfResult is double || TypeUtilities.IsPrimitive(valueOfResult) == true)
                        return valueOfResult;
                }

                // Try calling toString().
                object toStringResult;
                if (TryCallMemberFunction(out toStringResult, "toString") == true)
                {
                    // Return value must be primitive.
                    if (toStringResult is string || TypeUtilities.IsPrimitive(toStringResult) == true)
                        return toStringResult;
                }

            }
            else
            {

                // Try calling toString().
                object toStringResult;
                if (TryCallMemberFunction(out toStringResult, "toString") == true)
                {
                    // Return value must be primitive.
                    if (toStringResult is string || TypeUtilities.IsPrimitive(toStringResult) == true)
                        return toStringResult;
                }

                // Try calling valueOf().
                object valueOfResult;
                if (TryCallMemberFunction(out valueOfResult, "valueOf") == true)
                {
                    // Return value must be primitive.
                    if (valueOfResult is double || TypeUtilities.IsPrimitive(valueOfResult) == true)
                        return valueOfResult;
                }

            }

            throw new JavaScriptException(ErrorType.TypeError, "Attempted conversion of the object to a primitive value failed.  Check the toString() and valueOf() functions.");
        }

        /// <summary>
        /// Calls the function with the given name.  The function must exist on this object or an
        /// exception will be thrown.
        /// </summary>
        /// <param name="functionName"> The name of the function to call (or a symbol). </param>
        /// <param name="parameters"> The parameters to pass to the function. </param>
        /// <returns> The result of calling the function. </returns>
        public object CallMemberFunction(object functionName, params object[] parameters)
        {
            var function = GetPropertyValue(TypeConverter.ToPropertyKey(functionName));
            if (function == null)
                throw new JavaScriptException(ErrorType.TypeError, string.Format("Object {0} has no method '{1}'", this.ToString(), functionName));
            if ((function is FunctionInstance) == false)
                throw new JavaScriptException(ErrorType.TypeError, string.Format("Property '{1}' of object {0} is not a function", this.ToString(), functionName));
            return ((FunctionInstance)function).CallLateBound(this, parameters);
        }

        /// <summary>
        /// Calls the function with the given name.
        /// </summary>
        /// <param name="result"> The result of calling the function. </param>
        /// <param name="key"> The name or symbol of the function to call. </param>
        /// <param name="parameters"> The parameters to pass to the function. </param>
        /// <returns> <c>true</c> if the function was called successfully; <c>false</c> otherwise. </returns>
        public bool TryCallMemberFunction(out object result, object key, params object[] parameters)
        {
            var function = GetPropertyValue(TypeConverter.ToPropertyKey(key));
            if ((function is FunctionInstance) == false)
            {
                result = null;
                return false;
            }
            result = ((FunctionInstance)function).CallLateBound(this, parameters);
            return true;
        }

        /// <summary>
        /// Returns a string representing this object.
        /// </summary>
        /// <returns> A string representing this object. </returns>
        public override string ToString()
        {
            try
            {
                // Does a toString method/property exist?
                if (HasProperty("toString") == true)
                {
                    // Call the toString() method.
                    var result = CallMemberFunction("toString");

                    // Make sure we don't recursively loop forever.
                    if (result == this)
                        return "<error>";

                    // Convert to a string.
                    return TypeConverter.ToString(result);
                }
                else
                {
                    // Otherwise, return the type name.
                    var constructor = this["constructor"];
                    if (constructor is FunctionInstance)
                        return string.Format("[{0}]", ((FunctionInstance) constructor).Name);
                    return "<unknown>";
                }
            }
            catch (JavaScriptException)
            {
                return "<error>";
            }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Determines if a property with the given name exists on this object.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="thisObject"> The object that is being operated on. </param>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> <c>true</c> if a property with the given name exists on this object,
        /// <c>false</c> otherwise. </returns>
        /// <remarks> Objects in the prototype chain are not considered. </remarks>
        [JSInternalFunction(Name = "hasOwnProperty", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static bool HasOwnProperty(ScriptEngine engine, object thisObject, object key)
        {
            key = TypeConverter.ToPropertyKey(key);
            TypeUtilities.VerifyThisObject(engine, thisObject, "hasOwnProperty");
            return TypeConverter.ToObject(engine, thisObject).GetOwnPropertyDescriptor(key).Exists;
        }

        /// <summary>
        /// Determines if this object is in the prototype chain of the given object.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="thisObject"> The object that is being operated on. </param>
        /// <param name="obj"> The object to check. </param>
        /// <returns> <c>true</c> if this object is in the prototype chain of the given object;
        /// <c>false</c> otherwise. </returns>
        [JSInternalFunction(Name = "isPrototypeOf", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static bool IsPrototypeOf(ScriptEngine engine, object thisObject, object obj)
        {
            if ((obj is ObjectInstance) == false)
                return false;
            TypeUtilities.VerifyThisObject(engine, thisObject, "isPrototypeOf");
            var obj2 = obj as ObjectInstance;
            while (true)
            {
                obj2 = obj2.Prototype;
                if (obj2 == null)
                    return false;
                if (obj2 == thisObject)
                    return true;
            }
        }

        /// <summary>
        /// Determines if a property with the given name exists on this object and is enumerable.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="thisObject"> The object that is being operated on. </param>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> <c>true</c> if a property with the given name exists on this object and is
        /// enumerable, <c>false</c> otherwise. </returns>
        /// <remarks> Objects in the prototype chain are not considered. </remarks>
        [JSInternalFunction(Name = "propertyIsEnumerable", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static bool PropertyIsEnumerable(ScriptEngine engine, object thisObject, object key)
        {
            key = TypeConverter.ToPropertyKey(key);
            TypeUtilities.VerifyThisObject(engine, thisObject, "propertyIsEnumerable");
            var property = TypeConverter.ToObject(engine, thisObject).GetOwnPropertyDescriptor(key);
            return property.Exists && property.IsEnumerable;
        }

        /// <summary>
        /// Returns a locale-dependant string representing the current object.
        /// </summary>
        /// <returns> Returns a locale-dependant string representing the current object. </returns>
        public string ToLocaleString()
        {
            return TypeConverter.ToString(CallMemberFunction("toString"));
        }

        /// <summary>
        /// Calls the toString method of the "this" value, which is not converted to an object
        /// (Object.prototype.toLocaleString).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="thisObject"> The value of "this". </param>
        /// <returns> The result of the toString method. </returns>
        [JSInternalFunction(Name = "toLocaleString", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        internal static object ToLocaleStringJS(ScriptEngine engine, object thisObject)
        {
            return InvokeMethod(engine, thisObject, "toString");
        }

        /// <summary>
        /// Calls the method with the given name of a value, which is passed as the "this" value
        /// without being converted to an object (Invoke).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="value"> The value whose method is called. </param>
        /// <param name="methodName"> The name of the method. </param>
        /// <returns> The result of the method. </returns>
        internal static object InvokeMethod(ScriptEngine engine, object value, string methodName)
        {
            if (TypeConverter.ToObject(engine, value).GetPropertyValue(methodName, value) is FunctionInstance function)
                return function.CallLateBound(value);
            throw new JavaScriptException(ErrorType.TypeError, $"Property '{methodName}' is not a function.");
        }

        /// <summary>
        /// Returns a primitive value associated with the object.
        /// </summary>
        /// <returns> A primitive value associated with the object. </returns>
        [JSInternalFunction(Name = "valueOf")]
        public ObjectInstance ValueOf()
        {
            return this;
        }

        /// <summary>
        /// Returns a string representing the current object.
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The value of the "this" keyword. </param>
        /// <returns> A string representing the current object. </returns>
        [JSInternalFunction(Name = "toString", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static string ToStringJS(ScriptEngine engine, object thisObject)
        {
            if (thisObject == null || thisObject == Undefined.Value)
                return "[object Undefined]";
            if (thisObject == Null.Value)
                return "[object Null]";
            var obj = TypeConverter.ToObject(engine, thisObject);

            // The built-in tag (IsArray sees through proxies, and throws for a revoked proxy).
            string builtinTag;
            if (ArrayConstructor.IsArray(obj))
                builtinTag = "Array";
            else if (obj is StringInstance)
                builtinTag = "String";
            else if (obj is ArgumentsInstance)
                builtinTag = "Arguments";
            else if (obj is FunctionInstance)
                builtinTag = "Function";
            else if (obj is ErrorInstance)
                builtinTag = "Error";
            else if (obj is BooleanInstance)
                builtinTag = "Boolean";
            else if (obj is NumberInstance)
                builtinTag = "Number";
            else if (obj is DateInstance)
                builtinTag = "Date";
            else if (obj is RegExpInstance)
                builtinTag = "RegExp";
            else
                builtinTag = "Object";

            // If the value of @@toStringTag is a string, use it to form the result.
            object tag = obj.GetPropertyValue(Symbol.ToStringTag);
            if (tag is string || tag is ConcatenatedString)
                return $"[object {tag}]";
            return $"[object {builtinTag}]";
        }

        /// <summary>
        /// Defines a getter on the object (Annex B.2.2.2).
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The value of the "this" keyword. </param>
        /// <param name="key"> The property key. </param>
        /// <param name="getter"> The getter function. </param>
        [JSInternalFunction(Name = "__defineGetter__", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static void DefineGetter(ScriptEngine engine, object thisObject, object key, object getter)
        {
            DefineAccessor(engine, thisObject, key, getter, "get");
        }

        /// <summary>
        /// Defines a setter on the object (Annex B.2.2.3).
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The value of the "this" keyword. </param>
        /// <param name="key"> The property key. </param>
        /// <param name="setter"> The setter function. </param>
        [JSInternalFunction(Name = "__defineSetter__", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static void DefineSetter(ScriptEngine engine, object thisObject, object key, object setter)
        {
            DefineAccessor(engine, thisObject, key, setter, "set");
        }

        /// <summary>
        /// Implements __defineGetter__ and __defineSetter__.
        /// </summary>
        private static void DefineAccessor(ScriptEngine engine, object thisObject, object key, object function, string kind)
        {
            var obj = TypeConverter.ToObject(engine, thisObject);
            if (!(function is FunctionInstance))
                throw new JavaScriptException(ErrorType.TypeError, $"Object.prototype.__define{(kind == "get" ? "Getter" : "Setter")}__: expecting function.");
            var attributes = engine.Object.Construct();
            attributes[kind] = function;
            attributes["enumerable"] = true;
            attributes["configurable"] = true;
            ObjectConstructor.DefineProperty(obj, key, attributes);
        }

        /// <summary>
        /// Gets the getter of a property of the object or its prototype chain (Annex B.2.2.4).
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The value of the "this" keyword. </param>
        /// <param name="key"> The property key. </param>
        /// <returns> The getter, or <c>undefined</c>. </returns>
        [JSInternalFunction(Name = "__lookupGetter__", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object LookupGetter(ScriptEngine engine, object thisObject, object key)
        {
            return LookupAccessor(engine, thisObject, key, getter: true);
        }

        /// <summary>
        /// Gets the setter of a property of the object or its prototype chain (Annex B.2.2.5).
        /// </summary>
        /// <param name="engine"> The current script environment. </param>
        /// <param name="thisObject"> The value of the "this" keyword. </param>
        /// <param name="key"> The property key. </param>
        /// <returns> The setter, or <c>undefined</c>. </returns>
        [JSInternalFunction(Name = "__lookupSetter__", Flags = JSFunctionFlags.HasEngineParameter | JSFunctionFlags.HasThisObject)]
        public static object LookupSetter(ScriptEngine engine, object thisObject, object key)
        {
            return LookupAccessor(engine, thisObject, key, getter: false);
        }

        /// <summary>
        /// Implements __lookupGetter__ and __lookupSetter__.
        /// </summary>
        private static object LookupAccessor(ScriptEngine engine, object thisObject, object key, bool getter)
        {
            var obj = TypeConverter.ToObject(engine, thisObject);
            key = TypeConverter.ToPropertyKey(key);
            while (obj != null)
            {
                var descriptor = obj.GetOwnPropertyDescriptor(key);
                if (descriptor.Exists)
                {
                    if (!descriptor.IsAccessor)
                        return Undefined.Value;
                    return (object)(getter ? descriptor.Getter : descriptor.Setter) ?? Undefined.Value;
                }
                obj = obj.Prototype;
            }
            return Undefined.Value;
        }



        //     ATTRIBUTE-BASED PROTOTYPE POPULATION
        //_________________________________________________________________________________________

        private class MethodGroup
        {
            public List<JSBinderMethod> Methods;
            public int Length;
            public PropertyAttributes PropertyAttributes;
        }

        /// <summary>
        /// A function found by <see cref="PopulateFunctions(Type, BindingFlags)"/>: what is the
        /// same for every object of a type, in any engine.
        /// </summary>
        private sealed class FunctionDefinition
        {
            public string Name;
            public int Length;
            public PropertyAttributes PropertyAttributes;
            public Jurassic.Compiler.Binder CallBinder;
            public Jurassic.Compiler.Binder AsyncCallBinder;
        }

        /// <summary>
        /// A [JSProperty] property found by <see cref="PopulateFunctions(Type, BindingFlags)"/>.
        /// </summary>
        private sealed class PropertyDefinition
        {
            public string Name;
            public Jurassic.Compiler.Binder Getter;
            public Jurassic.Compiler.Binder Setter;
            public PropertyAttributes PropertyAttributes;
        }

        /// <summary>
        /// The functions and properties that <see cref="PopulateFunctions(Type, BindingFlags)"/>
        /// adds to the objects of a type.
        /// </summary>
        private sealed class TypeDefinition
        {
            public FunctionDefinition[] Functions;
            public PropertyDefinition[] Properties;
        }

        // The definitions of the types populated so far.  They do not refer to any engine: the
        // binders receive the engine when they are called, so the binders (and the methods they
        // generate) are shared by all the objects of a type, in all engines.  A type whose
        // definition throws (e.g. inconsistent attributes) is not added, so it throws again.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<(Type, BindingFlags), TypeDefinition> typeDefinitions =
            new System.Collections.Concurrent.ConcurrentDictionary<(Type, BindingFlags), TypeDefinition>();

        /// <summary>
        /// Finds the asynchronous variants of the methods of a function: the methods of another
        /// [JSFunction] function that return tasks, named either like the .NET method followed by
        /// "Async" (e.g. GetContent and GetContentAsync) or like the function followed by "Async"
        /// (e.g. getContent and getContentAsync).  Each method must have a variant that takes the
        /// same script parameters (a trailing cancellation token is not a script parameter).
        /// </summary>
        /// <param name="functions"> The functions, by name. </param>
        /// <param name="groupsByMethodName"> The functions that have a method of a given .NET
        /// name, in the order of <paramref name="functions"/>. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="group"> The methods of the function. </param>
        /// <returns> The binder methods of the asynchronous variants, or <c>null</c> if the
        /// function has none. </returns>
        private static List<JSBinderMethod> FindAsyncVariants(Dictionary<string, MethodGroup> functions,
            Dictionary<string, List<MethodGroup>> groupsByMethodName, string name, MethodGroup group)
        {
            // A function whose methods return tasks has no asynchronous variant.
            foreach (var method in group.Methods)
                if (JSBinder.IsTaskType(method.ReturnType))
                    return null;

            // The function whose methods are the asynchronous variants: by .NET name, then by
            // script name.
            MethodGroup asyncGroup = null;
            if (groupsByMethodName.TryGetValue(group.Methods[0].Name + "Async", out var candidates))
            {
                foreach (var candidate in candidates)
                {
                    if (candidate != group)
                    {
                        asyncGroup = candidate;
                        break;
                    }
                }
            }
            if (asyncGroup == null)
                functions.TryGetValue(name + "Async", out asyncGroup);
            if (asyncGroup == null)
                return null;
            foreach (var method in asyncGroup.Methods)
                if (!JSBinder.IsTaskType(method.ReturnType))
                    return null;

            // Each method must have a variant with the same script parameters.
            var result = new List<JSBinderMethod>(group.Methods.Count);
            foreach (var method in group.Methods)
            {
                var expected = method.GetParameters();
                var variant = asyncGroup.Methods.FirstOrDefault(candidate =>
                {
                    var parameters = candidate.GetParameters();
                    if (parameters.Length != expected.Length)
                        return false;
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        if (parameters[i].ParameterType != expected[i].ParameterType ||
                            parameters[i].IsOptional != expected[i].IsOptional ||
                            !Equals(parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null, expected[i].HasDefaultValue ? expected[i].DefaultValue : null) ||
                            Attribute.IsDefined(parameters[i], typeof(ParamArrayAttribute)) != Attribute.IsDefined(expected[i], typeof(ParamArrayAttribute)))
                            return false;
                    }
                    return true;
                });
                if (variant == null)
                    throw new InvalidOperationException(string.Format("The asynchronous variant of {0} must take the same parameters (optionally followed by a CancellationToken).", (MethodBase)method));
                result.Add(new JSBinderMethod((MethodInfo)(MethodBase)variant, variant.Flags));
            }
            return result;
        }

        /// <summary>
        /// Populates the object with functions by searching a .NET type for methods marked with
        /// the [JSFunction] attribute.  Should be called only once at startup.  Also automatically
        /// populates properties marked with the [JSProperty] attribute.
        /// </summary>
        internal protected void PopulateFunctions()
        {
            PopulateFunctions(null);
        }

        /// <summary>
        /// Populates the object with functions by searching a .NET type for methods marked with
        /// the [JSFunction] attribute.  Should be called only once at startup.  Also automatically
        /// populates properties marked with the [JSProperty] attribute.
        /// </summary>
        /// <param name="type"> The type to search for methods. </param>
        internal protected void PopulateFunctions(Type type)
        {
            PopulateFunctions(type, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
        }

        /// <summary>
        /// Populates the object with functions by searching a .NET type for methods marked with
        /// the [JSFunction] attribute.  Should be called only once at startup.  Also automatically
        /// populates properties marked with the [JSProperty] attribute.
        /// </summary>
        /// <param name="type"> The type to search for methods. </param>
        /// <param name="bindingFlags"> The binding flags to use to search for properties and methods. </param>
        /// <remarks> The methods and properties of a type are found once; the objects of the type
        /// get new function objects, which share the binders. </remarks>
        internal protected void PopulateFunctions(Type type, BindingFlags bindingFlags)
        {
            if (type == null)
                type = this.GetType();
            var definition = typeDefinitions.GetOrAdd((type, bindingFlags), static key => CreateTypeDefinition(key.Item1, key.Item2));

            // Add the functions as properties of the object.
            var functionPrototype = this.Engine.Function.InstancePrototype;
            foreach (var functionDefinition in definition.Functions)
            {
                var function = new ClrFunction(functionPrototype, functionDefinition.CallBinder, functionDefinition.Name, functionDefinition.Length);
                function.AsyncCallBinder = functionDefinition.AsyncCallBinder;
                this.FastSetProperty(functionDefinition.Name, function, functionDefinition.PropertyAttributes);
            }

            // Define the properties.
            foreach (var propertyDefinition in definition.Properties)
            {
                var getter = propertyDefinition.Getter == null ? null : new ClrFunction(functionPrototype, propertyDefinition.Getter, propertyDefinition.Name, 0);
                var setter = propertyDefinition.Setter == null ? null : new ClrFunction(functionPrototype, propertyDefinition.Setter, propertyDefinition.Name, 1);
                var descriptor = new PropertyDescriptor(getter, setter, propertyDefinition.PropertyAttributes);
                this.DefineProperty(propertyDefinition.Name, descriptor, true);
            }
        }

        /// <summary>
        /// Searches a .NET type for methods marked with the [JSFunction] attribute and properties
        /// marked with the [JSProperty] attribute.
        /// </summary>
        /// <param name="type"> The type to search. </param>
        /// <param name="bindingFlags"> The binding flags to use to search for properties and methods. </param>
        /// <returns> The functions and properties to add to the objects of the type. </returns>
        private static TypeDefinition CreateTypeDefinition(Type type, BindingFlags bindingFlags)
        {
            // Group the methods on the given type by name.
            var functions = new Dictionary<string, MethodGroup>(20);
            var methods = type.GetMethods(bindingFlags);
            foreach (var method in methods)
            {
                // Make sure the method has the [JSInternalFunction] attribute.
                var attribute = (JSFunctionAttribute)Attribute.GetCustomAttribute(method, typeof(JSFunctionAttribute));
                if (attribute == null)
                    continue;

                // Determine the name of the method.
                string name;
                if (attribute.Name != null)
                    name = attribute.Name;
                else
                    name = method.Name;

                // Get a reference to the method group.
                MethodGroup methodGroup;
                if (functions.ContainsKey(name) == false)
                {
                    methodGroup = new MethodGroup { Methods = new List<JSBinderMethod>(1), Length = -1 };
                    functions.Add(name, methodGroup);
                }
                else
                    methodGroup = functions[name];

                // Internal functions return nulls as undefined.  (GetCustomAttribute returns a
                // new attribute object, so this does not affect other callers.)
                if (attribute is JSInternalFunctionAttribute)
                    attribute.Flags |= JSFunctionFlags.ConvertNullReturnValueToUndefined;

                // Add the method to the list.
                methodGroup.Methods.Add(new JSBinderMethod(method, attribute.Flags));

                // If the length doesn't equal -1, that indicates an explicit length has been set.
                // Make sure it is consistant with the other methods.
                if (attribute.Length >= 0)
                {
                    if (methodGroup.Length != -1 && methodGroup.Length != attribute.Length)
                        throw new InvalidOperationException(string.Format("Inconsistant Length property detected on {0}.", method));
                    methodGroup.Length = attribute.Length;
                }

                // Check property attributes.
                var descriptorAttributes = PropertyAttributes.Sealed;
                if (attribute.IsEnumerable)
                    descriptorAttributes |= PropertyAttributes.Enumerable;
                if (attribute.IsConfigurable)
                    descriptorAttributes |= PropertyAttributes.Configurable;
                if (attribute.IsWritable)
                    descriptorAttributes |= PropertyAttributes.Writable;
                if (methodGroup.Methods.Count > 1 && methodGroup.PropertyAttributes != descriptorAttributes)
                    throw new InvalidOperationException(string.Format("Inconsistant property attributes detected on {0}.", method));
                methodGroup.PropertyAttributes = descriptorAttributes;
            }

            // The functions that have a method of a given .NET name (used to find asynchronous
            // variants).
            var groupsByMethodName = new Dictionary<string, List<MethodGroup>>();
            foreach (var methodGroup in functions.Values)
            {
                foreach (var method in methodGroup.Methods)
                {
                    if (!groupsByMethodName.TryGetValue(method.Name, out var groups))
                        groupsByMethodName.Add(method.Name, groups = new List<MethodGroup>(1));
                    if (groups.Count == 0 || groups[groups.Count - 1] != methodGroup)
                        groups.Add(methodGroup);
                }
            }

            // Create the binders of the functions.
            var functionDefinitions = new List<FunctionDefinition>(functions.Count);
            foreach (KeyValuePair<string, MethodGroup> pair in functions)
            {
                string name = pair.Key;
                MethodGroup methodGroup = pair.Value;
                var callBinder = new JSBinder(methodGroup.Methods);
                var asyncMethods = FindAsyncVariants(functions, groupsByMethodName, name, methodGroup);
                functionDefinitions.Add(new FunctionDefinition
                {
                    Name = name,
                    Length = methodGroup.Length,
                    PropertyAttributes = methodGroup.PropertyAttributes,
                    CallBinder = callBinder,
                    AsyncCallBinder = asyncMethods == null ? null : new JSBinder(asyncMethods) { IsAsyncVariant = true },
                });
            }

            var propertyDefinitions = new List<PropertyDefinition>();
            PropertyInfo[] properties = type.GetProperties(bindingFlags);
            foreach (PropertyInfo prop in properties)
            {
                var attribute = Attribute.GetCustomAttribute(prop, typeof(JSPropertyAttribute), false) as JSPropertyAttribute;
                if (attribute == null)
                    continue;

                // The property name.
                string name;
                if (attribute.Name != null)
                    name = attribute.Name;
                else
                    name = prop.Name;

                // The property getter.
                Jurassic.Compiler.Binder getter = null;
                if (prop.CanRead)
                {
                    var getMethod = prop.GetGetMethod(true);
                    getter = new JSBinder(new JSBinderMethod[] { new JSBinderMethod(getMethod) });
                }

                // The property setter.
                Jurassic.Compiler.Binder setter = null;
                if (prop.CanWrite)
                {
                    var setMethod = prop.GetSetMethod((bindingFlags & BindingFlags.NonPublic) != 0);
                    if (setMethod != null)
                        setter = new JSBinder(new JSBinderMethod[] { new JSBinderMethod(setMethod) });
                }

                // The property attributes.
                var descriptorAttributes = PropertyAttributes.Sealed;
                if (attribute.IsEnumerable)
                    descriptorAttributes |= PropertyAttributes.Enumerable;
                if (attribute.IsConfigurable)
                    descriptorAttributes |= PropertyAttributes.Configurable;

                propertyDefinitions.Add(new PropertyDefinition { Name = name, Getter = getter, Setter = setter, PropertyAttributes = descriptorAttributes });
            }

            return new TypeDefinition { Functions = functionDefinitions.ToArray(), Properties = propertyDefinitions.ToArray() };
        }

        /// <summary>
        /// Populates the object with properties by searching a .NET type for fields marked with
        /// the [JSField] attribute.  Should be called only once at startup.
        /// </summary>
        internal protected void PopulateFields()
        {
            PopulateFields(null);
        }

        /// <summary>
        /// Populates the object with properties by searching a .NET type for fields marked with
        /// the [JSField] attribute.  Should be called only once at startup.
        /// </summary>
        /// <param name="type"> The type to search for fields. </param>
        internal protected void PopulateFields(Type type)
        {
            if (type == null)
                type = this.GetType();

            // Find all fields with [JsField]
            foreach (var field in type.GetFields())
            {
                var attribute = (JSFieldAttribute)Attribute.GetCustomAttribute(field, typeof(JSFieldAttribute));
                if (attribute == null)
                    continue;
                this.FastSetProperty(field.Name, field.GetValue(this));
            }
        }
    }
}
