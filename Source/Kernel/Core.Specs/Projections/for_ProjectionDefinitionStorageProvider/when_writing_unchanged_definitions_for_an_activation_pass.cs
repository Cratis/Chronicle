// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_writing_unchanged_definitions_for_an_activation_pass : given.a_history_provider
{
    const int Count = 25;

    [Theory]
    [InlineData(false, Count, Count, 0)]
    [InlineData(true, 0, 0, Count)]
    public async Task should_count_the_operations(bool skipping, int preserves, int saves, int reads)
    {
        var provenance = Substitute.For<IReadModelSinkProvenance>();
        var options = Options.Create(new ChronicleOptions { Features = new Features { SkipUnchangedProjectionDefinitionWrites = skipping } });
        var provider = new ProjectionDefinitionStorageProvider(_storage, TimeProvider.System, provenance, options);
        var projections = _eventStoreStorage.Projections;
        for (var i = 0; i < Count; i++)
        {
            var definition = _firstDefinition with { Identifier = $"projection-{i}" };
            projections.FindOrDefault(definition.Identifier).Returns(definition with { });
            var state = Substitute.For<IGrainState<ProjectionDefinition>>();
            state.State.Returns(definition);
            await provider.WriteStateAsync("projection", GrainId.Create("projection", new ProjectionKey(definition.Identifier, _eventStore).ToString()), state);
        }

        await provenance.Received(preserves).Preserve(Arg.Any<EventStoreName>());
        await projections.Received(saves).Save(Arg.Any<ProjectionDefinition>());
        await projections.Received(reads).FindOrDefault(Arg.Any<ProjectionId>());
    }
}
