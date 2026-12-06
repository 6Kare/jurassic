/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class RegExpInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(13)
			{
				new PropertyNameAndValue("compile", new ClrStubFunction(engine, "compile", 2, __STUB__Compile), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("test", new ClrStubFunction(engine, "test", 1, __STUB__Test), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("exec", new ClrStubFunction(engine, "exec", 1, __STUB__Exec), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue(Symbol.Match, new ClrStubFunction(engine, "[Symbol.match]", 1, __STUB__Match), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue(Symbol.MatchAll, new ClrStubFunction(engine, "[Symbol.matchAll]", 1, __STUB__MatchAll), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue(Symbol.Replace, new ClrStubFunction(engine, "[Symbol.replace]", 2, __STUB__Replace), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue(Symbol.Search, new ClrStubFunction(engine, "[Symbol.search]", 1, __STUB__Search), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue(Symbol.Split, new ClrStubFunction(engine, "[Symbol.split]", 2, __STUB__Split), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("toString", new ClrStubFunction(engine, "toString", 0, __STUB__ToString), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Compile(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is RegExpInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'compile' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((RegExpInstance)thisObj).Compile(Undefined.Value, Undefined.Value);
				case 1:
					return ((RegExpInstance)thisObj).Compile(args[0], Undefined.Value);
				default:
					return ((RegExpInstance)thisObj).Compile(args[0], args[1]);
			}
		}

		private static object __STUB__Test(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Test(engine, thisObj, Undefined.Value);
				default:
					return Test(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__Exec(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is RegExpInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'exec' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((RegExpInstance)thisObj).Exec("undefined");
				default:
					return ((RegExpInstance)thisObj).Exec(TypeConverter.ToString(args[0]));
			}
		}

		private static object __STUB__Match(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Match(engine, thisObj, Undefined.Value);
				default:
					return Match(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__MatchAll(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return MatchAll(engine, thisObj, Undefined.Value);
				default:
					return MatchAll(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__Replace(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Replace(engine, thisObj, Undefined.Value, Undefined.Value);
				case 1:
					return Replace(engine, thisObj, args[0], Undefined.Value);
				default:
					return Replace(engine, thisObj, args[0], args[1]);
			}
		}

		private static object __STUB__Search(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Search(engine, thisObj, Undefined.Value);
				default:
					return Search(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__Split(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Split(engine, thisObj, Undefined.Value, Undefined.Value);
				case 1:
					return Split(engine, thisObj, args[0], Undefined.Value);
				default:
					return Split(engine, thisObj, args[0], args[1]);
			}
		}

		private static object __STUB__ToString(ScriptEngine engine, object thisObj, object[] args)
		{
			if (thisObj == null || thisObj == Undefined.Value || thisObj == Null.Value)
				throw new JavaScriptException(ErrorType.TypeError, "Cannot convert undefined or null to object.");
			return ToString(TypeConverter.ToObject(engine, thisObj));
		}
	}

}
