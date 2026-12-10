// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB;

internal static partial class MongoDBClientManagerLogging
{
    [LoggerMessage(LogLevel.Warning, "A scope sharing a MongoDB client failed to handle an authentication failure")]
    internal static partial void AuthenticationFailureListenerFailed(this ILogger logger);
}
