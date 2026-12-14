// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Represents why events and scheduled appends were not committed together.
/// </summary>
public sealed class AppendWithSchedulesFailure : OneOfBase<DuplicateEventSequenceNumber, SchedulesDelivering>
{
    AppendWithSchedulesFailure(OneOf<DuplicateEventSequenceNumber, SchedulesDelivering> value) : base(value)
    {
    }

    /// <summary>
    /// Converts a duplicate sequence number to a failure.
    /// </summary>
    /// <param name="value">The duplicate sequence number.</param>
    public static implicit operator AppendWithSchedulesFailure(DuplicateEventSequenceNumber value) => new(value);

    /// <summary>
    /// Converts schedules that are being delivered to a failure.
    /// </summary>
    /// <param name="value">The schedules being delivered.</param>
    public static implicit operator AppendWithSchedulesFailure(SchedulesDelivering value) => new(value);
}
