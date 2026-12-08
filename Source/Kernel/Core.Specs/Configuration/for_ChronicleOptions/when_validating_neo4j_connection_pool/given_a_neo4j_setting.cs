// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_validating_neo4j_connection_pool;

public abstract class given_a_neo4j_setting : Specification
{
    ServiceProvider _services;
    protected Exception? _error;

    protected abstract string Key { get; }
    protected abstract string Value { get; }

    void Establish()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            { "Cratis:Chronicle:Storage:Type", "InMemory" },
            { $"Cratis:Chronicle:Neo4j:{Key}", Value }
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        ChronicleOptions.AddConfiguration(services, configuration);
        _services = services.BuildServiceProvider();
    }

#pragma warning disable SYSLIB0066 // The synchronous IStartupValidator is what ValidateOnStart registers and the spec exercises.
    void Because() => _error = Catch.Exception(() => _services.GetRequiredService<IStartupValidator>().Validate());
#pragma warning restore SYSLIB0066

    void Destroy() => _services.Dispose();
}
