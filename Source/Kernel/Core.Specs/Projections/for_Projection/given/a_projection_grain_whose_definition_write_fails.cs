// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_Projection.given;

public class a_projection_grain_whose_definition_write_fails : a_projection_grain_with_a_versioned_definition
{
    protected ProjectionDefinition _incoming;
    protected Exception _failure;
    protected INotifyProjectionDefinitionsChanged _subscriber;
    protected virtual bool Skipping => true;
    protected IProjectionDefinitionsStorage Stored => _storage.GetEventStore(Arg.Any<EventStoreName>()).Projections;

    async Task Establish()
    {
        _options.Value.Returns(new ChronicleOptions { Features = new Features { SkipUnchangedProjectionDefinitionWrites = Skipping } });
        _incoming = _stored with { LastUpdated = DateTimeOffset.UtcNow };
        _stateStorage.WriteStateAsync().Returns(Task.FromException(new TimeoutException("write failed")));
        _comparer.Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
        _subscriber = Substitute.For<INotifyProjectionDefinitionsChanged>();
        await _grain.SubscribeDefinitionsChanged(_subscriber);
    }

    protected async Task SetIncoming() => _failure = await Catch.Exception(() => _grain.SetDefinition(_incoming));
}
