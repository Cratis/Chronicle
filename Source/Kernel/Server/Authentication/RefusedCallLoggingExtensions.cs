// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Extension methods for adding the logging of refused calls.
/// </summary>
internal static class RefusedCallLoggingExtensions
{
    /// <summary>
    /// Decorates the registered <see cref="IAuthorizationMiddlewareResultHandler"/>, or the default one when there is none, with <see cref="RefusedCallLogger"/>.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    internal static IServiceCollection AddRefusedCallLogging(this IServiceCollection services)
    {
        var previous = services.LastOrDefault(_ => _.ServiceType == typeof(IAuthorizationMiddlewareResultHandler));
        if (previous is not null)
        {
            services.Remove(previous);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<RefusalLogThrottle>();
        return services.AddSingleton<IAuthorizationMiddlewareResultHandler>(provider => new RefusedCallLogger(
            provider.GetRequiredService<ILogger<RefusedCallLogger>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<RefusalLogThrottle>(),
            Inner(provider, previous)));
    }

    static IAuthorizationMiddlewareResultHandler Inner(IServiceProvider provider, ServiceDescriptor? previous) => previous switch
    {
        null => new AuthorizationMiddlewareResultHandler(),
        { ImplementationInstance: IAuthorizationMiddlewareResultHandler instance } => instance,
        { ImplementationFactory: not null } => (IAuthorizationMiddlewareResultHandler)previous.ImplementationFactory(provider),
        { ImplementationType: not null } => (IAuthorizationMiddlewareResultHandler)ActivatorUtilities.CreateInstance(provider, previous.ImplementationType),
        _ => new AuthorizationMiddlewareResultHandler()
    };
}
