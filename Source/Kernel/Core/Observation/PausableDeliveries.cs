// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Decides how long a delivery may take when the client it goes to runs with a debugger attached.
/// </summary>
/// <remarks>
/// A developer can sit on a breakpoint inside a handler for minutes. The client tells the kernel it runs with a
/// debugger when it connects (<see cref="Concepts.Clients.ConnectedClient.IsRunningWithDebugger"/>), and a delivery to
/// such a client is waited for instead of timed out: a job gives it no subscriber deadline, bounded only by
/// <see cref="ObserverSubscriberResponseTimeout"/>. A live delivery is not affected and keeps the configured deadlines,
/// as does every other client.
/// </remarks>
internal static class PausableDeliveries
{
    /// <summary>
    /// How much earlier than <see cref="ObserverSubscriberResponseTimeout.Ceiling"/> a job delivery to a paused client gives up,
    /// so the subscriber answers before Orleans abandons the call.
    /// </summary>
    internal static readonly TimeSpan AbandonMargin = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Gets whether the client runs with a debugger a developer can pause it in.
    /// </summary>
    /// <remarks>
    /// The in-process clients of the integration fixtures report a debugger to be exempt from the keep-alive timeout.
    /// They are left out so a handler that deadlocks in a test fails after the configured deadline instead of waiting
    /// for the Orleans response ceiling.
    /// </remarks>
    /// <param name="client">The connected client.</param>
    /// <returns>True if a delivery to the client is waited for while it is paused.</returns>
    internal static bool IsPausable(this Concepts.Clients.ConnectedClient client) =>
        client.IsRunningWithDebugger && client.ClientType != Concepts.Clients.ConnectedClient.IntegrationTestClientType;

    /// <summary>
    /// Gets whether a delivery to the target may pause on a debugger breakpoint.
    /// </summary>
    /// <param name="target">The target the delivery goes to.</param>
    /// <returns>True if the target is a client running with a debugger attached.</returns>
    internal static bool MayPause(this ObserverSubscriberTarget? target) => target?.ConnectedClient is { } client && client.IsPausable();

    /// <summary>
    /// Gets whether a delivery with the subscriber context metadata may pause on a debugger breakpoint.
    /// </summary>
    /// <param name="context">The context the delivery is made with.</param>
    /// <returns>True if the delivery goes to a client running with a debugger attached.</returns>
    internal static bool MayPause(this ObserverSubscriberContext context) => context.Metadata is Concepts.Clients.ConnectedClient client && client.IsPausable();

    /// <summary>
    /// Gets the subscriber timeout a job step bounds a delivery to the target by.
    /// </summary>
    /// <param name="target">The target the delivery goes to.</param>
    /// <param name="configured">The configured subscriber timeout.</param>
    /// <returns>No deadline for a target that may pause; otherwise the configured timeout.</returns>
    internal static TimeSpan SubscriberTimeoutFor(this ObserverSubscriberTarget? target, TimeSpan configured) =>
        target.MayPause() ? TimeSpan.Zero : configured;

    /// <summary>
    /// Gets the recovery policy for a failed result of a delivery.
    /// </summary>
    /// <remarks>
    /// A delivery to a paused client that was discarded at the response ceiling has already waited as long as a call can run,
    /// so retrying it would only run the same handler and wait again. Its partition is parked instead; every other failure keeps
    /// the policy of the result.
    /// </remarks>
    /// <param name="result">The failed result.</param>
    /// <param name="mayPause">Whether the delivery went to a client that may pause.</param>
    /// <returns>The policy to record the failure with.</returns>
    internal static WebhookDeliveryFailurePolicy FailurePolicyOf(this ObserverSubscriberResult result, bool mayPause) =>
        mayPause && result.ExceptionMessages.Contains(AbandonedDeliveryDiscarded.ResultMessage)
            ? WebhookDeliveryFailurePolicy.ParkPartition
            : result.FailurePolicy;

    /// <summary>
    /// Gets the deadlines a job step delivers to a client that may pause with.
    /// </summary>
    /// <remarks>
    /// There is no delivery deadline, so the result of a handler a developer steps through is accepted. The subscriber gives
    /// up just before the Orleans response ceiling and answers with a discarded result instead of leaving the step with a
    /// timeout, and the deadline gives the step a fence for the delivery.
    /// </remarks>
    /// <param name="context">The context the delivery is made with.</param>
    /// <param name="clock">The clock.</param>
    /// <returns>The context for this dispatch.</returns>
    internal static ObserverSubscriberContext WithPausableDeadlines(this ObserverSubscriberContext context, TimeProvider clock) =>
        context with { DeliverBy = null, AbandonAt = clock.GetUtcNow() + ObserverSubscriberResponseTimeout.Ceiling - AbandonMargin };
}
