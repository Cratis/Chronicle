// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_many_without_a_match : given.a_text_time_container_collection
{
    UpdateResult _result;

    void Establish() => _matches = [];

    async Task Because() => _result = await Join();

    [Fact] void should_still_have_the_server_check_the_container() => _sent.ShouldContainOnly((TextTimeContainer.IndexName, (bool?)true));
    [Fact] void should_check_with_an_identifier_no_document_has() => _filters.Single()["_id"].ShouldEqual(BsonMinKey.Value);
    [Fact] void should_report_no_match() => _result.MatchedCount.ShouldEqual(0);
}
