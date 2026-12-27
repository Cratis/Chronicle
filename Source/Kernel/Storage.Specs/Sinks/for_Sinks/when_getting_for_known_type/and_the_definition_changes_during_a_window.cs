// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.when_getting_for_known_type;

public class and_the_definition_changes_during_a_window : given.a_sink_with_an_open_window
{
    ISink _result;

    async Task Because()
    {
        await _sinks.GetFor(_model);
        _result = await _sinks.GetFor(_changed);
    }

    [Fact] void should_return_the_sink_holding_the_window() => _result.ShouldEqual(_sink);
}
