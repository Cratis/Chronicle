// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// The exception that is thrown when the recovery of a partition skipped by catch-up could not be stored.
/// </summary>
/// <param name="partition">The skipped partition.</param>
/// <param name="observer">The observer that skipped it.</param>
public class SkippedPartitionRecoveryNotStored(Key partition, ObserverKey observer) : Exception($"Could not store the recovery of partition '{partition}', which catch-up skipped on observer '{observer}'.");
