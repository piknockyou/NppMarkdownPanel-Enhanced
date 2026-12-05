# Markdown Panel Enhanced build repository

Builds the Notepad++ Markdown Panel from the workshop patches and publishes the `latest-build` release.

## Commands and checks

- Push to `main`; GitHub Actions runs `.github/workflows/CI_build.yml`.
- Watch the run: `gh run list --repo piknockyou/NppMarkdownPanel-Enhanced --limit 1` and `gh run watch --repo piknockyou/NppMarkdownPanel-Enhanced`.
- Verify the release: `gh release view latest-build --repo piknockyou/NppMarkdownPanel-Enhanced --json assets`.
- The workflow vendors `mathjax@4.1.3` and `@mathjax/mathjax-stix2-font@4.1.3`, runs `build.ps1`, then `makerelease.ps1`, and uploads the x64 zip to the `latest-build` prerelease.

## Conventions

- The tree is the workshop's base tag plus its numbered patches. A source change starts as a patch in the workshop, never as a hand edit here.
- The release is public and self-contained: plugin DLLs, the four reading themes, the panel, the saved-reader variants and the offline math assets.
- The math package versions are pinned in the workflow; keep them pinned.
- The x64 zip is the release asset; the x86 build is a check.
- The public tree drops `.github/dependabot.yml` on purpose.
- Binaries never enter git; the release carries them.

## Traps

- `gh release view latest` and the GitHub `releases/latest` API return 404 because `latest-build` is a prerelease. Use the tag: `gh release view latest-build`.
- `gh release upload latest-build <zip> --clobber` overwrites the asset; the tag and title stay.
- The workflow does not use Actions artifact storage; the release asset is the output.
- A push to a pull request runs the build but does not publish; only `main` publishes.
- `makerelease.ps1` ends with `pause`, which waits for Enter in a local interactive run. Run it from the workflow, or redirect stdin.

## Boundaries

- This repository builds and releases. The source patches, reading assets, installer and tests live in the workshop `plugins/NppMarkdownPanel/`; the Notepad++ area's fleet installer installs the release.
- Upstream `mohzy83/NppMarkdownPanel` is the base tag only. No upstream pull request is maintained.
- No local build is planned; GitHub Actions is the build.
- The workflow uses the repository token; no other secret is needed.

## Where things live

- `README.md` — what the build is, how to install it, what it contains.
- `AGENTS.md` — this file.
- `.github/workflows/CI_build.yml` — the build and release workflow.
- `build.ps1` — builds the solution for x86 and x64.
- `makerelease.ps1` — assembles the release library folder and packs the x86 and x64 zips.
- `NppMarkdownPanel.sln` — the solution.
- `NppMarkdownPanel/`, `MarkdigWrapper/`, `PanelCommon/`, `Webview2Viewer/` — the projects.
- `License.txt` — the upstream license.
