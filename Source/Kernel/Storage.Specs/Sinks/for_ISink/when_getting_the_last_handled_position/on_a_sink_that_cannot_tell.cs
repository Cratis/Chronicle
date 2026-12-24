// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

public class on_a_sink_that_cannot_tell : Specification
{
    ISink _sink;
    LastHandledPosition _result;

    void Establish() => _sink = new given.a_legacy_sink();

    async Task Because() => _result = await _sink.GetLastHandledPosition(new("counter-1", ArrayIndexers.NoIndexers));

    [Fact] public void should_report_unknown() => _result.ShouldEqual(LastHandledPosition.Unknown);
}
