// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions;

public class when_the_pattern_scope_limit_is_not_positive
{
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void should_reject_the_configured_limit(string limit)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cratis:Chronicle:PatternDetection:MaximumResidentScopes"] = limit
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        ChronicleOptions.AddConfiguration(services, configuration);
        using var provider = services.BuildServiceProvider();

        var error = Catch.Exception(() => _ = provider.GetRequiredService<IOptions<ChronicleOptions>>().Value);

        error.ShouldBeOfExactType<OptionsValidationException>();
    }
}
