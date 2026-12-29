// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Statistics;

namespace Cratis.Chronicle.Projections.Kernel.for_KernelProjectionDeclarations.when_lowering;

public class the_sql_statistics_declaration : Specification
{
    ProjectionDefinition _definition;

    void Because() => _definition = KernelProjectionDeclarations.Lower(typeof(EventTypeStatisticsProjection), WellKnownSinkTypes.SQL).Projections.Single();

    [Fact] void should_count_into_the_serialized_column() => _definition.FromEvery.Properties[new("count")].ShouldEqual(WellKnownExpressions.Count);
    [Fact] void should_store_the_event_type() => _definition.FromEvery.Properties[new("eventType")].ShouldEqual("$eventContext(EventType.Id)");
    [Fact] void should_store_the_namespace() => _definition.FromEvery.Properties[new("namespace")].ShouldEqual("$eventContext(Namespace)");
}
