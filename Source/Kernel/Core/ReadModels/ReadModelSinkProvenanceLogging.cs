// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

internal static partial class ReadModelSinkProvenanceLogging
{
    [LoggerMessage(LogLevel.Error, "Read model sink provenance inventory for event store '{EventStore}' failed; the caller is refused as if it lacked access")]
    internal static partial void InventoryUnavailable(this ILogger<ReadModelSinkProvenance> logger, EventStoreName eventStore, Exception exception);

    [LoggerMessage(LogLevel.Error, "Read model sink provenance for event store '{EventStore}' in namespace '{Namespace}' could not establish eligibility; the caller is refused as if it lacked access")]
    internal static partial void ReadEligibilityUnavailable(this ILogger<ReadModelSinkProvenance> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);
}
