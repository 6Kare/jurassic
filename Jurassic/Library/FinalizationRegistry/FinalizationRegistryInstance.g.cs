/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class FinalizationRegistryInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(6)
			{
				new PropertyNameAndValue("register", new ClrStubFunction(engine, "register", 2, __STUB__Register), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("unregister", new ClrStubFunction(engine, "unregister", 1, __STUB__Unregister), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Register(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is FinalizationRegistryInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'register' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((FinalizationRegistryInstance)thisObj).Register(Undefined.Value, Undefined.Value, Undefined.Value);
				case 1:
					return ((FinalizationRegistryInstance)thisObj).Register(args[0], Undefined.Value, Undefined.Value);
				case 2:
					return ((FinalizationRegistryInstance)thisObj).Register(args[0], args[1], Undefined.Value);
				default:
					return ((FinalizationRegistryInstance)thisObj).Register(args[0], args[1], args[2]);
			}
		}

		private static object __STUB__Unregister(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is FinalizationRegistryInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'unregister' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((FinalizationRegistryInstance)thisObj).Unregister(Undefined.Value);
				default:
					return ((FinalizationRegistryInstance)thisObj).Unregister(args[0]);
			}
		}
	}

}
