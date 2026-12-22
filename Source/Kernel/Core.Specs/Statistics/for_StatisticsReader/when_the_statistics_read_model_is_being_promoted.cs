// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.EventStores;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Services.ReadModels.for_ReadModels.given;
using Cratis.Chronicle.Storage.ReadModels;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using ReadModelPrimaryIsChanging = Cratis.Chronicle.Storage.MongoDB.Sinks.ReadModelPrimaryIsChanging;
using StatisticsService = Cratis.Chronicle.Services.Statistics.Statistics;

namespace Cratis.Chronicle.Statistics.for_StatisticsReader;

public class when_the_statistics_read_model_is_being_promoted : all_dependencies
{
    StatisticsService _statistics;

    void Establish()
    {
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetAll().Returns(["test-namespace"]);
        _grainFactory.GetGrain<INamespaces>("test-store").Returns(namespaces);
        _sink.GetInstances(Arg.Any<ReadModelContainerName?>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromException<ReadModelInstances>(new ReadModelPrimaryIsChanging(_readModelDefinition.ContainerName)));
        var reader = new StatisticsReader(_service, _grainFactory, Substitute.For<IEventStoreInitialization>());
        _statistics = new(reader, NamespaceCasingContext.Create(), NullLogger<StatisticsService>.Instance);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_ask_the_caller_to_retry(bool forEventStore)
    {
        var error = await Catch.Exception(() => forEventStore
            ? _statistics.StatisticsForEventStore(new() { EventStore = "test-store" })
            : _statistics.StatisticsForNamespace(new() { EventStore = "test-store", Namespace = "test-namespace" }));

        ((RpcException)error).StatusCode.ShouldEqual(StatusCode.Unavailable);
        ((RpcException)error).Trailers.GetValue("retry-after").ShouldEqual("1");
    }
}
