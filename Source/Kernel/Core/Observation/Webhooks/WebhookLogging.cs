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

    [LoggerMessage(LogLevel.Warning, "Automatic replay for webhook '{Identifier}' in namespace '{Namespace}' failed - retrying")]
    internal static partial void RetryingReplayAfterFailure(this ILogger<Webhook> logger, WebhookId identifier, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Automatic replay for webhook '{Identifier}' in namespace '{Namespace}' kept failing - recommending a replay instead")]
    internal static partial void ReplayFailedRecommending(this ILogger<Webhook> logger, WebhookId identifier, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed to complete the replay recommendation for webhook '{Identifier}' in event store '{EventStore}', namespace '{Namespace}'")]
    internal static partial void FailedToCompleteReplayRecommendation(this ILogger<Webhook> logger, WebhookId identifier, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);
}
