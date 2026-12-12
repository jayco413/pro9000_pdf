# AGENTS.md

Guidance for AI coding agents (and humans) working in this repository. Read `README.md` and
`CONTRIBUTING.md` first; this file only adds the rules an agent most often gets wrong.

## Workflow

- Branch from `develop` as `feature/<short-name>` (or `fix/<short-name>`); never commit to `master` or `develop`.
- Open a pull request into `develop`. `master` only receives release pull requests from `develop`.
- Keep changes scoped to the request; propose unrelated refactors separately.
- For non-trivial work, keep a short plan in `docs/implementation_plans/<name>.md` (objective, checklist,
  validation results) and update it as you go.

## Build and test

- Build with zero warnings (warnings are errors) and run the full test suite before every commit:
  see the commands in `CONTRIBUTING.md`.
- Add or update tests for every behavior change. Tests must not need network services, databases, VMs or
  admin rights unless they are explicitly opt-in and skip cleanly when not configured.
- Update `README.md` and the `Unreleased` section of `CHANGELOG.md` when user-visible behavior changes.

## Portability

- The repository must build and test on any Windows machine after a fresh clone with only the .NET SDK
  from `global.json` installed.
- Never commit absolute paths, drive letters, user names, host names, IP addresses or machine-specific
  settings. Use repository-relative paths, or named settings (environment variables or a checked-in
  `*.example` file with a git-ignored local copy) with portable defaults.
- CI runs `tools/Test-Portability.ps1`; keep it passing. Exceptions in `.portability-allow` must be narrow
  and explained.

## Secrets and safety

- Never commit, print or log secrets, tokens, passwords, keys or connection strings with credentials.
  Configuration that needs them reads them from the environment or a git-ignored local file.
- Do not add third-party trademarks, logos or "clone of"-style claims to names, UI, docs or assets.
- Report security problems privately as described in `SECURITY.md`.
