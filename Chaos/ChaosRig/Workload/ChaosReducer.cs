// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Counts and sums contributions through the active reducer pipeline.
/// </summary>
[Reducer(Identifier)]
public sealed class ChaosReducer : IReducerFor<ChaosReductionModel>
{
    /// <summary>
    /// The stable observer identity shared with the drain oracle.
    /// </summary>
    public const string Identifier = "chronicle-chaos-reducer";

    /// <summary>
    /// Applies one contribution.
    /// </summary>
    /// <param name="event">The contribution.</param>
    /// <param name="current">Previous materialized state.</param>
    /// <param name="context">The delivery's position in the event log.</param>
    /// <returns>The updated state.</returns>
    public ChaosReductionModel Reduce(ChaosEvent @event, ChaosReductionModel? current, EventContext context)
    {
        var position = context.SequenceNumber.Value;
        var handled = current?.HandledSequences ?? [];
        if (current is not null && handled.Contains(position)) return current;
        return new(handled.Count + 1, (current?.Sum ?? 0) + @event.Payload, [..handled, position]);
    }
}
