// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Attribute to write the state of a read model to a further external service, after the one <see cref="ExternalServiceSinkAttribute"/> names.
/// </summary>
/// <remarks>
/// The services are written in the order given, so a resource is there before what depends on it. A removal goes the other way: the last service first,
/// so what depends on another resource is gone before the resource it depends on. Every service needs a read operation, because the state is read back before it is changed.
/// </remarks>
/// <param name="order">The position after the first service; services with a lower number are written first.</param>
/// <param name="service">The name of the registered external service.</param>
/// <param name="upsert">The name of the operation that creates or replaces an instance.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true)]
public sealed class ExternalServiceSinkThenAttribute(int order, string service, string upsert) : Attribute
{
    /// <summary>
    /// Gets the position after the first service.
    /// </summary>
    public int Order { get; } = order;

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
    /// Gets or sets the name of the operation that reads an instance back. Required.
    /// </summary>
    public string? Read { get; set; }
}
