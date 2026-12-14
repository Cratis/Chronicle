// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents the command for cancelling a scheduled append that is still pending.
/// </summary>
/// <param name="EventStore">The event store the sequence belongs to.</param>
/// <param name="Namespace">The namespace within the event store.</param>
/// <param name="EventSequenceId">The event sequence the append was scheduled for.</param>
/// <param name="Key">The key of the schedule.</param>
/// <remarks>
/// A cancel and the delivery cannot both win: whichever commits first decides. A schedule that is already being delivered,
/// or was delivered, is not cancelled, and the result says so.
/// </remarks>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.EventSequences)]
public record CancelScheduledAppend(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    Concepts.EventSequences.EventSequenceId EventSequenceId,
    string Key)
{
    /// <summary>
    /// Handles the command by cancelling the schedule.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> holding the schedules.</param>
    /// <returns>The <see cref="CancelScheduledAppendResult"/> describing the outcome.</returns>
    public Task<CancelScheduledAppendResult> Handle(IGrainFactory grainFactory) =>
        ScheduledAppendsKey.Resolve(grainFactory, EventStore, Namespace).Cancel(EventSequenceId.Value, Key);
}
