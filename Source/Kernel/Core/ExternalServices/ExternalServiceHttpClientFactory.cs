// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Http.Headers;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Helpers;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents an implementation of <see cref="IExternalServiceHttpClientFactory"/>.
/// </summary>
/// <param name="httpClientFactory">The <see cref="IHttpClientFactory"/>.</param>
/// <param name="oAuthClient">The <see cref="IOAuthClient"/> using the external-service destination policy.</param>
/// <param name="secrets">The <see cref="IExternalServiceSecrets"/> decrypting the stored credentials.</param>
[Singleton]
public class ExternalServiceHttpClientFactory(
    IHttpClientFactory httpClientFactory,
    [FromKeyedServices(ExternalServiceHttpClientFactory.HttpClientName)] IOAuthClient oAuthClient,
    IExternalServiceSecrets secrets) : IExternalServiceHttpClientFactory
{
    /// <summary>
    /// The name of the <see cref="HttpClient"/> to use.
    /// </summary>
    public const string HttpClientName = "external-service";

    /// <inheritdoc/>
    public Task<HttpClient> Create(ExternalServiceDefinition externalService)
    {
        // The credentials are stored encrypted and are in clear text only here, for the lifetime of the client.
        externalService = secrets.Reveal(externalService);
        if (externalService.Endpoint.Http is not { } http)
        {
            throw new ExternalServiceIsNotAnHttpService(externalService.Name);
        }

        var client = httpClientFactory.CreateClient(HttpClientName);

        if (Uri.TryCreate(http.Url, UriKind.Absolute, out var uri))
        {
            client.BaseAddress = uri;
        }

        http.Authorization.Switch(
            basic =>
            {
                var value = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{basic.Username}:{basic.Password}"));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", value);
            },
            bearer => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer.Token),
            oAuth => client = OAuthHttpMessageHandler.CreateClient(client, oAuth, oAuthClient),
            _ => { });

        foreach (var header in http.Headers)
        {
            CustomHttpHeaders.Add(client.DefaultRequestHeaders, header.Key, header.Value);
        }

        return Task.FromResult(client);
    }
}
