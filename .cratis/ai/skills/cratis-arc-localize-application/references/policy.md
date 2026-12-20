<!-- cratis-ai-managed: skills/cratis-arc-localize-application/references/policy.md -->
# Language policy

## Contents

- The policy file
- The backend policy
- Keep both sides aligned
- Use the generated policy
- Norwegian Bokmål and the `no` alias
- Packs and overrides

Language tags and paths below are illustrative.

## The policy file

`localization.json` in the frontend root declares the languages once:

```json
{
    "$schema": "./node_modules/@cratis/arc/dist/localization/schema.json",
    "languages": ["en", "nb"],
    "default": "en",
    "aliases": { "no": "nb" }
}
```

- `languages` and `default` are required. Use canonical tags, include the default and list each tag once.
- `aliases` maps a requested tag to a supported language, case-insensitively. An exactly supported tag wins over an alias, and an alias must not form a cycle.
- `generatedDir` (default `generated`) is a project-relative directory for the generated files.
- `$schema` is optional; adjust the path when `node_modules` is not beside the file.

## The backend policy

Set `Cratis:Arc:Localization` (or `ArcOptions.Localization`) with `SupportedUICultures`, `DefaultUICulture` and, for an alias, `Aliases`. The host does not read `localization.json`. The C# options are in `csharp.md`. A Node server sets `localization: { languages, default, aliases }` in code only, so `check --server` cannot see it; keep the two lists aligned by hand.

## Keep both sides aligned

Run `cratis-l10n check --server path/to/appsettings.json` in CI. It compares the frontend policy with `Cratis:Arc:Localization` in that file: each frontend language needs one server match, the defaults must match in both directions, each frontend alias needs an equivalent server alias, and a server alias needs a frontend counterpart unless its target has no frontend match. `nb` and `nb-NO` can match. The check does not read environment overrides, so it cannot see a value set only there.

## Use the generated policy

`cratis-l10n build` writes `localizationPolicy` (`supported`, `defaultLocale`, `aliases`) into `generated/localization-loaders.ts`. Pass it on instead of a hand-kept list: spread it into `createLocale`, and use `localizationPolicy.defaultLocale` as the registry's `default`. The wiring is in `typescript.md`, Step 3.

## Norwegian Bokmål and the `no` alias

Write `nb` (or `nb-NO`), never `no`, because the platform packs are Bokmål; Nynorsk is `nn`. A visitor can still ask for `no`, so the policy carries the explicit alias `no` → `nb`:

- `cratis-l10n add nb` (or `nb-NO`) adds the alias and reports it, unless `no` is already supported or aliased.
- `cratis-l10n check` warns when Bokmål is supported and `no` is neither supported nor aliased.
- On the backend, add the same alias to `Aliases` and confirm it with `check --server`.

## Packs and overrides

A pack is an optional maintained translation of platform text, installed as `@cratis/arc.locale.<tag>`; the Components pack is not installed by default (see `typescript-tooling.md`). Without one, platform text is English. `locales/<tag>/overrides.json` rewords single `arc.*` and `components.*` texts and beats a pack for the same ID; write it by hand and keep it in version control. Diagnosing a pack that does not load is in `typescript-tooling.md`.
