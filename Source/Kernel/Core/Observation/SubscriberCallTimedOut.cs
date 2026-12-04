// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics.Load;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// The exception that is thrown when a call handing events to an observer's subscriber does not come back within the
/// configured subscriber timeout.
/// </summary>
/// <remarks>
/// Derives from <see cref="TimeoutException"/> so that it classifies as <c language="csharp">FailureKind.Timeout</c> alongside the
/// transport's own timeout, and so that anything already handling a timeout keeps handling this one.
/// The message names only the timeout. The partition can identify a person and is recorded in its own structured field
/// on the failed partition, so it is kept out of the message, which is also used as a log reason.
/// </remarks>
/// <param name="timeout">The timeout that elapsed.</param>
public class SubscriberCallTimedOut(TimeSpan timeout)
    : TimeoutException($"The subscriber did not answer within {timeout}")
{
    /// <summary>Initializes a configured timeout for a tracked subscriber call.</summary>
    /// <param name="timeout">The timeout that elapsed.</param>
    /// <param name="subject">The observer identity, if known.</param>
    internal SubscriberCallTimedOut(TimeSpan timeout, PendingCallSubject? subject)
        : this(timeout) => Subject = subject;

    /// <summary>Gets the observer identity for the recorded failure.</summary>
    internal PendingCallSubject? Subject { get; }
}
