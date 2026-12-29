// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_SinkFactory.when_creating_for_a_named_sink;

public class and_the_kernel_stores_events_in_mongodb : given.a_named_sql_sink_on_a_mongodb_kernel
{
    ISink _sink;
    ReadModelInstances _instances;
    Exception _error;

    async Task Because()
    {
        _error = await Catch.Exception(async () =>
        {
            _sink = await _sinks.GetFor(_readModel);
            _instances = await _sink.GetInstances(null, 0, 10, ReadModelInstanceVisibility.InitializedOnly);
        });
    }

    [Fact] void should_create_the_sink_without_the_kernel_storage() => _error.ShouldBeNull();
    [Fact] void should_store_to_the_sql_sink() => _sink.ShouldBeOfExactType<Sink>();
    [Fact] void should_start_with_an_empty_read_model() => _instances.TotalCount.ShouldEqual(0);
    [Fact] void should_create_the_database_of_the_named_sink() => Directory.EnumerateFiles(_directory, "*.db").ShouldNotBeEmpty();
}
