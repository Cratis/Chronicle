---
name: cratis-screenplay-authentication-and-onboarding
description: Use when a Screenplay model must declare how people sign in (identity providers) or get in (self-signup, tenant and member invitations, legal terms, a starting offering, onboarding email templates), or must list the environment keys those declarations need. Not for which personas may run a command or query (use cratis-screenplay-declare-slice), filling environment values (cratis-environments-and-secrets), or running and troubleshooting Ante, AuthProxy or provisioning (cratis-onboarding-runtime).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-screenplay-authentication-and-onboarding/SKILL.md -->

# Screenplay authentication and onboarding

## Contents

- What the blocks are
- Default path
- Capability catalog
- Environment keys
- How Stage and cratis run realize the blocks
- Diagnostics
- Verify
- Route near misses

## What the blocks are

Two top-level blocks say how people reach an application:

- `authentication` names the identity providers people sign in with.
- `onboarding` says how people get in. It covers self-signup, who may invite whom, which terms a
  newcomer accepts, the offering a new tenant starts on and the emails onboarding sends.

Both blocks are metadata for whatever realizes the model. They are outside the executable semantic
model: the reference evaluator does not run them. Stage turns them into
AuthProxy, Ante and Herald configuration. Neither block grants access to a command or query:
`policy`, `persona` and `authorize` decide access; `role <Name>` declares the roles they use (`cratis-screenplay-declare-slice`, policies reference).

**The model never holds an environment value.** Client ids, client secrets, authorities, sender
addresses, mail servers and passwords can differ between test and production. Each declaration
instead derives **environment keys**, and every environment supplies values for those keys. A
configuration line under a provider is a compile error (`PLAY0183`), not a line the compiler ignores.
Do not add a value to the model to make it render.

An application has at most one of each block. A second block in the same document is `PLAY0125`
(`authentication`) or `PLAY0827` (`onboarding`). A second block in another file of the same model
folder is `PLAY0172`.

`creates tenant` and `joins tenant` describe how a newcomer is admitted. They do not switch tenancy
for the whole model, and `authentication` has no `tenancy` line. Typed information about the
caller belongs in the separate `identity` block, not in `authentication`.

Studio's event-model canvas carries neither block. Importing a model warns that `authentication`
is not carried and drops `onboarding` without a warning. Keep both blocks in the `.play` files and
edit them there.

## Default path

The names `Owner`, `Manager`, `Accountant` and `Partner` in this skill are illustrative.

1. Declare every persona that an invitation names, each holding a policy built only from
   `authenticated`, `role "<role>"` and `claim "<type>" matches "<literal>"` (no `not`, no code or
   `file` implementation). Stage turns a persona into those roles and claims; a persona it cannot
   reduce (`STAGE-AUTH-002`), including one without a policy, can neither invite nor be granted.
2. Declare `authentication` with one `provider` line per identity provider.
3. When newcomers sign up or receive invitations, declare `onboarding` next to it. For a
   self-service product on Stage, use open tenant creation with a named first-member persona, plus
   member invitations so tenants can grow:

   ```screenplay
   policy IsOwner
     require role "Owner"

   policy IsManager
     require role "Manager"

   policy IsAccountant
     require role "Accountant"

   persona Owner
     policy IsOwner

   persona Manager
     policy IsManager

   persona Accountant
     policy IsAccountant

   authentication
     provider EntraId
     provider GitHub

   onboarding
     signup open creates tenant
     invite tenant as Owner
     invite member
       by Owner, Manager
       grant Accountant
   ```

   `invite tenant as Owner` names the persona of a new tenant's first member, whether an invitation
   or a sign-up creates that tenant. If `signup open creates tenant` has no `invite tenant` line,
   Stage records the first member without a persona (`STAGE-ONBOARDING-003`).
   For **invitation-only** access, omit `signup` and keep `invite member`, `invite tenant` or both.
   With no `signup` line, self-signup is off and every newcomer arrives by invitation.
4. Compile strictly: `screenplay ./model --warnaserror`.
5. List the keys the model needs with `screenplay environment ./model`. Fill their values in each
   environment, and confirm with `cratis config --requires ./model` (see Environment keys).
6. Check sign-in and the lobby with `cratis run`. Register each provider's callback, sign in with
   every provider at `http://localhost:8080` and open the lobby at `http://localhost:8081` (see How
   Stage and cratis run realize the blocks). The sandbox provisions no tenant and sends no email.
7. Prove provisioning and email in a running rendered application: render it with
   `cratis-stage-render-slice` and run it behind AuthProxy and Ante with `cratis-onboarding-runtime`.
   A sign-up must provision the tenant and give its first member the named persona, and the
   invitation email must arrive (see [email templates and delivery](references/email-templates.md)).

