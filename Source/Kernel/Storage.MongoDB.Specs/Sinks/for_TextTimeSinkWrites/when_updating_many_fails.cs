// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_many_fails : given.a_text_time_container_collection
{
    MongoWriteException _refusal;
    Exception _error;

    void Establish()
    {
        _refusal = server_errors.Write(server_errors.BadValue, server_errors.MissingHint);
        _matches = [.. Enumerable.Range(0, 1001).Select(number => $"thing-{number}")];
        _onUpdate = number =>
        {
            if (number == 2) throw _refusal;
        };
    }

    async Task Because() => _error = await Catch.Exception(Join);

    [Fact] void should_report_the_failure_of_the_batch_unchanged() => ReferenceEquals(_error, _refusal).ShouldBeTrue();
    [Fact] void should_not_send_anything_after_it() => _sent.Count.ShouldEqual(2);
}
