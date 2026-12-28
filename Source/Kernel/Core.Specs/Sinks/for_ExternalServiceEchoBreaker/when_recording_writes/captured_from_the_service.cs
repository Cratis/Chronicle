// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceEchoBreaker.when_recording_writes;

public class captured_from_the_service : Specification
{
    readonly Causation[] _captured = [new(DateTimeOffset.UtcNow, new("capture"), new Dictionary<string, string> { ["externalService"] = "CustomersApi" })];
    FakeTime _time;
    ExternalServiceEchoBreaker _breaker;
    List<bool> _allowed;
    bool _afterTheWindow;
    bool _otherKey;

    void Establish()
    {
        _time = new();
        _breaker = new(_time);
    }

    void Because()
    {
        _allowed = [];
        for (var i = 0; i < ExternalServiceEchoBreaker.Threshold + 1; i++) _allowed.Add(_breaker.TryRecordWrite("CustomersApi", "c-1", _captured));

        _otherKey = _breaker.TryRecordWrite("CustomersApi", "c-2", _captured);
        _time.Advance(ExternalServiceEchoBreaker.Window + TimeSpan.FromSeconds(1));
        _afterTheWindow = _breaker.TryRecordWrite("CustomersApi", "c-1", _captured);
    }

    [Fact] void should_allow_writes_up_to_the_threshold() => _allowed.Take(ExternalServiceEchoBreaker.Threshold).All(_ => _).ShouldBeTrue();
    [Fact] void should_trip_after_the_threshold() => _allowed.Last().ShouldBeFalse();
    [Fact] void should_count_each_key_on_its_own() => _otherKey.ShouldBeTrue();
    [Fact] void should_allow_writes_again_after_the_window() => _afterTheWindow.ShouldBeTrue();

    sealed class FakeTime : TimeProvider
    {
        DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan span) => _now += span;
    }
}
