// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Observer timing defaults shared with the out-of-process chaos rig.
/// </summary>
internal static class ObservationDefaults
{
    /// <summary>The maximum hold for an abandoned delivery, in seconds.</summary>
    internal const int AbandonedDeliveryHold = 300;
}
