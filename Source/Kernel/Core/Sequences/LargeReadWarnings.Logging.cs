// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Sequences;

internal sealed partial class LargeReadWarnings
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Large unpaged event reply from {Operation} for {EventStore}/{Namespace}/{EventSequenceId}: requested from {RequestedFrom}, returned {FirstSequenceNumber} through {LastSequenceNumber} ({EventCount} events, {ContentCharacters} UTF-16 code units). Event source filtered: {EventSourceFiltered}; event types filtered: {EventTypesFiltered}. Previous window suppressed {SuppressedCount} warnings (max {SuppressedMaxEvents} events, {SuppressedMaxCharacters} UTF-16 code units)")]
    static partial void Warn(ILogger logger, string operation, string eventStore, string @namespace, string eventSequenceId, ulong requestedFrom, ulong firstSequenceNumber, ulong lastSequenceNumber, int eventCount, long contentCharacters, bool eventSourceFiltered, bool eventTypesFiltered, long suppressedCount, int suppressedMaxEvents, long suppressedMaxCharacters);
}
