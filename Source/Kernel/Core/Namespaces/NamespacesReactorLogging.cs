// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

internal static partial class NamespacesReactorLogging
{
    [LoggerMessage(LogLevel.Warning, "Failed subscribing pattern capture for event store {EventStore} in namespace {Namespace}. The event log will reconcile the subscription when active")]
    internal static partial void FailedSubscribingPatternCapture(this ILogger<NamespacesReactor> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Skipping the addition of namespace {Namespace} in event store {EventStore}: it is being removed")]
    internal static partial void SkippingNamespaceNotAdmitted(this ILogger<NamespacesReactor> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
