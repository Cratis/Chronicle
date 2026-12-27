// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_many_after_a_hinted_index_is_gone : given.a_text_time_container_collection
{
    Exception _error;

    async Task Establish()
    {
        _indexes.Add(Index(TextTimeContainer.DeclaredIndexName("author"), "author"));
        await Join("author");
        _indexes.RemoveAt(1);
        _failures.Enqueue(server_errors.Write(server_errors.BadValue, server_errors.MissingHint));
        _failures.Enqueue(server_errors.Write(server_errors.BadValue, server_errors.MissingHint));
    }

    async Task Because() => _error = await Catch.Exception(() => Join("author"));

    [Fact] void should_retry_with_what_exists() => _sent[2].Hint.ShouldEqual(TextTimeContainer.IndexName);
    [Fact] void should_retry_only_once() => _sent.Count.ShouldEqual(3);
    [Fact] void should_report_the_failure_of_the_retry() => TimeFormatRefusal.IsMissingHint(_error).ShouldBeTrue();
}
