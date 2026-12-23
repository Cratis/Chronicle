// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// A fake subscription source.
/// </summary>
public class FakeSubscriptions : IFederationSubscriptions
{
    public List<FederationSubscription> Subscriptions { get; } = [];

    public int Reads { get; private set; }

    /// <summary>
    /// Gets or sets an override for reading subscriptions.
    /// </summary>
    public Func<Task<IReadOnlyList<FederationSubscription>>>? Lookup { get; set; }

    public Task<IReadOnlyList<FederationSubscription>> Get(FederationBindingState binding)
    {
        Reads++;
        return Lookup?.Invoke() ?? Task.FromResult<IReadOnlyList<FederationSubscription>>([.. Subscriptions]);
    }
}
