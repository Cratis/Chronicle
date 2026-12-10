// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences;

internal static partial class EventSequencesStorageProviderLogging
{
    [LoggerMessage(LogLevel.Warning, "Refused to save the state of event sequence {EventSequence} in namespace {Namespace} of event store {EventStore}: the activation holds no namespace incarnation and the namespace is not its first open incarnation ({LifecycleStatus})")]
    internal static partial void RefusedStateWriteWithoutIncarnation(this ILogger<EventSequencesStorageProvider> logger, EventSequenceId eventSequence, EventStoreName eventStore, EventStoreNamespaceName @namespace, string lifecycleStatus);
}
