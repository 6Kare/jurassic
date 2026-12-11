using System;
using System.Collections.Generic;
using Jurassic.Library;
using Jurassic.Compiler;
using System.ComponentModel;
using System.Collections.Concurrent;

namespace Jurassic
{
    /// <summary>
    /// Represents the JavaScript script engine.  This is the first object that needs to be
    /// instantiated in order to execute javascript code.
    /// </summary>
    public sealed partial class ScriptEngine
    {
        // Compatibility mode.
        private CompatibilityMode compatibilityMode;

        // The built-in objects.
        private GlobalObject globalObject;
        private ArrayConstructor arrayConstructor;
        private BooleanConstructor booleanConstructor;
        private DateConstructor dateConstructor;
        private FunctionConstructor functionConstructor;
        private JSONObject jsonObject;
        private MapConstructor mapConstructor;
        private MathObject mathObject;
        private NumberConstructor numberConstructor;
        private ObjectConstructor objectConstructor;
        private PromiseConstructor promiseConstructor;
        private ProxyConstructor proxyConstructor;
        private ReflectObject reflectObject;
        private RegExpConstructor regExpConstructor;
        private SetConstructor setConstructor;
        private StringConstructor stringConstructor;
        private SymbolConstructor symbolConstructor;
        private BigIntConstructor bigIntConstructor;
        private WeakMapConstructor weakMapConstructor;
        private WeakSetConstructor weakSetConstructor;
        private WeakRefConstructor weakRefConstructor;
        private FinalizationRegistryConstructor finalizationRegistryConstructor;
        private IteratorConstructor iteratorConstructor;

        // The built-in error objects.
        private ErrorConstructor errorConstructor;
        private ErrorConstructor rangeErrorConstructor;
        private ErrorConstructor typeErrorConstructor;
        private ErrorConstructor syntaxErrorConstructor;
        private ErrorConstructor uriErrorConstructor;
        private ErrorConstructor evalErrorConstructor;
        private ErrorConstructor referenceErrorConstructor;
        private AggregateErrorConstructor aggregateErrorConstructor;

        // The built-in typed array objects.
        private ArrayBufferConstructor arrayBufferConstructor;
        private DataViewConstructor dataViewConstructor;
        private TypedArrayConstructor int8ArrayConstructor;
        private TypedArrayConstructor uint8ArrayConstructor;
        private TypedArrayConstructor uint8ClampedArrayConstructor;
        private TypedArrayConstructor int16ArrayConstructor;
        private TypedArrayConstructor uint16ArrayConstructor;
        private TypedArrayConstructor int32ArrayConstructor;
        private TypedArrayConstructor uint32ArrayConstructor;
        private TypedArrayConstructor float32ArrayConstructor;
        private TypedArrayConstructor float64ArrayConstructor;
        private TypedArrayConstructor bigInt64ArrayConstructor;
        private TypedArrayConstructor bigUint64ArrayConstructor;
        private TypedArrayConstructor float16ArrayConstructor;

        // Prototypes
        private ObjectInstance baseIteratorPrototype;
        private ObjectInstance stringIteratorPrototype;
        private ObjectInstance mapIteratorPrototype;
        private ObjectInstance setIteratorPrototype;
        private ObjectInstance iteratorHelperPrototype;
        private ObjectInstance wrapForValidIteratorPrototype;
        private ObjectInstance arrayIteratorPrototype;
        private ObjectInstance generatorFunctionPrototype;
        private ObjectInstance asyncFunctionPrototype;
        private ObjectInstance asyncIteratorPrototype;
        private ObjectInstance asyncGeneratorFunctionPrototype;
        private ObjectInstance asyncGeneratorPrototype;
        private ObjectInstance generatorPrototype;

