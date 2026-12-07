// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_writing_a_definition_that_differs_from_the_stored_one : given.a_skipping_provider
{
    [Theory]
    [InlineData("missing")]
    [InlineData("version")]
    [InlineData("last-updated")]
    [InlineData("legacy-flag")]
    [InlineData("content")]
    [InlineData("read-fails")]
    public async Task should_preserve_and_save_like_before(string difference)
    {
        if (difference == "read-fails")
        {
            _eventStoreStorage.Projections.FindOrDefault(_firstDefinition.Identifier).Returns<ProjectionDefinition?>(_ => throw new TimeoutException());
        }
        else
        {
            StoredIs(difference switch
            {
                "missing" => null,
                "version" => _firstDefinition with { Version = "0.9.0" },
                "last-updated" => _firstDefinition with { LastUpdated = _now },
                "legacy-flag" => _firstDefinition with { HasLegacyStorageFields = !_firstDefinition.HasLegacyStorageFields },
                _ => _firstDefinition with { IsActive = !_firstDefinition.IsActive }
            });
        }

        await Write();

        await _provenance.Received(1).Preserve(Arg.Any<EventStoreName>());
        await _history.Received(1).Record(Arg.Any<ProjectionDefinitionHistoryEntry>());
        await _eventStoreStorage.Projections.Received(1).Save(_firstDefinition);
    }
}
