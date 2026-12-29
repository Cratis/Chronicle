// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Extension methods for finding the named sink a type stores to.
/// </summary>
public static class SinkTypeExtensions
{
    /// <summary>
    /// Get the name of the sink a type declares with <see cref="SinkAttribute"/>.
    /// </summary>
    /// <param name="type">The type to get for.</param>
    /// <returns>The name, or null when the type declares none.</returns>
    public static string? GetSinkName(this Type type) =>
        type.GetCustomAttribute<SinkAttribute>() is { Name: { } name } && !string.IsNullOrWhiteSpace(name) ? name.Trim() : null;

    /// <summary>
    /// Get the external service a type declares as its storage with <see cref="ExternalServiceSinkAttribute"/>.
    /// </summary>
    /// <param name="type">The type to get for.</param>
    /// <returns>The <see cref="ExternalServiceSinkAttribute"/>, or null when the type is not stored in an external service.</returns>
    public static ExternalServiceSinkAttribute? GetExternalServiceSink(this Type type) =>
        type.GetCustomAttribute<ExternalServiceSinkAttribute>();

    /// <summary>
    /// Convert the declaration of an external service sink to its contract.
    /// </summary>
    /// <param name="attribute">The <see cref="ExternalServiceSinkAttribute"/>.</param>
    /// <param name="readModelType">The read model type, which can declare further services with <see cref="ExternalServiceSinkThenAttribute"/>.</param>
    /// <returns>The contract the kernel receives.</returns>
    public static Contracts.Sinks.ExternalServiceSinkConfiguration ToContract(this ExternalServiceSinkAttribute attribute, Type readModelType)
    {
        var contract = attribute.ToContract();
        contract.Then =
        [
            .. readModelType.GetCustomAttributes<ExternalServiceSinkThenAttribute>()
                .OrderBy(_ => _.Order)
                .Select(_ => new Contracts.Sinks.ExternalServiceSinkTarget
                {
                    Service = _.Service.Trim(),
                    Upsert = _.Upsert.Trim(),
                    Remove = string.IsNullOrWhiteSpace(_.Remove) ? null : _.Remove.Trim(),
                    Read = string.IsNullOrWhiteSpace(_.Read) ? null : _.Read.Trim()
                })
        ];
        return contract;
    }

    /// <summary>
    /// Converts the attribute to the contract, without the further services declared with <see cref="ExternalServiceSinkThenAttribute"/>.
    /// </summary>
    /// <param name="attribute">The <see cref="ExternalServiceSinkAttribute"/>.</param>
    /// <returns>The contract.</returns>
    public static Contracts.Sinks.ExternalServiceSinkConfiguration ToContract(this ExternalServiceSinkAttribute attribute) =>
        new()
        {
            Service = attribute.Service.Trim(),
            Upsert = attribute.Upsert.Trim(),
            Remove = string.IsNullOrWhiteSpace(attribute.Remove) ? null : attribute.Remove.Trim(),
            Read = string.IsNullOrWhiteSpace(attribute.Read) ? null : attribute.Read.Trim(),
            Replay = (Contracts.Sinks.ExternalServiceReplay)(int)attribute.Replay
        };
}