## Capability catalog

Every line of both blocks. Keywords and provider kinds are case-sensitive.

### `authentication`

| Form | What it does and when to use it |
|---|---|
| `authentication` | Top-level header, with nothing after the keyword (`PLAY0124`). Its body holds only `provider` lines; any other line is `PLAY0126`. |
| `provider <Kind>` | Declares one identity provider. The kinds AuthProxy can sign people in with are `EntraId`, `GitHub`, `Google`, `Apple` and `OpenId`. The compiler accepts any name, but Stage does not render another kind and warns `STAGE-AUTH-001`. |
| `provider <Kind> name <Alias>` | Gives the provider an alias as its **identity**. Use it when two entries share a kind, such as two `OpenId` registrations (`provider OpenId name Partner`). Without an alias, the identity is the kind. |
| body under a provider | Not allowed (`PLAY0183`): credentials, authorities and client ids belong to the environment. |

Identities must be unique **ignoring case**. The compiler rejects only identical identities
(`PLAY0169`), but AuthProxy refuses to start when two differ only by case, because the lowercase
identity names the callback path. Changing an identity changes the provider's environment keys and
its callback path, so treat an alias as stable once environments exist.

### `onboarding`

Every directive is optional and may appear at most once (`PLAY0830`), with at most one invitation
of each kind. An empty `onboarding` block compiles. The block requires an `authentication` block in
the model (`PLAY0828`). A line that is not one of these directives, or that is malformed or
incomplete, is `PLAY0829`. `PLAY0828` and `PLAY0831` are errors in every compile; only Draft
authoring (the authoring tools with the `Draft` reference policy) reports them as warnings while the
model is still being assembled.

| Form | What it does and when to use it |
|---|---|
| `onboarding` | Top-level header, with nothing after the keyword (`PLAY0826`). |
| `signup open creates tenant` | Lets anyone sign up. Signing up creates a new tenant (organization) for that person. This is the default for self-service products. |
| `signup open joins tenant` | Lets anyone sign up to join a tenant that already exists. Use it only with a host that implements this mode: Ante closes self-registration in this mode, so on Stage people join existing tenants only by invitation. Use `invite member` instead. |
| *(no `signup` line)* | Turns self-signup off, so newcomers arrive only by invitation. The host enforces this. |
| `invite tenant as <Persona>` | An invitation from the application's operator that creates a tenant. The invitee becomes `<Persona>` in it. It is one line with no body. On Stage, `<Persona>` is also the persona of a sign-up's first member. `as` accepts a comma-separated list, but a sign-up's first member receives only the first persona. |
| `invite member` | An invitation into an existing tenant. It needs both of its body lines. |
| `by <Persona>, ...` | Under `invite member`: the personas allowed to send the invitation. |
| `grant <Persona>, ...` | Under `invite member`: the personas the invitee receives. |
| `legal terms` | The documents a newcomer must accept. It needs at least one `file` line. The host collects and records acceptance; the declaration establishes no compliance. |
| `file <path>` | Under `legal terms`: one document. List exactly two, terms first and privacy second; Stage renders them in that order (`STAGE-ONBOARDING-004` otherwise). Put `privacy` in the privacy file's name: `cratis run` takes the first path containing `privacy` (any case) as the privacy policy and the first other path as the terms, and ignores any further file. |
| `offering <Name>` | The offering a new tenant starts on, written as an identifier. Screenplay validates it against no catalog; the provisioning host resolves it. Without the line, the model leaves the offering unspecified. |
| `emails` | Template files for the emails onboarding sends, plus their image folder. |
| `invitation file <path>` | Under `emails`: the invitation a newcomer receives. |
| `welcome file <path>` | Under `emails`: the welcome sent after someone joins. |
| `signupDeclined file <path>` | Under `emails`: the email sent when a held sign-up is declined. |
| `images <folder>` | Under `emails`: the folder holding images that the templates use. |

Every persona named by `as`, `by` or `grant` must be declared with `persona`; there are no
free-text roles (`PLAY0831`). An email name other than the three above is `PLAY0832`.

Every path is relative to the model root, not to the `.play` file that names it. An absolute path
is warning `PLAY0264`. Compilation does not open the files, so a missing file is not a compile
error. `cratis run` stops before starting containers when a legal file it uses is missing or
outside the model root. Stage reports `STAGE-ONBOARDING-005` when an email template cannot be read.

**Deliberately absent:** sender addresses, mail servers and credentials (environment keys), prices
(the offering catalog), email language selection (the host), and **sign-up review**, which holds a
sign-up for approval. Review has no syntax; it is host configuration covered in
`cratis-onboarding-runtime`.

