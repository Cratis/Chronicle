// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_NullSink;

public class when_getting_the_last_handled_position : Specification
{
    ISink _sink;
    LastHandledPosition _result;

    void Establish() => _sink = new NullSink();

    async Task Because() => _result = await _sink.GetLastHandledPosition(new("counter-1", ArrayIndexers.NoIndexers));

    [Fact] public void should_report_no_row() => _result.ShouldEqual(LastHandledPosition.NoRow);
}
