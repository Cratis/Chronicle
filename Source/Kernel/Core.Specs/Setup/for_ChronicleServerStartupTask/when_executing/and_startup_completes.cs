// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Security;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_startup_completes : given.a_startup_task_with_metrics
{
    readonly given.a_manual_time_provider _time = new();

    protected override TimeProvider GetTimeProvider() => _time;

    void Establish()
    {
        _storage.ReadGenerationFloors(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            return Task.FromResult<IReadOnlyDictionary<EventStoreName, GenerationFloor>>(new Dictionary<EventStoreName, GenerationFloor>());
        });
        _eventTypes.DiscoverAndRegister(EventStoreName.System).Returns(_ => SpendSeconds(2));
        _eventTypes.DiscoverAndRegister(_eventStore).Returns(_ => SpendSeconds(3));
        _jobsManager.Rehydrate().Returns(_ => SpendSeconds(4));
        var roster = Substitute.For<IAdministratorRoster>();
        roster.EnsureAdministratorPrivilege().Returns(_ => SpendSeconds(5));
        _grainFactory.GetGrain<IAdministratorRoster>(Cratis.Chronicle.Concepts.Security.AdministratorRoster.Key).Returns(roster);
    }

    Task Because() => Execute();

    [Theory]
    [InlineData("Admission", 1d)]
    [InlineData("SystemEventStore", 2d)]
    [InlineData("EventStores", 3d)]
    [InlineData("JobRecovery", 4d)]
    [InlineData("Authentication", 5d)]
    void should_report_each_completed_phase_on_every_collection(string phase, double seconds)
    {
        for (var scrape = 0; scrape < 2; scrape++)
        {
            var durations = Collect().Where(_ => _.Instrument == WellKnownMetricNames.StartupPhaseDuration).ToArray();
            durations.Length.ShouldEqual(5);
            durations.Single(_ => _.IsTagged(WellKnownTelemetryAttributes.StartupPhase, phase))
                .Value.ShouldEqual(seconds);
        }
    }

    [Fact] void should_report_the_total_duration() => Collect().Single(_ => _.Instrument == WellKnownMetricNames.StartupDuration).Value.ShouldEqual(15d);
    [Fact] void should_report_startup_as_completed() => Collect().Single(_ => _.Instrument == WellKnownMetricNames.StartupCompleted).Value.ShouldEqual(1d);

    Task SpendSeconds(int seconds)
    {
        _time.Advance(TimeSpan.FromSeconds(seconds));
        return Task.CompletedTask;
    }
}
