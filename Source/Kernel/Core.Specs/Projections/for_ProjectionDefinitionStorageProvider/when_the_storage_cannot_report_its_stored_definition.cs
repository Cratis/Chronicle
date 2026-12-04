// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_the_storage_cannot_report_its_stored_definition : given.a_skipping_provider
{
    void Establish() => _eventStoreStorage.Projections.FindOrDefault(Arg.Any<ProjectionId>()).Returns<ProjectionDefinition?>(_ => throw new NotSupportedException());

    async Task Because() => await Write();

    [Fact] Task should_have_asked_storage() => _eventStoreStorage.Projections.Received(1).FindOrDefault(Arg.Any<ProjectionId>());
    [Fact] Task should_preserve_provenance() => _provenance.Received(1).Preserve(Arg.Any<EventStoreName>());
    [Fact] Task should_save() => _eventStoreStorage.Projections.Received(1).Save(_firstDefinition);
}
