// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Concurrent;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle;

/// <summary>
/// Represents an <see cref="IInstancesOf{T}"/> for the extension points the client discovers in the type universe.
/// </summary>
/// <remarks>
/// A discovered type registered in the service provider is resolved from it on every enumeration, so its lifetime is
/// honored. A discovered type that is not registered is created once, with its dependencies taken from the service
/// provider, and reused. Hosts do not have to register the client's own implementations, nor every discovered type.
/// </remarks>
/// <param name="types">The <see cref="ITypes"/> used for finding the implementations.</param>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/> used for resolving or creating the instances.</param>
/// <typeparam name="T">The type of extension point.</typeparam>
internal sealed class DiscoveredInstancesOf<T>(ITypes types, IServiceProvider serviceProvider) : IInstancesOf<T>
    where T : class
{
    readonly Type[] _types = [.. types.FindMultiple<T>()];
    readonly ConcurrentDictionary<Type, T> _created = new();

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        foreach (var type in _types)
        {
            yield return Resolve(type);
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    T Resolve(Type type) =>
        serviceProvider.GetService(type) as T ??
        _created.GetOrAdd(type, static (type, serviceProvider) => (T)ActivatorUtilities.CreateInstance(serviceProvider, type), serviceProvider);
}
