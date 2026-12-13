// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents the result of waiting for projections to catch up to their event sequences as of the call.
/// </summary>
/// <param name="IsCaughtUp">Whether every requested projection caught up successfully.</param>
/// <param name="TimedOut">Whether the server or client timeout expired before the wait completed.</param>
/// <param name="FailedPartitions">The failed partitions reported by the kernel during the wait.</param>
/// <param name="OutstandingProjections">The identifiers of outstanding projections reported by the kernel, including unrecognized identifiers.</param>
public record ProjectionCaughtUpResult(
    bool IsCaughtUp,
    bool TimedOut,
    IEnumerable<FailedPartition> FailedPartitions,
    IEnumerable<string> OutstandingProjections);
