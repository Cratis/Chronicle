// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Statistics;

namespace Cratis.Chronicle.Projections.Kernel.for_KernelProjections;

public class when_comparing_statistics_stored_with_only_a_count : Engine.for_ProjectionDefinitionComparer.given.a_projection_definition_comparer
{
    ProjectionDefinition _stored;
    ProjectionDefinition _sql;
    ProjectionDefinition _mongoDB;
    ProjectionDefinitionCompareResult _sqlResult;
    ProjectionDefinitionCompareResult _mongoDBResult;
    ProjectionDefinitionCompareResult _legacySqlResult;
    ProjectionDefinitionCompareResult _legacyMongoDBResult;

    void Establish()
    {
        _projectionsStorage.Has(Arg.Any<ProjectionId>()).Returns(true);
        _sql = KernelProjectionDeclarations.Lower(typeof(EventTypeStatisticsProjection), WellKnownSinkTypes.SQL).Projections.Single();
        _mongoDB = KernelProjectionDeclarations.Lower(typeof(EventTypeStatisticsProjection), WellKnownSinkTypes.MongoDB).Projections.Single();

        // Earlier kernels stored the same definition for every sink: only the count, under the name of the CLR property.
        _stored = _mongoDB with
        {
            FromEvery = _mongoDB.FromEvery with
            {
                Properties = new Dictionary<PropertyPath, string> { [new(nameof(EventTypeStatistics.Count))] = WellKnownExpressions.Count }
            }
        };
    }

    async Task Because()
    {
        var legacy = _stored with { HasLegacyStorageFields = true };
        _sqlResult = await _comparer.Compare(_projectionKey, _stored, _sql);
        _mongoDBResult = await _comparer.Compare(_projectionKey, _stored, _mongoDB);
        _legacySqlResult = await _comparer.Compare(_projectionKey, legacy, _sql);
        _legacyMongoDBResult = await _comparer.Compare(_projectionKey, legacy, _mongoDB);
    }

    [Fact] void should_detect_the_change_for_sql() => _sqlResult.ShouldEqual(ProjectionDefinitionCompareResult.Different);
    [Fact] void should_detect_the_change_for_mongodb() => _mongoDBResult.ShouldEqual(ProjectionDefinitionCompareResult.Different);
    [Fact] void should_detect_the_change_for_sql_from_legacy_storage() => _legacySqlResult.ShouldEqual(ProjectionDefinitionCompareResult.Different);
    [Fact] void should_detect_the_change_for_mongodb_from_legacy_storage() => _legacyMongoDBResult.ShouldEqual(ProjectionDefinitionCompareResult.Different);
}
