// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_the_parent_of_a_waiting_reference_appears_on_an_unrelated_event : given.a_reference_waiting_for_its_parent
{
    int _readsBeforeTheParent;

    async Task Because()
    {
        await HandleEventFor("another-document");
        await HandleEventFor("another-document");
        _readsBeforeTheParent = _eventReads;
        await HandleEventFor("parent-key");
    }

    [Fact] void should_read_the_event_once_while_waiting() => _readsBeforeTheParent.ShouldEqual(1);
    [Fact] void should_read_the_event_again_before_applying_it() => _eventReads.ShouldEqual(2);
    [Fact] void should_apply_the_future() => _applied.ShouldEqual(1);
    [Fact] async Task should_remove_the_future() => (await _grain.GetFuturesWithReferences()).ShouldBeEmpty();
}
