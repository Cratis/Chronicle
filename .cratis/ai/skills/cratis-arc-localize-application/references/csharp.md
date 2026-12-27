<!-- cratis-ai-managed: skills/cratis-arc-localize-application/references/csharp.md -->
# Localize a C# Arc backend

## Contents

- Enable localization
- What changes on the server
- Refusals
- Text rendered outside a request
- Specs
- Avoid

The frontend steps are in `typescript.md`. Language tags and the resource name below are illustrative.

## Enable localization

Set `ArcOptions.Localization` (or `Cratis:Arc:Localization` in configuration) to the same languages as the frontend's `localization.json`. The host does not read that file; `cratis-l10n check --server path/to/appsettings.json` compares the two (see `policy.md`) and belongs in CI.

```csharp
builder.AddCratisArc(configureOptions: options =>
{
    options.Localization = new()
    {
        SupportedUICultures = ["en", "nb"],
        DefaultUICulture = "en"
    };
});
```

- Use distinct canonical .NET culture names and include the default. Invalid options stop startup.
- Without `Localization` Arc negotiates nothing and sends no `Content-Language`.
- Matching is exact, alias, supported parent, then a unique regional descendant: `nb-NO` selects a supported `nb` and `nb` selects a lone supported `nb-NO`, but `fr-CA` does not select `fr-FR`. Add an alias only when you want one; `Aliases` maps for example `no` to `nb`.
- Default source is `Accept-Language`. Add `Providers` (`QueryString`, `Cookie`, `AcceptLanguage`, in priority order) only when you need them; the cookie provider makes responses non-cacheable.
- The Arc client sends a `_cratisUiCulture` hint on stream URLs for you. If you use ASP.NET Core WebSockets, call `UseWebSockets()` before request localization.
- `UseCratisArc()` installs the middleware. Call `app.UseCratisRequestLocalization()` earlier only when earlier middleware needs the culture. Never run a second request-localization policy.
- The self-hosted `ArcApplication` listener applies the same policy.

Done when a request with `Accept-Language: nb` returns `Content-Language: nb` and an unsupported language returns the default.

## What changes on the server

The selection sets `CultureInfo.CurrentUICulture` for the request only. Formatting stays on `CultureInfo.InvariantCulture` unless you set `FormattingCulture`, and then it is fixed for every request: a client's language never selects a format or a time zone. Do not copy `CurrentUICulture` into `CurrentCulture`.

## Refusals

- The server keeps sending a stable `reason`, `reasonDetail` and English `message`. The client maps these to its catalog. For a refusal the client supplies the text; the server does not render it.
- For translated rule messages to reach the UI, run those rules on the server. See "Server-worded validation messages" in `typescript.md` for the proxy setup.
- For authored validation, use `.WithArcMessage("app.<feature>.<name>", arguments)`. The formatter tries its ID for authored rules, not for recognized framework rules; if the ID cannot be resolved it falls back to the mapped or framework copy, then the server prose. No descriptor mapping is needed for it.
- For a deliberately public exception failure, return `PublicFailureFeedback(messageId, messageArguments)` in the `ExceptionResponse`. It is a different path: the client renders it with `formatMappedFailureFeedback(locale, result)` from `@cratis/arc/localization` (a command form does this for you), only for an eligible failed command result, and shows the surface's generic failure text when the ID cannot be resolved.
- Arguments are public scalars; never put exception text or user input in them. Wording and IDs: `cratis-arc-write-localized-text`.
- For a message the server renders itself, resolve the resource inside a lambda so it is read at validation time, after the culture is known: `.WithMessage(_ => ValidationMessages.NameRequired)`. FluentValidation's built-in messages already follow the UI culture.
- Map a descriptor only when supplying client copy for a refusal without its own ID: give it a stable `reasonDetail` (see `cratis-arc-validate-command`) and a frontend catalog ID. When the server owns the wording (server-worded `.resx` text), the formatter displays it as written. Never make the client branch on message text.

## Text rendered outside a request

A job, reactor or email that must produce translated text itself uses the same catalogs, not `.resx`:

- `cratis-l10n build --catalog-output path/to/catalog.json` writes a portable catalog of the frontend messages instead of the browser loaders, so run it as a separate command next to the ordinary `build`. Ship the catalog with the backend. The portable catalog refuses `date`, `time`, `number, percent`, `selectordinal` and `plural offset:`; keep messages the server renders to plain text, `number`, `plural` and `select`.
- `MessageCatalog.Load(stream)` (`Cratis.Arc.Localization`, at most 1 MiB) returns an immutable catalog to share. `catalog.Render(messageId, arguments, culture)` returns `CatalogMessage(Text, Locale)` or null when no layer has the ID; it reads no ambient culture, so pass the recipient's culture explicitly. The invariant culture starts at the application default.

## Specs

Reference `Cratis.Arc.Testing` and import `Cratis.Arc.Testing.Localization`. For a spec that calls code reading the ambient culture, wrap the call in `using var culture = CultureScope.For("nb");`. It sets both formatting and UI cultures for that flow, including across `await`, and restores both on disposal even if the call throws. Assert the localized behavior without a host.

To test what the host selects, send the language on one request instead. `WithAcceptLanguage` appends to that request's header without changing the client's defaults or the test's culture. For a host configured to support `nb`, an excerpt using the fixture's `HttpClient`:

```csharp
using var request = new HttpRequestMessage(HttpMethod.Get, "/products")
    .WithAcceptLanguage("nb");
using var response = await client.SendAsync(request);

response.Content.Headers.ContentLanguage.Single().ShouldEqual("nb");
```

Assert the response's localized text too if the endpoint renders it. A request-header assertion alone does not test negotiation.

## Avoid

- Setting `DefaultThreadCurrentUICulture` for the process.
- A language list on the server that is incompatible with the frontend list: `check --server path/to/appsettings.json` verifies that every frontend language has a compatible server match, and that the defaults and aliases are compatible; the lists need not be identical.
- Putting personal data or secrets in a refusal message or its arguments: refusals travel to the client and may be logged.
