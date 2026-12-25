// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Patches;

/// <summary>
/// The exception that is thrown when the event statistics recount could not be started everywhere.
/// </summary>
/// <param name="failures">The event stores and namespaces that could not be recounted.</param>
[GenerateSerializer]
public class EventStatisticsRecountNotStarted(IEnumerable<EventStatisticsRecountFailure> failures)
    : Exception($"The event statistics recount could not be started for {string.Join("; ", failures.Select(_ => $"event store '{_.EventStore}'{(_.Namespace is { } ns ? $", namespace '{ns}'" : string.Empty)}: {_.Reason}"))}. The patch stays pending and is retried on the next start.");
