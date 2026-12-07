namespace Jurassic.Library
{
    /// <summary>
    /// The iterator returned by Iterator.prototype.map, filter, take, drop and flatMap (an
    /// Iterator Helper object).  It works like a generator: it cannot be resumed while it is
    /// running, and return() closes the underlying iterator.
    /// </summary>
    internal partial class IteratorHelper : ObjectInstance
    {
        /// <summary>
        /// The iterator helper method that created the helper.
        /// </summary>
        internal enum Kind
        {
            Map,
            Filter,
            Take,
            Drop,
            FlatMap,
        }

        private enum State
        {
            SuspendedStart,
            SuspendedYield,
            Running,
            Completed,
        }

        private readonly IteratorRecord iterated;
        private readonly Kind kind;
        private readonly FunctionInstance function;
        private double remaining;
        private double counter;
        private IteratorRecord inner;
        private State state;


        //     INITIALIZATION
        //_________________________________________________________________________________________

        /// <summary>
        /// Creates a new iterator helper.
        /// </summary>
        /// <param name="prototype"> The next object in the prototype chain. </param>
        /// <param name="iterated"> The underlying iterator. </param>
        /// <param name="kind"> The iterator helper method. </param>
        /// <param name="function"> The mapper or predicate, for map, filter and flatMap. </param>
        /// <param name="limit"> The limit, for take and drop. </param>
        internal IteratorHelper(ObjectInstance prototype, IteratorRecord iterated, Kind kind, FunctionInstance function, double limit)
            : base(prototype)
        {
            this.iterated = iterated;
            this.kind = kind;
            this.function = function;
            this.remaining = limit;
        }

        /// <summary>
        /// Creates the %IteratorHelperPrototype% object.
        /// </summary>
        /// <param name="engine"> The script environment. </param>
        internal static ObjectInstance CreatePrototype(ScriptEngine engine)
        {
            var result = ObjectInstance.CreateRawObject(engine.BaseIteratorPrototype);
            var properties = GetDeclarativeProperties(engine);
            properties.Add(new PropertyNameAndValue(Symbol.ToStringTag, "Iterator Helper", PropertyAttributes.Configurable));
            result.InitializeProperties(properties);
            return result;
        }



        //     JAVASCRIPT FUNCTIONS
        //_________________________________________________________________________________________

        /// <summary>
        /// Returns the next value.
        /// </summary>
        /// <returns> An iterator result object. </returns>
        [JSInternalFunction(Name = "next")]
        public ObjectInstance Next()
        {
            if (this.state == State.Running)
                throw new JavaScriptException(ErrorType.TypeError, "The iterator helper is already running.");
            if (this.state == State.Completed)
                return IteratorPrototype.CreateIterResult(Engine, Undefined.Value, true);
            this.state = State.Running;
            bool hasValue;
            object value;
            try
            {
                hasValue = Step(out value);
            }
            catch
            {
                this.state = State.Completed;
                this.inner = null;
                throw;
            }
            this.state = hasValue ? State.SuspendedYield : State.Completed;
            return IteratorPrototype.CreateIterResult(Engine, hasValue ? value : Undefined.Value, !hasValue);
        }

        /// <summary>
        /// Stops the iteration and closes the underlying iterator.
        /// </summary>
        /// <returns> A completed iterator result object. </returns>
        [JSInternalFunction(Name = "return")]
        public ObjectInstance Return()
        {
            if (this.state == State.Running)
                throw new JavaScriptException(ErrorType.TypeError, "The iterator helper is already running.");
            if (this.state == State.SuspendedStart)
            {
                this.state = State.Completed;
                this.iterated.Close();
            }
            else if (this.state == State.SuspendedYield)
            {
                this.state = State.Running;
                try
                {
                    if (this.inner != null)
                    {
                        try
                        {
                            this.inner.Close();
                        }
                        catch (JavaScriptException)
                        {
                            this.iterated.CloseOnThrow();
                            throw;
                        }
                    }
                    this.iterated.Close();
                }
                finally
                {
                    this.state = State.Completed;
                    this.inner = null;
                }
            }
            return IteratorPrototype.CreateIterResult(Engine, Undefined.Value, true);
        }



        //     HELPER METHODS
        //_________________________________________________________________________________________

        /// <summary>
        /// Computes the next value.
        /// </summary>
        /// <param name="value"> The next value. </param>
        /// <returns> <c>false</c> if the iteration is done. </returns>
        private bool Step(out object value)
        {
            value = null;
            switch (this.kind)
            {
                case Kind.Map:
                    if (!this.iterated.MoveNext())
                        return false;
                    value = CallOrClose(this.iterated.Current, this.counter);
                    this.counter++;
                    return true;

                case Kind.Filter:
                    while (this.iterated.MoveNext())
                    {
                        var candidate = this.iterated.Current;
                        bool selected = TypeConverter.ToBoolean(CallOrClose(candidate, this.counter));
                        this.counter++;
                        if (selected)
                        {
                            value = candidate;
                            return true;
                        }
                    }
                    return false;

                case Kind.Take:
                    if (this.remaining == 0)
                    {
                        this.iterated.Close();
                        return false;
                    }
                    if (!double.IsPositiveInfinity(this.remaining))
                        this.remaining--;
                    if (!this.iterated.MoveNext())
                        return false;
                    value = this.iterated.Current;
                    return true;

                case Kind.Drop:
                    while (this.remaining > 0)
                    {
                        if (!double.IsPositiveInfinity(this.remaining))
                            this.remaining--;
                        if (!this.iterated.MoveNext())
                            return false;
                    }
                    if (!this.iterated.MoveNext())
                        return false;
                    value = this.iterated.Current;
                    return true;

                case Kind.FlatMap:
                    while (true)
                    {
                        if (this.inner != null)
                        {
                            bool hasInnerValue;
                            try
                            {
                                hasInnerValue = this.inner.MoveNext();
                            }
                            catch (JavaScriptException)
                            {
                                this.iterated.CloseOnThrow();
                                throw;
                            }
                            if (hasInnerValue)
                            {
                                value = this.inner.Current;
                                return true;
                            }
                            this.inner = null;
                        }
                        if (!this.iterated.MoveNext())
                            return false;
                        var mapped = CallOrClose(this.iterated.Current, this.counter);
                        try
                        {
                            this.inner = IteratorPrototype.GetIteratorFlattenable(Engine, mapped, allowStrings: false);
                        }
                        catch (JavaScriptException)
                        {
                            this.iterated.CloseOnThrow();
                            throw;
                        }
                        this.counter++;
                    }

                default:
                    return false;
            }
        }

        /// <summary>
        /// Calls the mapper or predicate; if it throws, closes the underlying iterator.
        /// </summary>
        private object CallOrClose(object value, double counter)
        {
            try
            {
                return this.function.Call(Undefined.Value, value, counter);
            }
            catch (JavaScriptException)
            {
                this.iterated.CloseOnThrow();
                throw;
            }
        }
    }
}
