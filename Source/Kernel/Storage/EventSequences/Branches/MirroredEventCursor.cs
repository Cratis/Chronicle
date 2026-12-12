// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Represents an <see cref="IEventCursor"/> over production's event log that yields every event as a copy.
/// </summary>
/// <param name="inner">The cursor over production's event log.</param>
public sealed class MirroredEventCursor(IEventCursor inner) : IEventCursor
{
    /// <inheritdoc/>
    public IEnumerable<AppendedEvent> Current { get; private set; } = [];

    /// <inheritdoc/>
    public async Task<bool> MoveNext()
    {
        if (!await inner.MoveNext())
        {
            Current = [];
            return false;
        }

        Current = inner.Current.Select(MirroredEventSequenceStorage.AsCopy).ToArray();
        return true;
    }

    /// <inheritdoc/>
    public void Dispose() => inner.Dispose();
}
