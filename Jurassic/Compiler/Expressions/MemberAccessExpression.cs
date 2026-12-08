using Jurassic.Library;

namespace Jurassic.Compiler
{
    
    /// <summary>
    /// Represents a variable or member access.
    /// </summary>
    internal sealed class MemberAccessExpression : OperatorExpression, IReferenceExpression
    {
        /// <summary>
        /// Creates a new instance of MemberAccessExpression.
        /// </summary>
        /// <param name="operator"> The operator to base this expression on. </param>
        public MemberAccessExpression(Operator @operator)
            : base(@operator)
        {
        }

        /// <summary>
        /// Gets an expression that evaluates to the object that is being accessed or modified.
        /// </summary>
        public Expression Base
        {
            get { return this.GetOperand(0); }
        }

        /// <summary>
        /// Gets a value that indicates whether this is a private member access, e.g. "a.#b".
        /// </summary>
        public bool IsPrivate
        {
            get { return this.OperatorType == OperatorType.MemberAccess && this.OperandCount >= 2 && this.GetRawOperand(1) is PrivateNameExpression; }
        }

        /// <summary>
        /// Gets the type that results from evaluating this expression.
        /// </summary>
        public override PrimitiveType ResultType
        {
            get { return PrimitiveType.Any; }
        }

        /// <summary>
        /// Gets the static type of the reference.
        /// </summary>
        public PrimitiveType Type
        {
            get { return PrimitiveType.Any; }
        }

