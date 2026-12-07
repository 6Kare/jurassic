/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class RegExpConstructor
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(5)
			{
				new PropertyNameAndValue("escape", new ClrStubFunction(engine, "escape", 1, __STUB__Escape), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__CallImpl(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is RegExpConstructor))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'CallImpl' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((RegExpConstructor)thisObj).CallImpl(Undefined.Value, Undefined.Value);
				case 1:
					return ((RegExpConstructor)thisObj).CallImpl(args[0], Undefined.Value);
				default:
					return ((RegExpConstructor)thisObj).CallImpl(args[0], args[1]);
			}
		}

		private static ObjectInstance __STUB__Construct(ScriptEngine engine, FunctionInstance thisObj, FunctionInstance newTarget, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return ((RegExpConstructor)thisObj).Construct(newTarget, Undefined.Value, Undefined.Value);
				case 1:
					return ((RegExpConstructor)thisObj).Construct(newTarget, args[0], Undefined.Value);
				default:
					return ((RegExpConstructor)thisObj).Construct(newTarget, args[0], args[1]);
			}
		}

		private static object __STUB__Escape(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Escape(Undefined.Value);
				default:
					return Escape(args[0]);
			}
		}
	}

}
