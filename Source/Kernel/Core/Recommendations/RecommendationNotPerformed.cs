// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Recommendations;

/// <summary>
/// The exception that is thrown when performing a recommendation had no effect, so the recommendation is kept.
/// </summary>
/// <param name="reason">The reason to show the operator.</param>
public class RecommendationNotPerformed(string reason) : Exception(reason);
