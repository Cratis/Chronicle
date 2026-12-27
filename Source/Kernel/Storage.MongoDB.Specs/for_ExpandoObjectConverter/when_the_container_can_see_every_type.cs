// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter;

public class when_the_container_can_see_every_type : Specification
{
    ServiceProvider _services;
    IExpandoObjectConverter _result;

    void Establish()
    {
        // The kernel registers its concrete types as themselves, and that includes enumerations.
        var services = new ServiceCollection();
        services.AddSingleton<ITypeFormats, TypeFormats>();
        services.AddTransient(typeof(TimeOfDayFormat));
        services.AddSingleton<IExpandoObjectConverter, ExpandoObjectConverter>();
        _services = services.BuildServiceProvider();
    }

    void Because() => _result = _services.GetRequiredService<IExpandoObjectConverter>();

    [Fact] void should_create_the_converter() => _result.ShouldBeOfExactType<ExpandoObjectConverter>();

    void Destroy() => _services.Dispose();
}
