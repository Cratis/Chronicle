// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.given;

public class a_paged_source : an_api_capture_source_reader
{
    protected List<Uri> _requested;
    protected Dictionary<string, (string Body, Dictionary<string, string> Headers)> _pages;

    void Establish()
    {
        _requested = [];
        _pages = [];
        _respond = request =>
        {
            _requested.Add(request.RequestUri);
            if (!_pages.TryGetValue(request.RequestUri.PathAndQuery, out var page))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(page.Body) };
            foreach (var header in page.Headers)
            {
                response.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            return response;
        };
    }

    protected void Page(string pathAndQuery, string body, string? link = null) =>
        _pages[pathAndQuery] = (body, link is null ? [] : new() { ["Link"] = link });
}
