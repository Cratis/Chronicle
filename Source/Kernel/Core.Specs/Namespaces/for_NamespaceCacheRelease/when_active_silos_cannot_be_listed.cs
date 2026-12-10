// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceCacheRelease;

public class when_active_silos_cannot_be_listed
{
    [Fact]
    public async Task should_not_report_that_all_silos_forgot_the_namespace()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        var management = Substitute.For<IManagementGrain>();
        grainFactory.GetGrain<IManagementGrain>(0).Returns(management);
        management.GetHosts(onlyActive: true).ThrowsAsync(new InvalidOperationException());
        var release = new NamespaceCacheRelease(grainFactory, NullLogger<NamespaceCacheRelease>.Instance);

        (await release.TryForgetEverywhere("store", "tenant", TimeSpan.FromSeconds(1))).ShouldBeFalse();
    }
}
