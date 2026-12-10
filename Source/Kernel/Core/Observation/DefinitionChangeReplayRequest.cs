// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the request to replay an observer for a definition change, together with the subscription the caller expects.
/// </summary>
/// <param name="ChangeId">The identity of the definition change the replay is for.</param>
/// <param name="EventTypeIds">The ids of the event types the observer is expected to be subscribed with.</param>
/// <param name="SubscribesToAllEvents">Whether the observer is expected to subscribe to all events.</param>
/// <param name="GenerationDelivery">The <see cref="EventGenerationDelivery"/> the observer is expected to be subscribed with.</param>
/// <param name="IsReplayable">Whether the observer is expected to be subscribed as replayable.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.DefinitionChangeReplayRequest")]
public record DefinitionChangeReplayRequest(
    [Id(0)] string ChangeId,
    [Id(1)] IEnumerable<EventTypeId> EventTypeIds,
    [Id(2)] bool SubscribesToAllEvents,
    [Id(3)] EventGenerationDelivery GenerationDelivery,
    [Id(4)] bool IsReplayable = true);
