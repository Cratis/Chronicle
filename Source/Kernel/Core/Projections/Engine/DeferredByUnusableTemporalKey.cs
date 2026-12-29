// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// An ancestor's temporal key is unusable, but a later parent event can release this child.
/// </summary>
/// <param name="Future">The projection future for the waiting child.</param>
/// <param name="Unusable">The temporal key failure encountered during resolution.</param>
internal sealed record DeferredByUnusableTemporalKey(ProjectionFuture Future, UnusableTemporalKey Unusable) : DeferredKey(Future);
