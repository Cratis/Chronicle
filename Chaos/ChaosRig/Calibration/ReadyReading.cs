// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A readiness response, including transport failures separately from HTTP failures.
/// </summary>
/// <param name="StatusCode">The HTTP status, if one was received.</param>
/// <param name="FirstLine">The first response line, if it could be read.</param>
/// <param name="LatencyMs">Elapsed time to the first line or probe failure.</param>
/// <param name="Error">The probe failure category, if any.</param>
internal sealed record ReadyReading(int? StatusCode, string? FirstLine, double LatencyMs, string? Error);
