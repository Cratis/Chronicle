// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The exception that is thrown when a federation registry event could not be appended to the system event log.
/// </summary>
public class FederationEventAppendFailed : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FederationEventAppendFailed"/> class without including append errors in its message.
    /// </summary>
    /// <param name="id">The event source id.</param>
    /// <param name="errors">The underlying append errors, omitted because they may contain event content.</param>
    public FederationEventAppendFailed(string id, string errors)
        : base($"The federation event for '{id}' could not be appended.")
    {
        _ = errors;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FederationEventAppendFailed"/> class with the event type but no event content.
    /// </summary>
    /// <param name="id">The event source id.</param>
    /// <param name="eventType">The type of event.</param>
    public FederationEventAppendFailed(string id, Type eventType)
        : base($"The federation event '{eventType.Name}' for '{id}' could not be appended.")
    {
    }
}
