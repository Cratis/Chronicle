// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Webhooks.Signing;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.DependencyInjection;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using WebhookEvents = Cratis.Chronicle.Concepts.Observation.Webhooks.EventsToObserve;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Represents an implementation of <see cref="IWebhookMediator"/>.
/// </summary>
/// <param name="webhookHttpClientFactory">The <see cref="IWebhookHttpClientFactory"/>.</param>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/>.</param>
/// <param name="options">Webhook delivery defaults.</param>
/// <param name="logger">Delivery logging.</param>
/// <param name="signer">The delivery signer.</param>
/// <param name="timeProvider">The attempt clock.</param>
[Singleton]
public class WebhookMediator(IWebhookHttpClientFactory webhookHttpClientFactory, JsonSerializerOptions jsonSerializerOptions, IOptions<ChronicleOptions>? options = null, ILogger<WebhookMediator>? logger = null, IWebhookDeliverySigner? signer = null, TimeProvider? timeProvider = null) : IWebhookMediator
{
    readonly WebhookDeliveryMetrics _metrics = new(options?.Value?.Telemetry.MetricNames ?? MetricNames.Legacy);

    /// <inheritdoc/>
    public async Task<Catch> OnNext(EventStoreName? eventStore, WebhookTarget webhookTarget, Key partition, IEnumerable<AppendedEvent> events, string? accessToken = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var result = await Deliver(eventStore, webhookTarget, partition, events, accessToken, timeout, cancellationToken: cancellationToken);
        return result.IsSuccess ? Catch.Success() : Catch.Failed(result.Error!);
    }

