﻿using System;
using System.Collections.Generic;
using System.Linq;

namespace Jurassic.Library
{

    /// <summary>
    /// Represents a container for property names and attributes.
    /// </summary>
    /// <remarks>
    /// Schemas are shared by all engines in the process: objects that get the same properties in
    /// the same order have the same schema, in any engine, so that the caches of generated code
    /// (which may run in several engines on several threads at once) apply to all of them.  A
    /// shared schema never changes once it is visible to other threads: its properties
    /// dictionary is never modified, and its transitions are replaced with a single reference
    /// write (under a lock).  An object that grows past <see cref="MaxSharedPropertyCount"/>
    /// properties gets schemas of its own (not shared, and changed in place where possible), so
    /// that objects used as large maps cost no more than they did before.
    /// </remarks>
    internal sealed class HiddenClassSchema
    {
        /// <summary>
        /// The schema of ordinary objects with no properties: the root of the shared schemas.
        /// </summary>
        public static readonly HiddenClassSchema Empty = new HiddenClassSchema(new Dictionary<object, SchemaProperty>(), 0, 0, isShared: true);

        /// <summary>
        /// The schema of exotic objects (proxies, typed arrays, module namespaces) with no
        /// properties.  It is the root of a separate tree, so that an object with a schema of the
        /// tree of <see cref="Empty"/> is known to be an ordinary object.
        /// </summary>
        public static readonly HiddenClassSchema ExoticEmpty = new HiddenClassSchema(new Dictionary<object, SchemaProperty>(), 0, 0, isShared: true);

        // An object that would get a shared schema with more properties than this gets a schema
        // of its own instead (except if it asks to keep a shared schema).
        private const int MaxSharedPropertyCount = 128;

        // A lookup in a schema created by adding a property, whose properties dictionary has not
        // been created, checks the last added properties: at most this many, and only for the
        // first few lookups; then the dictionary is created.  (A schema that objects only pass
        // through while their properties are added does not need a dictionary.)
        private const int MaxLookupWalk = 8;
        private const int MaxWalkingLookups = 4;

        // The number of lookups that checked the added properties.  Several threads may update
        // it at once: an approximate count is enough.
        private int walkingLookups;

        // Properties.  For a shared schema the dictionary is never modified once it is set.
        private Dictionary<object, SchemaProperty> properties;

        // The property names in OrdinaryOwnPropertyKeys order, created on first use.
        private object[] orderedPropertyNames;

        // Transitions
        private readonly struct TransitionInfo : IEquatable<TransitionInfo>
        {
            public TransitionInfo(object key, PropertyAttributes attributes)
            {
                this.Key = key;
                this.Attributes = attributes;
            }

            public readonly object Key;
            public readonly PropertyAttributes Attributes;

            public bool Equals(TransitionInfo other)
            {
                return this.Attributes == other.Attributes && Equals(this.Key, other.Key);
            }

            public override bool Equals(object obj)
            {
                return obj is TransitionInfo other && Equals(other);
            }

            public override int GetHashCode()
            {
                return this.Key.GetHashCode() ^ (int)this.Attributes;
            }
        }

        // The transitions of a shared schema are replaced as a whole (copy on write) under a lock
        // on the schema, so they can be read without one.  Private schemas have none.
        private Dictionary<TransitionInfo, WeakReference<HiddenClassSchema>> addTransitions;
        private Dictionary<object, WeakReference<HiddenClassSchema>> deleteTransitions;
        private Dictionary<TransitionInfo, WeakReference<HiddenClassSchema>> modifyTransitions;

        // The index of the next value.
        private readonly int nextValueIndex;

        // The number of properties.
        private readonly int propertyCount;

        // Whether the schema can be used by several objects and threads.
        private readonly bool isShared;

        // Used to recreate the properties dictionary if properties == null.
        private HiddenClassSchema parent;
        private readonly TransitionInfo addPropertyTransitionInfo;

        /// <summary>
        /// Creates a new HiddenClassSchema instance from a modify or delete operation.
        /// </summary>
        private HiddenClassSchema(Dictionary<object, SchemaProperty> properties, int nextValueIndex, int propertyCount, bool isShared)
        {
            this.properties = properties;
            this.nextValueIndex = nextValueIndex;
            this.propertyCount = propertyCount;
            this.isShared = isShared;
        }

