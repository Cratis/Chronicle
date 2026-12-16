// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationMarkerDiagnostics;

/// <summary>
/// Specifies which reactors a timed-out marker reports as missed, with their activity readings.
/// </summary>
public class when_some_reactors_did_not_handle_the_marker : Specification
{
    CalibrationMarkerDiagnostics _result;
    CalibrationReactorActivity _missedReading;

    void Establish() => _missedReading = new(2, null) { IsConnected = false };

    void Because() => _result = CalibrationMarkerDiagnostics.From(true, [true, false, false], [new(0, null), _missedReading]);

    [Fact] void should_report_the_unhandled_reactors() => _result.Missed.ShouldContainOnly(1, 2);
    [Fact] void should_pair_each_reactor_with_its_reading() => _result.Reactors[2].Activity.ShouldEqual(_missedReading);
    [Fact] void should_keep_a_reactor_without_a_reading() => _result.Reactors[1].Activity.ShouldBeNull();
}
