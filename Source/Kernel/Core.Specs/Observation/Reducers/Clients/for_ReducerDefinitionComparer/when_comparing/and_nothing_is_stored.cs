// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerDefinitionComparer.when_comparing;

public class and_nothing_is_stored : given.two_definitions
{
    void Because() => _result = _comparer.Compare(null, _current);

    [Fact] void should_be_new() => _result.ShouldEqual(ReducerDefinitionCompareResult.New);
}