        /// <summary>
        /// Initializes a new scripting environment.
        /// </summary>
        public ScriptEngine()
        {
            // Create the base of the prototype chain.
            var baseObject = ObjectInstance.CreateRootObject(this);

            // Create the function object that second to last in the prototype chain.
            var baseFunction = new ClrStubFunction(baseObject, BaseFunctionImplementation);
            FunctionInstancePrototype = baseFunction;

            // Create the symbol prototype object.
            var baseSymbol = ObjectInstance.CreateRawObject(baseObject);

            // Create the built-in Symbol function first.
            this.symbolConstructor = new SymbolConstructor(baseFunction, baseSymbol);

            // Create the rest of the built-ins.
            this.globalObject = new GlobalObject(baseObject);
            this.mathObject = new MathObject(baseObject);
            this.jsonObject = new JSONObject(baseObject);
            this.objectConstructor = new ObjectConstructor(baseFunction, baseObject);
            this.functionConstructor = new FunctionConstructor(baseFunction, baseFunction);
            this.arrayConstructor = new ArrayConstructor(baseFunction);
            this.booleanConstructor = new BooleanConstructor(baseFunction);
            this.dateConstructor = new DateConstructor(baseFunction);
            this.mapConstructor = new MapConstructor(baseFunction);
            this.numberConstructor = new NumberConstructor(baseFunction);
            var baseBigInt = ObjectInstance.CreateRawObject(baseObject);
            this.bigIntConstructor = new BigIntConstructor(baseFunction, baseBigInt);
            BigIntInstance.InitializePrototypeProperties(baseBigInt, this.bigIntConstructor);
            this.promiseConstructor = new PromiseConstructor(baseFunction);
            this.proxyConstructor = new ProxyConstructor(baseFunction);
            this.reflectObject = new ReflectObject(baseObject);
            this.regExpConstructor = new RegExpConstructor(baseFunction);
            this.setConstructor = new SetConstructor(baseFunction);
            this.stringConstructor = new StringConstructor(baseFunction);
            this.weakMapConstructor = new WeakMapConstructor(baseFunction);
            this.weakSetConstructor = new WeakSetConstructor(baseFunction);
            this.weakRefConstructor = new WeakRefConstructor(baseFunction);
            this.finalizationRegistryConstructor = new FinalizationRegistryConstructor(baseFunction);
            this.iteratorConstructor = new IteratorConstructor(baseFunction);

            // Create the error functions.
            this.errorConstructor = new ErrorConstructor(baseFunction, ErrorType.Error);
            this.rangeErrorConstructor = new ErrorConstructor(this.errorConstructor, ErrorType.RangeError);
            this.typeErrorConstructor = new ErrorConstructor(this.errorConstructor, ErrorType.TypeError);
            this.syntaxErrorConstructor = new ErrorConstructor(this.errorConstructor, ErrorType.SyntaxError);
            this.uriErrorConstructor = new ErrorConstructor(this.errorConstructor, ErrorType.URIError);
            this.evalErrorConstructor = new ErrorConstructor(this.errorConstructor, ErrorType.EvalError);
            this.referenceErrorConstructor = new ErrorConstructor(this.errorConstructor, ErrorType.ReferenceError);
            this.aggregateErrorConstructor = new AggregateErrorConstructor(this.errorConstructor);

            // Create the typed array functions.
            this.arrayBufferConstructor = new ArrayBufferConstructor(baseFunction);
            this.dataViewConstructor = new DataViewConstructor(baseFunction);
            var typedArrayConstructor = new TypedArrayConstructor(baseFunction, TypedArrayInstance.ScriptEngine_GetDeclarativeProperties(this));
            this.int8ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Int8Array);
            this.uint8ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Uint8Array);
            this.uint8ClampedArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Uint8ClampedArray);
            this.int16ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Int16Array);
            this.uint16ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Uint16Array);
            this.int32ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Int32Array);
            this.uint32ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Uint32Array);
            this.float32ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Float32Array);
            this.float64ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Float64Array);
            this.bigInt64ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.BigInt64Array);
            this.bigUint64ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.BigUint64Array);
            this.float16ArrayConstructor = new TypedArrayConstructor(typedArrayConstructor, TypedArrayType.Float16Array);

            // Initialize the prototypes for the base of the prototype chain.
            ObjectInstance.InitializePrototypeProperties(baseObject, this.objectConstructor);
            FunctionInstance.InitializePrototypeProperties(baseFunction, this.functionConstructor);
            SymbolInstance.InitializePrototypeProperties(baseSymbol, this.symbolConstructor);

            // Add them as JavaScript-accessible properties of the global instance.
            var globalProperties = this.globalObject.GetGlobalProperties();
            globalProperties.Add(new PropertyNameAndValue("Array", this.arrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("BigInt", this.bigIntConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Boolean", this.booleanConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Date", this.dateConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Function", this.functionConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("JSON", this.jsonObject, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Map", this.mapConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Math", this.mathObject, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Number", this.numberConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Object", this.objectConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Promise", this.promiseConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Proxy", this.proxyConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Reflect", this.reflectObject, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("RegExp", this.regExpConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Set", this.setConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("String", this.stringConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Symbol", this.symbolConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("WeakMap", this.weakMapConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("WeakSet", this.weakSetConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("WeakRef", this.weakRefConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("FinalizationRegistry", this.finalizationRegistryConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Iterator", this.iteratorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Error", this.errorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("RangeError", this.rangeErrorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("TypeError", this.typeErrorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("SyntaxError", this.syntaxErrorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("URIError", this.uriErrorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("EvalError", this.evalErrorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("ReferenceError", this.referenceErrorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("AggregateError", this.aggregateErrorConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("ArrayBuffer", this.arrayBufferConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("DataView", this.dataViewConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Int8Array", this.int8ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Uint8Array", this.uint8ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Uint8ClampedArray", this.uint8ClampedArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Int16Array", this.int16ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Uint16Array", this.uint16ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Int32Array", this.int32ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Uint32Array", this.uint32ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Float32Array", this.float32ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Float64Array", this.float64ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("BigInt64Array", this.bigInt64ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("BigUint64Array", this.bigUint64ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("Float16Array", this.float16ArrayConstructor, PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("parseFloat", numberConstructor["parseFloat"], PropertyAttributes.NonEnumerable));
            globalProperties.Add(new PropertyNameAndValue("parseInt", numberConstructor["parseInt"], PropertyAttributes.NonEnumerable));
            this.globalObject.InitializeProperties(globalProperties);
        }

        /// <summary>
        /// Implements the behaviour of the function that is the prototype of the Function object.
        /// </summary>
        /// <param name="engine"></param>
        /// <param name="thisObj"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        private object BaseFunctionImplementation(ScriptEngine engine, object thisObj, object[] args)
        {
            return Undefined.Value;
        }



        //     PROPERTIES
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets a value that indicates whether to force ECMAScript 5 strict mode, even if
        /// the code does not contain a strict mode directive ("use strict").  The default is
        /// <c>false</c>.
        /// </summary>
        public bool ForceStrictMode
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets a value that indicates whether the script engine should run in
        /// compatibility mode.
        /// </summary>
        public CompatibilityMode CompatibilityMode
        {
            get { return this.compatibilityMode; }
            set
            {
                this.compatibilityMode = value;

                // Infinity, NaN and undefined are writable in ECMAScript 3 and read-only in ECMAScript 5.
                var attributes = PropertyAttributes.Sealed;
                if (this.CompatibilityMode == CompatibilityMode.ECMAScript3)
                    attributes = PropertyAttributes.Writable;
                this.Global.FastSetProperty("Infinity", double.PositiveInfinity, attributes, overwriteAttributes: true);
                this.Global.FastSetProperty("NaN", double.NaN, attributes, overwriteAttributes: true);
                this.Global.FastSetProperty("undefined", Undefined.Value, attributes, overwriteAttributes: true);
            }
        }

        /// <summary>
        /// Gets or sets a value that indicates whether to disassemble any generated IL and store it
        /// in the associated function.
        /// </summary>
        public bool EnableILAnalysis
        {
            get;
            set;
        }

        /// <summary>
        /// Get or sets a value that indicates the maximum recursion depth of user-defined
        /// functions that is allowed by this script engine.
        /// When a user-defined function exceeds the recursion depth limit, a
        /// <see cref="StackOverflowException"/> will be thrown.
        /// The default value is <c>0</c>, which allows unlimited recursion.
        /// </summary>
        public int RecursionDepthLimit
        {
            get;
            set;
        }

        /// <summary>
        /// Represents a method that transforms a stack frame when formatting the stack trace.
        /// </summary>
        /// <param name="context"></param>
        public delegate void StackFrameTransformDelegate(StackFrameTransformContext context);

        /// <summary>
        /// Gets or sets a delegate that transforms a stack frame when
        /// formatting the stack trace for <see cref="ErrorInstance.Stack"/>.
        /// This can be useful if you are using a source map to map generated lines
        /// to source lines and the stack trace should contain the source line numbers.
        /// </summary>
        public StackFrameTransformDelegate StackFrameTransform
        {
            get;
            set;
        }

        /// <summary>
        /// The instance prototype of the Function object (i.e. Function.InstancePrototype).
        /// </summary>
        /// <remarks>
        /// This property solves a circular reference in the initialization, plus it speeds up
        /// initialization.
        /// </remarks>
        internal FunctionInstance FunctionInstancePrototype
        {
            get;
            private set;
        }

        /// <summary>
        /// The %ThrowTypeError% intrinsic, which is used for the "caller" and "arguments"
        /// properties of Function.prototype and the "callee" property of strict mode arguments
        /// objects.
        /// </summary>
        internal FunctionInstance ThrowTypeError
        {
            get;
            set;
        }

        /// <summary>
        /// The Function.prototype[Symbol.hasInstance] function, which the instanceof operator
        /// does not need to call.
        /// </summary>
        internal FunctionInstance FunctionPrototypeHasInstance
        {
            get;
            set;
        }

        /// <summary>
        /// The initial value of Array.prototype.values (%Array.prototype.values%), which is also
        /// the @@iterator method of arguments objects.
        /// </summary>
        internal object ArrayPrototypeValues
        {
            get;
            set;
        }

        /// <summary>
        /// The prototype shared by all iterators.
        /// </summary>
        internal ObjectInstance BaseIteratorPrototype
        {
            get
            {
                if (this.baseIteratorPrototype == null)
                    this.baseIteratorPrototype = new IteratorPrototype(this);
                return this.baseIteratorPrototype;
            }
        }

        /// <summary>
        /// The prototype of the iterators returned by the iterator helper methods
        /// (%IteratorHelperPrototype%).
        /// </summary>
        internal ObjectInstance IteratorHelperPrototype
        {
            get
            {
                if (this.iteratorHelperPrototype == null)
                    this.iteratorHelperPrototype = IteratorHelper.CreatePrototype(this);
                return this.iteratorHelperPrototype;
            }
        }

        /// <summary>
        /// The prototype of the iterators returned by Iterator.from() for iterators that do not
        /// inherit from Iterator.prototype (%WrapForValidIteratorPrototype%).
        /// </summary>
        internal ObjectInstance WrapForValidIteratorPrototype
        {
            get
            {
                if (this.wrapForValidIteratorPrototype == null)
                    this.wrapForValidIteratorPrototype = IteratorWrapper.CreatePrototype(this);
                return this.wrapForValidIteratorPrototype;
            }
        }

        /// <summary>
        /// The prototype of all generator functions (%GeneratorFunction.prototype%).
        /// </summary>
        internal ObjectInstance GeneratorFunctionPrototype
        {
            get
            {
                if (this.generatorFunctionPrototype == null)
                {
                    var functionPrototype = ObjectInstance.CreateRawObject(FunctionInstancePrototype);
                    var generatorPrototype = GeneratorInstance.CreatePrototype(this);
                    functionPrototype.InitializeProperties(new List<PropertyNameAndValue>(2)
                    {
                        new PropertyNameAndValue("prototype", generatorPrototype, PropertyAttributes.Configurable),
                        new PropertyNameAndValue(Library.Symbol.ToStringTag, "GeneratorFunction", PropertyAttributes.Configurable),
                    });
                    generatorPrototype.DefineProperty("constructor", new Library.PropertyDescriptor(functionPrototype, PropertyAttributes.Configurable), throwOnError: false);
                    this.generatorPrototype = generatorPrototype;
                    new DynamicFunctionConstructor(this, "GeneratorFunction", functionPrototype, isGenerator: true, isAsync: false);
                    this.generatorFunctionPrototype = functionPrototype;
                }
                return this.generatorFunctionPrototype;
            }
        }

        /// <summary>
        /// The prototype of the prototype of all generator objects (%GeneratorPrototype%).
        /// </summary>
        internal ObjectInstance GeneratorPrototype
        {
            get
            {
                if (this.generatorPrototype == null)
                    _ = GeneratorFunctionPrototype;
                return this.generatorPrototype;
            }
        }

        /// <summary>
        /// The prototype of all async functions (%AsyncFunction.prototype%).
        /// </summary>
        internal ObjectInstance AsyncFunctionPrototype
        {
            get
            {
                if (this.asyncFunctionPrototype == null)
                {
                    var functionPrototype = ObjectInstance.CreateRawObject(FunctionInstancePrototype);
                    functionPrototype.InitializeProperties(new List<PropertyNameAndValue>(1)
                    {
                        new PropertyNameAndValue(Library.Symbol.ToStringTag, "AsyncFunction", PropertyAttributes.Configurable),
                    });
                    new DynamicFunctionConstructor(this, "AsyncFunction", functionPrototype, isGenerator: false, isAsync: true);
                    this.asyncFunctionPrototype = functionPrototype;
                }
                return this.asyncFunctionPrototype;
            }
        }

        /// <summary>
        /// The prototype of all async iterators (%AsyncIteratorPrototype%).
        /// </summary>
        internal ObjectInstance AsyncIteratorPrototype
        {
            get
            {
                if (this.asyncIteratorPrototype == null)
                {
                    var result = Object.Construct();
                    result.InitializeProperties(new List<PropertyNameAndValue>(1)
                    {
                        new PropertyNameAndValue(Library.Symbol.AsyncIterator, new ClrStubFunction(FunctionInstancePrototype, "[Symbol.asyncIterator]", 0,
                            (engine, thisObj, args) => thisObj), PropertyAttributes.NonEnumerable),
                    });
                    this.asyncIteratorPrototype = result;
                }
                return this.asyncIteratorPrototype;
            }
        }

        /// <summary>
        /// The prototype of all async generator functions (%AsyncGeneratorFunction.prototype%).
        /// </summary>
        internal ObjectInstance AsyncGeneratorFunctionPrototype
        {
            get
            {
                if (this.asyncGeneratorFunctionPrototype == null)
                {
                    var functionPrototype = ObjectInstance.CreateRawObject(FunctionInstancePrototype);
                    var generatorPrototype = AsyncGeneratorInstance.CreatePrototype(this);
                    functionPrototype.InitializeProperties(new List<PropertyNameAndValue>(2)
                    {
                        new PropertyNameAndValue("prototype", generatorPrototype, PropertyAttributes.Configurable),
                        new PropertyNameAndValue(Library.Symbol.ToStringTag, "AsyncGeneratorFunction", PropertyAttributes.Configurable),
                    });
                    generatorPrototype.DefineProperty("constructor", new Library.PropertyDescriptor(functionPrototype, PropertyAttributes.Configurable), throwOnError: false);
                    this.asyncGeneratorPrototype = generatorPrototype;
                    new DynamicFunctionConstructor(this, "AsyncGeneratorFunction", functionPrototype, isGenerator: true, isAsync: true);
                    this.asyncGeneratorFunctionPrototype = functionPrototype;
                }
                return this.asyncGeneratorFunctionPrototype;
            }
        }

        /// <summary>
        /// The prototype of the prototype of all async generator objects
        /// (%AsyncGeneratorPrototype%).
        /// </summary>
        internal ObjectInstance AsyncGeneratorPrototype
        {
            get
            {
                if (this.asyncGeneratorPrototype == null)
                    _ = AsyncGeneratorFunctionPrototype;
                return this.asyncGeneratorPrototype;
            }
        }

        /// <summary>
        /// The prototype of all string iterators.
        /// </summary>
        internal ObjectInstance StringIteratorPrototype
        {
            get
            {
                if (this.stringIteratorPrototype == null)
                    this.stringIteratorPrototype = StringIterator.CreatePrototype(this);
                return this.stringIteratorPrototype;
            }
        }

        /// <summary>
        /// The prototype of all map iterators.
        /// </summary>
        internal ObjectInstance MapIteratorPrototype
        {
            get
            {
                if (this.mapIteratorPrototype == null)
                    this.mapIteratorPrototype = MapIterator.CreatePrototype(this);
                return this.mapIteratorPrototype;
            }
        }

        /// <summary>
        /// The prototype of all set iterators.
        /// </summary>
        internal ObjectInstance SetIteratorPrototype
        {
            get
            {
                if (this.setIteratorPrototype == null)
                    this.setIteratorPrototype = SetIterator.CreatePrototype(this);
                return this.setIteratorPrototype;
            }
        }

        /// <summary>
        /// The prototype of all array iterators.
        /// </summary>
        internal ObjectInstance ArrayIteratorPrototype
        {
            get
            {
                if (this.arrayIteratorPrototype == null)
                    this.arrayIteratorPrototype = ArrayIterator.CreatePrototype(this);
                return this.arrayIteratorPrototype;
            }
        }



        //     GLOBAL BUILT-IN OBJECTS
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the built-in global object.  This object is implicitly accessed when creating
        /// global variables and functions.
        /// </summary>
        public GlobalObject Global
        {
            get { return this.globalObject; }
        }

        /// <summary>
        /// Gets the built-in Array object.
        /// </summary>
        public ArrayConstructor Array
        {
            get { return this.arrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Boolean object.
        /// </summary>
        public BooleanConstructor Boolean
        {
            get { return this.booleanConstructor; }
        }

        /// <summary>
        /// Gets the built-in Date object.
        /// </summary>
        public DateConstructor Date
        {
            get { return this.dateConstructor; }
        }

        /// <summary>
        /// Gets the built-in Function object.
        /// </summary>
        public FunctionConstructor Function
        {
            get { return this.functionConstructor; }
        }

        /// <summary>
        /// Gets the built-in Map object.
        /// </summary>
        public MapConstructor Map
        {
            get { return this.mapConstructor; }
        }

        /// <summary>
        /// Gets the built-in Math object.
        /// </summary>
        public MathObject Math
        {
            get { return this.mathObject; }
        }

        /// <summary>
        /// Gets the built-in Number object.
        /// </summary>
        public NumberConstructor Number
        {
            get { return this.numberConstructor; }
        }

        /// <summary>
        /// Gets the built-in Object object.
        /// </summary>
        public ObjectConstructor Object
        {
            get { return this.objectConstructor; }
        }

        /// <summary>
        /// Gets the built-in Promise object.
        /// </summary>
        public PromiseConstructor Promise
        {
            get { return this.promiseConstructor; }
        }

        /// <summary>
        /// Gets the built-in Proxy object.
        /// </summary>
        public ProxyConstructor Proxy
        {
            get { return this.proxyConstructor; }
        }

        /// <summary>
        /// Gets the built-in Reflect object.
        /// </summary>
        public ReflectObject Reflect
        {
            get { return this.reflectObject; }
        }

        /// <summary>
        /// Gets the built-in RegExp object.
        /// </summary>
        public RegExpConstructor RegExp
        {
            get { return this.regExpConstructor; }
        }

        /// <summary>
        /// Gets the built-in String object.
        /// </summary>
        public SetConstructor Set
        {
            get { return this.setConstructor; }
        }

        /// <summary>
        /// Gets the built-in String object.
        /// </summary>
        public StringConstructor String
        {
            get { return this.stringConstructor; }
        }

        /// <summary>
        /// Gets the built-in BigInt function.
        /// </summary>
        public BigIntConstructor BigInt
        {
            get { return this.bigIntConstructor; }
        }

        /// <summary>
        /// Gets the built-in Symbol object.
        /// </summary>
        public SymbolConstructor Symbol
        {
            get { return this.symbolConstructor; }
        }

        /// <summary>
        /// Gets the built-in WeakMap object.
        /// </summary>
        public WeakMapConstructor WeakMap
        {
            get { return this.weakMapConstructor; }
        }

        /// <summary>
        /// Gets the built-in WeakSet object.
        /// </summary>
        public WeakSetConstructor WeakSet
        {
            get { return this.weakSetConstructor; }
        }

        /// <summary>
        /// Gets the built-in Iterator object.
        /// </summary>
        public IteratorConstructor Iterator
        {
            get { return this.iteratorConstructor; }
        }

        /// <summary>
        /// Gets the built-in WeakRef object.
        /// </summary>
        public WeakRefConstructor WeakRef
        {
            get { return this.weakRefConstructor; }
        }

        /// <summary>
        /// Gets the built-in FinalizationRegistry object.
        /// </summary>
        public FinalizationRegistryConstructor FinalizationRegistry
        {
            get { return this.finalizationRegistryConstructor; }
        }

        /// <summary>
        /// Gets the built-in Error object.
        /// </summary>
        public ErrorConstructor Error
        {
            get { return this.errorConstructor; }
        }

        /// <summary>
        /// Gets the built-in RangeError object.
        /// </summary>
        public ErrorConstructor RangeError
        {
            get { return this.rangeErrorConstructor; }
        }

        /// <summary>
        /// Gets the built-in TypeError object.
        /// </summary>
        public ErrorConstructor TypeError
        {
            get { return this.typeErrorConstructor; }
        }

        /// <summary>
        /// Gets the built-in SyntaxError object.
        /// </summary>
        public ErrorConstructor SyntaxError
        {
            get { return this.syntaxErrorConstructor; }
        }

        /// <summary>
        /// Gets the built-in URIError object.
        /// </summary>
        public ErrorConstructor URIError
        {
            get { return this.uriErrorConstructor; }
        }

        /// <summary>
        /// Gets the built-in EvalError object.
        /// </summary>
        public ErrorConstructor EvalError
        {
            get { return this.evalErrorConstructor; }
        }

        /// <summary>
        /// Gets the built-in ReferenceError object.
        /// </summary>
        public ErrorConstructor ReferenceError
        {
            get { return this.referenceErrorConstructor; }
        }

        /// <summary>
        /// Gets the built-in AggregateError object.
        /// </summary>
        public AggregateErrorConstructor AggregateError
        {
            get { return this.aggregateErrorConstructor; }
        }

        /// <summary>
        /// Gets the built-in ArrayBuffer object.
        /// </summary>
        public ArrayBufferConstructor ArrayBuffer
        {
            get { return this.arrayBufferConstructor; }
        }

        /// <summary>
        /// Gets the built-in DataView object.
        /// </summary>
        public DataViewConstructor DataView
        {
            get { return this.dataViewConstructor; }
        }

        /// <summary>
        /// Gets the built-in Int8Array object.
        /// </summary>
        public TypedArrayConstructor Int8Array
        {
            get { return this.int8ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Uint8Array object.
        /// </summary>
        public TypedArrayConstructor Uint8Array
        {
            get { return this.uint8ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Uint8ClampedArray object.
        /// </summary>
        public TypedArrayConstructor Uint8ClampedArray
        {
            get { return this.uint8ClampedArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Int16Array object.
        /// </summary>
        public TypedArrayConstructor Int16Array
        {
            get { return this.int16ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Uint16Array object.
        /// </summary>
        public TypedArrayConstructor Uint16Array
        {
            get { return this.uint16ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Int32Array object.
        /// </summary>
        public TypedArrayConstructor Int32Array
        {
            get { return this.int32ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Uint32Array object.
        /// </summary>
        public TypedArrayConstructor Uint32Array
        {
            get { return this.uint32ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Float32Array object.
        /// </summary>
        public TypedArrayConstructor Float32Array
        {
            get { return this.float32ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Float64Array object.
        /// </summary>
        public TypedArrayConstructor Float64Array
        {
            get { return this.float64ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in BigInt64Array object.
        /// </summary>
        public TypedArrayConstructor BigInt64Array
        {
            get { return this.bigInt64ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in BigUint64Array object.
        /// </summary>
        public TypedArrayConstructor BigUint64Array
        {
            get { return this.bigUint64ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in Float16Array object.
        /// </summary>
        public TypedArrayConstructor Float16Array
        {
            get { return this.float16ArrayConstructor; }
        }

        /// <summary>
        /// Gets the built-in constructor for the given typed array type.
        /// </summary>
        /// <param name="type"> The typed array type. </param>
        /// <returns> The constructor, e.g. Int8Array. </returns>
        internal TypedArrayConstructor GetTypedArrayConstructor(TypedArrayType type)
        {
            switch (type)
            {
                case TypedArrayType.Int8Array: return this.int8ArrayConstructor;
                case TypedArrayType.Uint8Array: return this.uint8ArrayConstructor;
                case TypedArrayType.Uint8ClampedArray: return this.uint8ClampedArrayConstructor;
                case TypedArrayType.Int16Array: return this.int16ArrayConstructor;
                case TypedArrayType.Uint16Array: return this.uint16ArrayConstructor;
                case TypedArrayType.Int32Array: return this.int32ArrayConstructor;
                case TypedArrayType.Uint32Array: return this.uint32ArrayConstructor;
                case TypedArrayType.Float32Array: return this.float32ArrayConstructor;
                case TypedArrayType.Float64Array: return this.float64ArrayConstructor;
                case TypedArrayType.BigInt64Array: return this.bigInt64ArrayConstructor;
                case TypedArrayType.BigUint64Array: return this.bigUint64ArrayConstructor;
                case TypedArrayType.Float16Array: return this.float16ArrayConstructor;
                default: throw new NotSupportedException($"Unsupported TypedArray '{type}'.");
            }
        }



        //     DEBUGGING SUPPORT
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets or sets whether CLR types can be exposed directly to the script engine.  If this is set to 
        /// <c>false</c>, attempting to instantiate CLR types from script may result in exceptions being
        /// thrown in script.
        /// </summary>
        /// <remarks>
        /// <para>This property is intended to prevent script developers from accessing the entire CLR
        /// type system, for security purposes.  When this property is set to <c>false</c>, it should prevent
        /// new instances of CLR types from being exposed to the script engine, even if you have already 
        /// exposed CLR types to the script engine.</para>
        /// </remarks>
        public bool EnableExposedClrTypes
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets whether a script can declare a global name that an earlier script run by
        /// this engine declared, when one of the two declarations is a let, const or class
        /// declaration. The later declaration then replaces the earlier one (a let, const or class
        /// declaration shadows a global var). The default is <c>false</c>: such a declaration
        /// throws a SyntaxError, as the ECMAScript specification requires. Declaring a let, const
        /// or class named <c>undefined</c>, <c>NaN</c> or <c>Infinity</c> is always an error.
        /// </summary>
        /// <remarks>
        /// The global let, const and class bindings of a script are visible to the scripts that
        /// the engine runs later (and they are not properties of the global object).  Setting this
        /// property allows the same script, or scripts that declare the same names, to run more
        /// than once on one engine.
        /// </remarks>
        public bool AllowGlobalLexicalRedeclaration
        {
            get;
            set;
        }

        /// <summary>
        /// The global scope: the global object plus the global let, const and class bindings.
        /// Created by <see cref="RuntimeScope.CreateGlobalScope"/>.
        /// </summary>
        internal RuntimeScope GlobalScope;



        //     EXECUTION
        //_________________________________________________________________________________________

        /// <summary>
        /// Compiles the given source code and returns it in a form that can be executed many
        /// times.
        /// </summary>
        /// <param name="source"> The javascript source code to execute. </param>
        /// <returns> A CompiledScript instance, which can be executed as many times as needed. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="source"/> is a <c>null</c> reference. </exception>
        [Obsolete("Use CompiledEval.Compile() or CompiledScript.Compile() instead.")]
        public CompiledScript Compile(ScriptSource source)
        {
            return new CompiledScript(CompileCode(source, CreateOptions(), GlobalOrEvalMethodGenerator.GeneratorContext.Global));
        }

        /// <summary>
        /// Gets or sets the cache of compiled scripts used by <see cref="Execute(ScriptSource)"/>
        /// and <see cref="Evaluate(ScriptSource)"/> (and their overloads), or <c>null</c> to
        /// compile the source code every time (the default).  The same cache can be shared by
        /// any number of engines.  The <see cref="ParsingStarted"/>,
        /// <see cref="OptimizationStarted"/> and <see cref="CodeGenerationStarted"/> events are
        /// only raised when the source code is compiled.
        /// </summary>
        public CompilationCache CompilationCache { get; set; }

        /// <summary>
        /// Compiles global code or global eval code, using the compilation cache if there is one.
        /// </summary>
        /// <param name="source"> The source code. </param>
        /// <param name="kind"> The kind of code. </param>
        /// <param name="implicitAwait"> <c>true</c> to compile the code with implicit await (see
        /// <see cref="EvaluateAsync(ScriptSource)"/>). </param>
        /// <returns> The compiled code. </returns>
        private GlobalOrEvalMethodGenerator GetCompiledCode(ScriptSource source, GlobalOrEvalMethodGenerator.GeneratorContext kind, bool implicitAwait = false)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            var cache = this.CompilationCache;
            if (cache == null)
                return CompileCode(source, CreateOptions(), kind, implicitAwait);
            return cache.GetOrCompile(source, CreateOptions(), kind, implicitAwait, (compiledSource, options) => CompileCode(compiledSource, options, kind, implicitAwait));
        }

        /// <summary>
        /// Compiles global code or global eval code.
        /// </summary>
        /// <param name="source"> The source code. </param>
        /// <param name="options"> The compiler options. </param>
        /// <param name="kind"> The kind of code. </param>
        /// <param name="implicitAwait"> <c>true</c> to compile the code with implicit await. </param>
        /// <returns> The compiled code. </returns>
        private GlobalOrEvalMethodGenerator CompileCode(ScriptSource source, CompilerOptions options, GlobalOrEvalMethodGenerator.GeneratorContext kind, bool implicitAwait = false)
        {
            var methodGen = new GlobalOrEvalMethodGenerator(source, options, kind, implicitAwait);

            // Parse
            this.ParsingStarted?.Invoke(this, EventArgs.Empty);
            methodGen.Parse();

            // Optimize
            this.OptimizationStarted?.Invoke(this, EventArgs.Empty);
            methodGen.Optimize();

            // Generate code
            this.CodeGenerationStarted?.Invoke(this, EventArgs.Empty);
            methodGen.GenerateCode();
            VerifyGeneratedCode();

            return methodGen;
        }

        /// <summary>
        /// Executes the given source code.  Execution is bound to the global scope.
        /// </summary>
        /// <param name="code"> The javascript source code to execute. </param>
        /// <returns> The result of executing the source code. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="code"/> is a <c>null</c> reference. </exception>
        public object Evaluate(string code)
        {
            return Evaluate(new StringScriptSource(code));
        }

        /// <summary>
        /// Executes the given source code.  Execution is bound to the global scope.
        /// </summary>
        /// <typeparam name="T"> The type to convert the result to. </typeparam>
        /// <param name="code"> The javascript source code to execute. </param>
        /// <returns> The result of executing the source code. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="code"/> is a <c>null</c> reference. </exception>
        public T Evaluate<T>(string code)
        {
            return TypeConverter.ConvertTo<T>(this, Evaluate(code));
        }

        /// <summary>
        /// Executes the given source code.  Execution is bound to the global scope.
        /// </summary>
        /// <param name="source"> The javascript source code to execute. </param>
        /// <returns> The result of executing the source code. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="source"/> is a <c>null</c> reference. </exception>
        public object Evaluate(ScriptSource source)
        {
            try
            {
                GlobalOrEvalMethodGenerator methodGen;
                try
                {
                    methodGen = GetCompiledCode(source, GlobalOrEvalMethodGenerator.GeneratorContext.GlobalEval);
                }
                catch (SyntaxErrorException ex)
                {
                    throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath, ex);
                }

                // Execute
                this.ExecutionStarted?.Invoke(this, EventArgs.Empty);
                var result = methodGen.Execute(this, RuntimeScope.CreateGlobalScope(this), Global);

                // Execute any pending callbacks.
                ExecutePostExecuteSteps();

                // Normalize the result (convert null to Undefined, double to int, etc).
                return TypeUtilities.NormalizeValue(result);
            }
            finally
            {
                // Ensure the list of post-execute steps is cleared if there is an exception.
                ClearPostExecuteSteps();
            }
        }

        /// <summary>
        /// Executes the given source code.  Execution is bound to the global scope.
        /// </summary>
        /// <typeparam name="T"> The type to convert the result to. </typeparam>
        /// <param name="source"> The javascript source code to execute. </param>
        /// <returns> The result of executing the source code. </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="source"/> is a <c>null</c> reference. </exception>
        public T Evaluate<T>(ScriptSource source)
        {
            return TypeConverter.ConvertTo<T>(this, Evaluate(source));
        }

        /// <summary>
        /// Executes the given source code.  Execution is bound to the global scope.
        /// </summary>
        /// <param name="code"> The javascript source code to execute. </param>
        public void Execute(string code)
        {
            // Special case for executing pending callbacks only.
            if (string.IsNullOrEmpty(code))
            {
                try
                {
                    ParsingStarted?.Invoke(this, EventArgs.Empty);
                    OptimizationStarted?.Invoke(this, EventArgs.Empty);
                    CodeGenerationStarted?.Invoke(this, EventArgs.Empty);
                    ExecutionStarted?.Invoke(this, EventArgs.Empty);
                    ExecutePostExecuteSteps();
                }
                finally
                {
                    // Ensure the list of post-execute steps is cleared if there is an exception.
                    ClearPostExecuteSteps();
                }
                return;
            }

            Execute(new StringScriptSource(code));
        }

        /// <summary>
        /// Executes the given file.  If the file does not have a BOM then it is assumed to be UTF8.
        /// Execution is bound to the global scope.
        /// </summary>
        /// <param name="path"> The path to a javascript file.  This can be a local file path or a
        /// UNC path. </param>
        /// <exception cref="ArgumentNullException"> <paramref name="path"/> is a <c>null</c> reference. </exception>
        public void ExecuteFile(string path)
        {
            ExecuteFile(path, null);
        }

        /// <summary>
        /// Executes the given file.  Execution is bound to the global scope.
        /// </summary>
        /// <param name="path"> The path to a javascript file.  This can be a local file path or a
        /// UNC path. </param>
        /// <param name="encoding"> The character encoding to use if the file lacks a byte order
        /// mark (BOM). </param>
        /// <exception cref="ArgumentNullException"> <paramref name="path"/> is a <c>null</c> reference. </exception>
        public void ExecuteFile(string path, System.Text.Encoding encoding)
        {
            Execute(new FileScriptSource(path, encoding));
        }

        /// <summary>
        /// Executes the given source code.  Execution is bound to the global scope.
        /// </summary>
        /// <param name="source"> The javascript source code to execute. </param>
        /// <exception cref="ArgumentNullException"> <paramref name="source"/> is a <c>null</c> reference. </exception>
        public void Execute(ScriptSource source)
        {
            try
            {
                // Compile the script.
                var compiledScript = new CompiledScript(GetCompiledCode(source, GlobalOrEvalMethodGenerator.GeneratorContext.Global));

                // ...and execute it.
                this.ExecutionStarted?.Invoke(this, EventArgs.Empty);
                compiledScript.Execute(this);
            }
            catch (SyntaxErrorException ex)
            {
                throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath);
            }
        }

        /// <summary>
        /// Verifies the generated byte code.
        /// </summary>
        [System.Diagnostics.Conditional("DEBUG")]
        private void VerifyGeneratedCode()
        {
#if false
            if (this.EnableDebugging == false)
                return;

            var filePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JurassicDebug.dll");

            // set the entry point for the application and save it
            this.ReflectionEmitInfo.AssemblyBuilder.Save(System.IO.Path.GetFileName(filePath));

            // Copy this DLL there as well.
            var assemblyPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
            System.IO.File.Copy(assemblyPath, System.IO.Path.Combine(System.IO.Path.GetDirectoryName(filePath), System.IO.Path.GetFileName(assemblyPath)), true);

            var startInfo = new System.Diagnostics.ProcessStartInfo();
            startInfo.FileName = @"C:\Program Files (x86)\Microsoft SDKs\Windows\v7.0A\Bin\NETFX 4.0 Tools\x64\PEVerify.exe";
            startInfo.Arguments = string.Format("\"{0}\" /nologo /verbose /unique", filePath);
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.UseShellExecute = false;
            var verifyProcess = System.Diagnostics.Process.Start(startInfo);
            string output = verifyProcess.StandardOutput.ReadToEnd();

            if (verifyProcess.ExitCode != 0)
            {
                throw new InvalidOperationException(output);
            }
            //else
            //{
            //    System.Diagnostics.Process.Start(@"C:\Program Files\Reflector\Reflector.exe", string.Format("\"{0}\" /select:JavaScriptClass", filePath));
            //    Environment.Exit(0);
            //}

            // The assembly can no longer be modified - so don't use it again.
            this.ReflectionEmitInfo = null;
#endif
        }

        /// <summary>
        /// Creates a CompilerOptions instance using the script engine properties.
        /// </summary>
        /// <returns> A populated CompilerOptions instance. </returns>
        private CompilerOptions CreateOptions()
        {
            return new CompilerOptions()
            {
                ForceStrictMode = this.ForceStrictMode,
                CompatibilityMode = this.CompatibilityMode,
                EnableILAnalysis = this.EnableILAnalysis,
            };
        }



        //     GLOBAL HELPERS
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets a value that indicates whether the global variable with the given name is defined.
        /// </summary>
        /// <param name="variableName"> The name of the variable to check. </param>
        /// <returns> <c>true</c> if the given variable has a value; <c>false</c> otherwise. </returns>
        /// <remarks> Note that a variable that has been set to <c>undefined</c> is still
        /// considered to have a value. </remarks>
        public bool HasGlobalValue(string variableName)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));
            return this.Global.HasProperty(variableName);
        }

        /// <summary>
        /// Gets the value of the global variable with the given name.
        /// </summary>
        /// <param name="variableName"> The name of the variable to retrieve the value for. </param>
        /// <returns> The value of the global variable, or <c>Undefined.Value</c> if the variable
        /// doesn't exist. </returns>
        public object GetGlobalValue(string variableName)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));
            return TypeUtilities.NormalizeValue(this.Global.GetPropertyValue(variableName));
        }

        /// <summary>
        /// Gets the value of the global variable with the given name and coerces it to the given
        /// type.
        /// </summary>
        /// <typeparam name="T"> The type to coerce the value to. Should be <c>bool</c>,
        /// <c>int</c>, <c>double</c>, <c>string</c> or <see cref="ObjectInstance"/>. </typeparam>
        /// <param name="variableName"> The name of the variable to retrieve the value for. </param>
        /// <returns> The value of the global variable (or <c>Undefined.Value</c> if the variable
        /// doesn't exist), converted to the given type. </returns>
        /// <remarks> Note that <c>null</c> is coerced to the following values: <c>false</c> (if
        /// <typeparamref name="T"/> is <c>bool</c>), 0 (if <typeparamref name="T"/> is <c>int</c>
        /// or <c>double</c>), "undefined" (if <typeparamref name="T"/> is <c>string</c>). </remarks>
        public T GetGlobalValue<T>(string variableName)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));
            return TypeConverter.ConvertTo<T>(this, TypeUtilities.NormalizeValue(this.Global.GetPropertyValue(variableName)));
        }

        /// <summary>
        /// Sets the value of the global variable with the given name.  If the property does not
        /// exist, it will be created.
        /// </summary>
        /// <param name="variableName"> The name of the variable to set. </param>
        /// <param name="value"> The desired value of the variable.  This must be of a supported
        /// type (bool, int, double, string, Null, Undefined or a ObjectInstance-derived type). </param>
        /// <exception cref="JavaScriptException"> The property is read-only or the property does
        /// not exist and the object is not extensible. </exception>
        public void SetGlobalValue(string variableName, object value)
        {
            if (variableName == null)
                throw new ArgumentNullException(nameof(variableName));

            value = ToJavaScriptValue(value);
            this.Global.SetPropertyValue(variableName, value, this.Global, throwOnError: true);
        }

        /// <summary>
        /// Converts a .NET value to a value that script code can use, as
        /// <see cref="SetGlobalValue(string, object)"/> does: <c>null</c> becomes <c>null</c> in
        /// script code, smaller integer types become int, other numeric types become double, a
        /// char becomes a string, a <see cref="Type"/> becomes a wrapper of its static members and
        /// any other object that is not an <see cref="ObjectInstance"/> becomes a
        /// <see cref="ClrInstanceWrapper"/>.
        /// </summary>
        /// <param name="value"> The value to convert. </param>
        /// <returns> The converted value. </returns>
        /// <exception cref="ArgumentException"> The type of the value is not supported. </exception>
        internal object ToJavaScriptValue(object value)
        {
            if (value == null)
                value = Null.Value;
            else if (value != Undefined.Value && value != Null.Value)
            {
                switch (Type.GetTypeCode(value.GetType()))
                {
                    case TypeCode.Boolean:
                        break;
                    case TypeCode.Byte:
                        value = (int)(byte)value;
                        break;
                    case TypeCode.Char:
                        value = new string((char)value, 1);
                        break;
                    case TypeCode.Decimal:
                        value = decimal.ToDouble((decimal)value);
                        break;
                    case TypeCode.Double:
                        break;
                    case TypeCode.Int16:
                        value = (int)(short)value;
                        break;
                    case TypeCode.Int32:
                        break;
                    case TypeCode.Int64:
                        value = (double)(long)value;
                        break;
                    case TypeCode.Object:
                        if (value is Type)
                            value = ClrStaticTypeWrapper.FromCache(this, (Type)value);
                        else if ((value is ObjectInstance) == false)
                            value = new ClrInstanceWrapper(this, value);
                        break;
                    case TypeCode.SByte:
                        value = (int)(sbyte)value;
                        break;
                    case TypeCode.Single:
                        value = (double)(float)value;
                        break;
                    case TypeCode.String:
                        break;
                    case TypeCode.UInt16:
                        value = (int)(ushort)value;
                        break;
                    case TypeCode.UInt32:
                        break;
                    case TypeCode.UInt64:
                        value = (double)(ulong)value;
                        break;
                    default:
                        throw new ArgumentException(string.Format("Cannot store value of type {0}.", value.GetType()), nameof(value));
                }
            }
            return value;
        }

        /// <summary>
        /// Calls a global function and returns the result.
        /// </summary>
        /// <param name="functionName"> The name of the function to call. </param>
        /// <param name="argumentValues"> The argument values to pass to the function. </param>
        /// <returns> The return value from the function. </returns>
        public object CallGlobalFunction(string functionName, params object[] argumentValues)
        {
            if (functionName == null)
                throw new ArgumentNullException(nameof(functionName));
            if (argumentValues == null)
                throw new ArgumentNullException(nameof(argumentValues));
            var value = this.Global.GetPropertyValue(functionName);
            if ((value is FunctionInstance) == false)
                throw new InvalidOperationException(string.Format("'{0}' is not a function.", functionName));
            return ((FunctionInstance)value).CallLateBound(Global, argumentValues);
        }

        /// <summary>
        /// Calls a global function and returns the result.
        /// </summary>
        /// <typeparam name="T"> The type to coerce the value to. </typeparam>
        /// <param name="functionName"> The name of the function to call. </param>
        /// <param name="argumentValues"> The argument values to pass to the function. </param>
        /// <returns> The return value from the function, coerced to the given type. </returns>
        public T CallGlobalFunction<T>(string functionName, params object[] argumentValues)
        {
            if (functionName == null)
                throw new ArgumentNullException(nameof(functionName));
            if (argumentValues == null)
                throw new ArgumentNullException(nameof(argumentValues));
            return TypeConverter.ConvertTo<T>(this, CallGlobalFunction(functionName, argumentValues));
        }

        /// <summary>
        /// Sets the global variable with the given name to a function implemented by the provided
        /// delegate.
        /// </summary>
        /// <param name="functionName"> The name of the global variable to set. </param>
        /// <param name="functionDelegate"> The delegate that will implement the function. </param>
        public void SetGlobalFunction(string functionName, Delegate functionDelegate)
        {
            if (functionName == null)
                throw new ArgumentNullException(nameof(functionName));
            if (functionDelegate == null)
                throw new ArgumentNullException(nameof(functionDelegate));
            SetGlobalValue(functionName, new ClrFunction(this.Function.InstancePrototype, functionDelegate, functionName));
        }




        //     TIMING EVENTS
        //_________________________________________________________________________________________

        /// <summary>
        /// Fires when the compiler starts parsing javascript source code.
        /// </summary>
        public event EventHandler ParsingStarted;

        /// <summary>
        /// Fires when the compiler starts optimizing.
        /// </summary>
        public event EventHandler OptimizationStarted;

        /// <summary>
        /// Fires when the compiler starts generating byte code.
        /// </summary>
        public event EventHandler CodeGenerationStarted;

        /// <summary>
        /// Fires when the compiler starts running javascript code.
        /// </summary>
        public event EventHandler ExecutionStarted;



        //     HIDDEN CLASS INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Gets the schema of ordinary objects with no properties (shared by all engines).
        /// </summary>
        internal HiddenClassSchema EmptySchema
        {
            get { return HiddenClassSchema.Empty; }
        }



        //     EVAL SUPPORT
        //_________________________________________________________________________________________

        //private class EvalCacheKey
        //{
        //    public string Code;
        //    public Scope Scope;
        //    public bool StrictMode;

        //    public override int GetHashCode()
        //    {
        //        int bitValue = 1;
        //        int hashCode = this.Code.GetHashCode();
        //        var scope = this.Scope;
        //        do
        //        {
        //            if (scope is DeclarativeScope)
        //                hashCode ^= bitValue;
        //            scope = scope.ParentScope;
        //            bitValue *= 2;
        //        } while (scope != null);
        //        if (this.StrictMode == true)
        //            hashCode ^= bitValue;
        //        return hashCode;
        //    }

        //    public override bool Equals(object obj)
        //    {
        //        if ((obj is EvalCacheKey) == false)
        //            return false;
        //        var other = (EvalCacheKey) obj;
        //        if (this.Code != other.Code ||
        //            this.StrictMode != other.StrictMode)
        //            return false;
        //        var scope1 = this.Scope;
        //        var scope2 = other.Scope;
        //        do
        //        {
        //            if (scope1.GetType() != scope2.GetType())
        //                return false;
        //            scope1 = scope1.ParentScope;
        //            scope2 = scope2.ParentScope;
        //            if (scope1 == null && scope2 != null)
        //                return false;
        //            if (scope1 != null && scope2 == null)
        //                return false;
        //        } while (scope1 != null);
        //        return true;
        //    }
        //}

        //private Dictionary<EvalCacheKey, WeakReference> evalCache =
        //    new Dictionary<EvalCacheKey, WeakReference>();

        /// <summary>
        /// Evaluates the given javascript source code and returns the result.
        /// </summary>
        /// <param name="code"> The source code to evaluate. </param>
        /// <param name="scope"> The containing scope. </param>
        /// <param name="thisObject"> The value of the "this" keyword in the containing scope. </param>
        /// <param name="strictMode"> Indicates whether the eval statement is being called from
        /// strict mode code. </param>
        /// <returns> The value of the last statement that was executed, or <c>undefined</c> if
        /// there were no executed statements. </returns>
        internal object Eval(string code, RuntimeScope scope, object thisObject, bool strictMode)
        {
            return Eval(code, scope, thisObject, null, strictMode);
        }

        /// <summary>
        /// Evaluates the given javascript source code for a direct call to eval().
        /// </summary>
        /// <param name="code"> The source code to evaluate. </param>
        /// <param name="scope"> The containing scope. </param>
        /// <param name="callerContext"> The execution context of the code that called eval(). </param>
        /// <param name="strictMode"> Indicates whether the eval statement is being called from
        /// strict mode code. </param>
        /// <returns> The value of the last statement that was executed, or <c>undefined</c> if
        /// there were no executed statements. </returns>
        internal object Eval(string code, RuntimeScope scope, ExecutionContext callerContext, bool strictMode, string[] parameterNames = null)
        {
            return Eval(code, scope, null, callerContext, strictMode, parameterNames);
        }

        private object Eval(string code, RuntimeScope scope, object thisObject, ExecutionContext callerContext, bool strictMode, string[] parameterNames = null)
        {
            // Check if the cache contains the eval already.
            //var key = new EvalCacheKey() { Code = code, Scope = scope, StrictMode = strictMode };
            //WeakReference cachedEvalGenRef;
            //if (evalCache.TryGetValue(key, out cachedEvalGenRef) == true)
            //{
            //    var cachedEvalGen = (EvalMethodGenerator)cachedEvalGenRef.Target;
            //    if (cachedEvalGen != null)
            //    {
            //        // Replace the "this object" before running.
            //        cachedEvalGen.ThisObject = thisObject;

            //        // Execute the cached code.
            //        return ((EvalMethodGenerator)cachedEvalGen).Execute();
            //    }
            //}

            // Parse the eval string into an AST.
            var options = new CompilerOptions() { ForceStrictMode = strictMode };
            var evalGen = new GlobalOrEvalMethodGenerator(new StringScriptSource(code, EvalSourcePath),
                options,
                GlobalOrEvalMethodGenerator.GeneratorContext.Eval);
            evalGen.EvalCallerScope = scope;
            evalGen.EvalCallerContext = callerContext;
            evalGen.EvalParameterNames = parameterNames;

            // Make sure the eval cache doesn't get too big.  TODO: add some sort of LRU strategy?
            //if (evalCache.Count > 100)
            //    evalCache.Clear();

            //// Add the eval method generator to the cache.
            //evalCache[key] = new WeakReference(evalGen);

            try
            {

                // Compile and run the eval code.
                return evalGen.Execute(this, scope, thisObject);

            }
            catch (SyntaxErrorException ex)
            {
                throw new JavaScriptException(ErrorType.SyntaxError, ex.Message, ex.LineNumber, ex.SourcePath);
            }
        }



        //     STACK TRACE SUPPORT
        //_________________________________________________________________________________________

        private struct StackFrame
        {
            public string Path;
            public string Function;
            public int Line;
            public CallType CallType;
        }

        internal enum CallType
        {
            MethodCall,
            NewOperator,
        }

        // The javascript call stack: the frames are structs in an array that grows as needed,
        // so that a function call does not allocate.
        private StackFrame[] stackFrames = new StackFrame[16];
        private int stackFrameCount;

        /// <summary>
        /// Creates a stack trace.
        /// </summary>
        /// <param name="errorName"> The name of the error (e.g. "ReferenceError"). </param>
        /// <param name="message"> The error message. </param>
        /// <param name="path"> The path of the javascript source file that is currently executing. </param>
        /// <param name="function"> The name of the currently executing function. </param>
        /// <param name="line"> The line number of the statement that is currently executing. </param>
        internal string FormatStackTrace(string errorName, string message, string path, string function, int line)
        {
            var result = new System.Text.StringBuilder(errorName);
            if (string.IsNullOrEmpty(message) == false)
            {
                result.Append(": ");
                result.Append(message);
            }
            // The frames, from the innermost to the outermost.
            var stackFrameArray = this.stackFrames;
            int top = this.stackFrameCount - 1;
            if (path != null || function != null || line != 0)
            {
                CallType callType = top >= 0 ? stackFrameArray[top].CallType : CallType.MethodCall;
                AppendStackFrame(result, path, function, line, callType);
            }
            for (int i = top; i >= 0; i--)
            {
                var frame = stackFrameArray[i];
                CallType callType = i > 0 ? stackFrameArray[i - 1].CallType : CallType.MethodCall;
                AppendStackFrame(result, frame.Path, frame.Function, frame.Line, callType);
            }
            return result.ToString();
        }

        /// <summary>
        /// Appends a stack frame to the end of the given StringBuilder instance.
        /// </summary>
        /// <param name="result"> The StringBuilder to append to. </param>
        /// <param name="path"> The path of the javascript source file. </param>
        /// <param name="function"> The name of the function. </param>
        /// <param name="line"> The line number of the statement. </param>
        /// <param name="parentCallType"> The method by which the current stack frame was created. </param>
        private void AppendStackFrame(System.Text.StringBuilder result, string path, string function, int line, CallType parentCallType)
        {
            // Create a context object which is used for the StackFrameTransform.
            StackFrameTransformContext ctx = new StackFrameTransformContext()
            {
                Line = line,
                Path = path,
                Function = function
            };
            if (StackFrameTransform != null)
                StackFrameTransform(ctx);

            // Check if we need to suppress the current stack frame.
            if (ctx.SuppressStackFrame)
                return;

            result.AppendLine();
            result.Append("    ");
            result.Append("at ");
            if (string.IsNullOrEmpty(ctx.Function) == false)
            {
                if (parentCallType == CallType.NewOperator)
                    result.Append("new ");
                result.Append(ctx.Function);
                result.Append(" (");
            }
            result.Append(ctx.Path ?? "unknown");
            if (ctx.Line > 0)
            {
                result.Append(":");
                result.Append(ctx.Line);
            }
            if (string.IsNullOrEmpty(ctx.Function) == false)
                result.Append(")");
        }

        /// <summary>
        /// Pushes a frame to the javascript stack.  This needs to be called every time there is a
        /// function call.
        /// </summary>
        /// <param name="path"> The path of the javascript source file that contains the function. </param>
        /// <param name="function"> The name of the function that is calling another function. </param>
        /// <param name="line"> The line number of the function call. </param>
        /// <param name="callType"> The type of call that is being made. </param>
        internal void PushStackFrame(string path, string function, int line, CallType callType)
        {
            // Check the allowed recursion depth.
            int count = this.stackFrameCount;
            if (this.RecursionDepthLimit > 0 && count >= this.RecursionDepthLimit)
                throw new StackOverflowException("The allowed recursion depth of the script engine has been exceeded.");
            if (count == this.stackFrames.Length)
                System.Array.Resize(ref this.stackFrames, count * 2);
            ref var frame = ref this.stackFrames[count];
            frame.Path = path;
            frame.Function = function;
            frame.Line = line;
            frame.CallType = callType;
            this.stackFrameCount = count + 1;
        }

        /// <summary>
        /// Pops a frame from the javascript stack.
        /// </summary>
        internal void PopStackFrame()
        {
            // The references are cleared so that the strings can be collected.
            this.stackFrames[--this.stackFrameCount] = default;
        }

        /// <summary>
        /// Checks if the given <paramref name="exception"/> is catchable by JavaScript code with a
        /// <c>catch</c> clause.
        /// Note: This method is public for technical reasons only and should not be used by user code.
        /// </summary>
        /// <param name="exception"> The exception to check. </param>
        /// <returns><c>true</c> if the <see cref="Exception"/> is catchable, <c>false otherwise</c></returns>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool CanCatchException(object exception)
        {
            var jsException = exception as JavaScriptException;
            if (jsException == null)
                return false;
            return jsException.Engine == this || jsException.Engine == null;
        }



        //     CLRTYPEWRAPPER CACHE
        //_________________________________________________________________________________________

        private Dictionary<Type, ClrInstanceTypeWrapper> instanceTypeWrapperCache;
        private Dictionary<Type, ClrStaticTypeWrapper> staticTypeWrapperCache;

        /// <summary>
        /// Gets a dictionary that can be used to cache ClrInstanceTypeWrapper instances.
        /// </summary>
        internal Dictionary<Type, ClrInstanceTypeWrapper> InstanceTypeWrapperCache
        {
            get
            {
                if (this.instanceTypeWrapperCache == null)
                    this.instanceTypeWrapperCache = new Dictionary<Type, ClrInstanceTypeWrapper>();
                return this.instanceTypeWrapperCache;
            }
        }

        /// <summary>
        /// Gets a dictionary that can be used to cache ClrStaticTypeWrapper instances.
        /// </summary>
        internal Dictionary<Type, ClrStaticTypeWrapper> StaticTypeWrapperCache
        {
            get
            {
                if (this.staticTypeWrapperCache == null)
                    this.staticTypeWrapperCache = new Dictionary<Type, ClrStaticTypeWrapper>();
                return this.staticTypeWrapperCache;
            }
        }



        //     TEMPLATE STRINGS ARRAY CACHE
        //_________________________________________________________________________________________

        private object templateArraysLock = new object();
        private Dictionary<int, ArrayInstance> templateArraysCache;

        /// <summary>
        /// Returns a cached template array, suitable for passing to a tag function.
        /// </summary>
        /// <param name="cacheKey"> The cache key that identifies the array to return. </param>
        /// <returns> The cached template array, or <c>null</c> if no array with the given cache
        /// key has been cached. </returns>
        internal ArrayInstance GetCachedTemplateStringsArray(int cacheKey)
        {
            lock (templateArraysLock)
            {
                if (templateArraysCache == null)
                    return null;
                if (templateArraysCache.TryGetValue(cacheKey, out ArrayInstance result))
                    return result;
                return null;
            }
        }

        /// <summary>
        /// Caches a template array using the given cache key.
        /// </summary>
        /// <param name="cacheKey"> The cache key that identifies the array to cache. </param>
        /// <param name="cachedValue"> The cached value. </param>
        internal void SetCachedTemplateStringsArray(int cacheKey, ArrayInstance cachedValue)
        {
            lock (templateArraysLock)
            {
                if (templateArraysCache == null)
                    templateArraysCache = new Dictionary<int, ArrayInstance>();
                templateArraysCache[cacheKey] = cachedValue;
            }
        }



        //     POST EXECUTE STEPS
        //_________________________________________________________________________________________
        //
        // This is known as the job queue in the EMCAScript specification. It is used to run code
        // after execution has finished. Queued actions are executed in FIFO order.
        //_________________________________________________________________________________________

        private readonly Queue<Action> postExecuteSteps = new Queue<Action>();
        private bool currentlyExecutingPostExecuteSteps;

        // The targets of WeakRefs created or dereferenced during this execution (the
        // [[KeptAlive]] list); they are kept alive until the job queue is empty.
        private List<object> keptObjects;

        // FinalizationRegistry cleanups for collected targets.  The garbage collector's
        // finalizer thread adds to this queue; the jobs run with the post-execute steps.
        private readonly ConcurrentQueue<Action> finalizationCleanupJobs = new ConcurrentQueue<Action>();

        /// <summary>
        /// Keeps a WeakRef target alive until the current job queue is empty (AddToKeptObjects).
        /// </summary>
        /// <param name="value"> The target. </param>
        internal void AddToKeptObjects(object value)
        {
            if (this.keptObjects == null)
                this.keptObjects = new List<object>();
            this.keptObjects.Add(value);
        }

        /// <summary>
        /// Queues a FinalizationRegistry cleanup job.  Can be called from any thread.
        /// </summary>
        /// <param name="job"> The cleanup job. </param>
        internal void EnqueueFinalizationCleanup(Action job)
        {
            this.finalizationCleanupJobs.Enqueue(job);
        }

        /// <summary>
        /// Appends a callback that will be executed at the end of script execution.
        /// </summary>
        /// <param name="callback"> The callback function. </param>
        internal void AddPostExecuteStep(Action callback)
        {
            if (callback == null)
                throw new ArgumentNullException(nameof(callback));
            postExecuteSteps.Enqueue(callback);
        }

        /// <summary>
        /// This method is called at the end of script execution in order to execute pending
        /// callbacks registered with <see cref="AddPostExecuteStep(Action)"/>.
        /// </summary>
        internal void ExecutePostExecuteSteps()
        {
            // It's possible for pending callbacks to end up calling Execute(). If this is the
            // case, do nothing.
            if (currentlyExecutingPostExecuteSteps)
                return;
            currentlyExecutingPostExecuteSteps = true;
            try
            {
                while (true)
                {
                    while (postExecuteSteps.Count > 0)
                    {
                        CheckInterrupt();
                        var instance = postExecuteSteps.Dequeue();
                        instance();
                    }

                    // Run the cleanup callbacks of FinalizationRegistry objects whose targets
                    // were collected.
                    if (!finalizationCleanupJobs.TryDequeue(out var cleanup))
                        break;
                    cleanup();
                }
            }
            finally
            {
                currentlyExecutingPostExecuteSteps = false;

                // ClearKeptObjects.
                this.keptObjects = null;
            }
        }

        /// <summary>
        /// Clears (and does not execute) all queued post-execute actions.
        /// </summary>
        internal void ClearPostExecuteSteps()
        {
            postExecuteSteps.Clear();
        }



        //     EVENT QUEUE
        //_________________________________________________________________________________________
        //
        // This is used to schedule asynchronous actions so that they can be run synchronously.
        // Can be used to implement:
        // * Input event handlers (onclick, etc)
        // * Scheduling functions like setTimeout and setInterval
        // * Asynchronous promises (e.g. fetch)
        //_________________________________________________________________________________________

        private ConcurrentQueue<Action> eventQueue = new ConcurrentQueue<Action>();

        /// <summary>
        /// Adds a callback to the end of the event queue.
        /// </summary>
        /// <param name="action"> The action to enqueue. </param>
        /// <remarks> This method is thread-safe. </remarks>
        public void EnqueueEvent(Action action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));
            eventQueue.Enqueue(action);
            SignalEventQueueWaiter();
        }

        /// <summary>
        /// The number of queued actions in the event queue.
        /// </summary>
        public int EventQueueCount
        {
            get { return eventQueue.Count; }
        }

        /// <summary>
        /// Removes the first available action from the event queue, and executes it.  If there
        /// are pending promise jobs (for example after a script function was called directly),
        /// these are executed instead.
        /// </summary>
        /// <returns> <c>true</c> if an event queue action or pending promise jobs were executed,
        /// <c>false</c> if there was nothing to execute. </returns>
        /// <remarks>
        /// This method is meant to be called in a loop, like this:
        /// <code>
        /// while (scriptEngine.ExecuteNextEventQueueAction()) { }
        /// </code>
        /// If an exception is thrown, you should assume that the action was successfully removed
        /// from the queue. This means <see cref="ExecuteNextEventQueueAction()"/> can be called
        /// again without triggering the same exception.
        /// </remarks>
        public bool ExecuteNextEventQueueAction()
        {
            OnScriptEntry();

            // Run any pending promise jobs first.  They are queued when script code is run
            // without Evaluate() or Execute(), for example by calling a function directly.
            if (postExecuteSteps.Count > 0 && !currentlyExecutingPostExecuteSteps)
            {
                try
                {
                    ExecutePostExecuteSteps();
                }
                finally
                {
                    ClearPostExecuteSteps();
                }
                return true;
            }

            // Remove the next action from the queue.
            if (eventQueue.TryDequeue(out Action eventAction))
            {
                // Execute the action.
                try
                {
                    eventAction();
                    ExecutePostExecuteSteps();
                }
                finally
                {
                    // Ensure the list of post-execute steps is cleared if there is an exception.
                    ClearPostExecuteSteps();
                }
                return true;
            }
            return false;
        }
    }
}