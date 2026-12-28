// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_parent_event_arrives_while_a_reference_waits : given.a_reference_waiting_for_its_parent
{
    int _readsBeforeTheParentEvent;

    async Task Because()
    {
        await HandleEventFor("another-document");
        _readsBeforeTheParentEvent = _eventReads;
        await HandleEventFor("another-document", _parentEventType);
    }

    [Fact] void should_have_read_the_event_once() => _readsBeforeTheParentEvent.ShouldEqual(1);
    [Fact] void should_read_the_event_again() => _eventReads.ShouldEqual(2);
    [Fact] void should_not_apply_the_future_to_another_document() => _applied.ShouldEqual(0);
    [Fact] async Task should_keep_the_future() => (await _grain.GetFuturesWithReferences()).Count().ShouldEqual(1);
}
