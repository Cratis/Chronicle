// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry.given;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_many_commands_are_slow_within_the_window : command_events
{
    void Establish() => ConfigureTelemetry(DefaultThreshold);

    void Because()
    {
        for (var i = 0; i < 3; i++)
        {
            Succeed(Start(), DefaultThreshold);
        }

        Succeed(Start(collection: WellKnownCollectionNames.EventStores), DefaultThreshold);
        Time.Advance(ReportInterval);
        Succeed(Start(), DefaultThreshold);
    }

    [Fact]
    void should_warn_once_per_window_and_report_the_suppressed_count()
    {
        var warnings = Logger.Warnings.Where(entry => Equals(entry.Values["CollectionClass"], WellKnownCollectionNames.Administrators)).ToArray();
        warnings.Length.ShouldEqual(2);
        warnings[0].Values["Suppressed"].ShouldEqual(0);
        warnings[1].Values["Suppressed"].ShouldEqual(2);
    }

    [Fact]
    void should_warn_separately_for_another_collection_class() =>
        Logger.Warnings.Single(entry => Equals(entry.Values["CollectionClass"], WellKnownCollectionNames.EventStores)).Values["Suppressed"].ShouldEqual(0);
}
