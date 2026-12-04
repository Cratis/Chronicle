// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Storage.Projections;
using Grpc.Core;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_refusing_a_restricted_definition_equal_to_the_stored_one : given.a_skipping_provider
{
    Exception _exception;

    void Establish()
    {
        _firstDefinition = _firstDefinition with { EventSequenceId = EventSequenceId.System };
        _state.State.Returns(_firstDefinition);
        StoredIs(_firstDefinition with { });
    }

    async Task Because() => _exception = await Catch.Exception(Write);

    [Fact] void should_refuse() => ((RpcException)_exception).StatusCode.ShouldEqual(StatusCode.PermissionDenied);
    [Fact] Task should_not_record_history() => _history.DidNotReceive().Record(Arg.Any<ProjectionDefinitionHistoryEntry>());
    [Fact] Task should_not_save() => _eventStoreStorage.Projections.DidNotReceive().Save(Arg.Any<ProjectionDefinition>());
}
