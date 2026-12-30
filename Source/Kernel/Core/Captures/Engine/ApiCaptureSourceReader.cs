// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Web;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Sinks;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Represents an implementation of <see cref="ICaptureSourceReader"/> for API sources -
/// polling an HTTP external service for its current items while keeping requests on that service's origin,
/// or a gRPC external service through <see cref="IGrpcCaptureSourceReader"/>.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for resolving the external service.</param>
/// <param name="httpClientFactory"><see cref="IExternalServiceHttpClientFactory"/> for creating clients for the external service.</param>
/// <param name="grpcReader"><see cref="IGrpcCaptureSourceReader"/> for reading a gRPC external service.</param>
/// <param name="options">The kernel options containing the capture response budget.</param>
[Singleton]
public partial class ApiCaptureSourceReader(
    IStorage storage,
    IExternalServiceHttpClientFactory httpClientFactory,
    IGrpcCaptureSourceReader grpcReader,
    IOptions<ChronicleOptions> options) : ICaptureSourceReader
{
    /// <inheritdoc/>
    public SourceType Type => SourceType.Api;

    [GeneratedRegex(@"<(?<target>[^>]*)>(?<params>[^,<]*)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LinkPattern { get; }

    [GeneratedRegex(@";\s*rel\s*=\s*(""[^""]*\bnext\b[^""]*""|next\b)", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RelNext { get; }

    /// <inheritdoc/>
    public async Task<IEnumerable<JsonObject>> Read(EventStoreName eventStore, SourceDefinition source)
    {
        var externalServices = await storage.GetEventStore(eventStore).ExternalServices.GetAll();
        var externalService = externalServices.FirstOrDefault(service => service.Name == new ExternalServiceName(source.Api ?? string.Empty))
            ?? throw new MissingExternalServiceForCapture(source.Api ?? string.Empty);

        if (externalService.Endpoint.Type == ExternalServiceEndpointType.Grpc)
        {
            return await grpcReader.Read(eventStore, externalService, source.Route);
        }

        if (!CapturePaging.TryParse(source.Paging, out var paging, out var problem))
        {
            throw new CaptureResponseUnusable(externalService.Name, problem);
        }

        var limit = options.Value.Captures.MaximumPages;
        if (int.TryParse(source.Pages, out var requested) && requested > 0)
        {
            limit = Math.Min(limit, requested);
        }

        using var client = await httpClientFactory.Create(externalService);
        var service = externalService.Name;
        var first = CaptureRoute.Resolve(service.Value, client.BaseAddress, source.Route);
        var items = new List<JsonObject>();
        var visited = new HashSet<Uri> { first };
        var target = first;

        for (var page = 1; ; page++)
        {
            var (node, link) = await ReadPage(client, eventStore, service, target);
            items.AddRange(ItemsOf(node, source.Response, service));

            var next = NextPage(paging, node, link, first, target, client.BaseAddress, service);
            if (next is null)
            {
                return items;
            }

            if (page >= limit)
            {
                throw new CapturePageLimitReached(service, limit);
            }

            if (!visited.Add(next))
            {
                throw new CaptureResponseUnusable(service, $"the next page '{next}' was already read, so paging would never end.");
            }

            target = next;
        }
    }

    static JsonObject[] ItemsOf(JsonNode? response, string? path, ExternalServiceName service) =>
        ExternalServiceRequestShape.Walk(response, path ?? string.Empty, () => new CaptureResponseUnusable(service, $"the response has no '{path}'.")) switch
        {
            JsonArray array => array.OfType<JsonObject>().ToArray(),
            JsonObject @object => [@object],
            _ => []
        };

    static Uri? NextPage(CapturePaging paging, JsonNode? body, string? link, Uri first, Uri current, Uri? baseAddress, ExternalServiceName service)
    {
        switch (paging.Style)
        {
            case CapturePagingStyle.Url:
                return TextAt(body, paging.Path, service) is { } url ? CaptureRoute.Resolve(service.Value, baseAddress, url) : null;
            case CapturePagingStyle.Token:
                return TextAt(body, paging.Path, service) is { } token ? WithQuery(first, paging.Parameter, token) : null;
            case CapturePagingStyle.Link:
                return link is not null ? CaptureRoute.Resolve(service.Value, baseAddress, new Uri(current, link).AbsoluteUri) : null;
            default:
                return null;
        }
    }

    static string? TextAt(JsonNode? body, string path, ExternalServiceName service)
    {
        var node = ExternalServiceRequestShape.Walk(body, path, () => new CaptureResponseUnusable(service, $"the response has no '{path}' to find the next page at."));
        var text = node switch
        {
            null => null,
            JsonValue value when value.GetValueKind() == JsonValueKind.Null => null,
            JsonValue value when value.TryGetValue<string>(out var @string) => @string,
            JsonValue value => value.ToJsonString(),
            _ => throw new CaptureResponseUnusable(service, $"'{path}' is not a text or a number, so it cannot point to the next page.")
        };

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    static Uri WithQuery(Uri target, string name, string value)
    {
        var builder = new UriBuilder(target);
        var query = HttpUtility.ParseQueryString(builder.Query);
        query[name] = value;
        builder.Query = query.ToString();
        return builder.Uri;
    }

    static string? NextLink(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            foreach (Match match in LinkPattern.Matches(value))
            {
                var relations = match.Groups["params"].Value;
                if (RelNext.IsMatch(relations))
                {
                    return match.Groups["target"].Value;
                }
            }
        }

        return null;
    }

    static async Task<JsonNode?> ReadJson(HttpContent content, ExternalServiceName service, int limit, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > limit)
        {
            throw new CaptureResponseTooLarge(service, limit);
        }

        var stream = await content.ReadAsStreamAsync(cancellationToken);
        await using var body = new MemoryStream();
        var buffer = new byte[8192];
        var remaining = limit;
        while (true)
        {
            // Read at most one byte past the budget to distinguish an exact fit from overflow.
            var count = (int)Math.Min(buffer.Length, (long)remaining + 1);
            var read = await stream.ReadAsync(buffer.AsMemory(0, count), cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (read > remaining)
            {
                throw new CaptureResponseTooLarge(service, limit);
            }

            body.Write(buffer.AsSpan(0, read));
            remaining -= read;
        }

        return await ParseBody(content, body.GetBuffer(), (int)body.Length, cancellationToken);
    }

    static async Task<JsonNode?> ParseBody(HttpContent content, byte[] bytes, int length, CancellationToken cancellationToken)
    {
        var charset = content.Headers.ContentType?.CharSet;
        var isUtf8 = charset is null || string.Equals(charset, "utf-8", StringComparison.OrdinalIgnoreCase);
        var startsWithAscii = length == 0 || bytes[0] is > 0 and < 0x80;
        if (isUtf8 && startsWithAscii)
        {
            return JsonNode.Parse(bytes.AsSpan(0, length));
        }

        // Preserve charset and BOM handling for responses that cannot be parsed directly as UTF-8.
        using var encoded = new ByteArrayContent(bytes, 0, length);
        encoded.Headers.ContentType = content.Headers.ContentType;
        return JsonNode.Parse(await encoded.ReadAsStringAsync(cancellationToken));
    }

    async Task<(JsonNode? Body, string? Link)> ReadPage(HttpClient client, EventStoreName eventStore, ExternalServiceName service, Uri target)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, target);
        request.Options.Set(WebhookRequestOptions.EventStore, eventStore);

        // With ResponseHeadersRead, HttpClient.Timeout alone no longer covers reading the body.
        using var timeout = new CancellationTokenSource(client.Timeout);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();

        var body = await ReadJson(response.Content, service, options.Value.Captures.MaximumResponseBytes, timeout.Token);
        return (body, NextLink(response));
    }
}
