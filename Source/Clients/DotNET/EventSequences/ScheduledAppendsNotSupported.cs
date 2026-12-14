// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The exception that is thrown when scheduled appends cannot be used. Nothing was scheduled or cancelled.
/// </summary>
public class ScheduledAppendsNotSupported : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ScheduledAppendsNotSupported"/> class for a kernel that lacks scheduled appends.
    /// </summary>
    public ScheduledAppendsNotSupported()
        : base("The Chronicle kernel does not support scheduled appends. Nothing was scheduled.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ScheduledAppendsNotSupported"/> class for an event sequence implementation that lacks scheduled appends.
    /// </summary>
    /// <param name="implementation">The implementation that cannot schedule appends.</param>
    public ScheduledAppendsNotSupported(Type implementation)
        : base($"Event sequence implementation '{implementation.FullName}' does not support scheduled appends. Nothing was scheduled.")
    {
    }
}
