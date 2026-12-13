// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class LiveDeliveryAdmissionLogMessages
{
    [LoggerMessage(LogLevel.Information, "Live observer deliveries are limited to {Limit} at a time on this silo (0 = unlimited; computed automatically: {Automatic})")]
    internal static partial void LiveDeliveryLimit(this ILogger<LiveDeliveryAdmission> logger, int limit, bool automatic);
}
