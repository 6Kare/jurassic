using System;
using System.Collections.Generic;
using Jurassic.Compiler;

namespace Jurassic.Library
{
    /// <summary>
    /// Represents an arguments object.
    /// </summary>
    public partial class ArgumentsInstance : ObjectInstance
    {
        private UserDefinedFunction callee;
        private RuntimeScope bindings;
        private bool[] mappedArguments;



        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new Arguments instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="callee"> The function that was called. </param>
        /// <param name="bindings"> The bindings to allow modification. </param>
        /// <param name="argumentValues"> The argument values that were passed to the function. </param>
        /// <param name="mapped"> <c>false</c> if the items are not connected to the parameter
        /// variables even outside strict mode, because the parameter list is not simple. </param>
        internal ArgumentsInstance(ObjectInstance prototype, UserDefinedFunction callee, RuntimeScope bindings, object[] argumentValues, bool mapped = true)
            : base(prototype)
        {
            if (callee == null)
                throw new ArgumentNullException(nameof(callee));
            if (bindings == null)
                throw new ArgumentNullException(nameof(bindings));
            if (argumentValues == null)
                throw new ArgumentNullException(nameof(argumentValues));
            this.callee = callee;
            this.bindings = bindings;
            this.FastSetProperty(Symbol.Iterator, Engine.ArrayPrototypeValues, PropertyAttributes.NonEnumerable);
            this.FastSetProperty("length", argumentValues.Length, PropertyAttributes.NonEnumerable);

            if (this.callee.StrictMode == false && mapped)
            {
                this.FastSetProperty("callee", callee, PropertyAttributes.NonEnumerable);


                // Create an array mappedArguments where mappedArguments[i] = true means a mapping is
                // maintained between arguments[i] and the corresponding variable.
                this.mappedArguments = new bool[argumentValues.Length];
                var mappedNames = new Dictionary<string, int>();    // maps argument name -> index
                for (int i = 0; i < argumentValues.Length; i++)
                {
                    if (i < callee.ArgumentNames.Count)
                    {
                        // Check if the argument name appeared previously in the argument list.
                        int previousIndex;
                        if (mappedNames.TryGetValue(callee.ArgumentNames[i], out previousIndex) == true)
                        {
                            // The argument name has appeared before: only the last one is mapped.
                            this.mappedArguments[previousIndex] = false;
                        }

                        // Add the argument name and index to the hashtable.
                        mappedNames[callee.ArgumentNames[i]] = i;

                        // The argument is mapped by default.  The value of the property is read
                        // from (and written to) the corresponding variable while it is mapped.
                        InitializeElement((uint)i, argumentValues[i]);
                        this.mappedArguments[i] = true;
                    }
                    else
                    {
                        // This argument is unnamed - no mapping needs to happen.
                        InitializeElement((uint)i, argumentValues[i]);
                    }
                }
            }
            else
            {
                // In strict mode, arguments items are not connected to the variables.
                for (int i = 0; i < argumentValues.Length; i++)
                    InitializeElement((uint)i, argumentValues[i]);

                // In strict mode, accessing callee is illegal.
                var throwErrorFunction = this.Engine.ThrowTypeError;
                this.DefineProperty("callee", new PropertyDescriptor(throwErrorFunction, throwErrorFunction, PropertyAttributes.Sealed), false);
            }
        }



        //     OVERRIDES
        //_________________________________________________________________________________________

        /// <summary>
        /// Determines whether the element with the given index is mapped to a parameter variable.
        /// </summary>
        /// <param name="index"> The array index of the element. </param>
        /// <returns> <c>true</c> if the element is mapped; <c>false</c> otherwise. </returns>
        private bool IsMapped(uint index)
        {
            return this.mappedArguments != null && index < this.mappedArguments.Length && this.mappedArguments[index];
        }

        /// <summary>
        /// Gets a descriptor for the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property. </param>
        /// <returns> A property descriptor containing the property value and attributes. </returns>
        /// <remarks> The prototype chain is not searched. </remarks>
        public override PropertyDescriptor GetOwnPropertyDescriptor(uint index)
        {
            var descriptor = base.GetOwnPropertyDescriptor(index);
            if (descriptor.Exists && IsMapped(index))
                return new PropertyDescriptor(this.bindings.GetValue(this.callee.ArgumentNames[(int)index], 0, null), descriptor.Attributes);
            return descriptor;
        }

        /// <summary>
        /// Sets the value of the property with the given array index.
        /// </summary>
        /// <param name="index"> The array index of the property to set. </param>
        /// <param name="value"> The value to set the property to. </param>
        /// <param name="thisValue"> The value of the "this" keyword inside a setter. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set. </param>
        /// <returns> <c>false</c> if an error occurred. </returns>
        public override bool SetPropertyValue(uint index, object value, object thisValue, bool throwOnError)
        {
            if (!base.SetPropertyValue(index, value, thisValue, throwOnError))
                return false;
            if (IsMapped(index) && thisValue == this)
                this.bindings.SetValue(this.callee.ArgumentNames[(int)index], value ?? Undefined.Value, 0, null);
            return true;
        }

        /// <summary>
        /// Defines or redefines the value and attributes of a property.
        /// </summary>
        /// <param name="key"> The property key of the property to modify. </param>
        /// <param name="descriptor"> The property value and attributes. </param>
        /// <param name="throwOnError"> <c>true</c> to throw an exception if the property could not
        /// be set. </param>
        /// <returns> <c>true</c> if the property was successfully modified; <c>false</c> otherwise. </returns>
        public override bool DefineProperty(object key, PropertyDescriptor descriptor, bool throwOnError)
        {
            uint index = ArrayInstance.ParseArrayIndex(key);
            if (index == uint.MaxValue || !IsMapped(index))
                return base.DefineProperty(key, descriptor, throwOnError);

            // Bring the stored value up to date with the variable (a mapped element is always writable).
            string name = this.callee.ArgumentNames[(int)index];
            base.SetPropertyValue(index, this.bindings.GetValue(name, 0, null), this, throwOnError: false);

            if (!base.DefineProperty(key, descriptor, throwOnError))
                return false;

            if (descriptor.IsAccessor)
            {
                // Accessor properties are not mapped.
                this.mappedArguments[index] = false;
            }
            else
            {
                this.bindings.SetValue(name, descriptor.Value ?? Undefined.Value, 0, null);
                if (!descriptor.IsWritable)
                    this.mappedArguments[index] = false;
            }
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
            if (!base.Delete(index, throwOnError))
                return false;

            // Break the mapping between the array element of this object and the corresponding
            // variable name.
            if (IsMapped(index))
                this.mappedArguments[index] = false;
            return true;
        }



        //     JS FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Defines an element of a new arguments object (CreateDataProperty: a setter on the
        /// prototype chain is not called).
        /// </summary>
        private void InitializeElement(uint index, object value)
        {
            base.DefineProperty(index.ToString(), new PropertyDescriptor(value ?? Undefined.Value, PropertyAttributes.FullAccess), throwOnError: false);
        }

        /// <summary>
        /// Returns an iterator that iterates over the argument values.
        /// </summary>
        /// <returns> An iterator for the arguments instance. </returns>
        public ObjectInstance GetIterator()
        {
            return new ArrayIterator(Engine.ArrayIteratorPrototype, this, ArrayIterator.Kind.Value);
        }
    }
}