        /// <summary>
        /// Creates a new HiddenClassSchema instance from an add operation.
        /// </summary>
        private HiddenClassSchema(Dictionary<object, SchemaProperty> properties, int nextValueIndex, int propertyCount, bool isShared,
            HiddenClassSchema parent, TransitionInfo addPropertyTransitionInfo)
            : this(properties, nextValueIndex, propertyCount, isShared)
        {
            this.parent = parent;
            this.addPropertyTransitionInfo = addPropertyTransitionInfo;
        }

        /// <summary>
        /// Gets the number of properties defined in this schema.
        /// </summary>
        public int PropertyCount
        {
            get { return this.propertyCount; }
        }

        /// <summary>
        /// Indicates whether the schema can be used by several objects of several engines (it is
        /// never changed).  A schema that is not shared belongs to a single object.
        /// </summary>
        public bool IsShared
        {
            get { return this.isShared; }
        }

        /// <summary>
        /// Gets the index into the Values array of the next added property.
        /// </summary>
        public int NextValueIndex
        {
            get { return this.nextValueIndex; }
        }

        /// <summary>
        /// Enumerates the property names for this schema.
        /// </summary>
        /// <returns> An enumerable collection of property names. </returns>
        public IEnumerable<object> EnumeratePropertyNames()
        {
            var properties = GetProperties();
            if (!this.isShared)
                this.parent = null;     // Prevents the properties dictionary from being stolen while an enumeration is in progress.
            foreach (var pair in properties)
                yield return pair.Key;
        }

        /// <summary>
        /// Gets the property names for this schema in the order of OrdinaryOwnPropertyKeys:
        /// array indices in ascending order, then strings, then symbols.  The set of names of a
        /// schema never changes, so the ordered names are computed once.
        /// </summary>
        /// <returns> The ordered property names. Must not be modified. </returns>
        internal object[] GetOrderedPropertyNames()
        {
            if (this.orderedPropertyNames == null)
                this.orderedPropertyNames = ObjectInstance.OrderPropertyKeys(EnumeratePropertyNames()).ToArray();
            return this.orderedPropertyNames;
        }

        /// <summary>
        /// Enumerates the property names and values for this schema.
        /// </summary>
        /// <param name="values"> The array containing the property values. </param>
        /// <returns> An enumerable collection of property names and values. </returns>
        public IEnumerable<PropertyNameAndValue> EnumeratePropertyNamesAndValues(object[] values)
        {
            var properties = GetProperties();
            if (!this.isShared)
                this.parent = null;     // Prevents the properties dictionary from being stolen while an enumeration is in progress.
            foreach (var pair in properties)
                yield return new PropertyNameAndValue(pair.Key, values[pair.Value.Index], pair.Value.Attributes);
        }

        /// <summary>
        /// Gets the zero-based index of the property with the given name.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> The zero-based index of the property, or <c>-1</c> if a property with the
        /// given name does not exist. </returns>
        public int GetPropertyIndex(object key)
        {
            return GetPropertyIndexAndAttributes(key).Index;
        }

        /// <summary>
        /// Gets the zero-based index of the property with the given name and the attributes
        /// associated with the property.
        /// </summary>
        /// <param name="key"> The property key (either a string or a Symbol). </param>
        /// <returns> A structure containing the zero-based index of the property, or <c>-1</c> if a property with the
        /// given name does not exist. </returns>
        public SchemaProperty GetPropertyIndexAndAttributes(object key)
        {
            var properties = this.properties;
            if (properties == null && ++this.walkingLookups > MaxWalkingLookups)
                properties = GetProperties();
            if (properties == null)
            {
                // The schema was created by adding a property: check the last few added
                // properties, then the dictionary of the schema they were added to.
                var node = this;
                for (int steps = 0; ; steps++)
                {
                    properties = node.properties;
                    if (properties != null)
                        break;
                    if (Equals(node.addPropertyTransitionInfo.Key, key))
                        return new SchemaProperty(node.nextValueIndex - 1, node.addPropertyTransitionInfo.Attributes);
                    if (steps == MaxLookupWalk)
                    {
                        properties = GetProperties();
                        break;
                    }
                    node = node.parent;
                }
            }
            if (properties.TryGetValue(key, out SchemaProperty propertyInfo) == false)
                return SchemaProperty.Undefined;
            return propertyInfo;
        }

