// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB;

internal static partial class EventStoreStorageLogging
{
    [LoggerMessage(LogLevel.Warning, "Skipped drop of namespace {Namespace} in event store {EventStore}: the issuing removal checkpoint is no longer current")]
    internal static partial void NamespaceDropSkipped(this ILogger<EventStoreStorage> logger, string eventStore, string @namespace);
}