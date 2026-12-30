// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// The exception that is thrown when a capture reaches its page limit and the source still has more pages, so reading on
/// would be cut off and changes beyond the limit would silently never be seen.
/// </summary>
/// <param name="service">The name of the external service.</param>
/// <param name="limit">The number of pages that was allowed.</param>
public class CapturePageLimitReached(ExternalServiceName service, int limit)
    : Exception($"The capture of external service '{service}' still has more pages after {limit} pages. Raise 'pages' (up to Captures.MaximumPages) or fix the paging; the snapshot is not used because it would be incomplete.");
