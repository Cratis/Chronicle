// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry.given;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_resolving_telemetry_from_services : command_events
{
    ServiceProvider _services = null!;

    void Establish()
    {
        var loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(Logger);
        var services = new ServiceCollection();
        services.AddChronicleMeters();
        services.AddSingleton<TimeProvider>(Time);
        services.AddSingleton(loggerFactory);
        services.AddSingleton(Options.Create(new ChronicleOptions
        {
            Telemetry = new Telemetry
            {
                MongoDBCommandMetrics = true,
                MongoDBSlowCommandThreshold = TimeSpan.FromMilliseconds(1)
            }
        }));
        _services = services.BuildServiceProvider();
    }

    void Because()
    {
        Telemetry = MongoDBClientSettingsPreparation.GetTelemetry(_services)!;
        Succeed(Start(), TimeSpan.FromMilliseconds(1));
    }

    void Destroy() => _services.Dispose();

    [Fact] void should_warn_for_a_slow_command() => Logger.Warnings.Single().Values["DurationMs"].ShouldEqual(1d);
}
