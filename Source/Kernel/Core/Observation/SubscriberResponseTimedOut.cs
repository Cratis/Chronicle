// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// The exception that is thrown when Orleans gives up on a call handing events to an observer's subscriber before the
/// configured subscriber timeout elapsed.
/// </summary>
/// <remarks>
/// Kept apart from <see cref="SubscriberCallTimedOut"/> so the log says which timeout fired and how long the call
/// actually ran, rather than naming a subscriber timeout that never took effect. Derives from
/// <see cref="TimeoutException"/> so it classifies as <c language="csharp">FailureKind.Timeout</c>.
/// </remarks>
/// <param name="partition">The <see cref="Key">partition</see> whose events were being handed over.</param>
/// <param name="elapsed">How long the call ran before Orleans gave up on it.</param>
/// <param name="subscriberTimeout">The configured subscriber timeout; zero or less means waiting indefinitely.</param>
/// <param name="innerException">The Orleans <see cref="TimeoutException"/>.</param>
public class SubscriberResponseTimedOut(Key partition, TimeSpan elapsed, TimeSpan subscriberTimeout, Exception innerException)
    : TimeoutException(
        $"The Orleans response timeout fired after {elapsed:g} while handing events for partition '{partition}' to the subscriber, " +
        $"before the subscriber timeout ({Describe(subscriberTimeout)}) elapsed. Subscriber calls are bounded by Orleans at {ObserverSubscriberResponseTimeout.Ceiling:g}",
        innerException)
{
    const string FallbackSummary = "The Orleans response timeout fired while waiting for the subscriber to answer";

    string? Summary { get; } = $"The Orleans response timeout fired after {elapsed.ToString("g", CultureInfo.InvariantCulture)} while waiting for the subscriber to answer";

    /// <summary>Finds a response timeout and describes it without exposing either exception's grain key.</summary>
    /// <param name="exception">The exception chain to inspect.</param>
    /// <returns>A key-free summary, or null if this was not a subscriber response timeout.</returns>
    internal static string? SummaryFor(Exception? exception) => exception switch
    {
        null => null,
        SubscriberResponseTimedOut timeout => timeout.Summary ?? FallbackSummary,
        AggregateException aggregate => aggregate.InnerExceptions.Select(SummaryFor).FirstOrDefault(summary => summary is not null),
        _ => SummaryFor(exception.InnerException)
    };

    static string Describe(TimeSpan subscriberTimeout) =>
        subscriberTimeout > TimeSpan.Zero ? subscriberTimeout.ToString("g", CultureInfo.InvariantCulture) : "wait indefinitely";
}
