// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Diagnostics.Load.for_KernelLoad;

public class when_the_same_observer_degrades_the_silo_again_while_recovering : Specification
{
    readonly StructuredWarningCapture<KernelLoad> _logger = new();
    readonly ManualTimeProvider _time = new();
    readonly List<KernelLoadStatus> _statuses = [];
    int _firstWarningCount;
    int _earlyReentryWarningCount;
    int _lateReentryWarningCount;

    void Because()
    {
        var subject = new PendingCallSubject("observer", ObserverType.Reactor, "store", "namespace");
        var options = Options.Create(new ChronicleOptions { Overload = new() { MaxOldestPendingCallAgeSeconds = 15, RecoverySeconds = 30 } });
        var load = new KernelLoad(options, _logger, null, _time);
        var tracker = (IPendingCallTracker)load;
        var first = tracker.BeginPending("IObserverSubscriber", string.Empty, subject, "OnNext", "observer");
        _time.Advance(TimeSpan.FromSeconds(16));
        _statuses.Add(load.Status);
        _firstWarningCount = IdentityWarningCount();

        load.EndPending(first);
        _time.Advance(TimeSpan.FromSeconds(1));
        _statuses.Add(load.Status);
        var second = tracker.BeginPending("IObserverSubscriber", string.Empty, subject, "OnNext", "observer");
        _time.Advance(TimeSpan.FromSeconds(16));
        _statuses.Add(load.Status);
        _earlyReentryWarningCount = IdentityWarningCount();

        load.EndPending(second);
        _time.Advance(TimeSpan.FromSeconds(27));
        _statuses.Add(load.Status);
        tracker.BeginPending("IObserverSubscriber", string.Empty, subject, "OnNext", "observer");
        _time.Advance(TimeSpan.FromSeconds(17));
        _statuses.Add(load.Status);
        _lateReentryWarningCount = IdentityWarningCount();
    }

    [Fact] void should_go_through_recovering_between_degradations() => _statuses.ShouldEqual(new[]
    {
        KernelLoadStatus.Degraded, KernelLoadStatus.Recovering, KernelLoadStatus.Degraded, KernelLoadStatus.Recovering, KernelLoadStatus.Degraded
    });

    [Fact] void should_not_name_the_observer_again_on_reentry_within_a_minute() => _earlyReentryWarningCount.ShouldEqual(_firstWarningCount);

    [Fact] void should_name_the_observer_again_on_reentry_after_a_minute() => _lateReentryWarningCount.ShouldEqual(2);

    int IdentityWarningCount() => _logger.Warnings.Count(warning => warning.Event.Name == "OldestPendingCallNamed");
}
