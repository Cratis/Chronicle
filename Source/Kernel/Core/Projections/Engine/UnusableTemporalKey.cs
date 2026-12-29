// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// A present key value could not be converted to its declared date or time type.
/// </summary>
/// <param name="Property">The property being resolved.</param>
/// <param name="SourceType">The source type name.</param>
/// <param name="TargetType">The target type name.</param>
internal sealed record UnusableTemporalKey(string Property, string SourceType, string TargetType) : UnresolvableKey;
