// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_pulled_event_carries_named_tags : given.a_link_pump
{
    void Establish()
    {
        var tagged = given.FakePull.Event(42);
        tagged.NamedTags =
        [
            new() { Name = "audience", Value = "lobby-a" },
            new() { Name = "from", Value = "operator" }
        ];
        _pull.Enqueue(given.FakePull.Batch("remote", 44, 43, tagged, given.FakePull.Event(43)));
    }

    async Task Because() => await _pump.Step(default);

    [Fact] void should_append_the_event_with_its_named_tags() => _inbox.Events[0].NamedTags.ShouldEqual([new("audience", "lobby-a"), new("from", "operator")]);
    [Fact] void should_append_an_event_without_named_tags_with_none() => _inbox.Events[1].NamedTags.ShouldBeEmpty();
}
