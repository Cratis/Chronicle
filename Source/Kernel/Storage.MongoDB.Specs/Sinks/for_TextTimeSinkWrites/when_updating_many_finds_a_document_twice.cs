// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_many_finds_a_document_twice : given.a_text_time_container_collection
{
    UpdateResult _result;

    void Establish() => _matches = [.. Enumerable.Range(0, 1000).Select(number => $"thing-{number}"), "thing-0"];

    async Task Because() => _result = await Join();

    [Fact] void should_update_every_match_once() => _filters.SelectMany(IdentifiersIn).Order().ToArray().ShouldEqual(_matches.Distinct().Order().ToArray());
    [Fact] void should_count_every_match_once() => _result.MatchedCount.ShouldEqual(1000);
}
