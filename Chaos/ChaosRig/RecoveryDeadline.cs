// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Captures when the kernel next permits a recovery action.
/// </summary>
/// <param name="Kind">The source of the deadline.</param>
/// <param name="EligibleAt">The earliest time that action can run.</param>
internal sealed record RecoveryDeadline(string Kind, DateTimeOffset EligibleAt);
