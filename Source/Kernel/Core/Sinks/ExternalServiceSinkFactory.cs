// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents an implementation of <see cref="ISinkFactory"/> for <see cref="ExternalServiceSink"/>.
/// </summary>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/>; collaborators are resolved lazily because storage itself depends on the sink factories.</param>
public class ExternalServiceSinkFactory(IServiceProvider serviceProvider) : ISinkFactory
{
    static readonly ExternalServiceEchoBreaker _breaker = new();

    /// <inheritdoc/>
    public SinkTypeId TypeId => WellKnownSinkTypes.ExternalService;

    /// <inheritdoc/>
    public ISink CreateFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel)
    {
        readModel.Sink.EnsureReadModelSupported();
        ExternalServiceSinkValidator.EnsureDeclaration(readModel);

        return new ExternalServiceSink(
            eventStore,
            @namespace,
            readModel,
            readModel.Sink.ExternalService!,
            serviceProvider.GetRequiredService<IExternalServiceTransports>(),
            serviceProvider.GetRequiredService<IExpandoObjectConverter>(),
            _breaker);
    }
}
