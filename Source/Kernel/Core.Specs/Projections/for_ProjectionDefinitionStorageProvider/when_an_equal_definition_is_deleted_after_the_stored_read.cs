// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

/// <summary>
/// Documents the accepted linearization: a delete after the equality read leaves the same final state as save then delete.
/// </summary>
public class when_an_equal_definition_is_deleted_after_the_stored_read : given.a_skipping_provider
{
    void Establish() => _eventStoreStorage.Projections.FindOrDefault(_firstDefinition.Identifier).Returns(_ =>
    {
        var stored = _firstDefinition with { };
        _eventStoreStorage.Projections.Delete(_firstDefinition.Identifier);
        return stored;
    });

    async Task Because() => await Write();

    [Fact] Task should_not_save() => _eventStoreStorage.Projections.DidNotReceive().Save(Arg.Any<ProjectionDefinition>());
}
