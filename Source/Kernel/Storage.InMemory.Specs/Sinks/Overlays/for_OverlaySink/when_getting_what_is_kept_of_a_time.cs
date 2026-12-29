// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.InMemory.Branches;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

public class when_getting_what_is_kept_of_a_time : Specification
{
    static readonly TimeOnly _time = new(23, 59, 30);
    ISink _own;
    OverlaySink _overlay;
    long _kept;

    void Establish()
    {
        _own = Substitute.For<ISink>();
        _own.KeptTime(_time).Returns(42L);
        _own.KeepsTimeOfDayAsText.Returns(true);
        _overlay = new(_own, Substitute.For<ISink>(), new(new BranchTombstoneStorage(), BranchSuffix.For(new RehearsalName("Staging")), "orders"));
    }

    void Because() => _kept = _overlay.KeptTime(_time);

    [Fact] void should_answer_with_what_its_own_sink_keeps() => _kept.ShouldEqual(42L);
    [Fact] void should_answer_with_how_the_sink_it_wraps_keeps_times_of_day() => _overlay.KeepsTimeOfDayAsText.ShouldBeTrue();
}