        /// <summary>
        /// Generates CIL for the expression.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public override void GenerateCode(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // NOTE: this is a get reference because assignment expressions do not call this method.
            var nullLabel = BeginOptionalChain(generator, optimizationInfo, out bool isChainRoot);
            var lhs = this.GetOperand(0);
            if (!this.IsOptional && !IsSuperReference && lhs.ResultType == PrimitiveType.Any &&
                DetermineTypeOfMemberAccess(optimizationInfo, out string propertyName) == TypeOfMemberAccess.Static)
            {
                // GetMember(object, propertyReference, context, line, path, function): a single
                // call keeps the generated code (and the time the JIT spends on it) small.
                ContinueOptionalChain(optimizationInfo, nullLabel);
                lhs.GenerateCode(generator, optimizationInfo);
                LoadPropertyReference(generator, optimizationInfo, propertyName);
                EmitHelpers.LoadExecutionContext(generator);
                generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
                generator.LoadStringOrNull(optimizationInfo.Source.Path);
                generator.LoadStringOrNull(optimizationInfo.FunctionName);
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_GetMember);
            }
            else
            {
                GenerateReference(generator, optimizationInfo, nullLabel);
                GenerateGet(generator, optimizationInfo, false);
            }
            EndOptionalChain(generator, nullLabel, isChainRoot);
        }

        private enum TypeOfMemberAccess
        {
            /// <summary>
            /// Static property access e.g. a.b or a['b']
            /// </summary>
            Static,

            /// <summary>
            /// Numeric array indexer e.g. a[1]
            /// </summary>
            ArrayIndex,

            /// <summary>
            /// Dynamic property access e.g. a[someVariable]
            /// </summary>
            Dynamic,

            /// <summary>
            /// Private member access e.g. a.#b
            /// </summary>
            Private,
        }

        /// <summary>
        /// Determines the type of member access.
        /// </summary>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="propertyName"> Outputs the name of the property that is being accessed, if
        /// it is available at compile time, or <c>null</c> otherwise. </param>
        /// <returns></returns>
        /// <summary>
        /// Indicates whether this is a super property reference (super.x or super[x]), whose
        /// getters and setters are called with the current 'this' value.
        /// </summary>
        private bool IsSuperReference
        {
            get { return this.GetOperand(0) is SuperExpression; }
        }

        private TypeOfMemberAccess DetermineTypeOfMemberAccess(OptimizationInfo optimizationInfo, out string propertyName)
        {
            // Right-hand-side can be a property name (a.b)
            if (this.OperatorType == OperatorType.MemberAccess)
            {
                if (this.GetOperand(1) is PrivateNameExpression privateName)
                {
                    propertyName = privateName.Name;
                    return TypeOfMemberAccess.Private;
                }
                var rhs = this.GetOperand(1) as NameExpression;
                if (rhs == null)
                    throw new SyntaxErrorException("Invalid member access", optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);
                propertyName = rhs.Name;
                return TypeOfMemberAccess.Static;
            }

            // Or a constant indexer (a['b'])
            if (this.OperatorType == OperatorType.Index)
            {
                var rhs = this.GetOperand(1) as LiteralExpression;
                if (rhs != null && (PrimitiveTypeUtilities.IsNumeric(rhs.ResultType) || rhs.ResultType == PrimitiveType.String))
                {
                    propertyName = TypeConverter.ToString(rhs.Value);

                    // Or a array index (a[0]), except for super[0] (which has a receiver).
                    if ((rhs.ResultType == PrimitiveType.Int32 || (propertyName != null && Library.ArrayInstance.ParseArrayIndex(propertyName) != uint.MaxValue)) &&
                        !IsSuperReference)
                        return TypeOfMemberAccess.ArrayIndex;
                    return TypeOfMemberAccess.Static;
                }
            }

            propertyName = null;
            return TypeOfMemberAccess.Dynamic;
        }


        /// <summary>
        /// Outputs the values needed to get or set this reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void GenerateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            GenerateReference(generator, optimizationInfo, nullLabel: null);
        }

        /// <summary>
        /// Outputs the values needed to get this reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="nullLabel"> The label to branch to if the optional chain this expression
        /// belongs to short-circuits, or <c>null</c>. </param>
        private void GenerateReference(ILGenerator generator, OptimizationInfo optimizationInfo, ILLabel nullLabel)
        {
            string propertyName = null;
            TypeOfMemberAccess memberAccessType = DetermineTypeOfMemberAccess(optimizationInfo, out propertyName);

            if (memberAccessType == TypeOfMemberAccess.ArrayIndex)
            {
                // Array indexer
                // -------------

                // Load the left-hand side and convert to an object instance, then load the
                // right-hand side and convert to a uint32.
                var rhs = this.GetOperand(1);
                GenerateBaseAndKey(generator, optimizationInfo, nullLabel);
                EmitConversion.ToUInt32(generator, rhs.ResultType);
            }
            else if (memberAccessType == TypeOfMemberAccess.Static)
            {
                // Named property access (e.g. x = y.property or x = y['property'])
                // ----------------------------------------------------------------

                // Load the left-hand side and convert to an object instance.
                GenerateBase(generator, optimizationInfo, nullLabel);
            }
            else if (memberAccessType == TypeOfMemberAccess.Private)
            {
                // Private member access (e.g. x = y.#property)
                // --------------------------------------------

                // Load the left-hand side (which is not converted to an object), then the
                // private name.
                GenerateBase(generator, optimizationInfo, nullLabel, convertToObject: false);
                this.GetOperand(1).GenerateCode(generator, optimizationInfo);
            }
            else
            {
                // Dynamic property access
                // -----------------------

                // Load the left-hand side and convert to an object instance, then load the
                // value and convert it to a property key.
                var rhs = this.GetOperand(1);
                GenerateBaseAndKey(generator, optimizationInfo, nullLabel);
                EmitConversion.ToPropertyKey(generator, rhs.ResultType);
            }
        }

        /// <summary>
        /// Outputs the object that is being accessed, converted to an object instance, followed
        /// by the (unconverted) value of the property key expression.  The key expression is
        /// evaluated before the object is converted, so that an exception thrown by the key
        /// expression takes precedence over the TypeError for a null or undefined object.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="nullLabel"> The label to branch to if the optional chain this expression
        /// belongs to short-circuits, or <c>null</c>. </param>
        private void GenerateBaseAndKey(ILGenerator generator, OptimizationInfo optimizationInfo, ILLabel nullLabel)
        {
            var lhs = this.GetOperand(0);
            var rhs = this.GetOperand(1);
            if (rhs is LiteralExpression || rhs is NameExpression || lhs.ResultType == PrimitiveType.Object)
            {
                // Evaluating the key cannot throw (or the object cannot be null).
                GenerateBase(generator, optimizationInfo, nullLabel);
                rhs.GenerateCode(generator, optimizationInfo);
                return;
            }

            GenerateBase(generator, optimizationInfo, nullLabel, convertToObject: false);
            rhs.GenerateCode(generator, optimizationInfo);
            var key = generator.CreateTemporaryVariable(rhs.ResultType);
            generator.StoreVariable(key);
            EmitConversion.ToReferenceBase(generator, PrimitiveType.Any, optimizationInfo);
            generator.LoadVariable(key);
            generator.ReleaseTemporaryVariable(key);
        }

        /// <summary>
        /// Outputs the object that is being accessed, converted to an object instance.  For an
        /// optional link ("a?.b"), branches to the short-circuit label if it is null or undefined.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="nullLabel"> The label to branch to if the optional chain this expression
        /// belongs to short-circuits, or <c>null</c>. </param>
        /// <param name="convertToObject"> <c>false</c> to leave the value as it is, for a private
        /// member access. </param>
        private void GenerateBase(ILGenerator generator, OptimizationInfo optimizationInfo, ILLabel nullLabel, bool convertToObject = true)
        {
            var lhs = this.GetOperand(0);
            ContinueOptionalChain(optimizationInfo, nullLabel);
            lhs.GenerateCode(generator, optimizationInfo);
            if (!convertToObject)
            {
                EmitConversion.ToAny(generator, lhs.ResultType);
                if (this.IsOptional && nullLabel != null)
                    EmitOptionalCheck(generator, nullLabel);
            }
            else if (this.IsOptional && nullLabel != null)
            {
                EmitConversion.ToAny(generator, lhs.ResultType);
                EmitOptionalCheck(generator, nullLabel);
                EmitConversion.ToReferenceBase(generator, PrimitiveType.Any, optimizationInfo);
            }
            else
                EmitConversion.ToReferenceBase(generator, lhs.ResultType, optimizationInfo);
        }

        /// <summary>
        /// Gets the number of values <see cref="GenerateReference"/> pushes onto the stack.
        /// </summary>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <returns> The number of stack values that make up the reference. </returns>
        internal int GetReferenceSize(OptimizationInfo optimizationInfo)
        {
            return DetermineTypeOfMemberAccess(optimizationInfo, out _) == TypeOfMemberAccess.Static ? 1 : 2;
        }

        /// <summary>
        /// Determines whether an assignment to this reference must use
        /// <see cref="GenerateDeferredReference"/> and <see cref="GenerateDeferredSet"/>: the
        /// object and the key are converted (ToObject, ToPropertyKey) by PutValue, after the
        /// value is evaluated, and the conversions are observable unless the object is known
        /// to be an object and the key is known to be a primitive.
        /// </summary>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <returns> <c>true</c> if the deferred methods must be used. </returns>
        internal bool UsesDeferredReference(OptimizationInfo optimizationInfo)
        {
            var memberAccessType = DetermineTypeOfMemberAccess(optimizationInfo, out _);
            if (memberAccessType == TypeOfMemberAccess.Private)
                return false;
            if (this.GetOperand(0).ResultType != PrimitiveType.Object)
                return true;
            if (memberAccessType != TypeOfMemberAccess.Dynamic)
                return false;
            var keyType = this.GetOperand(1).ResultType;
            return keyType == PrimitiveType.Any || keyType == PrimitiveType.Object;
        }

        /// <summary>
        /// Outputs the unconverted values that make up the reference of an assignment target:
        /// the object, and the property key value unless the key is static.  Use
        /// <see cref="GenerateDeferredSet"/> to assign to the reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        internal void GenerateDeferredReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            var lhs = this.GetOperand(0);
            lhs.GenerateCode(generator, optimizationInfo);
            EmitConversion.ToAny(generator, lhs.ResultType);
            if (DetermineTypeOfMemberAccess(optimizationInfo, out _) != TypeOfMemberAccess.Static)
                this.GetOperand(1).GenerateCode(generator, optimizationInfo);
        }

        /// <summary>
        /// Stores the value on the top of the stack in a reference that was output by
        /// <see cref="GenerateDeferredReference"/> (PutValue): the object is converted to an
        /// object and the key to a property key after the value was evaluated.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="valueType"> The primitive type of the value that is on the top of the stack. </param>
        internal void GenerateDeferredSet(ILGenerator generator, OptimizationInfo optimizationInfo, PrimitiveType valueType)
        {
            var memberAccessType = DetermineTypeOfMemberAccess(optimizationInfo, out string propertyName);
            if (memberAccessType == TypeOfMemberAccess.Static && !IsSuperReference)
            {
                // SetMember(object, value, propertyReference, context, strictMode, line, path, function):
                // a single call keeps the generated code (and the time the JIT spends on it) small.
                EmitConversion.ToAny(generator, valueType);
                LoadPropertyReference(generator, optimizationInfo, propertyName);
                EmitHelpers.LoadExecutionContext(generator);
                generator.LoadBoolean(optimizationInfo.StrictMode);
                generator.LoadInt32(optimizationInfo.SourceSpan.StartLine);
                generator.LoadStringOrNull(optimizationInfo.Source.Path);
                generator.LoadStringOrNull(optimizationInfo.FunctionName);
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_SetMember);
                return;
            }
            var value = generator.CreateTemporaryVariable(valueType);
            generator.StoreVariable(value);
            ILLocalVariable key = null;
            var keyType = this.GetOperand(1).ResultType;
            if (memberAccessType != TypeOfMemberAccess.Static)
            {
                key = generator.CreateTemporaryVariable(keyType);
                generator.StoreVariable(key);
            }
            EmitConversion.ToReferenceBase(generator, PrimitiveType.Any, optimizationInfo);
            if (key != null)
            {
                generator.LoadVariable(key);
                generator.ReleaseTemporaryVariable(key);
                if (memberAccessType == TypeOfMemberAccess.ArrayIndex)
                    EmitConversion.ToUInt32(generator, keyType);
                else
                    EmitConversion.ToPropertyKey(generator, keyType);
            }
            generator.LoadVariable(value);
            generator.ReleaseTemporaryVariable(value);
            GenerateSet(generator, optimizationInfo, valueType);
        }

        /// <summary>
        /// Outputs the values needed to get or set this reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void DuplicateReference(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            string propertyName = null;
            TypeOfMemberAccess memberAccessType = DetermineTypeOfMemberAccess(optimizationInfo, out propertyName);

            if (memberAccessType == TypeOfMemberAccess.ArrayIndex)
            {
                // Array indexer
                var arg1 = generator.CreateTemporaryVariable(typeof(ObjectInstance));
                var arg2 = generator.CreateTemporaryVariable(typeof(uint));
                generator.StoreVariable(arg2);
                generator.StoreVariable(arg1);
                generator.LoadVariable(arg1);
                generator.LoadVariable(arg2);
                generator.LoadVariable(arg1);
                generator.LoadVariable(arg2);
                generator.ReleaseTemporaryVariable(arg1);
                generator.ReleaseTemporaryVariable(arg2);
            }
            else if (memberAccessType == TypeOfMemberAccess.Static)
            {
                // Named property access
                generator.Duplicate();
            }
            else
            {
                // Dynamic or private property access
                var arg1 = generator.CreateTemporaryVariable(memberAccessType == TypeOfMemberAccess.Private ? typeof(object) : typeof(ObjectInstance));
                var arg2 = generator.CreateTemporaryVariable(typeof(object));
                generator.StoreVariable(arg2);
                generator.StoreVariable(arg1);
                generator.LoadVariable(arg1);
                generator.LoadVariable(arg2);
                generator.LoadVariable(arg1);
                generator.LoadVariable(arg2);
                generator.ReleaseTemporaryVariable(arg1);
                generator.ReleaseTemporaryVariable(arg2);
            }
        }

        /// <summary>
        /// Pushes the value of the reference onto the stack.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="throwIfUnresolvable"> <c>true</c> to throw a ReferenceError exception if
        /// the name is unresolvable; <c>false</c> to output <c>null</c> instead. </param>
        public void GenerateGet(ILGenerator generator, OptimizationInfo optimizationInfo, bool throwIfUnresolvable)
        {
            string propertyName = null;
            TypeOfMemberAccess memberAccessType = DetermineTypeOfMemberAccess(optimizationInfo, out propertyName);

            if (memberAccessType == TypeOfMemberAccess.ArrayIndex)
            {
                // Array indexer
                // -------------
                // xxx = object[index]

                // Call the indexer.
                generator.Call(ReflectionHelpers.ObjectInstance_Indexer_UInt);
            }
            else if (memberAccessType == TypeOfMemberAccess.Static && IsSuperReference)
            {
                // Super property access (e.g. x = super.property)
                // value = object.GetPropertyValue("property", this)
                generator.LoadString(propertyName);
                EmitHelpers.LoadThis(generator);
                generator.Call(ReflectionHelpers.ObjectInstance_GetPropertyValue_Object_This);
            }
            else if (memberAccessType == TypeOfMemberAccess.Static)
            {
                // Named property access (e.g. x = y.property)
                // -------------------------------------------

                // value = object.GetPropertyValue(propertyReference), where propertyReference is
                // the cache of this site (it keeps where the property was found the last time).
                LoadPropertyReference(generator, optimizationInfo, propertyName);
                generator.Call(ReflectionHelpers.ObjectInstance_GetPropertyValue_PropertyReference);
            }
            else if (memberAccessType == TypeOfMemberAccess.Private)
            {
                // Private member access
                // ---------------------
                // x = PrivateGet(y, #property)

                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_PrivateGet);
            }
            else if (IsSuperReference)
            {
                // Super property access (e.g. x = super[property])
                // value = object.GetPropertyValue(property, this)
                EmitHelpers.LoadThis(generator);
                generator.Call(ReflectionHelpers.ObjectInstance_GetPropertyValue_Object_This);
            }
            else
            {
                // Dynamic property access
                // -----------------------
                // x = y.GetPropertyValue("property")

                generator.Call(ReflectionHelpers.ObjectInstance_Indexer_Object);
            }
        }

        /// <summary>
        /// Stores the value on the top of the stack in the reference.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        /// <param name="valueType"> The primitive type of the value that is on the top of the stack. </param>
        public void GenerateSet(ILGenerator generator, OptimizationInfo optimizationInfo, PrimitiveType valueType)
        {
            string propertyName = null;
            TypeOfMemberAccess memberAccessType = DetermineTypeOfMemberAccess(optimizationInfo, out propertyName);

            if (memberAccessType == TypeOfMemberAccess.ArrayIndex)
            {
                // Array indexer
                // -------------
                // xxx = object[index]

                // Call the indexer.
                EmitConversion.ToAny(generator, valueType);
                generator.LoadBoolean(optimizationInfo.StrictMode);
                generator.Call(ReflectionHelpers.ObjectInstance_SetPropertyValue_Int);
                generator.Pop();
            }
            else if (memberAccessType == TypeOfMemberAccess.Static)
            {
                // Named property modification (e.g. object.property = value)
                // ----------------------------------------------------------
                // object.SetPropertyValue(property, value, strictMode)

                // Convert the value to an object and store it in a temporary variable.
                var value = generator.CreateTemporaryVariable(typeof(object));
                EmitConversion.ToAny(generator, valueType);
                generator.StoreVariable(value);

                if (IsSuperReference)
                {
                    // object.SetPropertyValue("property", value, this, strictMode)
                    generator.LoadString(propertyName);
                    generator.LoadVariable(value);
                    EmitHelpers.LoadThis(generator);
                    generator.LoadBoolean(optimizationInfo.StrictMode);
                    generator.Call(ReflectionHelpers.ObjectInstance_SetPropertyValue_Object_This);
                    generator.Pop();
                }
                else
                {
                    // object.SetPropertyValue(propertyReference, value, strictMode), where
                    // propertyReference is the cache of this site.
                    LoadPropertyReference(generator, optimizationInfo, propertyName);
                    generator.LoadVariable(value);
                    generator.LoadBoolean(optimizationInfo.StrictMode);
                    generator.Call(ReflectionHelpers.ObjectInstance_SetPropertyValue_PropertyReference);
                    generator.Pop();
                }

                generator.ReleaseTemporaryVariable(value);
            }
            else if (memberAccessType == TypeOfMemberAccess.Private)
            {
                // Private member modification
                // ---------------------------
                // PrivateSet(object, #property, value)

                EmitConversion.ToAny(generator, valueType);
                generator.CallStatic(ReflectionHelpers.ReflectionHelpers_PrivateSet);
            }
            else
            {
                // Dynamic property access
                // -----------------------
                // object.SetPropertyValue(property, value, strictMode)

                EmitConversion.ToAny(generator, valueType);
                if (IsSuperReference)
                {
                    // object.SetPropertyValue(property, value, this, strictMode)
                    EmitHelpers.LoadThis(generator);
                    generator.LoadBoolean(optimizationInfo.StrictMode);
                    generator.Call(ReflectionHelpers.ObjectInstance_SetPropertyValue_Object_This);
                }
                else
                {
                    generator.LoadBoolean(optimizationInfo.StrictMode);
                    generator.Call(ReflectionHelpers.ObjectInstance_SetPropertyValue_Object);
                }
                generator.Pop();
            }
        }

        /// <summary>
        /// Pushes the property reference of an access site: a <see cref="PropertyReference"/>
        /// created when the code is generated, so its cache lasts across calls.
        /// </summary>
        private static void LoadPropertyReference(ILGenerator generator, OptimizationInfo optimizationInfo, string propertyName)
        {
            EmitHelpers.LoadConstant(generator, optimizationInfo, new PropertyReference(propertyName), typeof(PropertyReference));
        }

        /// <summary>
        /// Deletes the reference and pushes <c>true</c> if the delete succeeded, or <c>false</c>
        /// if the delete failed.
        /// </summary>
        /// <param name="generator"> The generator to output the CIL to. </param>
        /// <param name="optimizationInfo"> Information about any optimizations that should be performed. </param>
        public void GenerateDelete(ILGenerator generator, OptimizationInfo optimizationInfo)
        {
            // Load the left-hand side and convert to an object instance.
            var lhs = this.GetOperand(0);
            if (lhs is SuperExpression)
            {
                // Deleting a super reference is not allowed.
                EmitHelpers.EmitThrow(generator, ErrorType.ReferenceError, "Unsupported reference to 'super'.");
                generator.LoadNull();   // Extraneous, but helps with verification.
                return;
            }
            var nullLabel = BeginOptionalChain(generator, optimizationInfo, out bool isChainRoot);
            GenerateBase(generator, optimizationInfo, nullLabel);

            // Load the property name and convert to a string.
            var rhs = this.GetOperand(1);
            if (this.OperatorType == OperatorType.MemberAccess)
            {
                // delete a.b
                if (rhs is NameExpression nameExpession)
                    generator.LoadString(nameExpession.Name);
                else
                    throw new SyntaxErrorException("Invalid member access", optimizationInfo.SourceSpan.StartLine, optimizationInfo.Source.Path, optimizationInfo.FunctionName);
            }
            else
            {
                // delete a['1']
                rhs.GenerateCode(generator, optimizationInfo);
                EmitConversion.ToPropertyKey(generator, rhs.ResultType);
            }

            // Call Delete()
            generator.LoadBoolean(optimizationInfo.StrictMode);
            generator.Call(ReflectionHelpers.ObjectInstance_Delete);

            // "delete a?.b" is true if a is null or undefined.
            EndOptionalChain(generator, nullLabel, isChainRoot, isDelete: true);

            // If the return value is not wanted then pop it from the stack.
            //if (optimizationInfo.SuppressReturnValue == true)
            //    generator.Pop();
        }

        /// <summary>
        /// Checks the expression is valid and throws a SyntaxErrorException if not.
        /// Called after the expression tree is fully built out.
        /// </summary>
        /// <param name="context"> Indicates where the code is located e.g. inside a function, or a constructor, etc. </param>
        /// <param name="lineNumber"> The line number to use when throwing an exception. </param>
        /// <param name="sourcePath"> The source path to use when throwing an exception. </param>
        public override void CheckValidity(CodeContext context, int lineNumber, string sourcePath)
        {
            if (this.IsOptional && GetRawOperand(0) is SuperExpression)
                throw new SyntaxErrorException("Unexpected token '?.' after 'super'.", lineNumber, sourcePath);
            if (GetRawOperand(0) is SuperExpression superExpression)
            {
                if (context == CodeContext.ObjectLiteralFunction ||
                    context == CodeContext.Constructor ||
                    context == CodeContext.DerivedConstructor ||
                    context == CodeContext.ClassFunction)
                    superExpression.IsInValidContext = true;
                else
                    throw new SyntaxErrorException("'super' keyword unexpected here.", lineNumber, sourcePath);
            }
            if (this.IsPrivate)
            {
                // The private name itself is valid here.
                if (GetRawOperand(0) is SuperExpression)
                    throw new SyntaxErrorException("Unexpected private name after 'super'.", lineNumber, sourcePath);
                GetRawOperand(0).CheckValidity(context, lineNumber, sourcePath);
                return;
            }
            base.CheckValidity(context, lineNumber, sourcePath);
        }

        /// <summary>
        /// Converts the expression to a string.
        /// </summary>
        /// <returns> A string representing this expression. </returns>
        public override string ToString()
        {
            if (this.OperatorType == OperatorType.MemberAccess)
                return string.Format("{0}.{1}", this.GetRawOperand(0), this.OperandCount >= 2 ? this.GetRawOperand(1).ToString() : "?");
            return base.ToString();
        }
    }
}