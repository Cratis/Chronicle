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
/// <param name="managedIdentityTokens">The <see cref="IManagedIdentityTokens"/> acquiring tokens for managed and workload identity.</param>
/// <param name="targetPolicy">The <see cref="IExternalServiceTargetPolicy"/> deciding which identities, scopes and hosts the operator approved. Without it managed identity is refused.</param>
[Singleton]
public class ExternalServiceHttpClientFactory(
    IHttpClientFactory httpClientFactory,
    [FromKeyedServices(ExternalServiceHttpClientFactory.HttpClientName)] IOAuthClient oAuthClient,
    IManagedIdentityTokens managedIdentityTokens,
    IExternalServiceTargetPolicy? targetPolicy = null) : IExternalServiceHttpClientFactory
{
    /// <summary>
    /// The name of the <see cref="HttpClient"/> to use.
    /// </summary>
    public const string HttpClientName = "external-service";

    /// <summary>
    /// Initializes a factory for hosts without managed identity token acquisition.
    /// </summary>
    /// <param name="httpClientFactory">The <see cref="IHttpClientFactory"/>.</param>
    /// <param name="oAuthClient">The <see cref="IOAuthClient"/> using the external-service destination policy.</param>
    public ExternalServiceHttpClientFactory(IHttpClientFactory httpClientFactory, IOAuthClient oAuthClient)
        : this(httpClientFactory, oAuthClient, new ManagedIdentityTokens())
    {
    }

    /// <inheritdoc/>
    public Task<HttpClient> Create(ExternalServiceDefinition externalService)
    {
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
            _ => { },
            managedIdentity => client = TokenHttpMessageHandler.CreateClient(
                client,
                (eventStore, cancellation) =>
                {
                    if (targetPolicy?.CheckManagedIdentity(managedIdentity, http.Url, eventStore ?? ExternalServiceEventStoreScope.Current).IsAllowed != true)
                    {
                        throw new ManagedIdentityExternalServiceNotAllowed(externalService.Name);
                    }

                    return managedIdentityTokens.AcquireToken(managedIdentity, cancellation);
                },
                token => managedIdentityTokens.Invalidate(managedIdentity, token)));

        foreach (var header in http.Headers)
        {
            CustomHttpHeaders.Add(client.DefaultRequestHeaders, header.Key, header.Value);
        }

        return Task.FromResult(client);
    }
}
