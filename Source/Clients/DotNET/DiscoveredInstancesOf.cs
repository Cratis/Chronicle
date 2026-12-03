// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using Cratis.Types;

namespace Cratis.Chronicle;

/// <summary>
/// Represents an <see cref="IInstancesOf{T}"/> for the optional extension points the client discovers in the type universe.
/// </summary>
/// <remarks>
/// Each discovered type is resolved from the service provider on every enumeration, so its lifetime is honored. A discovered
/// type the service provider does not resolve is left out rather than failing, so a host only gets the extensions it registers
/// and the client's own built-in implementations, which the client adds explicitly, never need registering.
/// </remarks>
/// <param name="types">The <see cref="ITypes"/> used for finding the implementations.</param>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/> used for resolving the instances.</param>
/// <typeparam name="T">The type of extension point.</typeparam>
internal sealed class DiscoveredInstancesOf<T>(ITypes types, IServiceProvider serviceProvider) : IInstancesOf<T>
    where T : class
{
    readonly Type[] _types = [.. types.FindMultiple<T>()];

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        foreach (var type in _types)
        {
            if (serviceProvider.GetService(type) is T instance)
            {
                yield return instance;
            }
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
