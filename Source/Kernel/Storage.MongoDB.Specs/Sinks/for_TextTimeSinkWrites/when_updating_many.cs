// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_many : given.a_text_time_container_collection
{
    const string StartedToMatch = "started-to-match";
    UpdateResult _result;

    void Establish()
    {
        _matches = [.. Enumerable.Range(0, 1001).Select(number => $"thing-{number}")];
        _onUpdate = number =>
        {
            if (number == 1) _matches.Add(StartedToMatch);
        };
    }

    async Task Because() => _result = await Join();

    [Fact] void should_look_until_nothing_new_matches() => _lookups.Count.ShouldEqual(3);
    [Fact] void should_let_the_server_choose_the_index_to_find_the_matches_with() => _lookups.TrueForAll(options => options.Hint is null).ShouldBeTrue();
    [Fact] void should_hint_the_container_index_and_bypass_the_validator() => _sent.TrueForAll(write => write == (TextTimeContainer.IndexName, true)).ShouldBeTrue();
    [Fact] void should_keep_the_condition_of_the_join() => _filters.TrueForAll(filter => filter["author"] == "value").ShouldBeTrue();
    [Fact] void should_update_in_bounded_batches_and_then_what_started_to_match() => _filters.Select(filter => IdentifiersIn(filter).Length).ToArray().ShouldEqual([1000, 1, 1]);
    [Fact] void should_update_every_match_once() => _filters.SelectMany(IdentifiersIn).Order().ToArray().ShouldEqual(_matches.Order().ToArray());
    [Fact] void should_count_what_all_batches_matched() => _result.MatchedCount.ShouldEqual(1002);
    [Fact] void should_count_what_all_batches_modified() => _result.ModifiedCount.ShouldEqual(1002);
}
