// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Decides who receives the events an observer is given.
/// </summary>
internal static class ObserverDeliveryAudience
{
    /// <summary>
    /// Decide whether events delivered to a subscriber of the given kind leave the kernel.
    /// </summary>
    /// <param name="kind">The <see cref="ObserverSubscriptionKind"/> of the subscriber, if known.</param>
    /// <returns>True for client reactors, client reducers and webhooks.</returns>
    public static bool IsOutsideKernel(ObserverSubscriptionKind? kind) => kind is
        ObserverSubscriptionKind.ClientReactor or
        ObserverSubscriptionKind.ClientReducer or
        ObserverSubscriptionKind.Webhook;
}
