// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_a_transition_recurs : given.a_capturer
{
    async Task Establish()
    {
        SeedBaseline("inactive");
        _sourceItems.Add(Item("active"));
        await Start();
        _sourceItems[0]["status"] = "inactive";
        await Poll();
        _sourceItems[0]["status"] = "active";
    }

    async Task Because() => await Poll();

    [Fact] void should_append_the_same_transition_again() => _appends[2].Events.Single().Content.ToJsonString().ShouldEqual(_appends[0].Events.Single().Content.ToJsonString());
    [Fact] void should_use_a_new_key_for_the_recurring_transition() => _appends[2].Keys.Single().ShouldNotEqual(_appends[0].Keys.Single());
}
