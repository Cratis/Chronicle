// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Diagnostics.Load.for_KernelLoad;

public class when_the_oldest_pending_call_has_a_subject : Specification
{
    const string GrainType = "IObserverSubscriber";
    static readonly PendingCallSubject _first = new("oldest-observer", ObserverType.Projection, "first-store", "first-namespace");
    static readonly PendingCallSubject _second = new("other-observer", ObserverType.Reducer, "other-store", "other-namespace");
    readonly StructuredWarningCapture<KernelLoad> _logger = new();
    readonly ManualTimeProvider _time = new();
    string _reason;
    string _health;
    List<Dictionary<string, object>> _initial;
    List<Dictionary<string, object>> _beforeInterval;
    List<Dictionary<string, object>> _afterInterval;
    List<Dictionary<string, object>> _afterUnchanged;

    async Task Because()
    {
        var load = new KernelLoad(Options.Create(new ChronicleOptions { Overload = new() { MaxOldestPendingCallAgeSeconds = 15 } }), _logger, null, _time);
        var tracker = (IPendingCallTracker)load;
        var first = tracker.BeginPending(GrainType, string.Empty, _first);
        _time.Advance(TimeSpan.FromSeconds(16));
        _reason = load.Reasons.Single();
        _health = (await new KernelOverloadHealthCheck(load).CheckHealthAsync(new HealthCheckContext())).Description;
        _initial = IdentityLogs();

        tracker.BeginPending(GrainType, string.Empty, _second);
        _time.Advance(TimeSpan.FromSeconds(16));
        load.EndPending(first);
        _ = load.Status;
        _beforeInterval = IdentityLogs();
        _time.Advance(TimeSpan.FromSeconds(44));
        _ = load.Status;
        _afterInterval = IdentityLogs();
        _time.Advance(TimeSpan.FromMinutes(2));
        _ = load.Status;
        _afterUnchanged = IdentityLogs();
    }

    [Fact] void should_state_count_and_age_in_the_reason_and_health_description()
    {
        foreach (var output in new[] { _reason, _health })
        {
            output.ShouldContain("1 calls");
            output.ShouldContain("16 s");
        }
    }

    [Fact] void should_leave_identifiers_out_of_the_reason_and_health_description()
    {
        foreach (var output in new[] { _reason, _health })
        {
            foreach (var identifier in new[] { _first.ObserverId.Value, _first.ObserverType.ToString(), _first.EventStore.Value, _first.Namespace.Value, "event-source-marker", "partition-marker" })
            {
                Assert.DoesNotContain(identifier, output);
            }
        }
    }

    [Fact] void should_name_the_oldest_call() => ShouldName(_initial.Single(), _first);
    [Fact] void should_wait_before_naming_the_new_oldest_call() => _beforeInterval.Count.ShouldEqual(1);
    [Fact] void should_name_the_new_oldest_call_after_the_interval()
    {
        _afterInterval.Count.ShouldEqual(2);
        ShouldName(_afterInterval[1], _second);
    }

    [Fact] void should_not_name_an_unchanged_oldest_call_again() => _afterUnchanged.Count.ShouldEqual(2);

    static void ShouldName(Dictionary<string, object> entry, PendingCallSubject subject)
    {
        entry["ObserverId"].ShouldEqual(subject.ObserverId);
        entry["ObserverType"].ShouldEqual(subject.ObserverType);
        entry["EventStore"].ShouldEqual(subject.EventStore);
        entry["Namespace"].ShouldEqual(subject.Namespace);
        entry.Keys.Order().ShouldEqual(new[] { "AgeSeconds", "EventStore", "Namespace", "ObserverId", "ObserverType", "{OriginalFormat}" });
    }

    List<Dictionary<string, object>> IdentityLogs() => _logger.Warnings
        .Where(warning => warning.Event.Name == "OldestPendingCallNamed")
        .Select(warning => warning.Fields)
        .ToList();
}
