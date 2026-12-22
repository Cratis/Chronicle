// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Testing.Graphs.for_GraphScenario.when_targeting_a_graph_by_name;

public class and_the_graph_is_unknown : Specification
{
    GraphScenario _scenario;
    Exception _error;

    void Because()
    {
        _scenario = new GraphScenario();
        _error = Catch.Exception(() => _scenario.InGraph("NoSuchGraph"));
    }

    void Destroy() => _scenario.Dispose();

    [Fact] void should_say_that_no_graph_has_the_name() => _error.ShouldBeOfExactType<NoGraphWithName>();
}
