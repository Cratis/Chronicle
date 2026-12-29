// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// The subscription status of the former observer in the namespace being registered.
/// </summary>
public enum FormerObserverSubscription
{
    /// <summary>
    /// The subscription status could not be confirmed.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// The former observer is still subscribed.
    /// </summary>
    Subscribed = 1,

    /// <summary>
    /// The former observer is not subscribed.
    /// </summary>
    NotSubscribed = 2,
}
