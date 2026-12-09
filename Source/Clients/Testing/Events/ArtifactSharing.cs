// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Determines whether discovery can run without store-specific activation.
/// </summary>
internal static class ArtifactSharing
{
    /// <summary>
    /// Checks that the supplied types have no injected constructor arguments or registrations.
    /// </summary>
    /// <param name="services">The store's service provider.</param>
    /// <param name="types">The artifacts that discovery would activate.</param>
    /// <returns>Whether the discovered definitions can be shared.</returns>
    internal static bool IsIndependent(IServiceProvider services, IEnumerable<Type> types)
    {
        if (services is DefaultServiceProvider) return services.GetType() == typeof(DefaultServiceProvider);

        var candidates = types as Type[] ?? types.ToArray();
        if (candidates.Length == 0) return true;

        // An unknown provider may supply the artifact itself despite a parameterless constructor.
        var registrations = services is ServiceProvider provider ? provider.GetService<IServiceProviderIsService>() : services as IServiceProviderIsService;
        return registrations is not null && candidates.All(type =>
            !registrations.IsService(type) && type.GetConstructors().All(constructor => constructor.GetParameters().Length == 0));
    }
}