## Environment keys

Declarations decide the key names, which are dotted and case-sensitive. Each environment supplies
the values.

| Declaration | Keys | Secret |
|---|---|---|
| each provider | `authentication.providers.<Identity>.clientId` | no |
| each provider | `authentication.providers.<Identity>.clientSecret` | **yes** |
| `EntraId` | `authentication.providers.<Identity>.tenantId` | no |
| `OpenId` | `authentication.providers.<Identity>.authority` | no |
| `onboarding` | `onboarding.email.sender`, `onboarding.email.server.host`, `.port`, `.username` | no |
| `onboarding` | `onboarding.email.server.password` | **yes** |

The mail keys appear whenever the model declares `onboarding`, even when it has no `emails` block.
Named secrets and extension settings add other keys (`secrets.<Name>`, `systems.<System>.<setting>`).

List the keys rather than working them out by hand: `screenplay environment ./model` prints one
key per line and marks secrets. With a Cratis CLI environment selected, `cratis config --requires
./model` shows each key as `set` or `missing` without printing values, and exits `5` while one is
missing; `cratis config --missing` lists only the missing ones.

These are the keys the model derives. AuthProxy also reads optional settings under each provider's
prefix: `authority` overrides, `scopes`, `responseMode`, `invitationCompletion`, and GitHub's
endpoints and `issuer`. No command lists them; set one only when a provider needs it. Command
options, JSON output, exit codes and every provider setting are in
[environment keys](references/environment-keys.md). Setting the values is covered in
`cratis-environments-and-secrets`.

## How Stage and cratis run realize the blocks

**`cratis run`** resolves the environment before it starts Docker. If a key is missing, it starts
nothing, lists the missing key names without values, and exits `5`.

- With `authentication`, it starts AuthProxy on `--auth-port` (default `8080`). Open the
  application at `http://localhost:<--auth-port>`. Use `localhost`, never `127.0.0.1`, in the
  browser and in callbacks: the run routes and advertises its addresses under `localhost`.
- Register `http://localhost:<--auth-port>/signin-<identity in lowercase>` as each provider's
  callback, for example `http://localhost:8080/signin-github`.
- With `onboarding`, it also starts the application's own Ante and its MongoDB. The lobby is reached
  through AuthProxy at `http://localhost:<--lobby-port>` (default `8081`).
  AuthProxy forwards the verified email (`onboarding.emailClaim`) and Ante requires it, so the
  invitee's identity provider must supply a verified email.
- The sandbox runs the semantic engine. It provisions no tenant, records no member and sends no
  onboarding email, so the mail folder the run reports (`.cratis/local/mail`) stays empty. Without
  `onboarding.email.server.host` the run requires no mail key, though `cratis config --requires`
  still lists the mail keys as missing. Use the sandbox for sign-in and the lobby only.
- See `cratis-stage-run-sandbox` for the rest of a sandbox run.

**A Stage-rendered application** runs behind AuthProxy and trusts the identity that AuthProxy
forwards. Never expose it directly. `STAGE-AUTH-003` warns that the forwarded identity is unsigned;
a host that renders with Stage's `SignedForwardedIdentity` render option gets a signature check
instead, plus the secret keys `forwardedIdentity.arc.secretBase64` and
`forwardedIdentity.authProxy.secretBase64`. `cratis run` does not set the option. Rendering details
are in `cratis-stage-render-slice`.

With `onboarding`, Ante presents sign-up and invitations, issues invitation tokens and publishes
what happened. It sends no mail and creates nothing in the application; the rendered application
acts on the outcomes:

- Accepting a tenant invitation, or completing a sign-up that creates a tenant, creates the tenant
  and records its first member with the `invite tenant` persona.
- Accepting a member invitation records the member with the granted personas. A persona outside the
  model's list is refused.
- A member's persona roles and claims come only from the personas granted in the tenant of the
  request. Persona roles that arrive with the sign-in are replaced.
- `invite member` renders an `InviteMemberToTenant(Email, Personas)` command for its `by`
  personas. Only a caller holding a `by` persona in that tenant may send it, and it rejects a
  persona outside `grant` before anything is published. A member invitation with no inviting persona
  gets no command (`STAGE-ONBOARDING-006`).
- `invite tenant` names no sender, so it gets no command (`STAGE-ONBOARDING-002`). The operator
  invites a tenant by appending `UserInvitedToCreateTenant` to the application's outbox.
- `offering <Name>` starts each new tenant on that offering through Box Office (information
  `STAGE-ONBOARDING-008`). The operator must publish an offer with that name, and the host defines
  Box Office's seat and compute policies.

