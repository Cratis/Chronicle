<!-- cratis-ai-managed: skills/cratis-showrunner-herald/references/csharp-templates-and-images.md -->
# Herald templates and images

## Contents

- Folder layout
- Manifest
- Template
- Placeholders
- Rendering rules
- Languages
- Images
- Authoring for mail clients

## Folder layout

The templates folder holds, per kind, a manifest and one template per language. The images folder is separate in configuration and can sit inside the templates folder.

```
Emails/
  invitation.json          the values the invitation email accepts
  invitation.en.html       English
  invitation.nb.html       Norwegian
  images/
    logo.png
```

A kind is lowercase letters, digits and dashes, starting with a letter or digit. The files are read each time an email is rendered, at send and again at delivery, so an edit applies to emails already queued.

## Manifest

`{kind}.json` declares every value the email accepts:

```json
{
  "values": [
    { "name": "invitation.link", "required": true },
    "invitation.expiresAt",
    "inviter.name",
    "inviter.message"
  ]
}
```

- An omitted `values` property declares no values. JSON comments and trailing commas are accepted.
- A plain string, or an object without `"required": true`, is an optional value; an optional value that is not given is empty.
- A name is dotted segments of letters, digits and underscores, each segment starting with a letter.
- A name cannot be both a value and a group (`inviter` and `inviter.name`), cannot be declared twice, and cannot start with `look.`. Leave `look` itself free too: Herald uses it as the group for `look.brandColor` and `look.footer`.

## Template

A template starts with a header between two lines of three dashes, then email-ready HTML. The header holds `subject` (required) and optionally `preview`, the text mail clients show beside the subject; any other key is refused. Both may use placeholders.

```html
---
subject: {{inviter.name}} invited you to Ledger
preview: Accept the invitation before {{date invitation.expiresAt "d MMMM"}}
---
<html>
<head>
  <style>
    .button { background-color: {{look.brandColor}}; color: #ffffff; padding: 12px 24px; text-decoration: none; }
  </style>
</head>
<body>
  <table role="presentation" width="600" align="center"><tr><td>
    <img src="cid:logo.png" alt="Ledger" width="120">
    <p>{{inviter.name}} invited you to Ledger.</p>
    {{#if inviter.message}}<blockquote>{{inviter.message}}</blockquote>{{/if}}
    <a class="button" href="{{invitation.link}}">Accept the invitation</a>
    <p>{{look.footer}}</p>
  </td></tr></table>
</body>
</html>
```

## Placeholders

Templates are Handlebars rendered in strict mode with only these constructs:

| Construct | Meaning |
| --- | --- |
| `{{invitation.link}}` | A declared value, `{{look.brandColor}}` or `{{look.footer}}`. HTML-encoded in the body. |
| `{{#if inviter.message}}…{{else}}…{{/if}}` | Shows a section only when the value is not empty. |
| `{{date invitation.expiresAt "d MMMM"}}` | Formats a value given as ISO 8601 (`2026-11-15` or `2026-11-15T10:30:00Z`) with a .NET custom date format, in the culture of the template's language: `15 November` in English and `15 november` in Norwegian. Use `"d. MMMM"` in a Norwegian template for `15. november`. An empty value renders nothing. |
| `{{! note }}` | A comment; renders nothing. |

Everything else is refused when the template is read, with a message naming the email and the placeholder: triple braces (unescaped output), partials, other helpers, and any value the manifest does not declare. Encoding cannot be switched off, and a misspelled value is an error, never an empty space.

## Rendering rules

- An undeclared value in the request, or a required value that is missing or blank, stops the email before it is queued.
- Every value in the body is HTML-encoded, including quotes inside attributes, so `"` in a link cannot end the attribute.
- The subject is plain text, collapsed to one line. The preview is plain text, then encoded into a hidden block at the start of the body.
- Rules in the `<style>` element are moved into `style` attributes, because many clients ignore a style element; the element stays, so media queries such as `@media (prefers-color-scheme: dark)` still reach the clients that read them.
- The plain-text alternative is generated from the HTML: paragraphs and list items on their own lines, links as `text (address)`, images as their `alt` text.

## Languages

Herald uses the requested language (the default if omitted or empty), then the base before the first hyphen (`nb-NO` → `nb`), then the default. Lookup validates both the requested and default names for syntax: two or three letters, optionally followed by hyphen-separated segments of two to eight letters or digits. Use the same casing in the name and the file. Rendering checks only the selected language against the host’s cultures, so a syntactically valid unknown request can still fall back to a supported culture. Dates use the selected culture, and `EmailSent` records that language.

## Images

Put images in the images folder and refer to each by file name with the `cid:` scheme: `<img src="cid:logo.png" alt="Ledger" width="120">`. Herald embeds every referred image in the message as an inline part, so recipients do not need to fetch an image from an external host.

| Type | Result |
| --- | --- |
| PNG, JPEG, GIF (`.png`, `.jpg`, `.jpeg`, `.gif`) | Embedded. |
| SVG | Rendering fails with an error naming the file: mail clients do not render SVG. Export a PNG at twice the displayed size. |
| Anything else | Rendering fails. |

A referred image that is not in the folder, or any `cid:` image when no images folder is configured, fails rendering. Start each file name with an ASCII letter or digit, then use only letters, digits, dots, dashes and underscores. Refer to the name directly, not to a path.

## Authoring for mail clients

Use a table layout about 600 pixels wide, `role="presentation"` on layout tables and an `alt` on every image. Write styles as classes in one `<style>` element and let Herald inline them. Use `cid:` images, never remote `https://` images.
