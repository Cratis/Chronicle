// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks;

/// <content>
/// The position of the last event an instance has handled.
/// </content>
public partial class InMemorySink
{
    /// <inheritdoc/>
    public Task<LastHandledPosition> GetLastHandledPosition(Key key)
    {
        var keyValue = GetKeyValue(key);
        lock (_collectionLock)
        {
            if (!_collection.ContainsKey(keyValue)) return Task.FromResult(LastHandledPosition.NoRow);

            return Task.FromResult(_lastHandledEventSequenceNumbers.TryGetValue(keyValue, out var position)
                ? LastHandledPosition.At(position)
                : LastHandledPosition.Unknown);
        }
    }
}
