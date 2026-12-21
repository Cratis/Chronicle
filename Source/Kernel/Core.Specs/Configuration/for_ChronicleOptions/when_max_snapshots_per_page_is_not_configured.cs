// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions;

public class when_max_snapshots_per_page_is_not_configured : Specification
{
    ServiceProvider _services;
    int _pageSize;

    void Establish()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { { "Cratis:Chronicle:Storage:Type", "inmemory" } }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        ChronicleOptions.AddConfiguration(services, configuration);
        _services = services.BuildServiceProvider();
    }

    void Because() => _pageSize = _services.GetRequiredService<IOptions<ChronicleOptions>>().Value.ReadModels.MaxSnapshotsPerPage;

    [Fact] void should_default_to_one_hundred() => _pageSize.ShouldEqual(100);

    void Destroy() => _services.Dispose();
}
