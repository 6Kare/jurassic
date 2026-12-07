/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class ObjectInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(14)
			{
				new PropertyNameAndValue("hasOwnProperty", new ClrStubFunction(engine, "hasOwnProperty", 1, __STUB__HasOwnProperty), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("isPrototypeOf", new ClrStubFunction(engine, "isPrototypeOf", 1, __STUB__IsPrototypeOf), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("propertyIsEnumerable", new ClrStubFunction(engine, "propertyIsEnumerable", 1, __STUB__PropertyIsEnumerable), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("toLocaleString", new ClrStubFunction(engine, "toLocaleString", 0, __STUB__ToLocaleString), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("valueOf", new ClrStubFunction(engine, "valueOf", 0, __STUB__ValueOf), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("toString", new ClrStubFunction(engine, "toString", 0, __STUB__ToStringJS), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("__defineGetter__", new ClrStubFunction(engine, "__defineGetter__", 2, __STUB__DefineGetter), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("__defineSetter__", new ClrStubFunction(engine, "__defineSetter__", 2, __STUB__DefineSetter), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("__lookupGetter__", new ClrStubFunction(engine, "__lookupGetter__", 1, __STUB__LookupGetter), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("__lookupSetter__", new ClrStubFunction(engine, "__lookupSetter__", 1, __STUB__LookupSetter), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__HasOwnProperty(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return HasOwnProperty(engine, thisObj, Undefined.Value);
				default:
					return HasOwnProperty(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__IsPrototypeOf(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return IsPrototypeOf(engine, thisObj, Undefined.Value);
				default:
					return IsPrototypeOf(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__PropertyIsEnumerable(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return PropertyIsEnumerable(engine, thisObj, Undefined.Value);
				default:
					return PropertyIsEnumerable(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__ToLocaleString(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ObjectInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'toLocaleString' is not generic.");
			return ((ObjectInstance)thisObj).ToLocaleString();
		}

		private static object __STUB__ValueOf(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ObjectInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'valueOf' is not generic.");
			return ((ObjectInstance)thisObj).ValueOf();
		}

		private static object __STUB__ToStringJS(ScriptEngine engine, object thisObj, object[] args)
		{
			return ToStringJS(engine, thisObj);
		}

		private static object __STUB__DefineGetter(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					DefineGetter(engine, thisObj, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					DefineGetter(engine, thisObj, args[0], Undefined.Value); return Undefined.Value;
				default:
					DefineGetter(engine, thisObj, args[0], args[1]); return Undefined.Value;
			}
		}

		private static object __STUB__DefineSetter(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					DefineSetter(engine, thisObj, Undefined.Value, Undefined.Value); return Undefined.Value;
				case 1:
					DefineSetter(engine, thisObj, args[0], Undefined.Value); return Undefined.Value;
				default:
					DefineSetter(engine, thisObj, args[0], args[1]); return Undefined.Value;
			}
		}

		private static object __STUB__LookupGetter(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return LookupGetter(engine, thisObj, Undefined.Value);
				default:
					return LookupGetter(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__LookupSetter(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return LookupSetter(engine, thisObj, Undefined.Value);
				default:
					return LookupSetter(engine, thisObj, args[0]);
			}
		}
	}

}
