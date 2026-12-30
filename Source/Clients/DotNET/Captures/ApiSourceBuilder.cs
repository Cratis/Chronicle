// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures;

/// <summary>
/// Represents an implementation of <see cref="IApiSourceBuilder"/>.
/// </summary>
/// <param name="api">The name of the External Service to observe.</param>
public class ApiSourceBuilder(string api) : IApiSourceBuilder
{
    string? _poll;
    string? _route;
    string? _response;
    string? _paging;
    int? _pages;

    /// <inheritdoc/>
    public IApiSourceBuilder PollEvery(string interval)
    {
        _poll = interval;

        return this;
    }

    /// <inheritdoc/>
    public IApiSourceBuilder OnRoute(string route)
    {
        _route = route;

        return this;
    }

    /// <inheritdoc/>
    public IApiSourceBuilder SelectFromResponse(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _response = path;
        return this;
    }

    /// <inheritdoc/>
    public IApiSourceBuilder PagedByNextUrl(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _paging = $"url {path}";
        return this;
    }

    /// <inheritdoc/>
    public IApiSourceBuilder PagedByNextToken(string path, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(parameter);
        _paging = $"token {path} as {parameter}";
        return this;
    }

    /// <inheritdoc/>
    public IApiSourceBuilder PagedByLinkHeader()
    {
        _paging = "link";
        return this;
    }

    /// <inheritdoc/>
    public IApiSourceBuilder MaxPages(int pages)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pages, 1);
        _pages = pages;
        return this;
    }

    /// <summary>
    /// Builds the <see cref="SourceDefinition"/>.
    /// </summary>
    /// <returns>A new <see cref="SourceDefinition"/>.</returns>
    public SourceDefinition Build() => new(SourceType.Api, Api: api, Poll: _poll, Route: _route, Response: _response, Paging: _paging, Pages: _pages?.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
