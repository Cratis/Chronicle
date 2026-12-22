// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Records what this application needs from each source event store as a contribution of its own, so that other applications
/// subscribing to the same store are never overwritten. Falls back to the direct subscription when the kernel cannot take contributions.
/// </summary>
/// <remarks>
/// The owner is the registrant, without the software version, so a redeploy replaces its own earlier contribution instead of accumulating.
/// Two deployments that share a registrant but need different types therefore replace each other's set.
/// </remarks>
/// <param name="gateway">The <see cref="IContributionGateway"/> that sends to the kernel.</param>
/// <param name="isSupported">Tells whether the connected kernel advertises contributions.</param>
/// <param name="registrant">The registrant, normally the entry assembly name. Empty means no owner can be named and contributions are not used.</param>
internal class ImplicitSubscriptionContributions(IContributionGateway gateway, Func<bool> isSupported, string registrant)
{
    /// <summary>
    /// Gets the owner of the registration pass.
    /// </summary>
    internal string PassOwner => registrant;

    /// <summary>
    /// Gets the owner of a projection registered at runtime.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <returns>The owner.</returns>
    internal string ProjectionOwner(string projectionId) => $"{registrant}/projection/{projectionId}";

    /// <summary>
    /// Contributes what an owner needs from a source event store.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="definition">The subscription the owner needs.</param>
    /// <returns>True when the contribution is recorded; false when the caller must register the subscription directly.</returns>
    /// <exception cref="ImplicitSubscriptionRefused">The kernel refused the contribution.</exception>
    internal async Task<bool> TryContribute(string owner, EventStoreSubscriptionDefinition definition)
    {
        if (string.IsNullOrEmpty(registrant) || !isSupported()) return false;

        for (var attempt = 0; ; attempt++)
        {
            ContributionResult result;
            try
            {
                result = await gateway.Contribute(owner, definition);
            }
            catch (NotSupportedException)
            {
                return false;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Unimplemented)
            {
                return false;
            }

            if (result.Accepted) return true;
            if (result.Refusal == ContributionRefusal.NotYetAvailable) return false;
            if (result.Refusal != ContributionRefusal.Contended || attempt > 0)
            {
                throw new ImplicitSubscriptionRefused(definition.SourceEventStore, result.Refusal, result.Constraints);
            }
        }
    }

    /// <summary>
    /// Withdraws an owner's contribution. Does nothing when the kernel cannot take contributions.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="sourceEventStore">The source event store.</param>
    /// <returns>A task representing the withdrawal.</returns>
    internal async Task Withdraw(string owner, string sourceEventStore)
    {
        if (string.IsNullOrEmpty(registrant) || !isSupported()) return;
        try
        {
            await gateway.Withdraw(sourceEventStore, owner);
        }
        catch (NotSupportedException)
        {
            // Nothing was contributed to withdraw.
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unimplemented)
        {
            // Nothing was contributed to withdraw.
        }
    }
}
