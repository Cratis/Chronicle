<!-- cratis-ai-managed: skills/cratis-screenplay-authentication-and-onboarding/references/email-templates.md -->
# Onboarding email templates and delivery

A Stage-rendered application sends onboarding emails through Herald. Ante sends no mail, and the
`cratis run` sandbox sends none either, so prove email in a running rendered application.

## Templates

The three emails become the Herald kinds `invitation`, `welcome` and `signup-declined`.

- A template may start with a header between two `---` lines containing `subject:` and, optionally,
  `preview:`. Stage supplies a subject when the header is missing. Email-ready HTML follows.
- Templates are strict Handlebars and allow only `{{value}}` (HTML-encoded),
  `{{#if value}}…{{else}}…{{/if}}` and `{{date value "<format>"}}` (for example `"d MMMM"`, in the
  culture of the email's language).
- Using a value that the kind does not provide is refused. Herald also provides `{{look.brandColor}}`
  and `{{look.footer}}`.
- Reference an image from the `images` folder as `cid:<file>`. Stage copies only `.png`, `.jpg`,
  `.jpeg` and `.gif` files of at most 2 MiB with ASCII names from the folder itself, and skips the rest.
- The language is the default locale of the model's strings, or `en` when none is set.

| Kind | Values the template may use |
|---|---|
| `invitation` | `invitation.link` (required), `invitation.expiresAt`, `invitation.tenant`, `application.name` |
| `welcome` | `member.name`, `tenant.name`, `application.name`, `application.link` |
| `signup-declined` | `application.name`, `decline.message` |

Each kind is sent once per invitation or registration. An invitation whose token has an unknown or
past expiry is not announced. The sign-up declined email is sent only when the host turns on sign-up
review and a reviewer declines; review is host configuration, covered in `cratis-onboarding-runtime`.

## Delivery

The rendered application reads the mail keys of the selected environment at startup:

- `onboarding.email.sender` is always required. It is the address emails come from; the
  application's name is the sender name.
- `onboarding.email.server.host` and `.port` are required unless the process has
  `CRATIS_MAIL_PICKUP_FOLDER` set. With that variable, Herald writes each email as an `.eml` file to
  the folder instead of sending it. Use it to prove emails locally.
- `onboarding.email.server.username` and `.password` (a secret) are needed only when the server
  requires sign-in. Port `465` uses TLS. Any other port uses STARTTLS when a username is set and no
  encryption otherwise.

A missing required key stops the application at startup with an error naming the environment and
the missing keys. The process reads a value from a file named after the key in
`CRATIS_SECRETS_DIRECTORY` when that variable is set, and otherwise from configuration at
`Cratis:Environment:<key>`. `CRATIS_ENVIRONMENT` names the environment, `development` by default.
