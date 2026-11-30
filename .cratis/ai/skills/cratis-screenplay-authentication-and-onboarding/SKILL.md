---
name: cratis-screenplay-authentication-and-onboarding
description: Use when a Screenplay model needs sign-in providers, signup, invitations, legal terms, or onboarding emails. Not for deciding which personas may use an action (use cratis-screenplay-model-interaction).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-screenplay-authentication-and-onboarding/SKILL.md -->

# Screenplay authentication and onboarding

Declare sign-in providers in `authentication`, and add `onboarding` only when specifying how newcomers join. The application host provisions both; the reference evaluator does not run either.

Keep registrations and mail settings in the environment so the same model works in test and production. A configuration line under a provider is a compile error (`PLAY0183`). Use `cratis-environments-and-secrets` in `cratis/cli` to set values without putting them in the model.

## `authentication`

```text
authentication
  provider EntraId
```

- Put `authentication` at the top level. Use at most one block per document (`PLAY0125`). The header contains only the keyword (`PLAY0124`).
- Providers are `EntraId`, `GitHub`, `Google`, `Apple` and `OpenId`.
- A provider's **identity** is its `name` alias when it has one, otherwise the provider name.
  Choose distinct aliases when declaring multiple registrations of the same kind, for example
  `provider OpenId name Partner` and `provider OpenId name Supplier`. Duplicate identities are `PLAY0169`;
  changing an alias changes its environment keys.
- Typed information about the caller is the separate `identity` block, not part of `authentication`.

## `onboarding`

For open tenant creation on Stage, add this next to `authentication`. The `invite tenant` line also gives the first member of a self-created tenant the `Owner` persona. Without it, Stage records that member without a persona (`STAGE-ONBOARDING-003`).

```screenplay
persona Owner
  description "Owns the tenant"

onboarding
  signup open creates tenant
  invite tenant as Owner
```

Choose invitation-only onboarding for existing tenants on Ante: omit `signup` and declare `invite member` with the personas allowed to send and receive the grant. `signup open joins tenant` expresses self-signup into an existing tenant, but requires a host that implements it; Ante does not enable registration for that mode. For invitation syntax, legal terms, an offering or email templates, use [onboarding directives](references/onboarding-directives.md).

## Environment keys

Declarations determine the dotted, case-sensitive key names. Supply their values separately in each environment.

| Declaration | Keys | Secret |
|---|---|---|
| each provider | `authentication.providers.<Identity>.clientId` | no |
| each provider | `authentication.providers.<Identity>.clientSecret` | **yes** |
| `EntraId` | `authentication.providers.<Identity>.tenantId` | no |
| `OpenId` | `authentication.providers.<Identity>.authority` | no |
| `onboarding` | `onboarding.email.sender`, `onboarding.email.server.host`, `.port`, `.username` | no |
| `onboarding` | `onboarding.email.server.password` | **yes** |

List the keys for the model instead of working them out by hand:

```bash
screenplay environment ./model                 # one key per line, secrets marked "(secret)"
screenplay environment ./model --format json   # key, secret, source, owner, description
```

Pass the same model root the application uses: a folder, or the root `.play` file when imports select the model.
It exits `0` when it lists keys, `1` when the model does not compile, and `2` when it cannot run.
With a Cratis CLI environment selected, run `cratis config --requires ./model` to check requirements
without displaying values. Exit `5` reports missing requirements or an unrestored extension. Choose
`cratis config --missing keys.json` when checking a saved JSON array of key names rather than a model.

## Verify

1. `screenplay ./model --warnaserror` exits `0` with none of the diagnostics in the directives reference.
2. The listing includes the expected provider and mail keys, including mail keys when `onboarding` has no templates. Other declarations can add requirements.
3. Review the model for environment values, including hard-coded credentials outside the provider blocks. Report missing keys by name, never by value.
4. On Stage, verify that signup provisions the tenant and gives its first member the named persona. Use `cratis-onboarding-runtime` in `cratis/modeling/screenplay-stage` to verify provisioning, invitations, or held-signup review.

For the application’s access rules, use [model interaction](../cratis-screenplay-model-interaction/SKILL.md).
