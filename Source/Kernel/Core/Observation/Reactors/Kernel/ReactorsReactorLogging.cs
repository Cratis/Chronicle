// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Reactors.Kernel;

internal static partial class ReactorsReactorLogging
{
    [LoggerMessage(LogLevel.Information, "Not registering reactors for namespace {Namespace} in event store {EventStore}: it is being removed")]
    internal static partial void SkippingNamespaceNotAdmitted(this ILogger<ReactorsReactor> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
