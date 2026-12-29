// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents a constraint whose reindex was requested while no stored job is certain to rebuild it.
/// </summary>
/// <param name="Name">The <see cref="ConstraintName"/>.</param>
/// <param name="Reason">What the reindex is waiting for.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Events.Constraints.ConstraintReindexWaiting")]
public record ConstraintReindexWaiting([Id(0)] ConstraintName Name, [Id(1)] string Reason);
