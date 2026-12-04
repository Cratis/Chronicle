// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.given;

public class an_authentication_client_interceptor : Specification
{
    protected AuthenticationClientInterceptor _interceptor;
    protected ITokenProvider _tokenProvider;
    protected ILogger<AuthenticationClientInterceptor> _logger;

    void Establish()
    {
        _tokenProvider = Substitute.For<ITokenProvider>();
        _logger = Substitute.For<ILogger<AuthenticationClientInterceptor>>();
        _interceptor = new AuthenticationClientInterceptor(_tokenProvider, _logger);
    }

    /// <summary>
    /// Reads the headers a channel would send for a call, by running the call credentials the way the channel does when it starts the call.
    /// </summary>
    /// <param name="options">The options the call was made with.</param>
    /// <returns>The headers.</returns>
    protected static async Task<Metadata> HeadersSentFor(CallOptions options)
    {
        var headers = new Metadata();
        var reader = new CredentialsReader();
        options.Credentials?.InternalPopulateConfiguration(reader, null);
        foreach (var interceptor in reader.Interceptors)
        {
            await interceptor(new AuthInterceptorContext("http://localhost/TestService", "TestMethod", options.CancellationToken), headers);
        }

        return headers;
    }

    sealed class CredentialsReader : CallCredentialsConfiguratorBase
    {
        public List<AsyncAuthInterceptor> Interceptors { get; } = [];

        public override void SetAsyncAuthInterceptorCredentials(object? state, AsyncAuthInterceptor interceptor) => Interceptors.Add(interceptor);

        public override void SetCompositeCredentials(object? state, IReadOnlyList<CallCredentials> credentials)
        {
            foreach (var credential in credentials)
            {
                credential.InternalPopulateConfiguration(this, state);
            }
        }
    }
}