        /// <summary>
        /// Adds a property to the schema.
        /// </summary>
        /// <param name="key"> The property key of the property to add. </param>
        /// <param name="attributes"> The property attributes. </param>
        /// <param name="keepShared"> <c>true</c> to get a shared schema whatever the number of
        /// properties (for objects whose properties are known in advance, and the global object). </param>
        /// <returns> A new schema with the extra property. </returns>
        public HiddenClassSchema AddProperty(object key, PropertyAttributes attributes = PropertyAttributes.FullAccess, bool keepShared = false)
        {
            // Package the name and attributes into a struct.
            var transitionInfo = new TransitionInfo(key, attributes);

            if (this.isShared)
            {
                // Check if there is a transition to the schema already.
                var newSchema = FindTransition(this.addTransitions, transitionInfo);
                if (newSchema != null)
                    return newSchema;

                if (this.propertyCount >= MaxSharedPropertyCount && !keepShared)
                {
                    // The object gets a schema of its own.
                    var properties = new Dictionary<object, SchemaProperty>(GetProperties());
                    properties.Add(key, new SchemaProperty(this.nextValueIndex, attributes));
                    return new HiddenClassSchema(properties, this.nextValueIndex + 1, this.propertyCount + 1, isShared: false);
                }

                lock (this)
                {
                    newSchema = FindTransition(this.addTransitions, transitionInfo);
                    if (newSchema == null)
                    {
                        // The properties dictionary is created when it is needed.
                        newSchema = new HiddenClassSchema(null, this.nextValueIndex + 1, this.propertyCount + 1, isShared: true, this, transitionInfo);
                        this.addTransitions = AddTransition(this.addTransitions, transitionInfo, newSchema);
                    }
                    return newSchema;
                }
            }

            // A schema of a single object.
            if (this.parent == null)
            {
                // Create a new schema based on this one.  A complete copy must be made of the properties hashtable.
                var properties = new Dictionary<object, SchemaProperty>(GetProperties());
                properties.Add(key, new SchemaProperty(this.nextValueIndex, attributes));
                return new HiddenClassSchema(properties, this.nextValueIndex + 1, this.propertyCount + 1, isShared: false, this, transitionInfo);
            }
            else
            {
                // Create a new schema based on this one.  The properties hashtable is "given
                // away" so a copy does not have to be made.
                var properties = GetProperties();
                properties.Add(key, new SchemaProperty(this.nextValueIndex, attributes));
                var newSchema = new HiddenClassSchema(properties, this.nextValueIndex + 1, this.propertyCount + 1, isShared: false, this, transitionInfo);
                this.properties = null;
                return newSchema;
            }
        }

        /// <summary>
        /// Deletes a property from the schema.
        /// </summary>
        /// <param name="key"> The property key of the property to delete. </param>
        /// <returns> A new schema without the property. </returns>
        public HiddenClassSchema DeleteProperty(object key)
        {
            // Check if there is a transition to the schema already.
            var newSchema = FindTransition(this.deleteTransitions, key);
            if (newSchema != null)
                return newSchema;

            // Create a new schema based on this one.
            var properties = new Dictionary<object, SchemaProperty>(GetProperties());
            if (properties.Remove(key) == false)
                throw new InvalidOperationException(string.Format("The property '{0}' does not exist.", key));
            if (!this.isShared)
                return new HiddenClassSchema(properties, this.nextValueIndex, this.propertyCount - 1, isShared: false);

            lock (this)
            {
                newSchema = FindTransition(this.deleteTransitions, key);
                if (newSchema == null)
                {
                    newSchema = new HiddenClassSchema(properties, this.nextValueIndex, this.propertyCount - 1, isShared: true);
                    this.deleteTransitions = AddTransition(this.deleteTransitions, key, newSchema);
                }
                return newSchema;
            }
        }

