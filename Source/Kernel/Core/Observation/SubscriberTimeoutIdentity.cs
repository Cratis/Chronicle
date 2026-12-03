// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Diagnostics.Load;

namespace Cratis.Chronicle.Observation;

/// <summary>Attaches a subscriber's identity without changing a timeout's message or its classification.</summary>
internal static class SubscriberTimeoutIdentity
{
    static readonly ConditionalWeakTable<Exception, PendingCallSubject> _subjects = new();

    /// <summary>Associates a transport timeout with the observer whose dispatch failed.</summary>
    /// <param name="exception">The timeout.</param>
    /// <param name="subject">The observer subject, if known.</param>
    internal static void Attach(TimeoutException exception, PendingCallSubject? subject)
    {
        if (subject is not null && exception is not SubscriberCallTimedOut) _subjects.TryAdd(exception, subject);
    }

    /// <summary>Inserts the identity after the existing first message, bypassing any length limit on that message.</summary>
    /// <param name="exception">The dispatch failure or an exception wrapping it.</param>
    /// <param name="messages">The messages the caller already records.</param>
    /// <returns>The failure messages.</returns>
    internal static string[] IncludeIn(Exception exception, string[] messages)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var subject = current is SubscriberCallTimedOut deadline ? deadline.Subject : SubjectOf(current);
            if (subject is not null) return [messages[0], subject.FailureMessage, .. messages.AsSpan(1)];
        }

        return messages;
    }

    static PendingCallSubject? SubjectOf(Exception exception) => _subjects.TryGetValue(exception, out var subject) ? subject : null;
}
