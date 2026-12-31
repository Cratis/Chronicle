// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario.when_projecting_variants.when_a_variant_has_children;

public class and_only_children_are_recorded : Specification
{
    ReadModelScenario<CardInDoing> _doing;
    EventSourceId _card;

    void Establish()
    {
        _doing = new ReadModelScenario<CardInDoing>();
        _card = EventSourceId.New();
    }

    async Task Because() => await _doing.Given.ForEventSource(_card).Events(new CardLabelled("bug"), new CardTaskAdded("first", "Write it"));

    [Fact] void should_not_create_the_variant_from_its_children() => _doing.InstanceForEventSourceId(_card).ShouldBeNull();
}
