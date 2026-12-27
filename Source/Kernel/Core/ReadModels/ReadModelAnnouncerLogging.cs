// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

internal static partial class ReadModelAnnouncerLogging
{
    [LoggerMessage(LogLevel.Debug, "Server '{Server}' knows the changed read models of event store '{EventStore}', but could not compile projections {Projections} for them")]
    internal static partial void ProjectionsDoNotFitTheirReadModels(this ILogger<ReadModelAnnouncer> logger, string server, EventStoreName eventStore, string projections);
}
