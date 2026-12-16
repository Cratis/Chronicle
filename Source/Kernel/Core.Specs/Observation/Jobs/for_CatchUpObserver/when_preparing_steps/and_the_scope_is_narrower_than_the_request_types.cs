// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_preparing_steps;

/// <summary>
/// A persisted request can carry a scope narrower than the types its steps filter by; events of the
/// other types must still yield their keys.
/// </summary>
public class and_the_scope_is_narrower_than_the_request_types : given.a_catch_up_observer_job
{
    static readonly EventType _scoped = new("11111111-1111-1111-1111-111111111111", EventTypeGeneration.First);
    static readonly EventType _other = new("22222222-2222-2222-2222-222222222222", EventTypeGeneration.First);

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reactor, EventTypes = [_scoped, _other], ReaderScope = ObserverReaderScope.Explicit([_scoped]) };
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(CreateKeys((Key)"partition-1"));
    }

    async Task Because() => await StartAndLetTheStepsCome();

    [Fact] void should_enumerate_with_every_type_the_steps_filter_by() => _keyIndexes.Received(1).GetFor(_request.ObserverKey, Arg.Is<ObserverReaderScope>(_ => !_.IsWildcard && _.EventTypes.Count == 2 && _.EventTypes.Contains(_scoped) && _.EventTypes.Contains(_other)));
}
