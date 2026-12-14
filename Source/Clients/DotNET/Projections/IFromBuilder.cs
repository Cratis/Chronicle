// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines the builder for building from expressions.
/// </summary>
/// <typeparam name="TReadModel">Read model to build for.</typeparam>
/// <typeparam name="TEvent">Event to build for.</typeparam>
public interface IFromBuilder<TReadModel, TEvent> : IReadModelPropertiesBuilder<TReadModel, TEvent, IFromBuilder<TReadModel, TEvent>>
{
    /// <summary>
    /// Only update an existing, initialized root read model. An event that misses is discarded permanently.
    /// </summary>
    /// <returns>The builder for continuation.</returns>
    IFromBuilder<TReadModel, TEvent> UpdateOnly();
}
