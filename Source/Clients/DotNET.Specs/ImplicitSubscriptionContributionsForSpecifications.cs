// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventStoreSubscriptions;

namespace Cratis.Chronicle;

/// <summary>
/// Creates <see cref="ImplicitSubscriptionContributions"/> for specifications of an <see cref="EventStore"/> that is built without its constructor.
/// </summary>
internal static class ImplicitSubscriptionContributionsForSpecifications
{
    /// <summary>
    /// Creates contributions for a kernel that does not support them, so the event store registers plain subscriptions.
    /// </summary>
    /// <returns>The <see cref="ImplicitSubscriptionContributions"/>.</returns>
    public static ImplicitSubscriptionContributions CreateUnsupported() =>
        new(Substitute.For<IContributionGateway>(), () => false, "app");
}
