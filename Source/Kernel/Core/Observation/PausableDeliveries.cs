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
/// <see cref="ObserverSubscriberResponseTimeout"/>, and a live delivery that has to stop waiting keeps its original
/// delivery fenced for as long as the call can run. Every other client keeps the configured deadlines.
/// </remarks>
internal static class PausableDeliveries
{
    /// <summary>
    /// How much earlier than <see cref="ObserverSubscriberResponseTimeout.Ceiling"/> a job delivery to a paused client gives up,
    /// so the subscriber answers before Orleans abandons the call.
    /// </summary>
    internal static readonly TimeSpan AbandonMargin = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Gets whether a delivery to the target may pause on a debugger breakpoint.
    /// </summary>
    /// <param name="target">The target the delivery goes to.</param>
    /// <returns>True if the target is a client running with a debugger attached.</returns>
    internal static bool MayPause(this ObserverSubscriberTarget? target) => target?.ConnectedClient?.IsRunningWithDebugger == true;

    /// <summary>
    /// Gets whether a delivery with the subscriber context metadata may pause on a debugger breakpoint.
    /// </summary>
    /// <param name="context">The context the delivery is made with.</param>
    /// <returns>True if the delivery goes to a client running with a debugger attached.</returns>
    internal static bool MayPause(this ObserverSubscriberContext context) => context.Metadata is Concepts.Clients.ConnectedClient { IsRunningWithDebugger: true };

    /// <summary>
    /// Gets the subscriber timeout a job step bounds a delivery to the target by.
    /// </summary>
    /// <param name="target">The target the delivery goes to.</param>
    /// <param name="configured">The configured subscriber timeout.</param>
    /// <returns>No deadline for a target that may pause; otherwise the configured timeout.</returns>
    internal static TimeSpan SubscriberTimeoutFor(this ObserverSubscriberTarget? target, TimeSpan configured) =>
        target.MayPause() ? TimeSpan.Zero : configured;

    /// <summary>
    /// Gets how long an abandoned live delivery to the target stays fenced.
    /// </summary>
    /// <param name="target">The target the delivery goes to.</param>
    /// <param name="configured">The configured abandoned delivery hold.</param>
    /// <returns>The longest a subscriber call can run for a target that may pause; otherwise the configured hold.</returns>
    internal static TimeSpan AbandonedDeliveryHoldFor(this ObserverSubscriberTarget? target, TimeSpan configured) =>
        target.MayPause() ? ObserverSubscriberResponseTimeout.Ceiling : configured;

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
