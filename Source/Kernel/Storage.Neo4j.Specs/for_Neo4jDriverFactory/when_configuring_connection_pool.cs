// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;
using Neo4j.Driver;

namespace Cratis.Chronicle.Storage.Neo4j.for_Neo4jDriverFactory;

public class when_configuring_connection_pool
{
    [Theory]
    [InlineData(null, null)]
    [InlineData(Config.Infinite, null)]
    [InlineData(null, 4)]
    [InlineData(16, 4)]
    public async Task should_override_only_the_configured_pool_budgets(int? maxConnectionPoolSize, int? acquisitionTimeoutSeconds)
    {
        var options = new Neo4jOptions
        {
            MaxConnectionPoolSize = maxConnectionPoolSize,
            ConnectionAcquisitionTimeout = acquisitionTimeoutSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null
        };
        await using var factory = new Neo4jDriverFactory(Options.Create(new ChronicleOptions { Neo4j = options }));
        await using var defaultFactory = new Neo4jDriverFactory();
        var server = new Uri("bolt://localhost:7687");
        var authentication = Substitute.For<IAuthTokenManager>();

        var config = factory.Create(server, authentication).Config;
        var defaults = defaultFactory.Create(server, authentication).Config;
        config.MaxConnectionPoolSize.ShouldEqual(options.MaxConnectionPoolSize ?? defaults.MaxConnectionPoolSize);
        config.ConnectionAcquisitionTimeout.ShouldEqual(options.ConnectionAcquisitionTimeout ?? defaults.ConnectionAcquisitionTimeout);
    }
}
