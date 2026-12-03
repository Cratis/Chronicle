// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.for_DiscoveredInstancesOf.when_enumerating;

public class with_registered_and_unregistered_types : Specification
{
    public interface IExtension;

    public class RegisteredExtension : IExtension;

    public class UnregisteredExtension : IExtension;

    ITypes _types;
    ServiceProvider _provider;
    DiscoveredInstancesOf<IExtension> _instances;
    IExtension[] _first;
    IExtension[] _second;

    void Establish()
    {
        _types = Substitute.For<ITypes>();
        _types.FindMultiple<IExtension>().Returns([typeof(UnregisteredExtension), typeof(RegisteredExtension)]);
        var services = new ServiceCollection();
        services.AddTransient<RegisteredExtension>();
        _provider = services.BuildServiceProvider();
        _instances = new(_types, _provider);
    }

    void Because()
    {
        _first = [.. _instances];
        _second = [.. _instances];
    }

    void Destroy() => _provider.Dispose();

    [Fact] void should_leave_out_the_type_the_host_did_not_register() => _first.Select(_ => _.GetType()).ShouldEqual([typeof(RegisteredExtension)]);
    [Fact] void should_resolve_the_registered_type_from_the_service_provider_each_time() => _first[0].ShouldNotBeSame(_second[0]);
}
