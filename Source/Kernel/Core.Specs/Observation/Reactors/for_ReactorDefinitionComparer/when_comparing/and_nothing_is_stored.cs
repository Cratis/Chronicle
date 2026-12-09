// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reactors.for_ReactorDefinitionComparer.when_comparing;

public class and_nothing_is_stored : given.a_reactor_definition_comparer
{
    void Because() => _result = _comparer.Compare(null, _second);

    [Fact] void should_be_new() => _result.ShouldEqual(ReactorDefinitionCompareResult.New);
}
