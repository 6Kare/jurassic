using System.Runtime.CompilerServices;
using Jurassic.Library;

namespace Jurassic.Compiler
{
    /// <summary>
    /// The information about a function call site that does not change at runtime: where the
    /// call is (for the stack trace) and the error message if the callee is not a function.
    /// Generated code makes a call with a single helper call, which keeps the generated IL (and
    /// the time the JIT spends on it) small.
    /// </summary>
    internal sealed class FunctionCallSite
    {
        private readonly string path;
        private readonly string function;
        private readonly int line;
        private readonly string notAFunctionMessage;

        /// <summary>
        /// Creates a new FunctionCallSite instance.
        /// </summary>
        /// <param name="path"> The path of the source file.  Can be <c>null</c>. </param>
        /// <param name="function"> The name of the function containing the call.  Can be
        /// <c>null</c>. </param>
        /// <param name="line"> The line number of the call. </param>
        /// <param name="notAFunctionMessage"> The message of the TypeError thrown if the callee
        /// is not a function. </param>
        public FunctionCallSite(string path, string function, int line, string notAFunctionMessage)
        {
            this.path = path;
            this.function = function;
            this.line = line;
            this.notAFunctionMessage = notAFunctionMessage;
        }

        /// <summary>
        /// Calls a function (see <see cref="FunctionInstance.CallWithStackTrace"/>), or throws a
        /// TypeError if the value is not a function.  Not inlined: it is called from generated
        /// code, which is compiled by the JIT once for each script.
        /// </summary>
        /// <param name="function"> The value to call. </param>
        /// <param name="thisValue"> The value of the "this" keyword. </param>
        /// <param name="argumentValues"> The argument values. </param>
        /// <param name="site"> The call site. </param>
        /// <returns> The value that was returned from the function. </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static object Call(object function, object thisValue, object[] argumentValues, FunctionCallSite site)
        {
            if (function is FunctionInstance f)
            {
                // The same as CallWithStackTrace, without the extra stack frame.
                var engine = f.Engine;
                engine.PushStackFrame(site.path, site.function, site.line, ScriptEngine.CallType.MethodCall);
                try
                {
                    return f.CallLateBound(thisValue, argumentValues);
                }
                finally
                {
                    engine.PopStackFrame();
                }
            }
            throw new JavaScriptException(ErrorType.TypeError, site.notAFunctionMessage, site.line, site.path, site.function);
        }
    }
}
