// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider.given;

public class a_skipping_provider : a_history_provider
{
    protected IReadModelSinkProvenance _provenance;
    protected virtual bool Skipping => true;

    void Establish()
    {
        _provenance = Substitute.For<IReadModelSinkProvenance>();
        var options = Options.Create(new ChronicleOptions { Features = new Features { SkipUnchangedProjectionDefinitionWrites = Skipping } });
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_now);
        _provider = new(_storage, clock, _provenance, options);
    }

    protected static ProjectionDefinition Mapping(ProjectionDefinition definition, EventType eventType, string mappedProperty, string nestedProperty) =>
        definition with
        {
            From = new Dictionary<EventType, FromDefinition>
            {
                [eventType] = new(new Dictionary<PropertyPath, string> { ["name"] = "$event.name" }, "$eventSourceId", null)
            },
            Children = new Dictionary<PropertyPath, ChildrenDefinition>
            {
                ["items"] = new(
                    "id",
                    new Dictionary<EventType, FromDefinition>
                    {
                        [eventType] = new(new Dictionary<PropertyPath, string> { [mappedProperty] = nestedProperty }, "$eventSourceId", null)
                    },
                    new Dictionary<EventType, JoinDefinition>(),
                    new Dictionary<PropertyPath, ChildrenDefinition>(),
                    new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
                    new Dictionary<EventType, RemovedWithDefinition>(),
                    new Dictionary<EventType, RemovedWithJoinDefinition>(),
                    null,
                    AutoMap.Enabled)
            }
        };

    protected void StoredIs(ProjectionDefinition? stored) => _eventStoreStorage.Projections.FindOrDefault(_firstDefinition.Identifier).Returns(stored);
}
