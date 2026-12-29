// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Recognizes answers where a client reports a last successful observation that cannot be true for the events it was sent.
/// </summary>
/// <remarks>
/// Taken at face value, such an answer moves the observer past events nobody handled. Only answers from clients are checked:
/// a subscriber inside the kernel can validly report a position outside the delivery.
/// </remarks>
internal static class ImpossibleObservations
{
    /// <summary>
    /// Gets the limit on warnings about impossible observations, shared by every subscriber because they activate per partition.
    /// </summary>
    internal static readonly SuspectedSkipWarningLimiter SharedWarningLimiter = new();

    /// <summary>
    /// Checks whether the last successful observation of a result is impossible for the events that were delivered.
    /// </summary>
    /// <param name="result">The <see cref="ObserverSubscriberResult"/> the client reported.</param>
    /// <param name="first">The first delivered event, or <see cref="EventSequenceNumber.Unavailable"/> when there was none.</param>
    /// <param name="last">The last delivered event, or <see cref="EventSequenceNumber.Unavailable"/> when there was none.</param>
    /// <returns>True when the client was not sent any event it could have reported this way.</returns>
    internal static bool HasImpossibleObservation(this ObserverSubscriberResult result, EventSequenceNumber first, EventSequenceNumber last)
    {
        var reported = result.LastSuccessfulObservation;
        if (reported == EventSequenceNumber.Unavailable) return false;
        if (last == EventSequenceNumber.Unavailable || reported > last) return true;

        // A failure before the delivery would be recorded at an event that was not delivered. For any other state, a position
        // before the delivery handles none of it, which is what it says.
        return result.State == ObserverSubscriberState.Failed && reported < first;
    }

    /// <summary>
    /// Creates a result that reports none of the delivered events as handled.
    /// </summary>
    /// <param name="result">The <see cref="ObserverSubscriberResult"/> the client reported.</param>
    /// <returns>The result without a last successful observation, and without the resume point a deferral derived from it.</returns>
    internal static ObserverSubscriberResult WithNothingHandled(this ObserverSubscriberResult result) => result with
    {
        LastSuccessfulObservation = EventSequenceNumber.Unavailable,
        Deferral = result.Deferral is { } deferral ? deferral with { ResumeFrom = EventSequenceNumber.Unavailable } : null
    };
}
