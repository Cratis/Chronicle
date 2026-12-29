// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Grpc.Core;
using Orleans;

namespace Cratis.Chronicle.ReadModels.for_ReadModelPublicReadGuard;

/// <summary>
/// Chronicle holds no instances of a read model stored in an external service, so serving it publicly is refused, and the
/// refusal says where the read model is instead of claiming a System event store access problem.
/// </summary>
public class when_ensuring_a_read_model_stored_in_an_external_service : Specification
{
    IReadModelSinkProvenance _provenance;
    ReadModelDefinition _definition;
    RpcException _error;

    void Establish()
    {
        _provenance = Substitute.For<IReadModelSinkProvenance>();
        _definition = new(
            "customers",
            "customers",
            "Customers",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            ReadModelObserverIdentifier.Unspecified,
            new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: new("CustomersApi", "Put", "Delete", "Get")),
            new Dictionary<ReadModelGeneration, Schemas.JsonSchema> { [ReadModelGeneration.First] = Schemas.JsonSchema.FromJson("{\"type\":\"object\"}") },
            []);
    }

    async Task Because() => _error = (RpcException)await Catch.Exception(() => ReadModelPublicReadGuard.Ensure(_provenance, Substitute.For<IGrainFactory>(), "store", EventStoreNamespaceName.Default, _definition));

    [Fact] void should_refuse_the_read() => _error.ShouldNotBeNull();
    [Fact] void should_fail_a_precondition() => _error.StatusCode.ShouldEqual(StatusCode.FailedPrecondition);
    [Fact] void should_name_the_service() => _error.Status.Detail.ShouldContain("CustomersApi");
    [Fact] void should_not_blame_the_system_store() => _error.Status.Detail.ShouldNotContain("System event store");
    [Fact] void should_not_check_the_provenance() => _provenance.DidNotReceive().EnsureReadable(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReadModelDefinition>());
}
