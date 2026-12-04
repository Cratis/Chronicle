// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_writing_a_definition_equal_to_the_stored_one : given.a_skipping_provider
{
    void Establish() => StoredIs(_firstDefinition with { });

    async Task Because() => await Write();

    [Fact] Task should_not_preserve_provenance() => _provenance.DidNotReceive().Preserve(Arg.Any<EventStoreName>());
    [Fact] Task should_not_save() => _eventStoreStorage.Projections.DidNotReceive().Save(Arg.Any<ProjectionDefinition>());
    [Fact] Task should_record_history_when_not_yet_recorded() => _history.Received(1).Record(Arg.Any<ProjectionDefinitionHistoryEntry>());
    [Fact] Task should_read_the_stored_definition_once() => _eventStoreStorage.Projections.Received(1).FindOrDefault(_firstDefinition.Identifier);
}
