/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class ArrayConstructor
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(8)
			{
				new PropertyNameAndValue("isArray", new ClrStubFunction(engine, "isArray", 1, __STUB__IsArray), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("of", new ClrStubFunction(engine, "of", 0, __STUB__Of), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("from", new ClrStubFunction(engine, "from", 1, __STUB__From), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("fromAsync", new ClrStubFunction(engine, "fromAsync", 1, __STUB__FromAsync), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Call(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'Call' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((ArrayConstructor)thisObj).Call(new object[0]);
				default:
					return ((ArrayConstructor)thisObj).Call(args);
			}
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ((ArrayConstructor)thisObj).Construct(newTarget, new object[0]);
				default:
					return ((ArrayConstructor)thisObj).Construct(newTarget, args);
			}
		}

		private static object __STUB__IsArray(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return IsArray(Undefined.Value);
				default:
					return IsArray(args[0]);
			}
		}

		private static object __STUB__Of(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Of(engine, thisObj, new object[0]);
				default:
					return Of(engine, thisObj, args);
			}
		}

		private static object __STUB__From(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return From(engine, thisObj, Undefined.Value, Undefined.Value, Undefined.Value);
				case 1:
					return From(engine, thisObj, args[0], Undefined.Value, Undefined.Value);
				case 2:
					return From(engine, thisObj, args[0], args[1], Undefined.Value);
				default:
					return From(engine, thisObj, args[0], args[1], args[2]);
			}
		}

		private static object __STUB__FromAsync(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return FromAsync(engine, thisObj, Undefined.Value, Undefined.Value, Undefined.Value);
				case 1:
					return FromAsync(engine, thisObj, args[0], Undefined.Value, Undefined.Value);
				case 2:
					return FromAsync(engine, thisObj, args[0], args[1], Undefined.Value);
				default:
					return FromAsync(engine, thisObj, args[0], args[1], args[2]);
			}
		}
	}

}
