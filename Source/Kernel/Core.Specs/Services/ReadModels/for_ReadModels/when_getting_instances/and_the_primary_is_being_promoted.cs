// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Grpc.Core;
using ReadModelPrimaryIsChanging = Cratis.Chronicle.Storage.MongoDB.Sinks.ReadModelPrimaryIsChanging;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_instances;

public class and_the_primary_is_being_promoted : given.all_dependencies
{
    Exception _error;

    void Establish() =>
        _sink.GetInstances(Arg.Any<ReadModelContainerName?>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromException<ReadModelInstances>(new ReadModelPrimaryIsChanging(_readModelDefinition.ContainerName)));

    async Task Because() => _error = await Catch.Exception(() => _service.GetInstances(new()
    {
        EventStore = "test-store",
        Namespace = "test-namespace",
        ReadModel = _readModelDefinition.Identifier,
        PageSize = 10
    }));

    [Fact] void should_answer_unavailable() => ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.Unavailable);
    [Fact] void should_say_when_to_retry() => ((RpcException)_error).Trailers.GetValue("retry-after").ShouldEqual("1");
}
