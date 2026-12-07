using System;
using System.Collections.Generic;

namespace Jurassic.Library
{
    /// <summary>
    /// The Set object lets you store unique values of any type, whether primitive values or object references.
    /// </summary>
    public partial class SetInstance : ObjectInstance
    {
        private readonly Dictionary<object, LinkedListNode<object>> store;
        private readonly LinkedList<object> list;

        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new set instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        internal SetInstance(ObjectInstance prototype)
            : base(prototype)
        {
            this.store = new Dictionary<object, LinkedListNode<object>>(new SameValueZeroComparer());
            this.list = new LinkedList<object>();
        }

        /// <summary>
        /// Creates the Set prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, SetConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "Set", PropertyAttributes.Configurable));

            // From the spec: the initial value of the @@iterator property is the same function
            // object as the initial value of the Set.prototype.values property.
            PropertyNameAndValue valuesProperty = properties.Find(p => "values".Equals(p.Key));
            if (valuesProperty == null)
                throw new InvalidOperationException("Expected values property.");
            properties.Add(new PropertyNameAndValue(Symbol.Iterator, valuesProperty.Value, PropertyAttributes.NonEnumerable));

            // The initial value of the keys property is also the values function.
            int keysIndex = properties.FindIndex(p => "keys".Equals(p.Key));
            if (keysIndex >= 0)
                properties[keysIndex] = new PropertyNameAndValue("keys", valuesProperty.Value, PropertyAttributes.NonEnumerable);

            result.InitializeProperties(properties);
            return result;
        }



        //     .NET PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Called before a linked list node is deleted.
        /// </summary>
        internal event Action<LinkedListNode<object>> BeforeDelete;

        /// <summary>
        /// Gets the internal storage. Used by debugger decoration only.
        /// </summary>
        internal Dictionary<object, LinkedListNode<object>> Store
        {
            get { return this.store; }
        }