**Email templates on Stage** are Herald templates that the rendered application sends: the three
emails become the kinds `invitation`, `welcome` and `signup-declined`. The template syntax, the
values each kind provides, images, language and the mail settings a running application needs are
in [email templates and delivery](references/email-templates.md).

## Diagnostics

| Code | Meaning | Fix |
|---|---|---|
| `PLAY0124` | `authentication` carries more than the keyword. | Move providers into the body. |
| `PLAY0125` | A second `authentication` block in one document. | Merge into one block. |
| `PLAY0126` | A line under `authentication` is not `provider <Kind> [name <Alias>]`. | Use the provider form; there is no `tenancy` line. |
| `PLAY0169` | Two providers resolve to the same identity. | Give one a distinct `name` alias, unique ignoring case. |
| `PLAY1260`–`PLAY1262` | The root `platform` declaration is refused. | [Platform preset](references/platform.md). |
| `PLAY0172` | Two files of the model folder declare the same block. | Keep one block for the application. |
| `PLAY0183` | Configuration under a provider. | Move the value to the environment key. |
| `PLAY0264` | A `file` path is absolute (warning). | Use a model-root-relative path. |
| `PLAY0826` | `onboarding` carries more than the keyword. | Move content into the body. |
| `PLAY0827` | A second `onboarding` block. | Merge into one block. |
| `PLAY0828` | `onboarding` without `authentication` (warning in Draft authoring). | Declare the providers. |
| `PLAY0829` | An unknown, malformed or incomplete directive: a bad `signup` form, `invite member` without both `by` and `grant`, or an empty `legal terms`. | Use the forms in the catalog. |
| `PLAY0830` | A directive or invitation kind stated twice. | Keep one. |
| `PLAY0831` | An invitation names an undeclared persona (warning in Draft authoring). | Declare it with `persona`. |
| `PLAY0832` | `emails` names an email onboarding does not send. | Use `invitation`, `welcome` or `signupDeclined`. |
| `STAGE-AUTH-001` | Stage cannot sign people in with that provider kind, so it is not rendered. | Use a supported kind. |
| `STAGE-AUTH-002` | A persona cannot be reduced to roles and claims, so it can neither invite nor be granted. | Give it a policy of `authenticated`, `role` or literal `claim` requirements. |
| `STAGE-AUTH-003` | The rendered application trusts unsigned forwarded identity (warning). | Keep it behind AuthProxy, or render with `SignedForwardedIdentity`. |
| `STAGE-ONBOARDING-002` | `invite tenant` gets no command (information). | The operator appends `UserInvitedToCreateTenant` to the outbox. |
| `STAGE-ONBOARDING-003` | A sign-up creates a tenant, but no persona is named for its first member. | Add `invite tenant as <Persona>`. |
| `STAGE-ONBOARDING-004` | The model does not list exactly two legal documents. | List terms, then a privacy file whose name contains `privacy`. |
| `STAGE-ONBOARDING-005` | An email template could not be read from the model root, so that email is not sent. | Fix the path or file. |
| `STAGE-ONBOARDING-006` | A member invitation names no inviting persona, so it gets no command. | Add `by <Persona>, ...`. |
| `STAGE-ONBOARDING-008` | The offering starts through Box Office (information). | Publish an offer with that name; define the Box Office policies. |

## Verify

1. `screenplay ./model --warnaserror` exits `0`.
2. `screenplay environment ./model` lists exactly the provider and mail keys that the tables
   predict. Other declarations can add `secrets.` and `systems.` keys.
3. No `.play` file contains a client id, secret, authority, address or password. Report a missing
   key by name, never by value.
4. On Stage, the render reports no `STAGE-AUTH-002` for a persona that `onboarding` names.
5. In `cratis run`, every provider signs in at `http://localhost:<--auth-port>` and the lobby opens
   at `http://localhost:<--lobby-port>`.
6. In a running rendered application, prove behavior instead of stopping at a successful compile.
   A sign-up must provision the tenant and give its first member the named persona. A member
   invitation sent by a `by` persona must grant only `grant` personas, and its email must arrive.
   Use `cratis-onboarding-runtime` to diagnose provisioning, invitations or held sign-ups.

## Route near misses

- Personas, policies (including `group` conditions and `group` declarations, ESM v80) and `authorize` on commands and queries, or the `identity` block (ESM v81; details never decide access, `PLAY1237`):
  `cratis-screenplay-declare-slice`.
- Creating an environment and setting values or secrets: `cratis-environments-and-secrets`.
- Ante, AuthProxy, Herald, sign-up review and the default offering at runtime:
  `cratis-onboarding-runtime`.
- Booting the model in a sandbox: `cratis-stage-run-sandbox`. Rendering application files:
  `cratis-stage-render-slice`.
