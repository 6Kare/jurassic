/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class TypedArrayConstructor
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(6)
			{
				new PropertyNameAndValue("from", new ClrStubFunction(engine, "from", 1, __STUB__From), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("of", new ClrStubFunction(engine, "of", 0, __STUB__Of), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Call(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is TypedArrayConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'Call' is not generic.");
			return ((TypedArrayConstructor)thisObj).Call();
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ((TypedArrayConstructor)thisObj).Construct(newTarget, Undefined.Value, Undefined.Value, Undefined.Value);
				case 1:
					return ((TypedArrayConstructor)thisObj).Construct(newTarget, args[0], Undefined.Value, Undefined.Value);
				case 2:
					return ((TypedArrayConstructor)thisObj).Construct(newTarget, args[0], args[1], Undefined.Value);
				default:
					return ((TypedArrayConstructor)thisObj).Construct(newTarget, args[0], args[1], args[2]);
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

		private static object __STUB__Of(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Of(thisObj, new object[0]);
				default:
					return Of(thisObj, args);
			}
		}
	}

}
