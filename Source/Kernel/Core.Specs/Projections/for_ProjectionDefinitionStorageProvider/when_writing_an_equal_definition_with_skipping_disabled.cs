// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_writing_an_equal_definition_with_skipping_disabled : given.a_skipping_provider
{
    protected override bool Skipping => false;

    void Establish() => StoredIs(_firstDefinition with { });

    async Task Because() => await Write();

    [Fact] Task should_not_read_the_stored_definition() => _eventStoreStorage.Projections.DidNotReceive().FindOrDefault(Arg.Any<ProjectionId>());
    [Fact] Task should_preserve_provenance() => _provenance.Received(1).Preserve(Arg.Any<EventStoreName>());
    [Fact] Task should_save() => _eventStoreStorage.Projections.Received(1).Save(_firstDefinition);
}
