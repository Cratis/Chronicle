// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Holds log messages for <see cref="Webhook"/>.
/// </summary>
internal static partial class WebhookLogging
{
    [LoggerMessage(LogLevel.Debug, "Setting webhook definition and subscribing for webhook '{Identifier}'")]
    internal static partial void SettingDefinition(this ILogger<Webhook> logger, WebhookId identifier);

    [LoggerMessage(LogLevel.Debug, "Webhook '{Identifier}' is a new webhook")]
    internal static partial void WebhookIsNew(this ILogger<Webhook> logger, WebhookId identifier);

    [LoggerMessage(LogLevel.Debug, "Registering webhook '{Identifier}' has changed its definition")]
    internal static partial void WebhookHasChanged(this ILogger<Webhook> logger, WebhookId identifier);

    [LoggerMessage(LogLevel.Information, "Auto-replaying webhook '{Identifier}' for namespace '{Namespace}' due to definition change")]
    internal static partial void AutoReplayingWebhook(this ILogger<Webhook> logger, WebhookId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Automatic replay of webhook '{Identifier}' in namespace '{Namespace}' after a definition change failed - recommending a replay instead")]
    internal static partial void AutomaticReplayFailed(this ILogger<Webhook> logger, WebhookId identifier, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Automatic replay of webhook '{Identifier}' in namespace '{Namespace}' after a definition change did not start - recommending a replay instead")]
    internal static partial void AutomaticReplayNotStarted(this ILogger<Webhook> logger, WebhookId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Error, "Failed to recommend a replay of webhook '{Identifier}' in namespace '{Namespace}' after its automatic replay failed")]
    internal static partial void FailedToRecommendReplay(this ILogger<Webhook> logger, WebhookId identifier, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Saving the definition of webhook '{Identifier}' reported a failure, but the definition was committed - finishing the definition change")]
    internal static partial void DefinitionCommittedDespiteWriteFailure(this ILogger<Webhook> logger, WebhookId identifier, Exception exception);
}
