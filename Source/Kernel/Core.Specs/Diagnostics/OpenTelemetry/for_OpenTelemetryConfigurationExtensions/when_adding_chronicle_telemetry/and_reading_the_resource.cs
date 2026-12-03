// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sys;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry.for_OpenTelemetryConfigurationExtensions.when_adding_chronicle_telemetry;

[Collection(nameof(given.orleans_activity_source_collection))]
public class and_reading_the_resource : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_carry_the_service_version(bool metrics)
    {
        var configuration = new ConfigurationBuilder().Build();
        using var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration)
            .AddChronicleTelemetry(configuration).BuildServiceProvider();

        var resource = metrics
            ? services.GetRequiredService<MeterProvider>().GetResource()
            : services.GetRequiredService<TracerProvider>().GetResource();

        resource.Attributes.Single(_ => _.Key == "service.version").Value
            .ShouldEqual(KernelVersion.ParseVersion(KernelVersion.InformationalVersion));
    }
}
