# OSS packaging: PDF Pro 9000

## Objective

Make `jayco413/pro9000_pdf` a properly packaged, public, MIT-licensed open-source project (December 2026 repo
reorganization): full-history secret scan,
removal of third-party trademark claims and look-alike artwork, OSS community files, CI, a self-contained win-x64
release workflow, a first GitHub Release, and the visibility flip.

## Branch and workspace

- Branch: `feature/oss-packaging` from `develop` (default branch `develop`; `master` held only the initial commit).
- Workspace: the solution's agent workspace outside the repository (logs in `Logs\`). The test VMs are out of
  scope and were not touched.

## Applicability Summary

- [x] Applicable - `AGENTS.md`: replaced the long repo-local copy (and the copied `Guidelines/`) with the public agent guide that points to `CONTRIBUTING.md`.
- [x] Applicable - `CHECKIN_GUIDELINES.md`: feature -> develop PR, release -> master, sync-back -> develop.
- [x] Not applicable - `MODEL_DELEGATION_GUIDELINES.md`: OpenCode Task-tool delegation is unavailable in this Claude Code session (tooling limitation); review recorded below.
- [x] Applicable - `IMPLEMENTATION_PLAN_GUIDELINES.md`: this file.
- [x] Applicable - `CSHARP_GUIDELINES.md`: comment-only edits that drop third-party product names.
- [x] Not applicable - `DESKTOP_WPF_GUIDELINES.md`: the app is Avalonia now; no UI behavior change.
- [x] Not applicable - `JAVA_DESKTOP_GUIDELINES.md`: no Java.
- [x] Applicable - `DOTNET_PROJECT_METADATA_GUIDELINES.md`: new `Directory.Build.props` (Company, Copyright, license, version 0.1.0).
- [x] Conditional - `JAVASCRIPT_GUIDELINES.md`: browser extension text only (manifest strings unchanged in meaning); no JS logic change.
- [x] Not applicable - `CSS_GUIDELINES.md`, `HTML_FRONTEND_GUIDELINES.md`, `WEB_DEVELOPMENT_GUIDELINES.md`: no web UI.
- [x] Not applicable - `DATABASE_GUIDELINES.md`: no database.
- [x] Applicable - `USER_DOCUMENTATION_GUIDELINES.md`: user docs reworded to drop third-party product names.
- [x] Not applicable - `SAVE_FILE_GUIDELINES.md`: no save-format change.
- [x] Applicable - `SOLUTION_STRUCTURE_GUIDELINES.md`: solution folders updated (Guidelines copies removed, Pipelines folder added).
- [x] Conditional - `WINDOWS_INSTALLER_GUIDELINES.md`: MSI Manufacturer text only; installer logic unchanged.

## Checklist

- [x] [Model: anthropic/claude-opus-5-5] gitleaks full-history scan (all refs): 2 findings, both false positives (extension public key in `manifest.json`; a `password` parameter name). No `.pem`/`.pfx`/`.p12`/`.key`/`.crx` in history or working tree.
- [x] [Model: anthropic/claude-opus-5-5] Trademark review and rewording; app/document/extension icons recolored away from the red PDF-icon look.
- [x] [Model: anthropic/claude-opus-5-5] Remove the repo-local `Guidelines/` copies and the long `AGENTS.md` (later replaced by a public `AGENTS.md`, see the hotfix item).
- [x] [Model: anthropic/claude-opus-5-5] LICENSE holder, README, CONTRIBUTING, SECURITY, CODE_OF_CONDUCT, CHANGELOG, .editorconfig, Directory.Build.props.
- [x] [Model: anthropic/claude-opus-5-5] Issue/PR templates, Dependabot, CI and release workflows.
- [x] [Model: anthropic/claude-opus-5-5] Remove absolute paths and private VM-disk references from docs (owner rule: works on any computer).
- [x] [Model: anthropic/claude-opus-5-5] Hotfix `hotfix/release-hardening`: MSI harvest on a clean clone (publish payload before `GetHarvestDirectoryContent`), hardened release workflow (env-passed validated tag, tag on master, strict CHANGELOG notes, idempotent release, LF .sha256, no .pdb/createdump in the zip), public AGENTS.md.
- [x] [Model: anthropic/claude-opus-5-5] PR to develop, review, merge; release PR to master; sync-back; tag v0.1.0; verify release zip.
- [x] [Model: anthropic/claude-opus-5-5] VM test tooling moved to the shared opt-in harness (`tools/vm-gui-test`); no machine names, hosts or paths in the tree.
- [x] [Model: anthropic/claude-opus-5-5] Republish with a fresh single-commit history (owner decision). Full history, PR, issue and release exports archived privately; the GitHub repository was deleted and recreated under the same name. PR numbers above refer to the archived history.
- [x] [Model: anthropic/claude-opus-5-5] Independent review of #1; review follow-up #2 (neutral status notes); release #3, sync-back #4; gitleaks (two known false positives: the extension's public key and a `password` parameter name), author and portability checks on every commit; flipped public; `v0.1.0` re-tagged on the new `master`, release run 49040218575 rebuilt the release (zip and MSI checksums verified); enable secret scanning, push protection, Dependabot alerts/updates, private vulnerability reporting.

## Code paths and validation

| Path | Verification |
|---|---|
| C# comment edits (Domain, Platform, app) | build with warnings as errors; Domain + Platform test suites |
| `PdfFormFieldWriter` XFA error message text | build; `PdfFormFieldWriterTests` |
| Icons (`Assets/*.ico`, `*.png`, extension icons) | build embeds them; visual check |
| `.github/workflows/*.yml` | GitHub Actions on the PR, on master, and on the `v0.1.0` tag |
| Docs / user docs | review |

## Validation record

- Affected areas: back end (comment-only C# edits, one error-message string), configuration (project metadata,
  workflows), documentation, assets (icons).
- `dotnet build PdfPro9000.slnx -c Release -p:Platform=x64`: 0 warnings, 0 errors.
- `dotnet test PdfPro9000.slnx -c Release -p:Platform=x64`: Domain 356 passed, Platform 146 passed.
- `npm test` in `BrowserExtension`: 14 passed.
- `dotnet build PdfPro9000.Installer -c Release`: MSI built, 0 warnings.
- `dotnet publish` self-contained win-x64: `licenses/` with THIRD-PARTY-NOTICES and every listed license is in the output.
- No VM-dependent tests exist in the automated suites; test VMs are only used by the opt-in `tools/vm-gui-test` harness.

## Deviations

- `docs/research/` (a feature-gap analysis and a benchmark against a named commercial product) was removed from the
  tree rather than reworded: the content is about that product throughout. A copy is kept privately by the maintainer.
- The release also attaches the MSI, because the user documentation describes installing with it.

- Version stays 0.1.0 (the version the repo already uses) instead of 1.0.0.
- Promote-DevelopToMaster.ps1 not used: `master` had only the initial commit, so many first-parent changes were
  pending, which is outside the script's one-feature preconditions; the release and sync-back PRs were done by hand.

## Lessons Learned

None found.

## Commits / PRs

- Recorded in the PRs.
