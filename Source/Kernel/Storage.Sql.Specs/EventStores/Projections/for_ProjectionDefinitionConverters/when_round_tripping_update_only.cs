// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Kernel;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Statistics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionDefinitionConverters;

public class when_round_tripping_update_only : Specification
{
    [Theory]
    [InlineData(EventGenerationDelivery.Compatibility, false)]
    [InlineData(EventGenerationDelivery.Compatibility, true)]
    [InlineData(EventGenerationDelivery.Pinned, true)]
    void should_read_the_flag_and_default_to_false_when_absent(EventGenerationDelivery delivery, bool includeFlag)
    {
        var definition = KernelProjectionDeclarations.Lower(typeof(EventTypeStatisticsProjection)).Projections.Single() with
        {
            GenerationDelivery = delivery,
            From = new Dictionary<EventType, FromDefinition>
            {
                [new("PaymentRecorded", 1)] = new(new Dictionary<PropertyPath, string>(), PropertyExpression.NotSet, null) { UpdateOnly = true }
            }
        };
        var sql = definition.ToSql();
        if (!includeFlag)
        {
            var legacy = JsonNode.Parse(sql.Definitions[ProjectionGeneration.First])!;
            legacy["From"]!.AsObject().Single().Value!.AsObject().Remove("UpdateOnly");
            sql.Definitions[ProjectionGeneration.First] = legacy.ToJsonString();
        }

        sql.ToKernel().From.Single().Value.UpdateOnly.ShouldEqual(includeFlag);
    }
}
