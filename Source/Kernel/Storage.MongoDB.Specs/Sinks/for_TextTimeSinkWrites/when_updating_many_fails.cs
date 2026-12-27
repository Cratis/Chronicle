// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_many_fails : given.a_text_time_container_collection
{
    MongoWriteException _missingHint;
    MongoWriteException _refused;
    Exception _withoutContainerIndex;
    Exception _refusedByValidator;

    void Establish()
    {
        _missingHint = server_errors.Write(server_errors.BadValue, server_errors.MissingHint);
        _refused = server_errors.Write(server_errors.ValidationFailed);
    }

    async Task Because()
    {
        _failures.Enqueue(_refused);
        _refusedByValidator = await Catch.Exception(() => Join("author"));
        _indexes.Clear();
        _writes.ForgetIndexes();
        _failures.Enqueue(_missingHint);
        _withoutContainerIndex = await Catch.Exception(() => Join("author"));
    }

    [Fact] void should_report_a_refusal_unchanged() => ReferenceEquals(_refusedByValidator, _refused).ShouldBeTrue();
    [Fact] void should_report_a_missing_container_index_unchanged() => ReferenceEquals(_withoutContainerIndex, _missingHint).ShouldBeTrue();
    [Fact] void should_not_retry_either() => _sent.Count.ShouldEqual(2);
}
