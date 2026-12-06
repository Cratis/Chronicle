// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Grpc.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_provenance_refuses_a_destination : given.a_read_models_manager
{
    static readonly ReadModelDefinition _accepted = DefinitionFor("accepted", "Accepted");
    static readonly ReadModelDefinition _refused = DefinitionFor("refused", "Refused");

    readonly RpcException _refusal = new(new Status(StatusCode.PermissionDenied, string.Empty));
    Exception? _firstFailure;
    Exception? _retryFailure;

    void Establish() => _provenance.EnsureReadable(_eventStore, EventStoreNamespaceName.Default, _refused)
        .Returns(Task.FromException(_refusal));

    async Task Because()
    {
        _firstFailure = await Catch.Exception(() => _manager.Register([_accepted, _refused]));
        _retryFailure = await Catch.Exception(() => _manager.Register([_accepted, _refused]));
    }

    [Fact] void should_return_the_provenance_failure() => _firstFailure.ShouldEqual(_refusal);
    [Fact] void should_fail_again_on_retry() => _retryFailure.ShouldEqual(_refusal);
    [Fact] async Task should_validate_the_refused_destination_on_each_attempt() =>
        await _provenance.Received(2).EnsureReadable(_eventStore, EventStoreNamespaceName.Default, _refused);
    [Fact] void should_not_persist_any_definition() => _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().Writes.ShouldEqual(0);
    [Fact] async Task should_leave_no_definitions_registered() => (await _manager.GetDefinitions()).ShouldBeEmpty();
}
