// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.DevelopmentTools;
using Cratis.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Server.for_ObserverDevelopmentResetPermission;

public class when_composing_self_bindings : Specification
{
    [Fact] void should_leave_the_permission_unregistered_by_default()
    {
        var services = new ServiceCollection();
        services.AddSelfBindings();
        using var provider = services.BuildServiceProvider();
        Assert.Null(provider.GetService<ObserverDevelopmentResetPermission>());
    }

    [Fact] void should_resolve_only_the_explicit_singleton_when_enabled()
    {
        var services = new ServiceCollection();
        services.AddSingleton(ObserverDevelopmentResetPermission.Granted);
        services.AddSelfBindings();
        using var provider = services.BuildServiceProvider();
        Assert.Same(ObserverDevelopmentResetPermission.Granted, Assert.Single(provider.GetServices<ObserverDevelopmentResetPermission>()));
    }
}
