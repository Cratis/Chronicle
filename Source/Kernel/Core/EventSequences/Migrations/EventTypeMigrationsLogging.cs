// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations;

internal static partial class EventTypeMigrationsLogging
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The migration expression of event type {EventTypeId} from generation {FromGeneration} to {ToGeneration} could not be applied ({ExceptionType}); the content was carried over unchanged")]
    internal static partial void MigrationExpressionFailed(this ILogger logger, string exceptionType, EventTypeId eventTypeId, EventTypeGeneration fromGeneration, EventTypeGeneration toGeneration);
}
