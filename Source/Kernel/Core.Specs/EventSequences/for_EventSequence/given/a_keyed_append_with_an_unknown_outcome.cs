// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class a_keyed_append_with_an_unknown_outcome : an_event_sequence_with_idempotency_keys
{
    protected Func<EventPublication, EventPublication> _storedInSlot = own => own;

    void Establish()
    {
        _publications.TryGetPublications(Arg.Any<IEnumerable<string>>()).Returns(call => _log.TryGetPublications(call.Arg<IEnumerable<string>>()));
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>())
            .Returns(call => StoreAndLoseTheOutcome(call.Arg<IEnumerable<EventToAppendToStorage>>()));
    }

    async Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> StoreAndLoseTheOutcome(IEnumerable<EventToAppendToStorage> events)
    {
        await _log.AppendManyWithIdentities(events.Select(@event => @event with { Identity = _storedInSlot(@event.Identity!) }).ToArray());
        throw new SimulatedStorageError();
    }
}
