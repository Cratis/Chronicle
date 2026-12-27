// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ReadModels;

/// <summary>
/// How a read model stores times of day.
/// </summary>
public enum TimeOfDayFormat
{
    /// <summary>
    /// Store times of day as dates.
    /// </summary>
    Date = 0,

    /// <summary>
    /// Store times of day as text.
    /// </summary>
    Text = 1
}
