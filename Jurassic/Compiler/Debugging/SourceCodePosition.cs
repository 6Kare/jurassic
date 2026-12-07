using System;

namespace Jurassic.Compiler
{
    /// <summary>
    /// Represents a line and column number in a source file.
    /// </summary>
    internal struct SourceCodePosition
    {
        /// <summary>
        /// Creates a new SourceCodePosition instance.
        /// </summary>
        /// <param name="line"> The line number. Must be greater than zero. </param>
        /// <param name="column"> The column number. Must be greater than zero. </param>
        public SourceCodePosition(int line, int column)
            : this()
        {
            if (line < 1)
                throw new ArgumentOutOfRangeException("line");
            if (column < 1)
                throw new ArgumentOutOfRangeException("column");

            this.Line = line;
            this.Column = column;
        }

        /// <summary>
        /// Creates a new SourceCodePosition instance.
        /// </summary>
        /// <param name="line"> The line number. Must be greater than zero. </param>
        /// <param name="column"> The column number. Must be greater than zero. </param>
        /// <param name="offset"> The offset in characters from the start of the source. </param>
        public SourceCodePosition(int line, int column, int offset)
            : this(line, column)
        {
            this.offsetPlusOne = offset + 1;
        }

        // The offset plus one, so that zero (the default) means the offset is unknown.
        private int offsetPlusOne;

        /// <summary>
        /// Gets the offset in characters from the start of the source, or <c>-1</c> if it is not
        /// known.
        /// </summary>
        public int Offset
        {
            get { return this.offsetPlusOne - 1; }
        }

        /// <summary>
        /// Gets the line number.
        /// </summary>
        public int Line
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the column number.
        /// </summary>
        public int Column
        {
            get;
            private set;
        }
    }
}
