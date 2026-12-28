// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Represents the kernel's answer to a contribution.
/// </summary>
/// <param name="Accepted">Whether the contribution is recorded.</param>
/// <param name="Refusal">Why it was refused.</param>
/// <param name="Constraints">The names of what the live subscription is constrained by, when the refusal is <see cref="ContributionRefusal.Constrained"/>.</param>
/// <param name="Ready">Whether the subscription was ready within the kernel's wait.</param>
internal record ContributionResult(bool Accepted, ContributionRefusal Refusal, IReadOnlyCollection<string> Constraints, bool Ready);