        /// <summary>
        /// Modifies the attributes for a property in the schema.
        /// </summary>
        /// <param name="key"> The property key of the property to modify. </param>
        /// <param name="attributes"> The new attributes. </param>
        /// <returns> A new schema with the modified property. </returns>
        public HiddenClassSchema SetPropertyAttributes(object key, PropertyAttributes attributes)
        {
            // Package the name and attributes into a struct.
            var transitionInfo = new TransitionInfo(key, attributes);

            // Check if there is a transition to the schema already.
            var newSchema = FindTransition(this.modifyTransitions, transitionInfo);
            if (newSchema != null)
                return newSchema;

            // Check the attributes differ from the existing attributes.
            var propertyInfo = GetPropertyIndexAndAttributes(key);
            if (propertyInfo.Exists == false)
                throw new InvalidOperationException(string.Format("The property '{0}' does not exist.", key));
            if (attributes == propertyInfo.Attributes)
                return this;

            // Create a new schema based on this one.
            var properties = new Dictionary<object, SchemaProperty>(GetProperties());
            properties[key] = new SchemaProperty(propertyInfo.Index, attributes);
            if (!this.isShared)
                return new HiddenClassSchema(properties, this.nextValueIndex, this.propertyCount, isShared: false);

            lock (this)
            {
                newSchema = FindTransition(this.modifyTransitions, transitionInfo);
                if (newSchema == null)
                {
                    newSchema = new HiddenClassSchema(properties, this.nextValueIndex, this.propertyCount, isShared: true);
                    this.modifyTransitions = AddTransition(this.modifyTransitions, transitionInfo, newSchema);
                }
                return newSchema;
            }
        }

        /// <summary>
        /// Finds the schema a transition leads to, if it still exists.
        /// </summary>
        private static HiddenClassSchema FindTransition<TKey>(Dictionary<TKey, WeakReference<HiddenClassSchema>> transitions, TKey key)
        {
            if (transitions != null && transitions.TryGetValue(key, out var newSchemaRef) && newSchemaRef.TryGetTarget(out var newSchema))
                return newSchema;
            return null;
        }

        /// <summary>
        /// Returns a copy of the given transitions with one more (and without the transitions to
        /// schemas that no longer exist).  Must be called with the lock on the schema held.
        /// </summary>
        private static Dictionary<TKey, WeakReference<HiddenClassSchema>> AddTransition<TKey>(
            Dictionary<TKey, WeakReference<HiddenClassSchema>> transitions, TKey key, HiddenClassSchema newSchema)
        {
            var result = new Dictionary<TKey, WeakReference<HiddenClassSchema>>(transitions == null ? 1 : transitions.Count + 1);
            if (transitions != null)
            {
                foreach (var pair in transitions)
                    if (pair.Value.TryGetTarget(out _))
                        result.Add(pair.Key, pair.Value);
            }
            result[key] = new WeakReference<HiddenClassSchema>(newSchema);
            return result;
        }

        /// <summary>
        /// Gets the properties dictionary, creating it if necessary.  It must not be modified,
        /// except by <see cref="AddProperty"/> for a schema that is not shared.
        /// </summary>
        private Dictionary<object, SchemaProperty> GetProperties()
        {
            var properties = this.properties;
            if (properties == null)
            {
                // Several threads may create the dictionary of a shared schema at once: they all
                // create the same one.
                properties = CreatePropertiesDictionary();
                this.properties = properties;
            }
            return properties;
        }

        /// <summary>
        /// Creates the properties dictionary.
        /// </summary>
        private Dictionary<object, SchemaProperty> CreatePropertiesDictionary()
        {
            // Search up the tree until a schema is found with a populated properties hashtable,
            // while keeping a list of the transitions.

            var addTransitions = new Stack<KeyValuePair<object, SchemaProperty>>();
            var node = this;
            Dictionary<object, SchemaProperty> nodeProperties = null;
            while (node != null)
            {
                nodeProperties = node.properties;
                if (nodeProperties == null)
                {
                    // The schema is the same as the parent schema except with the addition of a single
                    // property.
                    addTransitions.Push(new KeyValuePair<object, SchemaProperty>(
                        node.addPropertyTransitionInfo.Key,
                        new SchemaProperty(node.NextValueIndex - 1, node.addPropertyTransitionInfo.Attributes)));
                }
                else
                {
                    // The schema has a populated properties hashtable - we can stop here.
                    break;
                }
                node = node.parent;
            }
            if (node == null)
                throw new InvalidOperationException("Internal error: no route to a populated schema was found.");

            // Add the properties to the hashtable in order.
            var result = new Dictionary<object, SchemaProperty>(nodeProperties);
            while (addTransitions.Count > 0)
            {
                var keyValuePair = addTransitions.Pop();
                result.Add(keyValuePair.Key, keyValuePair.Value);
            }
            return result;
        }
    }

}
