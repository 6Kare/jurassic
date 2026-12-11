using System;
using System.Collections.Generic;
using System.Reflection;
using Jurassic.Library;
using PropertyAttributes = Jurassic.Library.PropertyAttributes;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Used by the code generator.
    /// Not intended for user code (the class needs to be public because when using Reflection
    /// Emit, all calls into Jurassic.dll are cross-assembly and thus must be public).
    /// </summary>
    internal static class ReflectionHelpers
    {
        internal static MethodInfo TypeConverter_ToString;
        internal static MethodInfo TypeConverter_ToConcatenatedString;
        internal static MethodInfo TypeConverter_ToNumber;
        internal static MethodInfo TypeConverter_ToBoolean;
        internal static MethodInfo TypeConverter_ToObject;
        internal static MethodInfo TypeConverter_ToReferenceBase;
        internal static MethodInfo TypeConverter_ToInteger;
        internal static MethodInfo TypeConverter_ToInt32;
        internal static MethodInfo TypeConverter_ToUint32;
        internal static MethodInfo TypeConverter_ToPrimitive;
        internal static MethodInfo TypeConverter_ToPropertyKey;

        internal static MethodInfo TypeComparer_Equals;
        internal static MethodInfo TypeComparer_StrictEquals;
        internal static MethodInfo TypeComparer_LessThan;
        internal static MethodInfo TypeComparer_LessThanOrEqual;
        internal static MethodInfo TypeComparer_GreaterThan;
        internal static MethodInfo TypeComparer_GreaterThanOrEqual;

        internal static MethodInfo TypeUtilities_TypeOf;
        internal static MethodInfo TypeUtilities_EnumeratePropertyNames;
        internal static MethodInfo TypeUtilities_Add;
        internal static MethodInfo TypeUtilities_IsPrimitiveOrObject;
        internal static MethodInfo TypeUtilities_VerifyThisObject;
        internal static MethodInfo IteratorRecord_ForOf;
        internal static MethodInfo IteratorRecord_MoveNext;
        internal static FieldInfo IteratorRecord_Current;
        internal static MethodInfo IteratorRecord_Close;
        internal static MethodInfo IteratorRecord_CloseOnThrow;
        internal static MethodInfo IteratorRecord_StepValue;
        internal static MethodInfo IteratorRecord_RestToArray;
        internal static MethodInfo IteratorRecord_CloseIfNotDone;
        internal static MethodInfo IteratorRecord_CloseOnThrowIfNotDone;
        internal static MethodInfo AsyncIteration_GetAsyncIterator;
        internal static MethodInfo AsyncIteration_Next;
        internal static MethodInfo AsyncIteration_IsDone;
        internal static MethodInfo AsyncIteration_GetValue;
        internal static MethodInfo AsyncIteration_Return;
        internal static MethodInfo AsyncIteration_CheckReturnResult;
        internal static MethodInfo AsyncIteration_ReturnOnThrow;

        internal static MethodInfo FunctionInstance_HasInstance;
        internal static MethodInfo FunctionInstance_ConstructWithStackTrace;
        internal static MethodInfo FunctionCallSite_Call;
        internal static MethodInfo FunctionCallSite_CallImplicitAwait;
        internal static MethodInfo FunctionCallSite_GetAwaitedResult;
        internal static MethodInfo FunctionInstance_InstancePrototype;

        internal static MethodInfo ScriptEngine_Global;
        internal static MethodInfo ScriptEngine_Boolean;
        internal static MethodInfo ScriptEngine_Function;
        internal static MethodInfo ScriptEngine_RegExp;
        internal static MethodInfo ScriptEngine_Array;
        internal static MethodInfo ScriptEngine_Object;
        internal static MethodInfo ScriptEngine_CanCatchException;
        internal static MethodInfo ScriptEngine_CheckInterrupt;
        internal static MethodInfo ScriptEngine_OnFunctionEntry;
        internal static MethodInfo Global_Eval;
        internal static MethodInfo Global_DirectEval;
        internal static MethodInfo Global_DirectEvalInParameters;

        internal static ConstructorInfo String_Constructor_Char_Int;
        internal static MethodInfo String_Concat;
        internal static MethodInfo String_Concat_String_String;
        internal static MethodInfo String_Length;
        internal static MethodInfo String_CompareOrdinal;
        internal static MethodInfo String_Format;
        internal static MethodInfo String_GetChars;

        internal static ConstructorInfo ConcatenatedString_Constructor_String;
        internal static ConstructorInfo ConcatenatedString_Constructor_String_String;
        internal static MethodInfo ConcatenatedString_Length;
        internal static MethodInfo ConcatenatedString_Concatenate_Object;
        internal static MethodInfo ConcatenatedString_Concatenate_String;
        internal static MethodInfo ConcatenatedString_Concatenate_ConcatenatedString;
        internal static MethodInfo ConcatenatedString_Append_Object;
        internal static MethodInfo ConcatenatedString_Append_String;
        internal static MethodInfo ConcatenatedString_Append_ConcatenatedString;
        internal static MethodInfo ConcatenatedString_ToString;

        internal static MethodInfo IEnumerable_String_GetEnumerator;
        internal static MethodInfo IEnumerator_MoveNext;
        internal static MethodInfo IEnumerator_String_Current;

        internal static MethodInfo JavaScriptException_GetErrorObject;
        internal static MethodInfo Boolean_Construct;
        internal static MethodInfo Object_Construct;

        internal static MethodInfo RegExp_Construct;
        internal static MethodInfo Array_New;
        internal static MethodInfo Delegate_CreateDelegate;
        internal static MethodInfo Type_GetTypeFromHandle;
        internal static MethodInfo MethodBase_GetMethodFromHandle;
        internal static MethodInfo ClrInstanceWrapper_GetWrappedInstance;
        internal static MethodInfo ClrInstanceWrapper_Create;
        internal static MethodInfo Decimal_ToDouble;
        internal static MethodInfo BinderUtilities_ResolveOverloads;
        internal static MethodInfo Convert_ToInt32_Double;
        internal static MethodInfo Math_Pow;
        internal static MethodInfo Array_Empty_Object;

        internal static MethodInfo ObjectInstance_Delete;
        internal static MethodInfo ObjectInstance_DefineProperty;
        internal static MethodInfo ObjectInstance_HasProperty;
        internal static MethodInfo ObjectInstance_Indexer_Object;
        internal static MethodInfo ObjectInstance_Indexer_UInt;
        internal static MethodInfo ObjectInstance_GetPropertyValue_PropertyReference;
        internal static MethodInfo ObjectInstance_SetPropertyValue_Object;
        internal static MethodInfo ObjectInstance_SetPropertyValue_Int;
        internal static MethodInfo ObjectInstance_SetPropertyValue_PropertyReference;
        internal static MethodInfo ObjectInstance_InitializeMissingProperty;

        internal static ConstructorInfo JavaScriptException_Constructor_Error;
        internal static ConstructorInfo JavaScriptException_Constructor_Object;
        internal static ConstructorInfo PropertyDescriptor_Constructor2;
        internal static ConstructorInfo PropertyDescriptor_Constructor3;
        internal static ConstructorInfo Decimal_Constructor_Double;
        internal static ConstructorInfo PropertyName_Constructor;

        internal static FieldInfo Undefined_Value;
        internal static FieldInfo Null_Value;


        internal static MethodInfo FunctionTemplate_Create;
        internal static MethodInfo ReflectionHelpers_GetFunctionName;
        internal static MethodInfo ReflectionHelpers_SetMember;
        internal static MethodInfo ReflectionHelpers_GetMember;
        internal static MethodInfo ReflectionHelpers_SetObjectLiteralValue;
        internal static MethodInfo ReflectionHelpers_SetObjectLiteralPrototype;
        internal static MethodInfo ReflectionHelpers_IsNullish;
        internal static MethodInfo ReflectionHelpers_CopyDataProperties;
        internal static ConstructorInfo List_Object_Constructor;
        internal static MethodInfo List_Object_Add;
        internal static MethodInfo List_Object_ToArray;
        internal static MethodInfo ReflectionHelpers_AppendSpread;
        internal static MethodInfo ReflectionHelpers_CreateRestArray;
        internal static MethodInfo ReflectionHelpers_RequireObjectCoercible;
        internal static MethodInfo ReflectionHelpers_SetFunctionNameFromKey;
        internal static MethodInfo ReflectionHelpers_CreateBigInt;
        internal static MethodInfo NumericOperators_Binary;
        internal static MethodInfo NumericOperators_Negate;
        internal static MethodInfo NumericOperators_CompareObjectNumber;
        internal static MethodInfo NumericOperators_CompareNumberObject;
        internal static MethodInfo NumericOperators_BitwiseNot;
        internal static MethodInfo NumericOperators_Increment;
        internal static MethodInfo NumericOperators_IncrementValue;
        internal static MethodInfo TypeConverter_ToNumeric;
        internal static MethodInfo ReflectionHelpers_GetPatternValue;
        internal static MethodInfo ReflectionHelpers_CopyRestProperties;
        internal static MethodInfo ReflectionHelpers_SetObjectLiteralGetter;
        internal static MethodInfo ReflectionHelpers_SetObjectLiteralSetter;
        internal static MethodInfo ReflectionHelpers_ConstructClass;
        internal static MethodInfo ReflectionHelpers_SetClassValue;
        internal static MethodInfo ReflectionHelpers_SetClassGetter;
        internal static MethodInfo ReflectionHelpers_SetClassSetter;
        internal static MethodInfo ReflectionHelpers_CreatePrivateName;
        internal static MethodInfo ReflectionHelpers_AddClassField;
        internal static MethodInfo ReflectionHelpers_AddClassPrivateMethod;
        internal static MethodInfo ReflectionHelpers_AddClassStaticBlock;
        internal static MethodInfo ReflectionHelpers_InitializeStaticElements;
        internal static MethodInfo ReflectionHelpers_PrivateGet;
        internal static MethodInfo ReflectionHelpers_PrivateSet;
        internal static MethodInfo ReflectionHelpers_PrivateIn;
        internal static MethodInfo ReflectionHelpers_GetCachedTemplateStringsArray;
        internal static MethodInfo ReflectionHelpers_CreateTemplateStringsArray;
        internal static MethodInfo ReflectionHelpers_InstanceOf;

        internal static MethodInfo ExecutionContext_GetEngine;
        internal static MethodInfo ExecutionContext_GetThisValue;
        internal static MethodInfo ExecutionContext_GetSuperValue;
        internal static MethodInfo ObjectInstance_GetPropertyValue_Object_This;
        internal static MethodInfo ObjectInstance_SetPropertyValue_Object_This;
        internal static MethodInfo ExecutionContext_GetExecutingFunction;
        internal static MethodInfo ExecutionContext_GetNewTargetObject;
        internal static MethodInfo ExecutionContext_ConvertThisToObject;
        internal static MethodInfo ModuleLinker_InitializeEnvironment;
        internal static MethodInfo ModuleLinker_ImportCall;
        internal static MethodInfo ModuleLinker_GetImportMeta;
        internal static MethodInfo ExecutionContext_CallSuperClass;
        internal static MethodInfo ExecutionContext_CreateArgumentsInstance;
        internal static MethodInfo ExecutionContext_CreateUnmappedArgumentsInstance;
        internal static MethodInfo ExecutionContext_ParentScope;
        internal static MethodInfo ExecutionContext_CreateRuntimeScope;
        internal static MethodInfo ExecutionContext_CreateRuntimeScopeWithLayout;
        internal static MethodInfo RuntimeScope_GetSlotValue;
        internal static MethodInfo RuntimeScope_SetSlotValue;
        internal static MethodInfo RuntimeScope_InitializeSlotValue;
        internal static MethodInfo ExecutionContext_GetFrame;

        internal static FieldInfo SuspendableFrame_State;
        internal static FieldInfo SuspendableFrame_Resuming;
        internal static FieldInfo SuspendableFrame_Suspending;
        internal static FieldInfo SuspendableFrame_Delegating;
        internal static FieldInfo SuspendableFrame_Awaiting;
        internal static FieldInfo SuspendableFrame_Locals;
        internal static FieldInfo SuspendableFrame_Value;
        internal static MethodInfo SuspendableFrame_CheckResumeMode;

        internal static MethodInfo RuntimeScope_GetValue;
        internal static MethodInfo RuntimeScope_GetValueNoThrow;
        internal static MethodInfo RuntimeScope_GetValueStrict;
        internal static MethodInfo RuntimeScope_ResolveBinding;
        internal static MethodInfo RuntimeScope_GetBindingValue;
        internal static MethodInfo RuntimeScope_GetGlobalValue;
        internal static MethodInfo RuntimeScope_ResolveGlobalBinding;
        internal static MethodInfo RuntimeScope_GetGlobalBindingValue;
        internal static MethodInfo RuntimeScope_SetGlobalBindingValue;
        internal static MethodInfo RuntimeScope_SetBindingValue;
        internal static MethodInfo RuntimeScope_GetImplicitThis;
        internal static MethodInfo RuntimeScope_SetValue;
        internal static MethodInfo RuntimeScope_SetValueStrict;
        internal static MethodInfo RuntimeScope_InitializeValue;
        internal static MethodInfo RuntimeScope_CreatePerIterationCopy;
        internal static MethodInfo RuntimeScope_CreateUninitializedCopy;
        internal static MethodInfo RuntimeScope_MarkFunctionNameBinding;
        internal static MethodInfo RuntimeScope_MarkVarRedeclarableBinding;
        internal static MethodInfo RuntimeScope_Delete;
        internal static MethodInfo RuntimeScope_With;

        /// <summary>
        /// Initializes static members of this class.
        /// </summary>
        static ReflectionHelpers()
        {
            // Retrieve the various MethodInfos used for type conversion.
            TypeConverter_ToString = GetStaticMethod(typeof(TypeConverter), "ToString", typeof(object));
            TypeConverter_ToConcatenatedString = GetStaticMethod(typeof(TypeConverter), "ToConcatenatedString", typeof(object));
            TypeConverter_ToNumber = GetStaticMethod(typeof(TypeConverter), "ToNumber", typeof(object));
            TypeConverter_ToBoolean = GetStaticMethod(typeof(TypeConverter), "ToBoolean", typeof(object));
            TypeConverter_ToObject = GetStaticMethod(typeof(TypeConverter), "ToObject", typeof(ScriptEngine), typeof(object), typeof(int), typeof(string), typeof(string));
            TypeConverter_ToReferenceBase = GetStaticMethod(typeof(TypeConverter), "ToReferenceBase", typeof(ScriptEngine), typeof(object), typeof(int), typeof(string), typeof(string));
            TypeConverter_ToInteger = GetStaticMethod(typeof(TypeConverter), "ToInteger", typeof(object));
            TypeConverter_ToInt32 = GetStaticMethod(typeof(TypeConverter), "ToInt32", typeof(object));
            TypeConverter_ToUint32 = GetStaticMethod(typeof(TypeConverter), "ToUint32", typeof(object));
            TypeConverter_ToPrimitive = GetStaticMethod(typeof(TypeConverter), "ToPrimitive", typeof(object), typeof(PrimitiveTypeHint));
            TypeConverter_ToPropertyKey = GetStaticMethod(typeof(TypeConverter), "ToPropertyKey", typeof(object));

            TypeComparer_Equals = GetStaticMethod(typeof(TypeComparer), "Equals", typeof(object), typeof(object));
            TypeComparer_StrictEquals = GetStaticMethod(typeof(TypeComparer), "StrictEquals", typeof(object), typeof(object));
            TypeComparer_LessThan = GetStaticMethod(typeof(TypeComparer), "LessThan", typeof(object), typeof(object));
            TypeComparer_LessThanOrEqual = GetStaticMethod(typeof(TypeComparer), "LessThanOrEqual", typeof(object), typeof(object));
            TypeComparer_GreaterThan = GetStaticMethod(typeof(TypeComparer), "GreaterThan", typeof(object), typeof(object));
            TypeComparer_GreaterThanOrEqual = GetStaticMethod(typeof(TypeComparer), "GreaterThanOrEqual", typeof(object), typeof(object));

            TypeUtilities_TypeOf = GetStaticMethod(typeof(TypeUtilities), "TypeOf", typeof(object));
            TypeUtilities_EnumeratePropertyNames = GetStaticMethod(typeof(TypeUtilities), "EnumeratePropertyNames", typeof(ScriptEngine), typeof(object));
            TypeUtilities_Add = GetStaticMethod(typeof(TypeUtilities), "Add", typeof(object), typeof(object));
            TypeUtilities_IsPrimitiveOrObject = GetStaticMethod(typeof(TypeUtilities), "IsPrimitiveOrObject", typeof(object));
            TypeUtilities_VerifyThisObject = GetStaticMethod(typeof(TypeUtilities), "VerifyThisObject", typeof(ScriptEngine), typeof(object), typeof(string));
            IteratorRecord_ForOf = GetStaticMethod(typeof(IteratorRecord), nameof(IteratorRecord.ForOf), typeof(ScriptEngine), typeof(object));
            IteratorRecord_MoveNext = GetInstanceMethod(typeof(IteratorRecord), nameof(IteratorRecord.MoveNext));
            IteratorRecord_Current = GetField(typeof(IteratorRecord), nameof(IteratorRecord.Current));
            IteratorRecord_Close = GetInstanceMethod(typeof(IteratorRecord), nameof(IteratorRecord.Close));
            IteratorRecord_CloseOnThrow = GetInstanceMethod(typeof(IteratorRecord), nameof(IteratorRecord.CloseOnThrow));
            IteratorRecord_StepValue = GetInstanceMethod(typeof(IteratorRecord), nameof(IteratorRecord.StepValue));
            IteratorRecord_RestToArray = GetInstanceMethod(typeof(IteratorRecord), nameof(IteratorRecord.RestToArray), typeof(ScriptEngine));
            IteratorRecord_CloseIfNotDone = GetInstanceMethod(typeof(IteratorRecord), nameof(IteratorRecord.CloseIfNotDone));
            IteratorRecord_CloseOnThrowIfNotDone = GetInstanceMethod(typeof(IteratorRecord), nameof(IteratorRecord.CloseOnThrowIfNotDone));
            AsyncIteration_GetAsyncIterator = GetStaticMethod(typeof(AsyncIteration), nameof(AsyncIteration.GetAsyncIterator), typeof(ScriptEngine), typeof(object));
            AsyncIteration_Next = GetStaticMethod(typeof(AsyncIteration), nameof(AsyncIteration.Next), typeof(AsyncIteratorRecord));
            AsyncIteration_IsDone = GetStaticMethod(typeof(AsyncIteration), nameof(AsyncIteration.IsDone), typeof(object));
            AsyncIteration_GetValue = GetStaticMethod(typeof(AsyncIteration), nameof(AsyncIteration.GetValue), typeof(object));
            AsyncIteration_Return = GetStaticMethod(typeof(AsyncIteration), nameof(AsyncIteration.Return), typeof(AsyncIteratorRecord));
            AsyncIteration_CheckReturnResult = GetStaticMethod(typeof(AsyncIteration), nameof(AsyncIteration.CheckReturnResult), typeof(object));
            AsyncIteration_ReturnOnThrow = GetStaticMethod(typeof(AsyncIteration), nameof(AsyncIteration.ReturnOnThrow), typeof(AsyncIteratorRecord));

            ObjectInstance_Delete = GetInstanceMethod(typeof(ObjectInstance), "Delete", typeof(object), typeof(bool));
            ObjectInstance_DefineProperty = GetInstanceMethod(typeof(ObjectInstance), "DefineProperty", typeof(object), typeof(PropertyDescriptor), typeof(bool));
            ObjectInstance_HasProperty = GetInstanceMethod(typeof(ObjectInstance), "HasProperty", typeof(object));
            ObjectInstance_Indexer_Object = GetInstanceMethod(typeof(ObjectInstance), "get_Item", typeof(object));
            ObjectInstance_Indexer_UInt = GetInstanceMethod(typeof(ObjectInstance), "get_Item", typeof(uint));
            ObjectInstance_GetPropertyValue_PropertyReference = GetInstanceMethod(typeof(ObjectInstance), "GetPropertyValue", typeof(PropertyReference));
            ObjectInstance_SetPropertyValue_Object = GetInstanceMethod(typeof(ObjectInstance), "SetPropertyValue", typeof(object), typeof(object), typeof(bool));
            ObjectInstance_GetPropertyValue_Object_This = GetInstanceMethod(typeof(ObjectInstance), "GetPropertyValue", typeof(object), typeof(object));
            ObjectInstance_SetPropertyValue_Object_This = GetInstanceMethod(typeof(ObjectInstance), "SetPropertyValue", typeof(object), typeof(object), typeof(object), typeof(bool));
            ObjectInstance_SetPropertyValue_Int = GetInstanceMethod(typeof(ObjectInstance), "SetPropertyValue", typeof(uint), typeof(object), typeof(bool));
            ObjectInstance_SetPropertyValue_PropertyReference = GetInstanceMethod(typeof(ObjectInstance), "SetPropertyValue", typeof(PropertyReference), typeof(object), typeof(bool));
            ObjectInstance_InitializeMissingProperty = GetInstanceMethod(typeof(ObjectInstance), "InitializeMissingProperty", typeof(object), typeof(PropertyAttributes));

            FunctionInstance_HasInstance = GetInstanceMethod(typeof(FunctionInstance), "HasInstance", typeof(object));
            FunctionInstance_ConstructWithStackTrace = GetInstanceMethod(typeof(FunctionInstance), "ConstructWithStackTrace", typeof(string), typeof(string), typeof(int), typeof(FunctionInstance), typeof(object[]));
            FunctionCallSite_Call = GetStaticMethod(typeof(FunctionCallSite), nameof(FunctionCallSite.Call), typeof(object), typeof(object), typeof(object[]), typeof(FunctionCallSite));
            FunctionCallSite_CallImplicitAwait = GetStaticMethod(typeof(FunctionCallSite), nameof(FunctionCallSite.CallImplicitAwait), typeof(object), typeof(object), typeof(object[]), typeof(FunctionCallSite));
            FunctionCallSite_GetAwaitedResult = GetStaticMethod(typeof(FunctionCallSite), nameof(FunctionCallSite.GetAwaitedResult), typeof(object), typeof(FunctionCallSite));
            FunctionInstance_InstancePrototype = GetInstanceMethod(typeof(FunctionInstance), "get_InstancePrototype");

            ScriptEngine_Global = GetInstanceMethod(typeof(ScriptEngine), "get_Global");
            ScriptEngine_Boolean = GetInstanceMethod(typeof(ScriptEngine), "get_Boolean");
            ScriptEngine_Function = GetInstanceMethod(typeof(ScriptEngine), "get_Function");
            ScriptEngine_RegExp = GetInstanceMethod(typeof(ScriptEngine), "get_RegExp");
            ScriptEngine_Array = GetInstanceMethod(typeof(ScriptEngine), "get_Array");
            ScriptEngine_Object = GetInstanceMethod(typeof(ScriptEngine), "get_Object");
            ScriptEngine_CanCatchException = GetInstanceMethod(typeof(ScriptEngine), "CanCatchException", typeof(object));
            ScriptEngine_CheckInterrupt = GetInstanceMethod(typeof(ScriptEngine), nameof(ScriptEngine.CheckInterrupt));
            ScriptEngine_OnFunctionEntry = GetInstanceMethod(typeof(ScriptEngine), nameof(ScriptEngine.OnFunctionEntry));
            Global_DirectEval = GetStaticMethod(typeof(GlobalObject), nameof(GlobalObject.DirectEval), typeof(ScriptEngine), typeof(object), typeof(RuntimeScope), typeof(ExecutionContext), typeof(bool));
            Global_DirectEvalInParameters = GetStaticMethod(typeof(GlobalObject), nameof(GlobalObject.DirectEvalInParameters), typeof(ScriptEngine), typeof(object), typeof(RuntimeScope), typeof(ExecutionContext), typeof(bool), typeof(string[]));
            Global_Eval = GetStaticMethod(typeof(GlobalObject), nameof(GlobalObject.Eval), typeof(ScriptEngine), typeof(object), typeof(RuntimeScope), typeof(object), typeof(bool));

            String_Constructor_Char_Int = GetConstructor(typeof(string), typeof(char), typeof(int));
            String_Concat = GetStaticMethod(typeof(string), "Concat", typeof(string[]));
            String_Concat_String_String = GetStaticMethod(typeof(string), "Concat", typeof(string), typeof(string));
            String_Length = GetInstanceMethod(typeof(string), "get_Length");
            String_CompareOrdinal = GetStaticMethod(typeof(string), "CompareOrdinal", typeof(string), typeof(string));
            String_Format = GetStaticMethod(typeof(string), "Format", typeof(string), typeof(object[]));
            String_GetChars = GetInstanceMethod(typeof(string), "get_Chars", typeof(int));

            ConcatenatedString_Constructor_String = GetConstructor(typeof(ConcatenatedString), typeof(string));
            ConcatenatedString_Constructor_String_String = GetConstructor(typeof(ConcatenatedString), typeof(string), typeof(string));
            ConcatenatedString_Length = GetInstanceMethod(typeof(ConcatenatedString), "get_Length");
            ConcatenatedString_Concatenate_Object = GetInstanceMethod(typeof(ConcatenatedString), "Concatenate", typeof(object));
            ConcatenatedString_Concatenate_String = GetInstanceMethod(typeof(ConcatenatedString), "Concatenate", typeof(string));
            ConcatenatedString_Concatenate_ConcatenatedString = GetInstanceMethod(typeof(ConcatenatedString), "Concatenate", typeof(ConcatenatedString));
            ConcatenatedString_Append_Object = GetInstanceMethod(typeof(ConcatenatedString), "Append", typeof(object));
            ConcatenatedString_Append_String = GetInstanceMethod(typeof(ConcatenatedString), "Append", typeof(string));
            ConcatenatedString_Append_ConcatenatedString = GetInstanceMethod(typeof(ConcatenatedString), "Append", typeof(ConcatenatedString));
            ConcatenatedString_ToString = GetInstanceMethod(typeof(ConcatenatedString), "ToString");

            JavaScriptException_Constructor_Error = GetConstructor(typeof(JavaScriptException), typeof(ErrorType), typeof(string), typeof(int), typeof(string), typeof(string));
            JavaScriptException_Constructor_Object = GetConstructor(typeof(JavaScriptException), typeof(object), typeof(int), typeof(string), typeof(string));
            IEnumerable_String_GetEnumerator = GetInstanceMethod(typeof(IEnumerable<string>), "GetEnumerator");
            IEnumerator_MoveNext = GetInstanceMethod(typeof(System.Collections.IEnumerator), "MoveNext");
            IEnumerator_String_Current = GetInstanceMethod(typeof(IEnumerator<string>), "get_Current");
            JavaScriptException_GetErrorObject = GetInstanceMethod(typeof(JavaScriptException), "GetErrorObject", typeof(ScriptEngine));
            Boolean_Construct = GetInstanceMethod(typeof(BooleanConstructor), "Construct", typeof(bool));
            
            RegExp_Construct = GetInstanceMethod(typeof(RegExpConstructor), "Construct", typeof(object), typeof(string));
            Array_New = GetInstanceMethod(typeof(ArrayConstructor), "New", typeof(object[]));
            Object_Construct = GetInstanceMethod(typeof(ObjectConstructor), "Construct");
            Delegate_CreateDelegate = GetStaticMethod(typeof(Delegate), "CreateDelegate", typeof(Type), typeof(MethodInfo));
            Type_GetTypeFromHandle = GetStaticMethod(typeof(Type), "GetTypeFromHandle", typeof(RuntimeTypeHandle));
            MethodBase_GetMethodFromHandle = GetStaticMethod(typeof(MethodBase), "GetMethodFromHandle", typeof(RuntimeMethodHandle));
            PropertyDescriptor_Constructor2 = GetConstructor(typeof(PropertyDescriptor), typeof(object), typeof(PropertyAttributes));
            PropertyDescriptor_Constructor3 = GetConstructor(typeof(PropertyDescriptor), typeof(FunctionInstance), typeof(FunctionInstance), typeof(PropertyAttributes));
            Decimal_Constructor_Double = GetConstructor(typeof(decimal), typeof(double));
            PropertyName_Constructor = GetConstructor(typeof(PropertyReference), typeof(string));

            ClrInstanceWrapper_GetWrappedInstance = GetInstanceMethod(typeof(ClrInstanceWrapper), "get_WrappedInstance");
            ClrInstanceWrapper_Create = GetStaticMethod(typeof(ClrInstanceWrapper), "Create", new Type[] { typeof(ScriptEngine), typeof(object) });
            Decimal_ToDouble = GetStaticMethod(typeof(decimal), "ToDouble", typeof(decimal));
            BinderUtilities_ResolveOverloads = GetStaticMethod(typeof(BinderUtilities), "ResolveOverloads", typeof(RuntimeMethodHandle[]), typeof(ScriptEngine), typeof(object), typeof(object[]));
            Convert_ToInt32_Double = GetStaticMethod(typeof(Convert), "ToInt32", typeof(double));
            Math_Pow = GetStaticMethod(typeof(MathObject), "Pow", typeof(double), typeof(double));
            Array_Empty_Object = typeof(Array).GetMethod(nameof(Array.Empty)).MakeGenericMethod(typeof(object));

            Undefined_Value = GetField(typeof(Undefined), "Value");
            Null_Value = GetField(typeof(Null), "Value");


            // Functions
            FunctionTemplate_Create = GetInstanceMethod(typeof(FunctionTemplate), nameof(FunctionTemplate.Create),
                typeof(ExecutionContext), typeof(string), typeof(RuntimeScope), typeof(ObjectInstance));
            ReflectionHelpers_GetFunctionName = GetStaticMethod(typeof(ReflectionHelpers), nameof(GetFunctionName), typeof(object));
            ReflectionHelpers_SetMember = GetStaticMethod(typeof(ReflectionHelpers), nameof(SetMember), typeof(object), typeof(object),
                typeof(PropertyReference), typeof(ExecutionContext), typeof(bool), typeof(int), typeof(string), typeof(string));
            ReflectionHelpers_GetMember = GetStaticMethod(typeof(ReflectionHelpers), nameof(GetMember), typeof(object),
                typeof(PropertyReference), typeof(ExecutionContext), typeof(int), typeof(string), typeof(string));

            // Object literals
            ReflectionHelpers_SetObjectLiteralValue = GetStaticMethod(typeof(ReflectionHelpers), "SetObjectLiteralValue", typeof(ObjectInstance), typeof(object), typeof(object));
            ReflectionHelpers_SetObjectLiteralPrototype = GetStaticMethod(typeof(ReflectionHelpers), nameof(SetObjectLiteralPrototype), typeof(ObjectInstance), typeof(object));
            ReflectionHelpers_SetObjectLiteralGetter = GetStaticMethod(typeof(ReflectionHelpers), "SetObjectLiteralGetter", typeof(ObjectInstance), typeof(object), typeof(UserDefinedFunction));
            ReflectionHelpers_SetObjectLiteralSetter = GetStaticMethod(typeof(ReflectionHelpers), "SetObjectLiteralSetter", typeof(ObjectInstance), typeof(object), typeof(UserDefinedFunction));
            ReflectionHelpers_CopyDataProperties = GetStaticMethod(typeof(ReflectionHelpers), nameof(CopyDataProperties), typeof(ObjectInstance), typeof(object));

            // Nullish coalescing and optional chaining
            ReflectionHelpers_IsNullish = GetStaticMethod(typeof(ReflectionHelpers), nameof(IsNullish), typeof(object));

            // Spread and rest
            List_Object_Constructor = GetConstructor(typeof(List<object>));
            List_Object_Add = GetInstanceMethod(typeof(List<object>), "Add", typeof(object));
            List_Object_ToArray = GetInstanceMethod(typeof(List<object>), "ToArray");
            ReflectionHelpers_AppendSpread = GetStaticMethod(typeof(ReflectionHelpers), nameof(AppendSpread), typeof(ScriptEngine), typeof(List<object>), typeof(object));
            ReflectionHelpers_CreateRestArray = GetStaticMethod(typeof(ReflectionHelpers), nameof(CreateRestArray), typeof(ScriptEngine), typeof(object[]), typeof(int));

            // Destructuring
            ReflectionHelpers_RequireObjectCoercible = GetStaticMethod(typeof(ReflectionHelpers), nameof(RequireObjectCoercible), typeof(object));
            ReflectionHelpers_SetFunctionNameFromKey = GetStaticMethod(typeof(ReflectionHelpers), nameof(SetFunctionNameFromKey), typeof(object), typeof(object));
            ReflectionHelpers_CreateBigInt = GetStaticMethod(typeof(ReflectionHelpers), nameof(CreateBigInt), typeof(string));
            NumericOperators_Binary = GetStaticMethod(typeof(NumericOperators), nameof(NumericOperators.Binary), typeof(object), typeof(object), typeof(int));
            NumericOperators_CompareObjectNumber = GetStaticMethod(typeof(NumericOperators), nameof(NumericOperators.Compare), typeof(object), typeof(double), typeof(int));
            NumericOperators_CompareNumberObject = GetStaticMethod(typeof(NumericOperators), nameof(NumericOperators.Compare), typeof(double), typeof(object), typeof(int));
            NumericOperators_Negate = GetStaticMethod(typeof(NumericOperators), nameof(NumericOperators.Negate), typeof(object));
            NumericOperators_BitwiseNot = GetStaticMethod(typeof(NumericOperators), nameof(NumericOperators.BitwiseNot), typeof(object));
            NumericOperators_IncrementValue = GetStaticMethod(typeof(NumericOperators), nameof(NumericOperators.IncrementValue), typeof(object), typeof(bool));
            NumericOperators_Increment = GetStaticMethod(typeof(NumericOperators), nameof(NumericOperators.Increment), typeof(object), typeof(bool));
            TypeConverter_ToNumeric = GetStaticMethod(typeof(TypeConverter), nameof(TypeConverter.ToNumeric), typeof(object));
            ReflectionHelpers_GetPatternValue = GetStaticMethod(typeof(ReflectionHelpers), nameof(GetPatternValue), typeof(ScriptEngine), typeof(object), typeof(object));
            ReflectionHelpers_CopyRestProperties = GetStaticMethod(typeof(ReflectionHelpers), nameof(CopyRestProperties), typeof(ScriptEngine), typeof(object), typeof(List<object>));

            // Classes
            ReflectionHelpers_ConstructClass = GetStaticMethod(typeof(ReflectionHelpers), "ConstructClass", typeof(ScriptEngine), typeof(string), typeof(object), typeof(UserDefinedFunction), typeof(string));
            ReflectionHelpers_SetClassValue = GetStaticMethod(typeof(ReflectionHelpers), "SetClassValue", typeof(ObjectInstance), typeof(object), typeof(object));
            ReflectionHelpers_SetClassGetter = GetStaticMethod(typeof(ReflectionHelpers), "SetClassGetter", typeof(ObjectInstance), typeof(object), typeof(UserDefinedFunction));
            ReflectionHelpers_SetClassSetter = GetStaticMethod(typeof(ReflectionHelpers), "SetClassSetter", typeof(ObjectInstance), typeof(object), typeof(UserDefinedFunction));
            ReflectionHelpers_CreatePrivateName = GetStaticMethod(typeof(ReflectionHelpers), nameof(CreatePrivateName), typeof(string));
            ReflectionHelpers_AddClassField = GetStaticMethod(typeof(ReflectionHelpers), nameof(AddClassField), typeof(FunctionInstance), typeof(object), typeof(UserDefinedFunction), typeof(bool), typeof(bool));
            ReflectionHelpers_AddClassPrivateMethod = GetStaticMethod(typeof(ReflectionHelpers), nameof(AddClassPrivateMethod), typeof(FunctionInstance), typeof(object), typeof(UserDefinedFunction), typeof(int), typeof(bool));
            ReflectionHelpers_AddClassStaticBlock = GetStaticMethod(typeof(ReflectionHelpers), nameof(AddClassStaticBlock), typeof(FunctionInstance), typeof(UserDefinedFunction));
            ReflectionHelpers_InitializeStaticElements = GetStaticMethod(typeof(ReflectionHelpers), nameof(InitializeStaticElements), typeof(FunctionInstance));
            ReflectionHelpers_PrivateGet = GetStaticMethod(typeof(ReflectionHelpers), nameof(PrivateGet), typeof(object), typeof(object));
            ReflectionHelpers_PrivateSet = GetStaticMethod(typeof(ReflectionHelpers), nameof(PrivateSet), typeof(object), typeof(object), typeof(object));
            ReflectionHelpers_PrivateIn = GetStaticMethod(typeof(ReflectionHelpers), nameof(PrivateIn), typeof(object), typeof(object));

            // Template literals
            ReflectionHelpers_GetCachedTemplateStringsArray = GetStaticMethod(typeof(ReflectionHelpers), nameof(GetCachedTemplateStringsArray), typeof(ScriptEngine), typeof(int));
            ReflectionHelpers_CreateTemplateStringsArray = GetStaticMethod(typeof(ReflectionHelpers), nameof(CreateTemplateStringsArray), typeof(ScriptEngine), typeof(int), typeof(string[]), typeof(string[]));

            // instanceof
            ReflectionHelpers_InstanceOf = GetStaticMethod(typeof(ReflectionHelpers), nameof(InstanceOf), typeof(object), typeof(object), typeof(int), typeof(string), typeof(string));

            // ExecutionContext
            ExecutionContext_GetEngine = GetInstanceMethod(typeof(ExecutionContext), "get_" + nameof(ExecutionContext.Engine));
            ExecutionContext_GetThisValue = GetInstanceMethod(typeof(ExecutionContext), "get_" + nameof(ExecutionContext.ThisValue));
            ExecutionContext_GetSuperValue = GetInstanceMethod(typeof(ExecutionContext), "get_" + nameof(ExecutionContext.SuperBase));
            ExecutionContext_GetExecutingFunction = GetInstanceMethod(typeof(ExecutionContext), "get_" + nameof(ExecutionContext.ExecutingFunction));
            ExecutionContext_GetNewTargetObject = GetInstanceMethod(typeof(ExecutionContext), "get_" + nameof(ExecutionContext.NewTargetObject));
            ExecutionContext_ConvertThisToObject = GetInstanceMethod(typeof(ExecutionContext), nameof(ExecutionContext.ConvertThisToObject));
            ModuleLinker_InitializeEnvironment = GetStaticMethod(typeof(ModuleLinker), nameof(ModuleLinker.InitializeEnvironment), typeof(ExecutionContext), typeof(RuntimeScope));
            ModuleLinker_ImportCall = GetStaticMethod(typeof(ModuleLinker), nameof(ModuleLinker.ImportCall), typeof(ExecutionContext), typeof(object), typeof(object), typeof(string));
            ModuleLinker_GetImportMeta = GetStaticMethod(typeof(ModuleLinker), nameof(ModuleLinker.GetImportMeta), typeof(ExecutionContext));
            ExecutionContext_CallSuperClass = GetInstanceMethod(typeof(ExecutionContext), nameof(ExecutionContext.CallSuperClass), typeof(object[]));
            ExecutionContext_CreateArgumentsInstance = GetInstanceMethod(typeof(ExecutionContext), nameof(ExecutionContext.CreateArgumentsInstance), typeof(RuntimeScope), typeof(object[]));
            ExecutionContext_CreateUnmappedArgumentsInstance = GetInstanceMethod(typeof(ExecutionContext), nameof(ExecutionContext.CreateUnmappedArgumentsInstance), typeof(RuntimeScope), typeof(object[]));
            ExecutionContext_ParentScope = GetInstanceMethod(typeof(ExecutionContext), "get_" + nameof(ExecutionContext.ParentScope));
            ExecutionContext_CreateRuntimeScope = GetInstanceMethod(typeof(ExecutionContext), nameof(ExecutionContext.CreateRuntimeScope), typeof(RuntimeScope), typeof(ScopeType), typeof(string[]), typeof(string[]), typeof(string[]), typeof(string[]));
            ExecutionContext_CreateRuntimeScopeWithLayout = GetInstanceMethod(typeof(ExecutionContext), nameof(ExecutionContext.CreateRuntimeScope), typeof(RuntimeScope), typeof(RuntimeScope.Layout));
            RuntimeScope_GetSlotValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetSlotValue), typeof(RuntimeScope), typeof(int), typeof(int), typeof(string), typeof(bool), typeof(int), typeof(string));
            RuntimeScope_SetSlotValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.SetSlotValue), typeof(RuntimeScope), typeof(int), typeof(int), typeof(string), typeof(object), typeof(bool), typeof(int), typeof(string));
            RuntimeScope_InitializeSlotValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.InitializeSlotValue), typeof(RuntimeScope), typeof(int), typeof(int), typeof(string), typeof(object), typeof(int), typeof(string));
            ExecutionContext_GetFrame = GetInstanceMethod(typeof(ExecutionContext), "get_" + nameof(ExecutionContext.Frame));

            // SuspendableFrame
            SuspendableFrame_State = GetField(typeof(SuspendableFrame), nameof(SuspendableFrame.State));
            SuspendableFrame_Resuming = GetField(typeof(SuspendableFrame), nameof(SuspendableFrame.Resuming));
            SuspendableFrame_Suspending = GetField(typeof(SuspendableFrame), nameof(SuspendableFrame.Suspending));
            SuspendableFrame_Delegating = GetField(typeof(SuspendableFrame), nameof(SuspendableFrame.Delegating));
            SuspendableFrame_Awaiting = GetField(typeof(SuspendableFrame), nameof(SuspendableFrame.Awaiting));
            SuspendableFrame_Locals = GetField(typeof(SuspendableFrame), nameof(SuspendableFrame.Locals));
            SuspendableFrame_Value = GetField(typeof(SuspendableFrame), nameof(SuspendableFrame.Value));
            SuspendableFrame_CheckResumeMode = GetInstanceMethod(typeof(SuspendableFrame), nameof(SuspendableFrame.CheckResumeMode), typeof(int), typeof(string), typeof(string));

            // RuntimeScope
            RuntimeScope_GetValue = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetValue), typeof(string), typeof(int), typeof(string));
            RuntimeScope_GetValueNoThrow = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetValueNoThrow), typeof(string), typeof(int), typeof(string));
            RuntimeScope_GetValueStrict = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetValueStrict), typeof(string), typeof(int), typeof(string));
            RuntimeScope_ResolveBinding = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.ResolveBinding), typeof(string));
            RuntimeScope_GetBindingValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetBindingValue), typeof(RuntimeScope), typeof(string), typeof(bool), typeof(int), typeof(string));
            RuntimeScope_GetGlobalValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetGlobalValue), typeof(ScriptEngine), typeof(GlobalVariableReference), typeof(bool), typeof(int), typeof(string));
            RuntimeScope_ResolveGlobalBinding = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.ResolveGlobalBinding), typeof(ScriptEngine), typeof(GlobalVariableReference));
            RuntimeScope_GetGlobalBindingValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetGlobalBindingValue), typeof(RuntimeScope), typeof(ScriptEngine), typeof(GlobalVariableReference), typeof(bool), typeof(int), typeof(string));
            RuntimeScope_SetGlobalBindingValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.SetGlobalBindingValue), typeof(RuntimeScope), typeof(ScriptEngine), typeof(GlobalVariableReference), typeof(object), typeof(bool), typeof(int), typeof(string));
            RuntimeScope_SetBindingValue = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.SetBindingValue), typeof(RuntimeScope), typeof(RuntimeScope), typeof(string), typeof(object), typeof(bool), typeof(int), typeof(string));
            RuntimeScope_GetImplicitThis = GetStaticMethod(typeof(RuntimeScope), nameof(RuntimeScope.GetImplicitThis), typeof(RuntimeScope));
            RuntimeScope_SetValue = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.SetValue), typeof(string), typeof(object), typeof(int), typeof(string));
            RuntimeScope_SetValueStrict = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.SetValueStrict), typeof(string), typeof(object), typeof(int), typeof(string));
            RuntimeScope_InitializeValue = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.InitializeValue), typeof(string), typeof(object), typeof(int), typeof(string));
            RuntimeScope_CreatePerIterationCopy = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.CreatePerIterationCopy));
            RuntimeScope_CreateUninitializedCopy = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.CreateUninitializedCopy));
            RuntimeScope_MarkFunctionNameBinding = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.MarkFunctionNameBinding), typeof(string));
            RuntimeScope_MarkVarRedeclarableBinding = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.MarkVarRedeclarableBinding), typeof(string));
            RuntimeScope_Delete = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.Delete), typeof(string));
            RuntimeScope_With = GetInstanceMethod(typeof(RuntimeScope), nameof(RuntimeScope.With), typeof(object));
        }



        //     CODE-GEN METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new instance of a user-defined function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="container"> A reference to the containing class prototype or object literal (or <c>null</c>). </param>
        /// <remarks> This is used by functions declared in JavaScript code (including getters and setters). </remarks>
        public static UserDefinedFunction CreateFunction(ObjectInstance prototype, string name, IList<string> argumentNames,
            RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ObjectInstance container)
        {
            return new UserDefinedFunction(prototype, name, argumentNames, parentScope, bodyText, generatedMethod, strictMode, container);
        }

        /// <summary>
        /// Creates a new instance of a method, getter or setter (of an object literal or class):
        /// it is not a constructor and has no "prototype" property.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="container"> A reference to the containing class prototype or object literal (or <c>null</c>). </param>
        public static UserDefinedFunction CreateMethod(ObjectInstance prototype, string name, IList<string> argumentNames,
            RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ObjectInstance container)
        {
            return new UserDefinedFunction(prototype, name, argumentNames, parentScope, bodyText, generatedMethod, strictMode, container, isMethod: true);
        }

        /// <summary>
        /// Creates a new instance of an arrow function.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="lexicalContext"> The execution context of the code that creates the
        /// function; it provides "this", "super" and "new.target". </param>
        /// <param name="hasExpressionBody"> <c>true</c> if the body is an expression rather than a block. </param>
        /// <param name="isAsync"> <c>true</c> for an async arrow function. </param>
        internal static UserDefinedFunction CreateArrowFunction(ObjectInstance prototype, string name, IList<string> argumentNames,
            RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ExecutionContext lexicalContext, bool hasExpressionBody, bool isAsync)
        {
            if (isAsync)
                prototype = prototype.Engine.AsyncFunctionPrototype;
            return new UserDefinedFunction(prototype, name, argumentNames, parentScope, bodyText, generatedMethod, strictMode, lexicalContext, hasExpressionBody, isAsync);
        }

        /// <summary>
        /// Gets the value of a named property ("target.name"): converts the target to an object,
        /// then gets the property.  Not inlined: it replaces a sequence that costs the JIT much
        /// more than it costs to run.
        /// </summary>
        /// <param name="target"> The value whose property is read. </param>
        /// <param name="property"> The property reference (and cache) of the access site. </param>
        /// <param name="context"> The execution context. </param>
        /// <param name="lineNumber"> The line number of the property access. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <param name="functionName"> The name of the function.  Can be <c>null</c>. </param>
        /// <returns> The value of the property. </returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static object GetMember(object target, PropertyReference property, ExecutionContext context,
            int lineNumber, string sourcePath, string functionName)
        {
            var obj = TypeConverter.ToReferenceBase(context.Engine, target, lineNumber, sourcePath, functionName);
            return obj.GetPropertyValue(property);
        }

        /// <summary>
        /// Assigns a value to a named property (PutValue of "target.name = value"): converts the
        /// target to an object, then sets the property.  Not inlined: it replaces a sequence that
        /// costs the JIT much more than it costs to run.
        /// </summary>
        /// <param name="target"> The value whose property is set. </param>
        /// <param name="value"> The value to assign. </param>
        /// <param name="property"> The property reference (and cache) of the access site. </param>
        /// <param name="context"> The execution context. </param>
        /// <param name="strictMode"> <c>true</c> if the code is strict mode code. </param>
        /// <param name="lineNumber"> The line number of the assignment. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <param name="functionName"> The name of the function.  Can be <c>null</c>. </param>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void SetMember(object target, object value, PropertyReference property, ExecutionContext context,
            bool strictMode, int lineNumber, string sourcePath, string functionName)
        {
            var obj = TypeConverter.ToReferenceBase(context.Engine, target, lineNumber, sourcePath, functionName);
            obj.SetPropertyValue(property, value, strictMode);
        }

        /// <summary>
        /// Gets the name of a function from a computed property key: a symbol key gives
        /// "[description]".
        /// </summary>
        /// <param name="key"> The property key. </param>
        /// <returns> The function name. </returns>
        internal static string GetFunctionName(object key)
        {
            key = TypeConverter.ToPropertyKey(key);
            if (key is Symbol symbol)
                return symbol.Description == null ? string.Empty : "[" + symbol.Description + "]";
            return TypeConverter.ToString(key);
        }

        /// <summary>
        /// Creates a generator function.
        /// </summary>
        /// <param name="prototype"> The prototype of Function instances; generator functions
        /// use the engine's %GeneratorFunction.prototype% instead. </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function, plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="container"> The object containing the function (for methods), or <c>null</c>. </param>
        /// <returns> A new generator function. </returns>
        internal static UserDefinedFunction CreateGeneratorFunction(ObjectInstance prototype, string name, IList<string> argumentNames,
            RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ObjectInstance container)
        {
            return new UserDefinedFunction(prototype.Engine.GeneratorFunctionPrototype, name, argumentNames, parentScope, bodyText, generatedMethod, strictMode, container, isGenerator: true, isAsync: false);
        }

        /// <summary>
        /// Creates an async function (or async method).
        /// </summary>
        /// <param name="prototype"> The prototype of Function (used to find the script engine). </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function, plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="container"> The object that contains the method (used for super), or <c>null</c>. </param>
        /// <returns> A new async function. </returns>
        internal static UserDefinedFunction CreateAsyncFunction(ObjectInstance prototype, string name, IList<string> argumentNames,
            RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ObjectInstance container)
        {
            return new UserDefinedFunction(prototype.Engine.AsyncFunctionPrototype, name, argumentNames, parentScope, bodyText, generatedMethod, strictMode, container, isGenerator: false, isAsync: true);
        }

        /// <summary>
        /// Creates an async generator function (or async generator method).
        /// </summary>
        /// <param name="prototype"> The prototype of Function (used to find the script engine). </param>
        /// <param name="name"> The name of the function. </param>
        /// <param name="argumentNames"> The names of the arguments. </param>
        /// <param name="parentScope"> The scope at the point the function is declared. </param>
        /// <param name="bodyText"> The source code for the function body. </param>
        /// <param name="generatedMethod"> A delegate which represents the body of the function, plus any dependencies. </param>
        /// <param name="strictMode"> <c>true</c> if the function body is strict mode; <c>false</c> otherwise. </param>
        /// <param name="container"> The object that contains the method (used for super), or <c>null</c>. </param>
        /// <returns> A new async generator function. </returns>
        internal static UserDefinedFunction CreateAsyncGeneratorFunction(ObjectInstance prototype, string name, IList<string> argumentNames,
            RuntimeScope parentScope, string bodyText, GeneratedMethod generatedMethod, bool strictMode, ObjectInstance container)
        {
            return new UserDefinedFunction(prototype.Engine.AsyncGeneratorFunctionPrototype, name, argumentNames, parentScope, bodyText, generatedMethod, strictMode, container, isGenerator: true, isAsync: true);
        }

        /// <summary>
        /// Sets the value of a object literal property to a value.
        /// </summary>
        /// <param name="obj"> The object to set the property on. </param>
        /// <param name="key"> The property key (can be a string or a symbol). </param>
        /// <param name="value"> The value to set. </param>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void SetObjectLiteralValue(ObjectInstance obj, object key, object value)
        {
            obj.DefineProperty(key, new PropertyDescriptor(value, PropertyAttributes.FullAccess), throwOnError: false);
        }

        /// <summary>
        /// Sets the prototype of an object literal ("__proto__: value"), if the value is an
        /// object or null (Annex B.3.1).
        /// </summary>
        /// <param name="obj"> The object literal. </param>
        /// <param name="value"> The new prototype. </param>
        public static void SetObjectLiteralPrototype(ObjectInstance obj, object value)
        {
            if (value is ObjectInstance prototype)
                obj.SetPrototype(prototype, throwOnError: false);
            else if (value == Null.Value)
                obj.SetPrototype(null, throwOnError: false);
        }

        /// <summary>
        /// Determines whether a value is null or undefined (used by ?? and ?.).
        /// </summary>
        /// <param name="value"> The value to check. </param>
        /// <returns> <c>true</c> if the value is null or undefined. </returns>
        public static bool IsNullish(object value)
        {
            return value == null || value == Undefined.Value || value == Null.Value;
        }

        /// <summary>
        /// Sets the value of a object literal property to a getter.  If the value already has a
        /// setter then it will be retained.
        /// </summary>
        /// <param name="obj"> The object to set the property on. </param>
        /// <param name="key"> The property key (can be a string or a symbol). </param>
        /// <param name="getter"> The getter function. </param>
        public static void SetObjectLiteralGetter(ObjectInstance obj, object key, UserDefinedFunction getter)
        {
            var descriptor = obj.GetOwnPropertyDescriptor(key);
            if (descriptor.Exists == false || !descriptor.IsAccessor)
                obj.DefineProperty(key, new PropertyDescriptor(getter, null, PropertyAttributes.FullAccess), throwOnError: false);
            else
                obj.DefineProperty(key, new PropertyDescriptor(getter, descriptor.Setter, PropertyAttributes.FullAccess), throwOnError: false);
        }

        /// <summary>
        /// Sets the value of a object literal property to a setter.  If the value already has a
        /// getter then it will be retained.
        /// </summary>
        /// <param name="obj"> The object to set the property on. </param>
        /// <param name="key"> The property key (can be a string or a symbol).</param>
        /// <param name="setter"> The setter function. </param>
        public static void SetObjectLiteralSetter(ObjectInstance obj, object key, UserDefinedFunction setter)
        {
            var descriptor = obj.GetOwnPropertyDescriptor(key);
            if (descriptor.Exists == false || !descriptor.IsAccessor)
                obj.DefineProperty(key, new PropertyDescriptor(null, setter, PropertyAttributes.FullAccess), throwOnError: false);
            else
                obj.DefineProperty(key, new PropertyDescriptor(descriptor.Getter, setter, PropertyAttributes.FullAccess), throwOnError: false);
        }

        /// <summary>
        /// Copies the own enumerable properties of an object to another object, e.g. for
        /// "{ ...source }" (CopyDataProperties).
        /// </summary>
        /// <param name="target"> The object to copy the properties to. </param>
        /// <param name="source"> The object to copy the properties from.  Nothing is copied if it
        /// is undefined or null. </param>
        public static void CopyDataProperties(ObjectInstance target, object source)
        {
            if (source == Undefined.Value || source == Null.Value)
                return;
            var sourceObject = TypeConverter.ToObject(target.Engine, source);
            foreach (var key in sourceObject.OwnKeys)
            {
                var descriptor = sourceObject.GetOwnPropertyDescriptor(key);
                if (descriptor.Exists && descriptor.IsEnumerable)
                    target.DefineProperty(key, new PropertyDescriptor(sourceObject[key], PropertyAttributes.FullAccess), throwOnError: false);
            }
        }

        /// <summary>
        /// Adds the values of an iterable to a list, for a spread element ("...iterable").
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="list"> The list to add the values to. </param>
        /// <param name="iterable"> The iterable. </param>
        public static void AppendSpread(ScriptEngine engine, List<object> list, object iterable)
        {
            list.AddRange(TypeUtilities.ForOf(engine, iterable));
        }

        /// <summary>
        /// Creates the array for a rest parameter ("...args").
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="arguments"> The arguments passed to the function. </param>
        /// <param name="index"> The index of the rest parameter. </param>
        /// <returns> An array containing the arguments from the given index onwards. </returns>
        public static ArrayInstance CreateRestArray(ScriptEngine engine, object[] arguments, int index)
        {
            if (index >= arguments.Length)
                return engine.Array.New(new object[0]);
            var values = new object[arguments.Length - index];
            Array.Copy(arguments, index, values, 0, values.Length);
            return engine.Array.New(values);
        }

        /// <summary>
        /// Creates the value of a BigInt literal.
        /// </summary>
        /// <param name="value"> The value, in decimal. </param>
        /// <returns> The BigInt value. </returns>
        public static BigIntValue CreateBigInt(string value)
        {
            return new BigIntValue(System.Numerics.BigInteger.Parse(value, System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Names an anonymous function or class after the computed key of the property it is
        /// assigned to, e.g. "{ [key]: function () {} }" (SetFunctionName).  A class that
        /// defines its own static "name" member keeps it.
        /// </summary>
        /// <param name="value"> The function or class. </param>
        /// <param name="key"> The property key (a string or a symbol). </param>
        /// <returns> The value. </returns>
        public static object SetFunctionNameFromKey(object value, object key)
        {
            if (value is FunctionInstance function && function.GetOwnPropertyDescriptor("name").Value is string name && name.Length == 0)
                function.DefineProperty("name", new PropertyDescriptor(GetFunctionName(key), PropertyAttributes.Configurable), throwOnError: false);
            return value;
        }

        /// <summary>
        /// Throws a TypeError if the value to destructure with an object pattern is undefined
        /// or null (RequireObjectCoercible).
        /// </summary>
        /// <param name="value"> The value to destructure. </param>
        public static void RequireObjectCoercible(object value)
        {
            if (value == Undefined.Value || value == Null.Value)
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot destructure '{TypeConverter.ToString(value)}' as it is {TypeConverter.ToString(value)}.");
        }

        /// <summary>
        /// Gets a property value for an element of an object destructuring pattern (GetV).
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="value"> The value being destructured; not undefined or null. </param>
        /// <param name="key"> The property key. </param>
        /// <returns> The value of the property. </returns>
        public static object GetPatternValue(ScriptEngine engine, object value, object key)
        {
            return TypeConverter.ToObject(engine, value)[key];
        }

        /// <summary>
        /// Creates the object for the rest element of an object destructuring pattern: a copy
        /// of the own enumerable properties that are not named in the pattern.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="value"> The value being destructured; not undefined or null. </param>
        /// <param name="excludedKeys"> The keys of the properties named in the pattern. </param>
        /// <returns> A new object. </returns>
        public static ObjectInstance CopyRestProperties(ScriptEngine engine, object value, List<object> excludedKeys)
        {
            var result = engine.Object.Construct();
            var source = TypeConverter.ToObject(engine, value);
            foreach (var key in source.OwnKeys)
            {
                if (IsExcludedKey(excludedKeys, key))
                    continue;
                var descriptor = source.GetOwnPropertyDescriptor(key);
                if (descriptor.Exists && descriptor.IsEnumerable)
                    result.DefineProperty(key, new PropertyDescriptor(source[key], PropertyAttributes.FullAccess), throwOnError: false);
            }
            return result;
        }

        /// <summary>
        /// Determines whether a property key is in the list of excluded keys.
        /// </summary>
        private static bool IsExcludedKey(List<object> excludedKeys, object key)
        {
            var keyString = key is Symbol ? null : TypeConverter.ToString(key);
            foreach (var excludedKey in excludedKeys)
            {
                if (excludedKey is Symbol)
                {
                    if (excludedKey == key)
                        return true;
                }
                else if (keyString != null && TypeConverter.ToString(excludedKey) == keyString)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Retrieves a cached template string array, using the given call site ID as the cache key.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="callSiteId"> The call site ID to use as a cache key. </param>
        /// <returns></returns>
        public static ArrayInstance GetCachedTemplateStringsArray(ScriptEngine engine, int callSiteId)
        {
            return engine.GetCachedTemplateStringsArray(callSiteId);
        }

        /// <summary>
        /// Creates an array suitable for passing to a tag function.
        /// </summary>
        /// <param name="engine"> The associated script engine. </param>
        /// <param name="callSiteId"> The call site ID to use as a cache key. </param>
        /// <param name="strings"> An array of strings that make up the template literal,
        /// with escape character processing. </param>
        /// <param name="rawStrings"> An array of strings that make up the template literal,
        /// without any escape character processing. </param>
        /// <returns> A JS array suitable for passing to a tag function. </returns>
        public static ArrayInstance CreateTemplateStringsArray(ScriptEngine engine, int callSiteId, string[] strings, string[] rawStrings)
        {
            // The result is a frozen array with a 'raw' property which is also a frozen array.  A
            // string with an invalid escape sequence (null) is undefined.
            var cooked = new object[strings.Length];
            for (int i = 0; i < strings.Length; i++)
                cooked[i] = strings[i] ?? (object)Undefined.Value;
            var result = engine.Array.New(cooked);
            var raw = engine.Array.New(rawStrings);
            ObjectConstructor.Freeze(raw);
            result.DefineProperty("raw", new PropertyDescriptor(raw, PropertyAttributes.Sealed), throwOnError: true);
            ObjectConstructor.Freeze(result);
            engine.SetCachedTemplateStringsArray(callSiteId, result);
            return result;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="name"></param>
        /// <param name="extends"></param>
        /// <param name="constructor"></param>
        /// <returns></returns>
        public static FunctionInstance ConstructClass(ScriptEngine engine, string name, object extends, UserDefinedFunction constructor)
        {
            return ConstructClass(engine, name, extends, constructor, sourceText: null);
        }

        /// <summary>
        /// Creates a class function.
        /// </summary>
        /// <param name="engine"> The script engine. </param>
        /// <param name="name"> The class name. </param>
        /// <param name="extends"> The value of the extends clause, or <c>null</c> if there is none. </param>
        /// <param name="constructor"> The constructor, or <c>null</c> for the default constructor. </param>
        /// <param name="sourceText"> The source text of the class, or <c>null</c>. </param>
        /// <returns> The class function. </returns>
        public static FunctionInstance ConstructClass(ScriptEngine engine, string name, object extends, UserDefinedFunction constructor, string sourceText)
        {
            var result = ConstructClassCore(engine, name, extends, constructor);
            result.SourceText = sourceText;
            return result;
        }

        private static ClassFunction ConstructClassCore(ScriptEngine engine, string name, object extends, UserDefinedFunction constructor)
        {
            if (extends == null)
            {
                // There is no extends clause.
                return new ClassFunction(engine.Function.InstancePrototype, name, engine.Object.Construct(), constructor, isDerived: false);
            }
            else if (extends == Null.Value)
            {
                return new ClassFunction(engine.Function.InstancePrototype, name, ObjectInstance.CreateRootObject(engine), constructor, isDerived: true);
            }
            else
            {
                // The superclass must be a constructor, and its prototype property must be an
                // object or null.
                if (!(extends is FunctionInstance extendsFunction) || !extendsFunction.IsConstructor)
                    throw new JavaScriptException(ErrorType.TypeError, $"Class {name} cannot extend a value that is not a constructor.");
                var protoParent = extendsFunction["prototype"];
                if (protoParent != Null.Value && !(protoParent is ObjectInstance))
                    throw new JavaScriptException(ErrorType.TypeError, $"Class {name} cannot extend a constructor whose prototype property is not an object or null.");
                var instancePrototype = protoParent is ObjectInstance protoParentObject ?
                    ObjectInstance.CreateRawObject(protoParentObject) : ObjectInstance.CreateRootObject(engine);
                return new ClassFunction(extendsFunction, name, instancePrototype, constructor, isDerived: true);
            }
        }

        /// <summary>
        /// Sets the value of a class property to a value.
        /// </summary>
        /// <param name="obj"> The object to set the property on. </param>
        /// <param name="key"> The property key (can be a string or a symbol). </param>
        /// <param name="value"> The value to set. </param>
        public static void SetClassValue(ObjectInstance obj, object key, object value)
        {
            obj.DefineProperty(key, new PropertyDescriptor(value, Library.PropertyAttributes.NonEnumerable), throwOnError: true);
        }

        /// <summary>
        /// Sets the value of a class property to a getter.  If the value already has a
        /// setter then it will be retained.
        /// </summary>
        /// <param name="obj"> The object to set the property on. </param>
        /// <param name="key"> The property key (can be a string or a symbol). </param>
        /// <param name="getter"> The getter function. </param>
        public static void SetClassGetter(ObjectInstance obj, object key, UserDefinedFunction getter)
        {
            var descriptor = obj.GetOwnPropertyDescriptor(key);
            if (descriptor.Exists == false || !descriptor.IsAccessor)
                obj.DefineProperty(key, new PropertyDescriptor(getter, null, Library.PropertyAttributes.NonEnumerable), throwOnError: true);
            else
                obj.DefineProperty(key, new PropertyDescriptor(getter, descriptor.Setter, Library.PropertyAttributes.NonEnumerable), throwOnError: true);
        }

        /// <summary>
        /// Sets the value of a class property to a setter.  If the value already has a
        /// getter then it will be retained.
        /// </summary>
        /// <param name="obj"> The object to set the property on. </param>
        /// <param name="key"> The property key (can be a string or a symbol).</param>
        /// <param name="setter"> The setter function. </param>
        public static void SetClassSetter(ObjectInstance obj, object key, UserDefinedFunction setter)
        {
            var descriptor = obj.GetOwnPropertyDescriptor(key);
            if (descriptor.Exists == false || !descriptor.IsAccessor)
                obj.DefineProperty(key, new PropertyDescriptor(null, setter, Library.PropertyAttributes.NonEnumerable), throwOnError: true);
            else
                obj.DefineProperty(key, new PropertyDescriptor(descriptor.Getter, setter, Library.PropertyAttributes.NonEnumerable), throwOnError: true);
        }

        /// <summary>
        /// Creates a new private name, for a private name declared in a class body.
        /// </summary>
        /// <param name="description"> The private name, including the '#'. </param>
        /// <returns> A new private name. </returns>
        public static object CreatePrivateName(string description)
        {
            return new PrivateName(description);
        }

        /// <summary>
        /// Adds a field to a class.
        /// </summary>
        /// <param name="classFunction"> The class. </param>
        /// <param name="key"> The property key, or the private name. </param>
        /// <param name="initializer"> The initializer, or <c>null</c> if the field has none. </param>
        /// <param name="isStatic"> <c>true</c> for a static field. </param>
        /// <param name="nameFunctionAfterKey"> <c>true</c> if the initializer is an anonymous
        /// function definition which is named after the computed key. </param>
        public static void AddClassField(FunctionInstance classFunction, object key, UserDefinedFunction initializer, bool isStatic, bool nameFunctionAfterKey)
        {
            ((ClassFunction)classFunction).AddField(key, initializer, isStatic, nameFunctionAfterKey);
        }

        /// <summary>
        /// Adds a private method, getter or setter to a class.
        /// </summary>
        /// <param name="classFunction"> The class. </param>
        /// <param name="name"> The private name. </param>
        /// <param name="function"> The method, getter or setter. </param>
        /// <param name="kind"> 0 for a method, 1 for a getter, 2 for a setter. </param>
        /// <param name="isStatic"> <c>true</c> for a static method. </param>
        public static void AddClassPrivateMethod(FunctionInstance classFunction, object name, UserDefinedFunction function, int kind, bool isStatic)
        {
            ((ClassFunction)classFunction).AddPrivateMethod((PrivateName)name, function, kind, isStatic);
        }

        /// <summary>
        /// Adds a static block to a class.
        /// </summary>
        /// <param name="classFunction"> The class. </param>
        /// <param name="body"> The body of the static block. </param>
        public static void AddClassStaticBlock(FunctionInstance classFunction, UserDefinedFunction body)
        {
            ((ClassFunction)classFunction).AddStaticBlock(body);
        }

        /// <summary>
        /// Adds the static private methods to a class, then defines its static fields and runs
        /// its static blocks.
        /// </summary>
        /// <param name="classFunction"> The class. </param>
        public static void InitializeStaticElements(FunctionInstance classFunction)
        {
            ((ClassFunction)classFunction).InitializeStaticElements();
        }

        /// <summary>
        /// Finds the private element of an object, or throws a TypeError if the object does not
        /// have it.
        /// </summary>
        private static PrivateElement FindPrivateElement(object obj, PrivateName name)
        {
            if (obj is ObjectInstance instance && instance.PrivateElements != null &&
                instance.PrivateElements.TryGetValue(name, out var element))
                return element;
            throw new JavaScriptException(ErrorType.TypeError, $"Cannot access private member {name} from an object whose class did not declare it.");
        }

        /// <summary>
        /// Gets the value of a private field, method or accessor, e.g. "obj.#x" (PrivateGet).
        /// </summary>
        /// <param name="obj"> The object. </param>
        /// <param name="name"> The private name. </param>
        /// <returns> The value. </returns>
        public static object PrivateGet(object obj, object name)
        {
            var element = FindPrivateElement(obj, (PrivateName)name);
            if (element.Kind != PrivateElementKind.Accessor)
                return element.Value;
            if (element.Getter == null)
                throw new JavaScriptException(ErrorType.TypeError, $"'{name}' was defined without a getter.");
            return element.Getter.CallLateBound(obj);
        }

        /// <summary>
        /// Sets the value of a private field, or calls a private setter, e.g. "obj.#x = value"
        /// (PrivateSet).
        /// </summary>
        /// <param name="obj"> The object. </param>
        /// <param name="name"> The private name. </param>
        /// <param name="value"> The value to set. </param>
        public static void PrivateSet(object obj, object name, object value)
        {
            var element = FindPrivateElement(obj, (PrivateName)name);
            if (element.Kind == PrivateElementKind.Field)
                element.Value = value;
            else if (element.Kind == PrivateElementKind.Method)
                throw new JavaScriptException(ErrorType.TypeError, $"Private method {name} is not writable.");
            else if (element.Setter == null)
                throw new JavaScriptException(ErrorType.TypeError, $"'{name}' was defined without a setter.");
            else
                element.Setter.CallLateBound(obj, value);
        }

        /// <summary>
        /// Implements "#x in obj".
        /// </summary>
        /// <param name="name"> The private name. </param>
        /// <param name="obj"> The right-hand side value. </param>
        /// <returns> <c>true</c> if the object has the private element. </returns>
        public static bool PrivateIn(object name, object obj)
        {
            if (!(obj is ObjectInstance instance))
                throw new JavaScriptException(ErrorType.TypeError, $"Cannot use 'in' operator to search for '{name}' in {TypeConverter.ToString(obj)}.");
            return instance.PrivateElements != null && instance.PrivateElements.ContainsKey((PrivateName)name);
        }

        /// <summary>
        /// Implements the 'instanceof' operator.
        /// </summary>
        /// <param name="lhs"> The left-hand side value. </param>
        /// <param name="rhs"> The right-hand side value. </param>
        /// <param name="lineNumber"> The line number in the source file the error occurred on. </param>
        /// <param name="sourcePath"> The path or URL of the source file.  Can be <c>null</c>. </param>
        /// <param name="functionName"> The name of the function.  Can be <c>null</c>. </param>
        /// <returns> The result of the 'instanceof' operator. </returns>
        public static bool InstanceOf(object lhs, object rhs, int lineNumber, string sourcePath, string functionName)
        {
            if (rhs is ObjectInstance rhsObjectInstance)
            {
                // Look for rhs[Symbol.hasInstance] function.
                var hasInstanceObj = rhsObjectInstance[Symbol.HasInstance];
                if (hasInstanceObj == rhsObjectInstance.Engine.FunctionPrototypeHasInstance && rhs is FunctionInstance function)
                {
                    // Fast path for Function.prototype[Symbol.hasInstance].
                    return function.HasInstance(lhs);
                }
                if (hasInstanceObj != Undefined.Value && hasInstanceObj != Null.Value)
                {
                    // rhs[Symbol.hasInstance] exists, check it's a function.
                    if (hasInstanceObj is FunctionInstance hasInstanceFunction)
                    {
                        // rhs[Symbol.hasInstance] is a function, call it.
                        return TypeConverter.ToBoolean(hasInstanceFunction.Call(rhs, lhs));
                    }
                    else
                        throw new JavaScriptException(ErrorType.TypeError, "Symbol.hasInstance value is not a function.", lineNumber, sourcePath, functionName);
                }

                // Fallback: make sure rhs is a function.
                if (rhs is FunctionInstance rhsFunctionInstance)
                {
                    // Apply the ECMAScript algorithm.
                    return rhsFunctionInstance.HasInstance(lhs);
                }
                else
                    throw new JavaScriptException(ErrorType.TypeError, "Right-hand side of 'instanceof' is not an object.", lineNumber, sourcePath, functionName);
            }
            else
                throw new JavaScriptException(ErrorType.TypeError, "Right-hand side of 'instanceof' is not an object.", lineNumber, sourcePath, functionName);
        }



        //     HELPER METHODS
        //_________________________________________________________________________________________


        internal struct ReflectionField
        {
            public string FieldName;
            public MemberInfo MemberInfo;
        }

        /// <summary>
        /// Gets an enumerable list of all the MemberInfos that are statically known to be used by this DLL.
        /// </summary>
        /// <returns> An enumerable list of all the MemberInfos that are used by this DLL. </returns>
        internal static IEnumerable<ReflectionField> GetMembers()
        {
            foreach (FieldInfo field in typeof(ReflectionHelpers).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (field.FieldType != typeof(MethodInfo) && field.FieldType != typeof(ConstructorInfo) && field.FieldType != typeof(FieldInfo))
                    continue;
                yield return new ReflectionField() { FieldName = field.Name, MemberInfo = (MemberInfo)field.GetValue(null) };
            }
        }

        /// <summary>
        /// Gets the FieldInfo for a field.  Throws an exception if the search fails.
        /// </summary>
        /// <param name="type"> The type to search. </param>
        /// <param name="name"> The name of the field. </param>
        /// <returns> The FieldInfo for a field. </returns>
        public static FieldInfo GetField(Type type, string name)
        {
            FieldInfo result = type.GetField(name);
            if (result == null)
                throw new InvalidOperationException(string.Format("The field '{1}' does not exist on type '{0}'.", type, name));
            return result;
        }

        /// <summary>
        /// Gets the ConstructorInfo for a constructor.  Throws an exception if the search fails.
        /// </summary>
        /// <param name="type"> The type to search. </param>
        /// <param name="parameterTypes"> The types of the parameters accepted by the constructor. </param>
        /// <returns> The ConstructorInfo for the constructor. </returns>
        public static ConstructorInfo GetConstructor(Type type, params Type[] parameterTypes)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            ConstructorInfo result = type.GetConstructor(flags, null, parameterTypes, null);
            if (result == null)
                throw new InvalidOperationException(string.Format("The constructor {0}({1}) does not exist.", type.FullName, StringHelpers.Join<Type>(", ", parameterTypes)));
            return result;
        }

        /// <summary>
        /// Gets the MethodInfo for an instance method.  Throws an exception if the search fails.
        /// </summary>
        /// <param name="type"> The type to search. </param>
        /// <param name="name"> The name of the method to search for. </param>
        /// <param name="parameterTypes"> The types of the parameters accepted by the method. </param>
        /// <returns> The MethodInfo for the method. </returns>
        public static MethodInfo GetInstanceMethod(Type type, string name, params Type[] parameterTypes)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly | BindingFlags.ExactBinding;
            MethodInfo result = type.GetMethod(name, flags, null, parameterTypes, null);
            if (result == null)
                throw new InvalidOperationException(string.Format("The instance method {0}.{1}({2}) does not exist.", type.FullName, name, StringHelpers.Join<Type>(", ", parameterTypes)));
            return result;
        }

        /// <summary>
        /// Gets the MethodInfo for a static method.  Throws an exception if the search fails.
        /// </summary>
        /// <param name="type"> The type to search. </param>
        /// <param name="name"> The name of the method to search for. </param>
        /// <param name="parameterTypes"> The types of the parameters accepted by the method. </param>
        /// <returns> The MethodInfo for the method. </returns>
        public static MethodInfo GetStaticMethod(Type type, string name, params Type[] parameterTypes)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly | BindingFlags.ExactBinding;
            MethodInfo result = type.GetMethod(name, flags, null, parameterTypes, null);
            if (result == null)
                throw new InvalidOperationException(string.Format("The static method {0}.{1}({2}) does not exist.", type.FullName, name, StringHelpers.Join<Type>(", ", parameterTypes)));
            return result;
        }

        /// <summary>
        /// Gets the MethodInfo for a generic instance method.  Throws an exception if the search fails.
        /// </summary>
        /// <param name="type"> The type to search. </param>
        /// <param name="name"> The name of the method to search for. </param>
        /// <returns> The MethodInfo for the method. </returns>
        private static MethodInfo GetGenericInstanceMethod(Type type, string name)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            MethodInfo result = type.GetMethod(name, flags);
            if (result == null)
                throw new InvalidOperationException(string.Format("The instance method {0}.{1}(...) does not exist.", type.FullName, name));
            return result;
        }

    }

}