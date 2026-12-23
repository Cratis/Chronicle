// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_value_is_erased_after_its_parent_key_was_held : given.a_reference_waiting_for_its_parent
{
    async Task Because()
    {
        await HandleEventFor("another-document");
        _storedParentId = string.Empty;
        _erasedProperties = ["parentId"];
        await HandleEventFor("parent-key");
    }

    [Fact] void should_read_the_event_again() => _eventReads.ShouldEqual(2);
    [Fact] void should_not_apply_the_future() => _applied.ShouldEqual(0);
    [Fact] async Task should_remove_the_future() => (await _grain.GetFuturesWithReferences()).ShouldBeEmpty();
}
