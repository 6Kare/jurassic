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
				new PropertyNameAndValue("reject", new ClrStubFunction(engine, "reject", 1, __STUB__RejectJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("resolve", new ClrStubFunction(engine, "resolve", 1, __STUB__ResolveJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("race", new ClrStubFunction(engine, "race", 1, __STUB__RaceJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("all", new ClrStubFunction(engine, "all", 1, __STUB__AllJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("allSettled", new ClrStubFunction(engine, "allSettled", 1, __STUB__AllSettledJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("any", new ClrStubFunction(engine, "any", 1, __STUB__AnyJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("withResolvers", new ClrStubFunction(engine, "withResolvers", 0, __STUB__WithResolversJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("try", new ClrStubFunction(engine, "try", 1, __STUB__TryJS), PropertyAttributes.NonEnumerable),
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

		private static object __STUB__RejectJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return RejectJS(engine, thisObj, Undefined.Value);
				default:
					return RejectJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__ResolveJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ResolveJS(engine, thisObj, Undefined.Value);
				default:
					return ResolveJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__RaceJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return RaceJS(engine, thisObj, Undefined.Value);
				default:
					return RaceJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__AllJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return AllJS(engine, thisObj, Undefined.Value);
				default:
					return AllJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__AllSettledJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return AllSettledJS(engine, thisObj, Undefined.Value);
				default:
					return AllSettledJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__AnyJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return AnyJS(engine, thisObj, Undefined.Value);
				default:
					return AnyJS(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__WithResolversJS(ScriptEngine engine, object thisObj, object[] args)
		{
			return WithResolversJS(engine, thisObj);
		}

		private static object __STUB__TryJS(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return TryJS(engine, thisObj, Undefined.Value, new object[0]);
				case 1:
					return TryJS(engine, thisObj, args[0], new object[0]);
				default:
					return TryJS(engine, thisObj, args[0], TypeUtilities.SliceArray(args, 1));
			}
		}
	}

}
