// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ReadModels;

/// <summary>
/// Represents how a read model stores a <see cref="TimeOnly"/>.
/// </summary>
public enum TimeOfDayFormat
{
    /// <summary>
    /// The native date type of the store, which keeps milliseconds in MongoDB.
    /// </summary>
    Date = 0,

    /// <summary>
    /// Text on the form HH:mm:ss.fffffff, which keeps every digit and orders the same way the times do.
    /// </summary>
    Text = 1
}
