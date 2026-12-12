// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Represents an <see cref="IEventCursor"/> reading the origin of a branch up to its fork point and then the branch itself,
/// as one sequence.
/// </summary>
/// <param name="origin">The <see cref="IEventCursor"/> over the origin, or null when nothing is read from the origin.</param>
/// <param name="forkPoint">The fork point; events of the origin after it are not read.</param>
/// <param name="branch">Opens the <see cref="IEventCursor"/> over the branch once the origin has been read.</param>
public sealed class ForkPointCursor(IEventCursor? origin, EventSequenceNumber forkPoint, Func<Task<IEventCursor>> branch) : IEventCursor
{
    IEventCursor? _origin = origin;
    IEventCursor? _branch;

    /// <inheritdoc/>
    public IEnumerable<AppendedEvent> Current { get; private set; } = [];

    /// <inheritdoc/>
    public async Task<bool> MoveNext()
    {
        while (_origin is not null)
        {
            if (!await _origin.MoveNext())
            {
                CloseOrigin();
                break;
            }

            var batch = _origin.Current.Where(IsUpToForkPoint).ToArray();
            if (batch.Length < _origin.Current.Count())
            {
                CloseOrigin();
            }

            if (batch.Length > 0)
            {
                Current = batch;
                return true;
            }
        }

        _branch ??= await branch();
        if (await _branch.MoveNext())
        {
            Current = _branch.Current;
            return true;
        }

        Current = [];
        return false;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _origin?.Dispose();
        _branch?.Dispose();
    }

    bool IsUpToForkPoint(AppendedEvent @event) =>
        forkPoint.IsActualValue && @event.Context.SequenceNumber.Value <= forkPoint.Value;

    void CloseOrigin()
    {
        _origin?.Dispose();
        _origin = null;
    }
}