    /// <inheritdoc/>
    public async Task<WebhookDeliveryResult> Deliver(EventStoreName? eventStore, WebhookTarget webhookTarget, Key partition, IEnumerable<AppendedEvent> events, string? accessToken = null, TimeSpan? timeout = null, WebhookMessageIdentity? signingIdentity = null, CancellationToken cancellationToken = default)
    {
        using var deadline = CreateDeadline(timeout, cancellationToken);

        var batch = events.ToArray();
        try
        {
            var httpClient = webhookHttpClientFactory.Create(webhookTarget, accessToken);
            using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty)
            {
                Content = JsonContent.Create(new WebhookEvents(partition.ToString(), batch.Select(@event => PublicEventContentRedactor.Redact(@event, jsonSerializerOptions)).ToArray()), options: jsonSerializerOptions)
            };
            if (eventStore is not null) request.Options.Set(WebhookRequestOptions.EventStore, eventStore);
            if (signingIdentity is not null) await SignRequest(request, eventStore, signingIdentity, deadline.Token);
            using var response = await httpClient.SendAsync(request, deadline.Token);
            if (IsSignedRedirect(signingIdentity, response))
            {
                return WebhookDeliveryErrors.FromException(webhookTarget, new WebhookSigningUnavailable(), null);
            }
            if (!response.IsSuccessStatusCode)
            {
                return DeliveryRejected(response, webhookTarget, batch);
            }

            return new(batch.LastOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable);
        }
        catch (BrokenCircuitException error)
        {
            return CircuitOpen(webhookTarget, error, batch);
        }
        catch (Exception error)
        {
            return WebhookDeliveryErrors.FromException(webhookTarget, error, FindTargetRejection(error));
        }
    }

    /// <summary>
    /// Gets a valid receiver-provided retry deadline without applying delivery-specific limits.
    /// </summary>
    /// <param name="response">The receiver response.</param>
    /// <param name="maximumSeconds">The maximum permitted delay in seconds.</param>
    /// <returns>The retry deadline, or null for an invalid or expired header.</returns>
    internal static DateTimeOffset? GetRetryAfter(HttpResponseMessage response, int maximumSeconds = 24 * 60 * 60)
    {
        if (!response.Headers.TryGetValues("Retry-After", out var values)) return null;
        var value = values.FirstOrDefault();
        var now = DateTimeOffset.UtcNow;
        var maximum = TimeSpan.FromSeconds(Math.Max(1, maximumSeconds));
        if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            return now + TimeSpan.FromSeconds(Math.Clamp(seconds, 1, (long)maximum.TotalSeconds));
        }

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) && date > now)
        {
            return date - now > maximum ? now + maximum : date;
        }

        return null;
    }

    static CancellationTokenSource CreateDeadline(TimeSpan? timeout, CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout is { } duration && duration > TimeSpan.Zero)
        {
            deadline.CancelAfter(duration);
        }

        return deadline;
    }

    static bool IsConfigurationRejection(HttpStatusCode statusCode) =>
        (int)statusCode is >= 400 and < 500 && statusCode is not HttpStatusCode.RequestTimeout and not HttpStatusCode.TooManyRequests;

    static bool IsSignedRedirect(WebhookMessageIdentity? identity, HttpResponseMessage response) =>
        identity is not null && (int)response.StatusCode is >= 300 and < 400;

    static void SetSigningHeader(HttpRequestMessage request, string name, string value)
    {
        request.Headers.Remove(name);
        request.Headers.Add(name, value);
    }

    static WebhookTargetRejected? FindTargetRejection(Exception error)
    {
        if (error is WebhookTargetRejected rejection) return rejection;
        if (error is AggregateException aggregate)
        {
            return aggregate.InnerExceptions.Select(FindTargetRejection).FirstOrDefault(rejection => rejection is not null);
        }

        return error.InnerException is { } inner ? FindTargetRejection(inner) : null;
    }

    async Task SignRequest(HttpRequestMessage request, EventStoreName? eventStore, WebhookMessageIdentity identity, CancellationToken cancellationToken)
    {
        try
        {
            var signingStore = eventStore ?? throw new WebhookSigningUnavailable();
            if (signingStore != identity.EventStore) throw new WebhookSigningUnavailable();

            // Buffer once, sign those bytes, and send that same buffer without another serialization.
            var body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            request.Content.Dispose();
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
            var messageId = WebhookMessageIds.For(identity);
            await ApplySignature(request, signingStore, messageId, body, cancellationToken);
            request.Options.Set(WebhookRequestOptions.Resign, (retry, token) => ApplySignature(retry, signingStore, messageId, body, token));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            throw new WebhookSigningUnavailable();
        }
    }

    async Task ApplySignature(HttpRequestMessage request, EventStoreName eventStore, string messageId, byte[] body, CancellationToken cancellationToken)
    {
        try
        {
            var deliverySigner = signer ?? throw new WebhookSigningUnavailable();
            var timestamp = (timeProvider ?? TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
            var signature = await deliverySigner.Sign(eventStore, messageId, timestamp, body, cancellationToken);
            SetSigningHeader(request, "webhook-id", signature.Id);
            SetSigningHeader(request, "webhook-timestamp", signature.Timestamp);
            SetSigningHeader(request, "webhook-signature", signature.Signature);
            SetSigningHeader(request, "Cratis-Key-Id", signature.KeyId);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            throw new WebhookSigningUnavailable();
        }
    }

    WebhookDeliveryResult CircuitOpen(WebhookTarget webhookTarget, BrokenCircuitException error, AppendedEvent[] batch)
    {
        var now = DateTimeOffset.UtcNow;
        var delay = error.RetryAfter ?? TimeSpan.FromSeconds(options?.Value.Webhooks.CircuitBreakerBreakDurationSeconds ?? 15);
        var authority = WebhookDiagnostics.Authority(webhookTarget.Url);
        _metrics.CircuitRejected(authority);
        (logger ?? NullLogger<WebhookMediator>.Instance).TargetUnavailable(authority, now + delay);
        return new(EventSequenceNumber.Unavailable, WebhookDeliveryErrors.SafeError(webhookTarget, error), new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now + delay, batch.FirstOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.First));
    }

    DateTimeOffset? GetDeferralDeadline(HttpResponseMessage response) =>
        response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable
            ? GetRetryAfter(response, options?.Value.Webhooks.MaximumRetryAfterSeconds ?? 24 * 60 * 60)
            : null;

    WebhookDeliveryResult DeliveryRejected(HttpResponseMessage response, WebhookTarget target, AppendedEvent[] batch)
    {
        var error = WebhookDeliveryErrors.ForResponse(target, response);
        var authority = WebhookDiagnostics.Authority(target.Url);
        var deliveryLogger = logger ?? NullLogger<WebhookMediator>.Instance;
        if (GetDeferralDeadline(response) is { } until)
        {
            var now = DateTimeOffset.UtcNow;
            deliveryLogger.TargetRateLimited(authority, (int)response.StatusCode, until);
            return new(EventSequenceNumber.Unavailable, error, new(Guid.NewGuid(), PartitionDeferralReason.RetryAfter, now, until, batch.FirstOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.First));
        }

        if (response.StatusCode == HttpStatusCode.Gone)
        {
            deliveryLogger.TargetGone(authority);
            return new(EventSequenceNumber.Unavailable, error) { FailurePolicy = WebhookDeliveryFailurePolicy.ParkPartition };
        }

        if (IsConfigurationRejection(response.StatusCode))
        {
            deliveryLogger.TargetConfigurationRejected(authority, (int)response.StatusCode);
            return new(EventSequenceNumber.Unavailable, error) { FailurePolicy = WebhookDeliveryFailurePolicy.PauseObserver };
        }

        return new(EventSequenceNumber.Unavailable, error);
    }
}
