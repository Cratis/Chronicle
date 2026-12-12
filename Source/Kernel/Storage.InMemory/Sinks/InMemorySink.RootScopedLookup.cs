// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.Sinks;

public partial class InMemorySink
{
    /// <inheritdoc/>
    public Task<Option<Key>> TryFindRootKeyByChildValueInRoot(PropertyPath childPropertyPath, object childValue, Key rootKey)
    {
        // A composite root is stored under its encoded key (see GetKeyValue), so it is looked up by that value.
        // Scalar roots keep the lenient comparison, which also matches a Guid named by its text.
        var rootKeyValue = rootKey.Value is ExpandoObject ? GetKeyValue(rootKey) : rootKey.Value;
        lock (_collectionLock)
        {
            var root = Collection.FirstOrDefault(entry => ValuesAreEqual(entry.Key, rootKeyValue));
            var found = root.Value is not null && TryFindValueInDocument(root.Value, childPropertyPath.Segments.ToArray(), 0, childValue);
            return Task.FromResult(found
                ? new Option<Key>(new Key(root.Key, ArrayIndexers.NoIndexers))
                : Option<Key>.None());
        }
    }
}
