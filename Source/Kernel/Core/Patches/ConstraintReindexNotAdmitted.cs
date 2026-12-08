// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Patches;

/// <summary>
/// The exception that is thrown when one or more constraint reindexes required by a patch are not admitted.
/// </summary>
/// <param name="refusals">The constraint reindexes that were not admitted.</param>
[GenerateSerializer]
public class ConstraintReindexNotAdmitted(IEnumerable<ConstraintReindexRefusal> refusals)
    : Exception($"Constraint index rebuild was not admitted for {string.Join("; ", refusals.Select(_ => $"event store '{_.EventStore}', namespace '{_.Namespace}', event sequence '{_.EventSequenceId}': {_.Error}"))}. The patch stays pending and is retried on the next start.");
