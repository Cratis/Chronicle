// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.ObjectModel;

namespace Cratis.Chronicle.Schemas;

public partial class JsonSchema
{
    /// <summary>
    /// Holds the mutable property entries separately from the source JSON and caches read-only snapshots.
    /// </summary>
    /// <param name="entries">The entries loaded from the source JSON.</param>
    sealed class PropertyEntries(Dictionary<string, JsonSchemaProperty> entries) : IDictionary<string, JsonSchemaProperty>
    {
        readonly Lock _gate = new();
        volatile IReadOnlyDictionary<string, JsonSchemaProperty>? _snapshot;

        public IReadOnlyDictionary<string, JsonSchemaProperty> Snapshot
        {
            get
            {
                if (_snapshot is { } snapshot)
                {
                    return snapshot;
                }

                lock (_gate)
                {
                    return _snapshot ??= new ReadOnlyDictionary<string, JsonSchemaProperty>(new Dictionary<string, JsonSchemaProperty>(entries, StringComparer.Ordinal));
                }
            }
        }

        public ICollection<string> Keys => entries.Keys;

        public ICollection<JsonSchemaProperty> Values => entries.Values;

        public int Count => entries.Count;

        public bool IsReadOnly => false;

        public JsonSchemaProperty this[string key]
        {
            get
            {
                return entries[key];
            }
            set
            {
                lock (_gate)
                {
                    entries[key] = value;
                    _snapshot = null;
                }
            }
        }

        public void Add(string key, JsonSchemaProperty value)
        {
            lock (_gate)
            {
                entries.Add(key, value);
                _snapshot = null;
            }
        }

        public void Add(KeyValuePair<string, JsonSchemaProperty> item) => Add(item.Key, item.Value);

        public bool Remove(string key)
        {
            lock (_gate)
            {
                if (!entries.Remove(key))
                {
                    return false;
                }

                _snapshot = null;
                return true;
            }
        }

        public bool Remove(KeyValuePair<string, JsonSchemaProperty> item)
        {
            lock (_gate)
            {
                if (!((ICollection<KeyValuePair<string, JsonSchemaProperty>>)entries).Remove(item))
                {
                    return false;
                }

                _snapshot = null;
                return true;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                entries.Clear();
                _snapshot = null;
            }
        }

        public bool ContainsKey(string key) => entries.ContainsKey(key);

        public bool Contains(KeyValuePair<string, JsonSchemaProperty> item) => ((ICollection<KeyValuePair<string, JsonSchemaProperty>>)entries).Contains(item);

        public bool TryGetValue(string key, out JsonSchemaProperty value) => entries.TryGetValue(key, out value!);

        public void CopyTo(KeyValuePair<string, JsonSchemaProperty>[] array, int arrayIndex) => ((ICollection<KeyValuePair<string, JsonSchemaProperty>>)entries).CopyTo(array, arrayIndex);

        public IEnumerator<KeyValuePair<string, JsonSchemaProperty>> GetEnumerator() => entries.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
