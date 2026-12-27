// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;
using Grpc.Core;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_all_instances;

public class and_the_event_count_is_above_the_largest_limit : given.all_dependencies
{
    [Theory]
    [InlineData(Concepts.ReadModels.ReadModelObserverType.Projection)]
    [InlineData(Concepts.ReadModels.ReadModelObserverType.Reducer)]
    async Task should_refuse_the_request_before_reading(Concepts.ReadModels.ReadModelObserverType observerType)
    {
        _readModelDefinition = _readModelDefinition with { ObserverType = observerType };
        _readModel.GetDefinition().Returns(_readModelDefinition);

        var error = await Catch.Exception(async () => await _service.GetAllInstances(new()
        {
            EventStore = "test-store",
            Namespace = "test-namespace",
            ReadModelIdentifier = _readModelDefinition.Identifier,
            EventSequenceId = "event-log",
            EventCount = int.MaxValue + 1UL
        }));

        error.ShouldBeOfExactType<RpcException>();
        ((RpcException)error).StatusCode.ShouldEqual(StatusCode.InvalidArgument);
        await _readModel.DidNotReceive().GetDefinition();
        _namespaceStorage.DidNotReceive().GetEventSequence(Arg.Any<Concepts.EventSequences.EventSequenceId>());
    }
}
