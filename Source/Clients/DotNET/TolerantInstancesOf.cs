// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle;

/// <summary>
/// Represents an implementation of <see cref="IInstancesOf{T}"/> for a discovery set that mixes types the
/// container is expected to construct with types a built-in consumer constructs itself.
/// </summary>
/// <remarks>
/// Discovery finds every type implementing <typeparamref name="T"/>, including Chronicle's own built-in
/// implementations that are never registered because their consumer constructs them directly (so it can
/// put them first, or pass them constructor arguments discovery cannot supply). <see cref="InstancesOf{T}"/>
/// requires every discovered type to resolve; this skips the ones the container was never asked to construct
/// instead of failing on them.
/// </remarks>
/// <typeparam name="T">Base type to discover for - must be an abstract class or an interface.</typeparam>
/// <param name="types"><see cref="ITypes"/> used for finding types.</param>
/// <param name="serviceProvider"><see cref="IServiceProvider"/> used for resolving instances of the discovered types.</param>
internal sealed class TolerantInstancesOf<T>(ITypes types, IServiceProvider serviceProvider) : IInstancesOf<T>
    where T : class
{
    readonly IEnumerable<Type> _types = types.FindMultiple<T>();

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        foreach (var type in _types)
        {
            if (serviceProvider.GetService(type) is T instance) yield return instance;
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
