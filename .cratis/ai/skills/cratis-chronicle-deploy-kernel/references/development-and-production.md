<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/development-and-production.md -->
# Development and production images

## Contents

- Pick an image
- What the build decides
- Leave development

## Pick an image

| Image | Contains | Use for |
| --- | --- | --- |
| `cratis/chronicle:latest-development` | Development build plus a MongoDB server | A developer's machine: one container, nothing else to run |
| `cratis/chronicle:latest-development-slim` | Development build only | Local work against a database you run yourself (set `storage.type` and `storage.connectionDetails`) |
| `cratis/chronicle:latest` | Production build | Every shared, staging or production environment |

## What the build decides

Development behaviour is compiled into the image. Setting an environment name
such as `Development` or `Production` on the container does not switch it.

| Behaviour | Development image | Production image |
| --- | --- | --- |
| TLS certificate | Self-signed, generated at start when none is configured | Required; startup fails without one |
| Encryption certificate | Not needed | Required while the kernel issues its own tokens |
| Administrator sign-in | Built-in development administrator password | No password until setup; see [authentication](authentication.md) |
| Client credentials | A development client application is created automatically, so local SDK clients connect without configuration | None; define `clients` or add applications |
| Webhook and external service destination validation | `Warn` | `BlockLocalAddresses` |
| Reset kernel state (Workbench Development Tools) | Available | Does nothing |
| `observers.subscriberTimeout` | 5 seconds from the bundled `/app/chronicle.json` (30, the code default, when you mount your own file) | 30 seconds |
| Storage | Full image: bundled MongoDB. Slim image: must be configured | Must be configured |
| Shell and `curl` in the container | Not relied on | None; probe over HTTP from outside |

Never publish a development image beyond loopback: its credentials are public
knowledge and its bundled database has no authentication.

## Leave development

Moving an application from a development image to a production one changes
more than the tag.

1. Provision storage, a TLS certificate for the service host name and an
   encryption certificate, and inject their secrets.
2. Start from **empty** production storage. Storage that a development image
   wrote to still holds the development client application and administrator;
   do not promote it.
3. Create the administrator and one client application per service, and give
   each application its own client id and secret in its connection string.
   Remove any development-credential or TLS-validation shortcuts from the
   application's configuration.
4. Raise handler budgets consciously: handlers that passed locally under the
   5 second timeout now get 30 seconds, and retries, quarantine and definition
   evolution follow the production defaults in the
   [configuration reference](configuration.md).
5. Set webhook and external-service destination policy explicitly rather than
   relying on the build default.
6. Walk the [production checklist](production-checklist.md).
