// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Projections.Graphs.for_GraphProjections;

public class when_discovering_a_graph_with_times_of_day_as_text : Specification
{
    GraphProjections _graphs;

    void Establish() => _graphs = given.graph_projections.For([typeof(Worker)], [], string.Empty);

    void Because() => _graphs.Discover();

    [Fact] void should_ask_for_text_so_the_kernel_can_refuse_it() => _graphs.Registrations.Single().ReadModel.TimesOfDay.ShouldEqual(TimeOfDayFormat.Text);

    [Graph("Shifts")]
    [Node]
    [TimesOfDayAsText]
    [FromEvent<for_GraphDefinitionBuilder.given.PersonRegistered>]
    public record Worker([Key] Guid PersonId, string Name);
}
