// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

namespace Cratis.Chronicle.Projections.Engine.Graphs.for_GraphProjectionPlanFactory.when_creating_a_plan;

public class with_a_template_key : given.a_plan_factory
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => _factory.Create("organization", Edges("VISITED", EdgeFrom("VisitRecorded+1", "`${visitId}`")), Graph));

    [Fact] void should_reject_the_template_edge_identity() => _error.ShouldBeOfExactType<InvalidTemplateExpression>();
}
