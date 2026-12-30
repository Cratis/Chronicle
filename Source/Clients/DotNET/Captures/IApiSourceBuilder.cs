// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures;

/// <summary>
/// Defines the builder for configuring API capture sources.
/// </summary>
/// <remarks>
/// The API source references a configured External Service by name. The base URL and authentication
/// for the connection are configured on the External Service, not on the capture - so no authentication
/// is configured here.
/// </remarks>
public interface IApiSourceBuilder
{
    /// <summary>
    /// Sets how often the API source should be polled.
    /// </summary>
    /// <param name="interval">The poll interval.</param>
    /// <returns>The builder continuation.</returns>
    IApiSourceBuilder PollEvery(string interval);

    /// <summary>
    /// Sets the route to poll on the referenced External Service, relative to its configured base URL.
    /// </summary>
    /// <param name="route">The route to use.</param>
    /// <returns>The builder continuation.</returns>
    IApiSourceBuilder OnRoute(string route);

    /// <summary>
    /// Sets the dot-separated path to the list (or the single instance) in the response, for a response that wraps it in an envelope
    /// such as <c language="json">{ "items": [ ... ] }</c>. Without it the response itself is the list.
    /// </summary>
    /// <param name="path">The path, such as 'items' or 'data.customers'.</param>
    /// <returns>The builder continuation.</returns>
    IApiSourceBuilder SelectFromResponse(string path);

    /// <summary>
    /// Follows the next page's URL found at a path in each response. The URL can be absolute or relative to the external service,
    /// and must stay on the service's origin.
    /// </summary>
    /// <param name="path">The dot-separated path in the response, such as 'paging.next'.</param>
    /// <returns>The builder continuation.</returns>
    IApiSourceBuilder PagedByNextUrl(string path);

    /// <summary>
    /// Follows a next-page token found at a path in each response, sent as a query parameter on the next request.
    /// </summary>
    /// <param name="path">The dot-separated path in the response, such as 'meta.cursor'.</param>
    /// <param name="parameter">The query parameter to send the token as, such as 'cursor'.</param>
    /// <returns>The builder continuation.</returns>
    IApiSourceBuilder PagedByNextToken(string path, string parameter);

    /// <summary>
    /// Follows the <c language="text">rel="next"</c> target of the <c language="text">Link</c> response header.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    IApiSourceBuilder PagedByLinkHeader();

    /// <summary>
    /// Sets the maximum number of pages to follow. Reaching it with more pages remaining fails the poll instead of returning a partial list.
    /// The kernel's <c language="text">Captures:MaximumPages</c> is the upper bound.
    /// </summary>
    /// <param name="pages">The maximum number of pages, at least 1.</param>
    /// <returns>The builder continuation.</returns>
    IApiSourceBuilder MaxPages(int pages);
}
