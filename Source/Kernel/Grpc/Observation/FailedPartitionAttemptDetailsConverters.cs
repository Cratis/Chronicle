// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Services.Observation;

/// <summary>
/// Converts the attempt diagnostics to their generated nested transport message.
/// </summary>
internal static class FailedPartitionAttemptDetailsConverters
{
    /// <summary>
    /// Converts one attempt on the requested partition.
    /// </summary>
    /// <param name="source">The attempt to convert.</param>
    /// <returns>The transport attempt.</returns>
    public static Contracts.Observation.FailedPartitionAttemptDetails ToContract(this FailedPartitionAttemptDetails source) => new()
    {
        Occurred = source.Occurred,
        SequenceNumber = source.SequenceNumber,
        Messages = source.Messages,
        StackTrace = source.StackTrace,
        Kind = (Contracts.Observation.FailureKind)source.Kind
    };
}
