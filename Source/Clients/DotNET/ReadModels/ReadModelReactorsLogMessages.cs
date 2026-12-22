// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

internal static partial class ReadModelReactorsLogMessages
{
    [LoggerMessage(LogLevel.Error, "Failed to activate read model reactor of type '{ReactorType}'")]
    internal static partial void FailedActivatingReadModelReactor(this ILogger<ReadModelReactors> logger, string reactorType, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed dispatching read model change to reactor of type '{ReactorType}'")]
    internal static partial void FailedDispatchingReadModelChange(this ILogger<ReadModelReactors> logger, string reactorType, Exception exception);

    [LoggerMessage(LogLevel.Warning, "The read model reactor queue stayed full ({MaxPendingInvocations} pending invocations) for {WaitTimeout}; admitting changes above the limit until it drains. A handler may be waiting for a later change of a read model that reactors watch")]
    internal static partial void ReadModelReactorQueueAdmittedOverLimit(this ILogger<ReadModelReactors> logger, int maxPendingInvocations, TimeSpan waitTimeout);

    [LoggerMessage(LogLevel.Error, "Observing materialized read model '{ReadModelType}' for reactor of type '{ReactorType}' failed; the reactor receives no further changes")]
    internal static partial void FailedObservingMaterializedReadModel(this ILogger<ReadModelReactors> logger, string readModelType, string reactorType, Exception exception);
}
