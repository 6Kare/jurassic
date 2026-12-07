/*
 * This file is auto-generated, do not modify directly.
 */

using System.Collections.Generic;
using Jurassic;

namespace Jurassic.Library
{

	public partial class ArrayBufferInstance
	{
		private static List<PropertyNameAndValue> GetDeclarativeProperties(ScriptEngine engine)
		{
			return new List<PropertyNameAndValue>(8)
			{
				new PropertyNameAndValue("byteLength", new PropertyDescriptor(new ClrStubFunction(engine, "get byteLength", 0, __GETTER__ByteLength), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("maxByteLength", new PropertyDescriptor(new ClrStubFunction(engine, "get maxByteLength", 0, __GETTER__MaxByteLength), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("resizable", new PropertyDescriptor(new ClrStubFunction(engine, "get resizable", 0, __GETTER__Resizable), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("detached", new PropertyDescriptor(new ClrStubFunction(engine, "get detached", 0, __GETTER__Detached), null, PropertyAttributes.Configurable)),
				new PropertyNameAndValue("slice", new ClrStubFunction(engine, "slice", 2, __STUB__Slice), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("resize", new ClrStubFunction(engine, "resize", 1, __STUB__Resize), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("transfer", new ClrStubFunction(engine, "transfer", 0, __STUB__Transfer), PropertyAttributes.NonEnumerable),
				new PropertyNameAndValue("transferToFixedLength", new ClrStubFunction(engine, "transferToFixedLength", 0, __STUB__TransferToFixedLength), PropertyAttributes.NonEnumerable),
			};
		}

		private static object __GETTER__ByteLength(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get byteLength' is not generic.");
			return ((ArrayBufferInstance)thisObj).ByteLength;
		}

		private static object __GETTER__MaxByteLength(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get maxByteLength' is not generic.");
			return ((ArrayBufferInstance)thisObj).MaxByteLength;
		}

		private static object __GETTER__Resizable(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get resizable' is not generic.");
			return ((ArrayBufferInstance)thisObj).Resizable;
		}

		private static object __GETTER__Detached(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'get detached' is not generic.");
			return ((ArrayBufferInstance)thisObj).Detached;
		}

		private static object __STUB__Slice(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'slice' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((ArrayBufferInstance)thisObj).Slice(Undefined.Value, Undefined.Value);
				case 1:
					return ((ArrayBufferInstance)thisObj).Slice(args[0], Undefined.Value);
				default:
					return ((ArrayBufferInstance)thisObj).Slice(args[0], args[1]);
			}
		}

		private static object __STUB__Resize(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'resize' is not generic.");
			switch (args.Length)
			{
				case 0:
					((ArrayBufferInstance)thisObj).Resize(Undefined.Value); return Undefined.Value;
				default:
					((ArrayBufferInstance)thisObj).Resize(args[0]); return Undefined.Value;
			}
		}

		private static object __STUB__Transfer(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'transfer' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((ArrayBufferInstance)thisObj).Transfer(Undefined.Value);
				default:
					return ((ArrayBufferInstance)thisObj).Transfer(args[0]);
			}
		}

		private static object __STUB__TransferToFixedLength(ScriptEngine engine, object thisObj, object[] args)
		{
			thisObj = TypeConverter.ToObject(engine, thisObj);
			if (!(thisObj is ArrayBufferInstance))
				throw new JavaScriptException(ErrorType.TypeError, "The method 'transferToFixedLength' is not generic.");
			switch (args.Length)
			{
				case 0:
					return ((ArrayBufferInstance)thisObj).TransferToFixedLength(Undefined.Value);
				default:
					return ((ArrayBufferInstance)thisObj).TransferToFixedLength(args[0]);
			}
		}
	}

}
