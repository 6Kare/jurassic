using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Jurassic.Library
{
    /// <summary>
    /// A FinalizationRegistry object: calls a cleanup callback with a held value after a
    /// registered target has been garbage collected.
    /// </summary>
    /// <remarks>
    /// Each target has a hook object, attached to it with a ConditionalWeakTable, whose finalizer
    /// runs after the target has been collected.  The finalizer queues a cleanup job on the
    /// engine, which calls the callback when the post-execute steps (the job queue) next run.
    /// Exceptions thrown by the callback are ignored.
    /// </remarks>
    public partial class FinalizationRegistryInstance : ObjectInstance
    {
        private readonly FunctionInstance cleanupCallback;
        private readonly ConditionalWeakTable<object, TargetHook> hooks = new ConditionalWeakTable<object, TargetHook>();
        private readonly List<Cell> cells = new List<Cell>();

        /// <summary>
        /// A registration (a record of [[Cells]]).
        /// </summary>
        private sealed class Cell
        {
            public object HeldValue;
            public WeakReference<object> UnregisterToken;
            public bool Removed;
        }

        /// <summary>
        /// The registrations of one target.  The finalizer runs after the target is collected.
        /// </summary>
        private sealed class TargetHook
        {
            private readonly WeakReference<FinalizationRegistryInstance> registry;
            public readonly List<Cell> Cells = new List<Cell>();

            public TargetHook(FinalizationRegistryInstance registry)
            {
                this.registry = new WeakReference<FinalizationRegistryInstance>(registry);
            }

            ~TargetHook()
            {
                // Nothing to do if the registry itself has been collected.
                if (this.registry.TryGetTarget(out var registry))
                {
                    var cells = this.Cells;
                    registry.Engine.EnqueueFinalizationCleanup(() => registry.Cleanup(cells));
                }
            }
        }


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new FinalizationRegistry instance.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="cleanupCallback"> The function to call with the held value of each
        /// collected target. </param>
        internal FinalizationRegistryInstance(ObjectInstance prototype, FunctionInstance cleanupCallback)
            : base(prototype)
        {
            this.cleanupCallback = cleanupCallback;
        }

        /// <summary>
        /// Creates the FinalizationRegistry prototype object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        /// <param name="constructor"> A reference to the constructor that owns the prototype. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine, FinalizationRegistryConstructor constructor)
        {
            var result = engine.Object.Construct();
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue("constructor", constructor, PropertyAttributes.NonEnumerable));
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "FinalizationRegistry", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Registers a target: once it has been collected, the cleanup callback is called with the
        /// held value.
        /// </summary>
        /// <param name="target"> The object or non-registered symbol to watch. </param>
        /// <param name="heldValue"> The value to pass to the cleanup callback. </param>
        /// <param name="unregisterToken"> A value that can be passed to unregister(), or
        /// undefined. </param>
        /// <returns> Undefined. </returns>
        [JSInternalFunction(Name = "register", Length = 2)]
        public object Register(object target, object heldValue, object unregisterToken)
        {
            if (!TypeUtilities.CanBeHeldWeakly(target))
                throw new JavaScriptException(ErrorType.TypeError, "The target must be an object or a non-registered symbol.");
            if (TypeComparer.SameValue(target, heldValue))
                throw new JavaScriptException(ErrorType.TypeError, "The target and the held value must not be the same.");
            if (!TypeUtilities.CanBeHeldWeakly(unregisterToken))
            {
                if (unregisterToken != Undefined.Value)
                    throw new JavaScriptException(ErrorType.TypeError, "The unregister token must be an object, a non-registered symbol or undefined.");
                unregisterToken = null;
            }
            var cell = new Cell
            {
                HeldValue = heldValue,
                UnregisterToken = unregisterToken == null ? null : new WeakReference<object>(unregisterToken),
            };
            this.cells.Add(cell);
            this.hooks.GetValue(target, t => new TargetHook(this)).Cells.Add(cell);
            return Undefined.Value;
        }

        /// <summary>
        /// Removes the registrations that have the given unregister token.
        /// </summary>
        /// <param name="unregisterToken"> The unregister token. </param>
        /// <returns> <c>true</c> if any registration was removed. </returns>
        [JSInternalFunction(Name = "unregister")]
        public bool Unregister(object unregisterToken)
        {
            if (!TypeUtilities.CanBeHeldWeakly(unregisterToken))
                throw new JavaScriptException(ErrorType.TypeError, "The unregister token must be an object or a non-registered symbol.");
            bool removed = false;
            this.cells.RemoveAll(cell =>
            {
                if (cell.UnregisterToken != null && cell.UnregisterToken.TryGetTarget(out var token) && token == unregisterToken)
                {
                    cell.Removed = true;
                    removed = true;
                    return true;
                }
                return false;
            });
            return removed;
        }



        //     IMPLEMENTATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Calls the cleanup callback for the registrations of a collected target that have not
        /// been unregistered (CleanupFinalizationRegistry).
        /// </summary>
        private void Cleanup(List<Cell> collectedCells)
        {
            foreach (var cell in collectedCells)
            {
                if (cell.Removed)
                    continue;
                cell.Removed = true;
                this.cells.Remove(cell);
                try
                {
                    this.cleanupCallback.Call(Undefined.Value, cell.HeldValue);
                }
                catch (JavaScriptException)
                {
                    // There is no caller to report the error to.
                }
            }
        }
    }
}
