/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	internal partial class IteratorPrototype
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(15)
			{
				new PropertyNameAndValue("map", new ClrStubFunction(engine, "map", 1, __STUB__Map), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("filter", new ClrStubFunction(engine, "filter", 1, __STUB__Filter), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("take", new ClrStubFunction(engine, "take", 1, __STUB__Take), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("drop", new ClrStubFunction(engine, "drop", 1, __STUB__Drop), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("flatMap", new ClrStubFunction(engine, "flatMap", 1, __STUB__FlatMap), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("reduce", new ClrStubFunction(engine, "reduce", 1, __STUB__Reduce), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("toArray", new ClrStubFunction(engine, "toArray", 0, __STUB__ToArray), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("forEach", new ClrStubFunction(engine, "forEach", 1, __STUB__ForEach), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("some", new ClrStubFunction(engine, "some", 1, __STUB__Some), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("every", new ClrStubFunction(engine, "every", 1, __STUB__Every), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("find", new ClrStubFunction(engine, "find", 1, __STUB__Find), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __STUB__Map(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Map(engine, thisObj, Undefined.Value);
				default:
					return Map(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__Filter(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Filter(engine, thisObj, Undefined.Value);
				default:
					return Filter(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__Take(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Take(engine, thisObj, Undefined.Value);
				default:
					return Take(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__Drop(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Drop(engine, thisObj, Undefined.Value);
				default:
					return Drop(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__FlatMap(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return FlatMap(engine, thisObj, Undefined.Value);
				default:
					return FlatMap(engine, thisObj, args[0]);
			}
		}

		private static object __STUB__Reduce(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Reduce(thisObj, Undefined.Value, new object[0]);
				case 1:
					return Reduce(thisObj, args[0], new object[0]);
				default:
					return Reduce(thisObj, args[0], TypeUtilities.SliceArray(args, 1));
			}
		}

		private static object __STUB__ToArray(ScriptEngine engine, object thisObj, object[] args)
		{
			return ToArray(engine, thisObj);
		}

		private static object __STUB__ForEach(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					ForEach(thisObj, Undefined.Value); return Undefined.Value;
				default:
					ForEach(thisObj, args[0]); return Undefined.Value;
			}
		}

		private static object __STUB__Some(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Some(thisObj, Undefined.Value);
				default:
					return Some(thisObj, args[0]);
			}
		}

		private static object __STUB__Every(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Every(thisObj, Undefined.Value);
				default:
					return Every(thisObj, args[0]);
			}
		}

		private static object __STUB__Find(ScriptEngine engine, object thisObj, object[] args)
		{
			switch (args.Length)
			{
				case 0:
					return Find(thisObj, Undefined.Value);
				default:
					return Find(thisObj, args[0]);
			}
		}
	}

}
