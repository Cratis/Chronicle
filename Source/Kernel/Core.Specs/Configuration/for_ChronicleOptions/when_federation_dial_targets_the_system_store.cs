// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions;

public class when_federation_dial_targets_the_system_store : Specification
{
    ServiceProvider _services;
    Exception? _failure;

    void Establish()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cratis:Chronicle:Federation:Dial:Enabled"] = "true",
            ["Cratis:Chronicle:Federation:Dial:EventStore"] = "sYsTeM"
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        ChronicleOptions.AddConfiguration(services, configuration);
        _services = services.BuildServiceProvider();
    }

#pragma warning disable SYSLIB0066 // Exercise the synchronous validation registered by ValidateOnStart.
    void Because() => _failure = Catch.Exception(() => _services.GetRequiredService<IStartupValidator>().Validate());
#pragma warning restore SYSLIB0066

    [Fact] void should_refuse_startup() => _failure.ShouldBeOfExactType<OptionsValidationException>();
    [Fact] void should_name_the_dial_event_store() => (_failure as OptionsValidationException)?.Failures.Any(_ => _.Contains("Federation:Dial:EventStore")).ShouldEqual(true);

    void Destroy() => _services.Dispose();
}
