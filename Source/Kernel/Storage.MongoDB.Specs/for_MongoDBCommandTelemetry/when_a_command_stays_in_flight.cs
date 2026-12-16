// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry.given;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_a_command_stays_in_flight : command_events
{
    void Establish()
    {
        using var caller = CallingGrain.Enter("ITimerCreator");
        ConfigureTelemetry(DefaultThreshold);
    }

    [Fact]
    void should_report_the_oldest_command_and_count_only_commands_over_the_threshold()
    {
        using (CallingGrain.Enter("IObserver"))
        {
            Start();
        }

        Time.Advance(TimeSpan.FromSeconds(1));
        Start(collection: WellKnownCollectionNames.EventStores);
        Time.Advance(TimeSpan.FromSeconds(1));
        Start();
        Time.FireTimers();

        var warning = Logger.Warnings.Single();
        warning.Values["Command"].ShouldEqual("find");
        warning.Values["CollectionClass"].ShouldEqual(WellKnownCollectionNames.Administrators);
        warning.Values["Database"].ShouldEqual(DatabaseName);
        warning.Values["GrainType"].ShouldEqual("IObserver");
        warning.Values["AgeMs"].ShouldEqual(2000d);
        warning.Values["OverThreshold"].ShouldEqual(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_not_report_below_threshold_or_after_completion(bool completed)
    {
        var request = Start();
        if (completed)
        {
            Succeed(request, TimeSpan.FromMilliseconds(1));
            Time.Advance(DefaultThreshold);
        }

        Time.FireTimers();
        Logger.Warnings.ShouldBeEmpty();
    }

    [Fact] void should_not_flow_the_creating_calls_context_to_the_timer() => Time.FlowSuppressedAtTimerCreation.ShouldBeTrue();
}
