// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry.given;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_a_command_is_slow : command_events
{
    void Establish() => ConfigureTelemetry(DefaultThreshold);

    [Theory]
    [InlineData(false, "succeeded")]
    [InlineData(true, "failed")]
    void should_warn_once_with_the_command_and_its_attribution(bool failed, string outcome)
    {
        int request;
        using (CallingGrain.Enter("IObserver"))
        {
            request = Start();
        }

        if (failed)
        {
            Fail(request, DefaultThreshold);
        }
        else
        {
            Succeed(request, DefaultThreshold);
        }

        var warning = Logger.Warnings.Single();
        warning.Values["Command"].ShouldEqual("find");
        warning.Values["CollectionClass"].ShouldEqual(WellKnownCollectionNames.Administrators);
        warning.Values["Database"].ShouldEqual(DatabaseName);
        warning.Values["DurationMs"].ShouldEqual(DefaultThreshold.TotalMilliseconds);
        warning.Values["Outcome"].ShouldEqual(outcome);
        warning.Values["GrainType"].ShouldEqual("IObserver");
        warning.Values["Suppressed"].ShouldEqual(0);
        warning.HasException.ShouldBeFalse();
        warning.Message.ShouldNotContain("private driver error");
    }

    [Fact]
    void should_not_warn_for_a_fast_command()
    {
        Succeed(Start(), TimeSpan.FromMilliseconds(999));
        Logger.Warnings.ShouldBeEmpty();
    }
}
