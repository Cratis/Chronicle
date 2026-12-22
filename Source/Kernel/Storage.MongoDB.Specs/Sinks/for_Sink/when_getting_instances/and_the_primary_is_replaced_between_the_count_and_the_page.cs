// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_instances;

public class and_the_primary_is_replaced_between_the_count_and_the_page : given.a_sink_observing_a_container
{
    ReadModelInstances? _result;
    Exception? _error;
    int _finds;

    void Establish()
    {
        _primaryId = Guid.NewGuid();
        _collection.CountDocumentsAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<CountOptions>(), Arg.Any<CancellationToken>()).Returns(1L);

        // The first page is read while the primary is being replaced and finds nothing; the next one finds it settled.
        _duringFind = () =>
        {
            if (++_finds == 1)
            {
                _primaryId = Guid.NewGuid();
            }
            else
            {
                _documents = [new BsonDocument("_id", "account-1")];
            }
        };
    }

    async Task Because() => _error = await Catch.Exception(async () => _result = await _sink.GetInstances());

    [Fact] void should_retry_without_failing() => _error.ShouldBeNull();
    [Fact] void should_return_the_new_page() => _result!.Instances.Count().ShouldEqual(1);
}
