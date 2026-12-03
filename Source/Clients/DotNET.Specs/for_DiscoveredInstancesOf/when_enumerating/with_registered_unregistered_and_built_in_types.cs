// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.for_DiscoveredInstancesOf.when_enumerating;

public class with_registered_unregistered_and_built_in_types : Specification
{
    public interface IExtension;

    public record Dependency;

    public class BuiltInExtension : IExtension;

    public class RegisteredExtension : IExtension;

    public class UnregisteredExtension(Dependency dependency) : IExtension
    {
        public Dependency Dependency { get; } = dependency;
    }

    ITypes _types;
    ServiceProvider _provider;
    Dependency _dependency;
    DiscoveredInstancesOf<IExtension> _instances;
    IExtension[] _first;
    IExtension[] _second;

    void Establish()
    {
        _types = Substitute.For<ITypes>();
        _types.FindMultiple<IExtension>().Returns([typeof(BuiltInExtension), typeof(RegisteredExtension), typeof(UnregisteredExtension)]);
        _dependency = new();
        var services = new ServiceCollection();
        services.AddTransient<RegisteredExtension>();
        services.AddSingleton(_dependency);
        _provider = services.BuildServiceProvider();
        _instances = new(_types, _provider);
    }

    void Because()
    {
        _first = [.. _instances];
        _second = [.. _instances];
    }

    void Destroy() => _provider.Dispose();

    [Fact] void should_create_the_type_the_host_did_not_register() => _first[0].ShouldBeOfExactType<BuiltInExtension>();
    [Fact] void should_resolve_the_registered_type_from_the_service_provider_each_time() => _first[1].ShouldNotBeSame(_second[1]);
    [Fact] void should_create_the_unregistered_type_with_its_dependencies() => ((UnregisteredExtension)_first[2]).Dependency.ShouldBeSame(_dependency);
    [Fact] void should_reuse_the_created_instance() => _first[2].ShouldBeSame(_second[2]);
}
