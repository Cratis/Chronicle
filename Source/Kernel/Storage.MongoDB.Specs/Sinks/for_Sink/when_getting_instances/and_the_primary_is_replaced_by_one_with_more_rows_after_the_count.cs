// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_instances;

public class and_the_primary_is_replaced_by_one_with_more_rows_after_the_count : given.a_sink_observing_a_container
{
    ReadModelInstances? _result;
    Exception? _error;
    long _count = 1;

    void Establish()
    {
        _primaryId = Guid.NewGuid();
        _documents = [new BsonDocument("_id", "account-1")];
        _collection.CountDocumentsAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<CountOptions>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_count));

        // The old primary has been counted; the page already comes from the one that replaced it.
        _duringFind = () =>
        {
            if (_count == 1)
            {
                _count = 2;
                _primaryId = Guid.NewGuid();
                _documents = [new BsonDocument("_id", "account-1"), new BsonDocument("_id", "account-2")];
            }
        };
    }

    async Task Because() => _error = await Catch.Exception(async () => _result = await _sink.GetInstances());

    [Fact] void should_retry_without_failing() => _error.ShouldBeNull();
    [Fact] void should_return_the_new_page() => _result!.Instances.Count().ShouldEqual(2);
    [Fact] void should_count_the_new_rows() => _result!.TotalCount.ShouldEqual(2);
}
