// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Stores a read model, projected or reduced, in an external HTTP or gRPC service instead of in Chronicle. The external service
/// is the storage: nothing is materialized in Chronicle, and the read model is in the shape the service expects.
/// </summary>
/// <remarks>
/// The service and its named operations are registered with <see cref="ExternalServices.IExternalServices"/>. The service must allow writes.
/// A stateful read model or reducer needs a read operation, so previous state is read back from the service.
/// </remarks>
/// <param name="service">The name of the registered external service.</param>
/// <param name="upsert">The name of the operation that creates or replaces an instance.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false)]
public sealed class ExternalServiceSinkAttribute(string service, string upsert) : Attribute
{
    /// <summary>
    /// Gets the name of the registered external service.
    /// </summary>
    public string Service { get; } = service;

    /// <summary>
    /// Gets the name of the operation that creates or replaces an instance.
    /// </summary>
    public string Upsert { get; } = upsert;

    /// <summary>
    /// Gets or sets the name of the operation that removes an instance. Without it, removals are refused.
    /// </summary>
    public string? Remove { get; set; }

    /// <summary>
    /// Gets or sets the name of the operation that reads an instance back. Needed by stateful read models and reducers.
    /// </summary>
    public string? Read { get; set; }

    /// <summary>
    /// Gets or sets whether the state can be replayed. When it cannot, the observer is not replayable.
    /// </summary>
    public ExternalServiceReplay Replay { get; set; } = ExternalServiceReplay.Allowed;
}
