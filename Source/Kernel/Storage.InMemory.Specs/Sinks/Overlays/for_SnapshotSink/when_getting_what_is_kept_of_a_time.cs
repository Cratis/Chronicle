// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink;

public class when_getting_what_is_kept_of_a_time : given.a_branch_of_main
{
    static readonly TimeOnly _time = new(23, 59, 30);
    ISink _inner;
    long _kept;

    void Establish()
    {
        _inner = Substitute.For<ISink>();
        _inner.KeptTime(_time).Returns(42L);
        _inner.KeepsTimeOfDayAsText.Returns(true);
        _snapshot = new(_inner, _eventStore, _namespace, _snapshots, scope => Task.FromResult(_overlays[scope]));
    }

    void Because() => _kept = _snapshot.KeptTime(_time);

    [Fact] void should_answer_with_what_the_sink_it_wraps_keeps() => _kept.ShouldEqual(42L);
    [Fact] void should_answer_with_how_the_sink_it_wraps_keeps_times_of_day() => _snapshot.KeepsTimeOfDayAsText.ShouldBeTrue();
}