        //     JAVASCRIPT PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// The number of elements in the Set.
        /// </summary>
        [JSProperty(Name = "size")]
        public int Size
        {
            get { return this.store.Count; }
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Appends a new element with a specified value to the end of the Set.
        /// </summary>
        /// <param name="value"> The value of the element to add to the Set. </param>
        /// <returns> The Set object. </returns>
        [JSInternalFunction(Name = "add")]
        public SetInstance Add(object value)
        {
            value = value ?? Undefined.Value;

            if (this.store.ContainsKey(value))
                return this;
            if (value is double && TypeUtilities.IsNegativeZero((double)value))
                value = 0;
            var node = this.list.AddLast(value);
            this.store.Add(value, node);
            return this;
        }

        /// <summary>
        /// Removes all elements from a Set
        /// </summary>
        [JSInternalFunction(Name = "clear")]
        public void Clear()
        {
            this.store.Clear();
            this.list.Clear();
        }

        /// <summary>
        /// Removes the specified value from the Set.
        /// </summary>
        /// <param name="value"> The value of the element to remove from the Set. </param>
        /// <returns> <c>true</c> if an element in the Set object has been removed successfully;
        /// otherwise <c>false</c>. </returns>
        [JSInternalFunction(Name = "delete")]
        public bool Delete(object value)
        {
            LinkedListNode<object> node;
            bool found = this.store.TryGetValue(value, out node);
            if (!found)
                return false;
            this.store.Remove(value);
            BeforeDelete?.Invoke(node);
            this.list.Remove(node);
            return true;
        }

        /// <summary>
        /// Returns a new array iterator object that contains the key/value pairs for each index in
        /// the array.
        /// </summary>
        /// <returns> An array iterator object that contains the key/value pairs for each index in
        /// the array. </returns>
        [JSInternalFunction(Name = "entries")]
        public ObjectInstance Entries()
        {
            return new SetIterator(Engine.SetIteratorPrototype, this, this.list, SetIterator.Kind.KeyAndValue);
        }

        /// <summary>
        /// Executes a provided function once per each value in the Set, in insertion order.
        /// </summary>
        /// <param name="callback"> Function to execute for each element. </param>
        /// <param name="thisArg"> Value to use as this when executing callback. </param>
        [JSInternalFunction(Name = "forEach", Length = 1)]
        public void ForEach(FunctionInstance callback, object thisArg)
        {
            var node = this.list.First;

            // This event handler is for when the user-supplied callback deletes the current
            // linked list node while we're iterating over it.
            Action<LinkedListNode<object>> beforeDeleteHandler = (deletedNode) =>
            {
                if (deletedNode == node)
                    node = node.Previous;
            };
            BeforeDelete += beforeDeleteHandler;
            try
            {

                while (node != null)
                {
                    // Call the user-supplied callback.
                    callback.Call(thisArg, node.Value, node.Value, this);

                    // Go to the next node in the linked list.
                    node = node == null ? this.list.First : node.Next;
                }

            }
            finally
            {
                BeforeDelete -= beforeDeleteHandler;
            }
        }

        /// <summary>
        /// Returns a boolean indicating whether an element with the specified value exists in the
        /// Set or not.
        /// </summary>
        /// <param name="value"> The value to test for presence in the Set. </param>
        /// <returns> <c>true</c> if an element with the specified value exists in the Set object;
        /// otherwise <c>false</c>. </returns>
        [JSInternalFunction(Name = "has")]
        public bool Has(object value)
        {
            return this.store.ContainsKey(value);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the keys for each index in the array.
        /// </summary>
        /// <returns> An array iterator object that contains the keys for each index in the array. </returns>
        [JSInternalFunction(Name = "keys")]
        public ObjectInstance Keys()
        {
            return new SetIterator(Engine.SetIteratorPrototype, this, this.list, SetIterator.Kind.Key);
        }

        /// <summary>
        /// Returns a new array iterator object that contains the values for each index in the
        /// array.
        /// </summary>
        /// <returns> An array iterator object that contains the values for each index in the
        /// array. </returns>
        [JSInternalFunction(Name = "values")]
        public ObjectInstance Values()
        {
            return new SetIterator(Engine.SetIteratorPrototype, this, this.list, SetIterator.Kind.Value);
        }

        /// <summary>
        /// Returns a new Set containing the elements of this Set and of another set-like object.
        /// </summary>
        /// <param name="other"> A Set, or an object with size, has and keys. </param>
        /// <returns> A new Set. </returns>
        [JSInternalFunction(Name = "union")]
        public SetInstance Union(object other)
        {
            var otherRecord = SetRecord.From(other);
            var keys = otherRecord.GetKeysIterator();
            var result = Copy();
            while (keys.MoveNext())
                result.Add(keys.Current);
            return result;
        }

        /// <summary>
        /// Returns a new Set containing the elements of this Set that are also in another
        /// set-like object.
        /// </summary>
        /// <param name="other"> A Set, or an object with size, has and keys. </param>
        /// <returns> A new Set. </returns>
        [JSInternalFunction(Name = "intersection")]
        public SetInstance Intersection(object other)
        {
            var otherRecord = SetRecord.From(other);
            var result = new SetInstance(Engine.Set.InstancePrototype);
            if (this.store.Count <= otherRecord.Size)
            {
                // Calls to has() may change this set, so the iteration is live.
                foreach (var value in LiveValues())
                {
                    if (otherRecord.Has(value))
                        result.Add(value);
                }
            }
            else
            {
                var keys = otherRecord.GetKeysIterator();
                while (keys.MoveNext())
                {
                    var value = CanonicalizeKey(keys.Current);
                    if (this.store.ContainsKey(value))
                        result.Add(value);
                }
            }
            return result;
        }

        /// <summary>
        /// Returns a new Set containing the elements of this Set that are not in another
        /// set-like object.
        /// </summary>
        /// <param name="other"> A Set, or an object with size, has and keys. </param>
        /// <returns> A new Set. </returns>
        [JSInternalFunction(Name = "difference")]
        public SetInstance Difference(object other)
        {
            var otherRecord = SetRecord.From(other);
            var result = Copy();
            if (this.store.Count <= otherRecord.Size)
            {
                // The elements of the copy are tested, in their original order.
                foreach (var value in new List<object>(result.list))
                {
                    if (result.store.ContainsKey(value) && otherRecord.Has(value))
                        result.Delete(value);
                }
            }
            else
            {
                var keys = otherRecord.GetKeysIterator();
                while (keys.MoveNext())
                    result.Delete(CanonicalizeKey(keys.Current));
            }
            return result;
        }

        /// <summary>
        /// Returns a new Set containing the elements that are in either this Set or another
        /// set-like object, but not in both.
        /// </summary>
        /// <param name="other"> A Set, or an object with size, has and keys. </param>
        /// <returns> A new Set. </returns>
        [JSInternalFunction(Name = "symmetricDifference")]
        public SetInstance SymmetricDifference(object other)
        {
            var otherRecord = SetRecord.From(other);
            var keys = otherRecord.GetKeysIterator();
            var result = Copy();
            while (keys.MoveNext())
            {
                var value = CanonicalizeKey(keys.Current);
                bool alreadyInResult = result.store.ContainsKey(value);
                if (this.store.ContainsKey(value))
                {
                    if (alreadyInResult)
                        result.Delete(value);
                }
                else if (!alreadyInResult)
                    result.Add(value);
            }
            return result;
        }

        /// <summary>
        /// Determines whether every element of this Set is in another set-like object.
        /// </summary>
        /// <param name="other"> A Set, or an object with size, has and keys. </param>
        /// <returns> <c>true</c> if this Set is a subset of the other. </returns>
        [JSInternalFunction(Name = "isSubsetOf")]
        public bool IsSubsetOf(object other)
        {
            var otherRecord = SetRecord.From(other);
            if (this.store.Count > otherRecord.Size)
                return false;
            foreach (var value in LiveValues())
            {
                if (!otherRecord.Has(value))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Determines whether every element of another set-like object is in this Set.
        /// </summary>
        /// <param name="other"> A Set, or an object with size, has and keys. </param>
        /// <returns> <c>true</c> if this Set is a superset of the other. </returns>
        [JSInternalFunction(Name = "isSupersetOf")]
        public bool IsSupersetOf(object other)
        {
            var otherRecord = SetRecord.From(other);
            if (this.store.Count < otherRecord.Size)
                return false;
            var keys = otherRecord.GetKeysIterator();
            while (keys.MoveNext())
            {
                if (!this.store.ContainsKey(keys.Current))
                {
                    keys.Close();
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Determines whether this Set has no elements in common with another set-like object.
        /// </summary>
        /// <param name="other"> A Set, or an object with size, has and keys. </param>
        /// <returns> <c>true</c> if the sets have no elements in common. </returns>
        [JSInternalFunction(Name = "isDisjointFrom")]
        public bool IsDisjointFrom(object other)
        {
            var otherRecord = SetRecord.From(other);
            if (this.store.Count <= otherRecord.Size)
            {
                foreach (var value in LiveValues())
                {
                    if (otherRecord.Has(value))
                        return false;
                }
            }
            else
            {
                var keys = otherRecord.GetKeysIterator();
                while (keys.MoveNext())
                {
                    if (this.store.ContainsKey(keys.Current))
                    {
                        keys.Close();
                        return false;
                    }
                }
            }
            return true;
        }



        //     HELPER METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new Set (with the original Set.prototype) with the elements of this Set.
        /// </summary>
        private SetInstance Copy()
        {
            var result = new SetInstance(Engine.Set.InstancePrototype);
            foreach (var value in this.list)
                result.Add(value);
            return result;
        }

        /// <summary>
        /// Converts -0 to +0 (CanonicalizeKeyedCollectionKey).
        /// </summary>
        private static object CanonicalizeKey(object value)
        {
            value = value ?? Undefined.Value;
            if (value is double number && number == 0)
                return 0.0;
            return value;
        }

        /// <summary>
        /// Enumerates the elements of this Set while it may be changed: deleted elements are
        /// skipped and added elements are visited.
        /// </summary>
        private IEnumerable<object> LiveValues()
        {
            var node = this.list.First;
            Action<LinkedListNode<object>> beforeDeleteHandler = (deletedNode) =>
            {
                if (deletedNode == node)
                    node = node.Previous;
            };
            BeforeDelete += beforeDeleteHandler;
            try
            {
                while (node != null)
                {
                    yield return node.Value;
                    node = node == null ? this.list.First : node.Next;
                }
            }
            finally
            {
                BeforeDelete -= beforeDeleteHandler;
            }
        }

        /// <summary>
        /// A set-like object: the size, has and keys of a Set or another object (GetSetRecord).
        /// </summary>
        private sealed class SetRecord
        {
            private ObjectInstance set;
            private FunctionInstance has;
            private FunctionInstance keys;

            /// <summary>
            /// The size of the set (an integer or infinity).
            /// </summary>
            public double Size;

            /// <summary>
            /// Gets the record of a set-like object (GetSetRecord).
            /// </summary>
            /// <param name="obj"> The set-like object. </param>
            public static SetRecord From(object obj)
            {
                if (!(obj is ObjectInstance set))
                    throw new JavaScriptException(ErrorType.TypeError, "The argument must be a set-like object.");
                var rawSize = set["size"];
                double numSize = TypeConverter.ToNumber(rawSize);
                if (double.IsNaN(numSize))
                    throw new JavaScriptException(ErrorType.TypeError, "The 'size' property of the set-like object is not a number.");
                double size = ArrayInstance.ToIntegerOrInfinity(numSize);
                if (size < 0)
                    throw new JavaScriptException(ErrorType.RangeError, "The 'size' property of the set-like object is negative.");
                if (!(set["has"] is FunctionInstance has))
                    throw new JavaScriptException(ErrorType.TypeError, "The 'has' property of the set-like object is not a function.");
                if (!(set["keys"] is FunctionInstance keys))
                    throw new JavaScriptException(ErrorType.TypeError, "The 'keys' property of the set-like object is not a function.");
                return new SetRecord { set = set, Size = size, has = has, keys = keys };
            }

            /// <summary>
            /// Calls the has method of the set-like object.
            /// </summary>
            public bool Has(object value)
            {
                return TypeConverter.ToBoolean(this.has.Call(this.set, value));
            }

            /// <summary>
            /// Calls the keys method of the set-like object (GetIteratorFromMethod).
            /// </summary>
            public IteratorRecord GetKeysIterator()
            {
                if (!(this.keys.Call(this.set) is ObjectInstance iterator))
                    throw new JavaScriptException(ErrorType.TypeError, "The result of the 'keys' method is not an object.");
                return new IteratorRecord { Iterator = iterator, NextMethod = iterator["next"] };
            }
        }



        //     HELPER CLASSES
        //_________________________________________________________________________________________

        /// <summary>
        /// Implements the SameValueZero comparison operation.
        /// </summary>
        private class SameValueZeroComparer : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y)
            {
                return TypeComparer.SameValueZero(x, y);
            }

            public int GetHashCode(object obj)
            {
                return TypeUtilities.NormalizeValue(obj).GetHashCode();
            }
        }
    }
}
