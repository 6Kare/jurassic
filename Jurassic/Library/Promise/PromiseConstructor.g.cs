/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class PromiseConstructor
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(12)
			{
				new PropertyNameAndValue(Symbol.Species, new PropertyDescriptor(new ClrStubFunction(engine, "get [Symbol.species]", 0, __GETTER__Species), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("reject", new ClrStubFunction(engine, "reject", 1, __STUB__Reject), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("resolve", new ClrStubFunction(engine, "resolve", 1, __STUB__Resolve), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("race", new ClrStubFunction(engine, "race", 1, __STUB__Race), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("all", new ClrStubFunction(engine, "all", 1, __STUB__All), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("allSettled", new ClrStubFunction(engine, "allSettled", 1, __STUB__AllSettled), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("any", new ClrStubFunction(engine, "any", 1, __STUB__Any), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("withResolvers", new ClrStubFunction(engine, "withResolvers", 0, __STUB__WithResolvers), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("try", new ClrStubFunction(engine, "try", 1, __STUB__Try), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Call(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'Call' is not generic.");
			return ((PromiseConstructor)thisObj).Call();
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					throw new JavaScriptException(ErrorType.TypeError, "undefined cannot be converted to an object");
				default:
					return ((PromiseConstructor)thisObj).Construct(TypeConverter.ToObject<FunctionInstance>(engine, args[0]));
			}
		}

		private static object __GETTER__Species(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get [Symbol.species]' is not generic.");
			return ((PromiseConstructor)thisObj).Species;
		}

		private static object __STUB__Reject(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'reject' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((PromiseConstructor)thisObj).Reject(Undefined.Value);
				default:
					return ((PromiseConstructor)thisObj).Reject(args[0]);
			}
		}

		private static object __STUB__Resolve(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'resolve' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((PromiseConstructor)thisObj).Resolve(Undefined.Value);
				default:
					return ((PromiseConstructor)thisObj).Resolve(args[0]);
			}
		}

		private static object __STUB__Race(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'race' is not generic.");
			switch (args.Length)
			{
				case 0:
					throw new JavaScriptException(ErrorType.TypeError, "undefined cannot be converted to an object");
				default:
					return ((PromiseConstructor)thisObj).Race(TypeConverter.ToObject(engine, args[0]));
			}
		}

		private static object __STUB__All(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'all' is not generic.");
			switch (args.Length)
			{
				case 0:
					throw new JavaScriptException(ErrorType.TypeError, "undefined cannot be converted to an object");
				default:
					return ((PromiseConstructor)thisObj).All(TypeConverter.ToObject(engine, args[0]));
			}
		}

		private static object __STUB__AllSettled(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'allSettled' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((PromiseConstructor)thisObj).AllSettled(Undefined.Value);
				default:
					return ((PromiseConstructor)thisObj).AllSettled(args[0]);
			}
		}

		private static object __STUB__Any(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'any' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((PromiseConstructor)thisObj).Any(Undefined.Value);
				default:
					return ((PromiseConstructor)thisObj).Any(args[0]);
			}
		}

		private static object __STUB__WithResolvers(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'withResolvers' is not generic.");
			return ((PromiseConstructor)thisObj).WithResolvers();
		}

		private static object __STUB__Try(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is PromiseConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'try' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((PromiseConstructor)thisObj).Try(Undefined.Value, new object[0]);
				case 1:
					return ((PromiseConstructor)thisObj).Try(args[0], new object[0]);
				default:
					return ((PromiseConstructor)thisObj).Try(args[0], TypeUtilities.SliceArray(args, 1));
			}
		}
	}

}
