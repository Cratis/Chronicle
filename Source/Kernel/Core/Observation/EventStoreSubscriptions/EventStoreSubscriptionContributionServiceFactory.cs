// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Creates the <see cref="EventStoreSubscriptionContributionService"/> and the contributor identity the contribution commands share.
/// </summary>
internal static class EventStoreSubscriptionContributionServiceFactory
{
    /// <summary>
    /// Creates the service from what a command handler is given.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
    /// <param name="storage">The <see cref="IStorage"/>.</param>
    /// <param name="serializer">The <see cref="IEventSerializer"/>.</param>
    /// <param name="options">The <see cref="IOptions{ChronicleOptions}"/>.</param>
    /// <param name="releases">The <see cref="IClusterReleases"/>.</param>
    /// <param name="services">The <see cref="IServiceProvider"/> to resolve the optional event proof and the logger from.</param>
    /// <returns>The service.</returns>
    internal static EventStoreSubscriptionContributionService Create(
        IGrainFactory grainFactory,
        IStorage storage,
        IEventSerializer serializer,
        IOptions<ChronicleOptions> options,
        IClusterReleases releases,
        IServiceProvider services) =>
        new(
            grainFactory,
            storage,
            serializer,
            options,
            releases,
            services.GetService<IKernelEventProof>(),
            (services.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance).CreateLogger<EventStoreSubscriptionContributionService>());

    /// <summary>
    /// Gets who is contributing. The principal is recorded only while store entitlements are enforced and the caller can be identified.
    /// </summary>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/>.</param>
    /// <param name="options">The <see cref="IOptions{ChronicleOptions}"/>.</param>
    /// <param name="owner">The owner the caller chose.</param>
    /// <returns>The contributor.</returns>
    internal static EventStoreSubscriptionContributor ContributorOf(ICurrentPrincipalAccessor principalAccessor, IOptions<ChronicleOptions> options, string owner)
    {
        if (!options.Value.Authentication.EnforceStoreEntitlements) return new(null, owner);
        var holder = PrincipalKey.From(principalAccessor.Current, options.Value.Authentication);
        return new(holder.IsUnidentified || string.IsNullOrWhiteSpace(holder.Subject) ? null : holder, owner);
    }
}
