using System;

namespace Jurassic.Library
{

    /// <summary>
    /// Represents a property name. Used to speed up access to object properties and global variables.
    /// </summary>
    public sealed class PropertyReference
    {
        private readonly string propertyName;

        /// <summary>
        /// Creates a new PropertyName instance.
        /// </summary>
        /// <param name="propertyName"> The name of the property to be accessed. </param>
        public PropertyReference(string propertyName)
        {
            if (propertyName == null)
                throw new ArgumentNullException(nameof(propertyName));
            this.propertyName = propertyName;
        }

        /// <summary>
        /// The property name.
        /// </summary>
        public string Name
        {
            get { return propertyName; }
        }

        /// <summary>
        /// Where the property was found for objects of one schema: an immutable entry.  The
        /// entries of a reference are replaced as a whole with a single reference write, so a
        /// reference shared by several threads (the generated code of a script that runs in
        /// several engines at once) never sees a half-updated cache.  An entry refers to schemas
        /// only, never to objects: schemas are shared by all engines, so an entry applies to the
        /// objects of every engine, and does not keep an engine alive.
        /// </summary>
        internal sealed class CacheEntry
        {
            private CacheEntry(HiddenClassSchema schema, int index, bool isAccessor, bool isWritableOwnData, HiddenClassSchema newSchema,
                int depth, HiddenClassSchema prototype1Schema, HiddenClassSchema prototype2Schema)
            {
                this.Schema = schema;
                this.Index = index;
                this.IsAccessor = isAccessor;
                this.IsWritableOwnData = isWritableOwnData;
                this.NewSchema = newSchema;
                this.Depth = depth;
                this.Prototype1Schema = prototype1Schema;
                this.Prototype2Schema = prototype2Schema;
            }

            /// <summary>
            /// A property of the object itself.
            /// </summary>
            public static CacheEntry Own(HiddenClassSchema schema, int index, bool isAccessor, bool isWritable)
            {
                return new CacheEntry(schema, index, isAccessor, isWritable && !isAccessor, null, 0, null, null);
            }

            /// <summary>
            /// A property of the prototype (if <paramref name="prototype2Schema"/> is <c>null</c>)
            /// or of the prototype of the prototype, given their schemas.
            /// </summary>
            public static CacheEntry Inherited(HiddenClassSchema schema, int index, bool isAccessor,
                HiddenClassSchema prototype1Schema, HiddenClassSchema prototype2Schema)
            {
                return new CacheEntry(schema, index, isAccessor, false, null,
                    prototype2Schema != null ? 2 : 1, prototype1Schema, prototype2Schema);
            }

            /// <summary>
            /// The creation of a property by an assignment: an object of the schema becomes an
            /// object of <paramref name="newSchema"/>, with the value at <paramref name="index"/>.
            /// Valid for an object whose prototype chain has the given schemas: the prototype, and
            /// the prototype of the prototype which must be the last one (<c>null</c> if there is
            /// no such object).
            /// </summary>
            public static CacheEntry Add(HiddenClassSchema schema, HiddenClassSchema newSchema, int index,
                HiddenClassSchema prototype1Schema, HiddenClassSchema prototype2Schema)
            {
                return new CacheEntry(schema, index, false, false, newSchema, 0, prototype1Schema, prototype2Schema);
            }

            /// <summary> The schema of the object the property is read from or written to. </summary>
            public readonly HiddenClassSchema Schema;

            /// <summary> The index of the value, in the object that holds the property. </summary>
            public readonly int Index;

            /// <summary> <c>true</c> if the value is a <see cref="PropertyAccessorValue"/>. </summary>
            public readonly bool IsAccessor;

            /// <summary> <c>true</c> if the entry is a writable data property of the object
            /// itself (a write can use it). </summary>
            public readonly bool IsWritableOwnData;

            /// <summary> For the creation of a property: the schema of the object after it;
            /// <c>null</c> otherwise. </summary>
            public readonly HiddenClassSchema NewSchema;

            /// <summary> For an inherited property: 1 if the prototype has it, 2 if the
            /// prototype of the prototype has it; 0 otherwise. </summary>
            public readonly int Depth;

            /// <summary> The schema of the prototype (or <c>null</c>). </summary>
            public readonly HiddenClassSchema Prototype1Schema;

            /// <summary> The schema of the prototype of the prototype (or <c>null</c>). </summary>
            public readonly HiddenClassSchema Prototype2Schema;

            /// <summary>
            /// Indicates whether this entry and the given one are for the same objects (the same
            /// schema and prototype schemas, and the same kind of access).
            /// </summary>
            public bool IsForSameObjects(CacheEntry other)
            {
                return this.Schema == other.Schema && this.Prototype1Schema == other.Prototype1Schema &&
                    this.Prototype2Schema == other.Prototype2Schema && (this.NewSchema == null) == (other.NewSchema == null);
            }
        }

        // The most entries kept: a site that sees objects of more schemas than this replaces
        // its oldest entry.
        private const int MaxEntries = 4;

        // The entries, most recent first (or null).  Read once into a local.
        private CacheEntry[] entries;

        /// <summary>
        /// The cache entries, most recent first, or <c>null</c>.  The array must not be
        /// modified.
        /// </summary>
        internal CacheEntry[] Entries
        {
            get { return this.entries; }
        }

        /// <summary>
        /// Adds an entry to the cache, replacing the entry for the same objects if there is one,
        /// and the oldest entry if there are too many.
        /// </summary>
        /// <param name="entry"> The new entry. </param>
        internal void AddEntry(CacheEntry entry)
        {
            var current = this.entries;
            if (current == null)
            {
                this.entries = new[] { entry };
                return;
            }
            int kept = 0;
            foreach (var existing in current)
                if (!existing.IsForSameObjects(entry))
                    kept++;
            var result = new CacheEntry[Math.Min(kept, MaxEntries - 1) + 1];
            result[0] = entry;
            int count = 1;
            foreach (var existing in current)
            {
                if (count == result.Length)
                    break;
                if (!existing.IsForSameObjects(entry))
                    result[count++] = existing;
            }
            this.entries = result;
        }

        /// <summary>
        /// Caches the location of a property of the object itself, unless it is cached already.
        /// </summary>
        /// <param name="schema"> The schema of the object. </param>
        /// <param name="index"> The index of the property value. </param>
        /// <param name="isAccessor"> <c>true</c> if the value is a getter and setter. </param>
        /// <param name="isWritable"> <c>true</c> if the property is writable. </param>
        internal void CacheOwnProperty(HiddenClassSchema schema, int index, bool isAccessor, bool isWritable)
        {
            var current = this.entries;
            if (current != null && current[0].Schema == schema && current[0].Depth == 0 && current[0].NewSchema == null &&
                current[0].Index == index && current[0].IsAccessor == isAccessor && current[0].IsWritableOwnData == (isWritable && !isAccessor))
                return;
            AddEntry(CacheEntry.Own(schema, index, isAccessor, isWritable));
        }

        /// <summary>
        /// Returns a string that represents the current object.
        /// </summary>
        /// <returns> A string that represents the current object. </returns>
        public override string ToString()
        {
            return Name;
        }
    }

}
