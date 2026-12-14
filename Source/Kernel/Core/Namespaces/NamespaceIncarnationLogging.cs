// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

internal static partial class NamespaceIncarnationLogging
{
    [LoggerMessage(LogLevel.Error, "Namespace {Namespace} requires explicit recovery: {Failure}")]
    internal static partial void NamespaceRecoveryRequired(this ILogger logger, EventStoreNamespaceName @namespace, string? failure);

    [LoggerMessage(LogLevel.Warning, "Namespace {Namespace} removal checkpoint {Stage} of operation {OperationId} failed with {ExceptionTypes}")]
    internal static partial void NamespaceRemovalEffectFailed(this ILogger logger, EventStoreNamespaceName @namespace, NamespaceRemovalStage stage, Guid operationId, string exceptionTypes);

    [LoggerMessage(LogLevel.Information, "Namespace {Namespace} removal operation {OperationId} extended its Cleanup deadline to {Deadline} after observer cleanup made progress")]
    internal static partial void NamespaceRemovalCleanupExtended(this ILogger logger, EventStoreNamespaceName @namespace, Guid operationId, DateTimeOffset deadline);

    [LoggerMessage(LogLevel.Information, "Namespace {Namespace} removal checkpoint {Stage} reconciled from its verified storage outcome; next checkpoint {Next}")]
    internal static partial void NamespaceRemovalReconciled(this ILogger logger, EventStoreNamespaceName @namespace, NamespaceRemovalStage stage, NamespaceRemovalStage next);
}
