# Markdown Panel Enhanced for Notepad++

An enhanced, self-contained build of the [Markdown Panel](https://github.com/mohzy83/NppMarkdownPanel) plugin for Notepad++ 64-bit, based on upstream 0.9.3. It is built from this repository by GitHub Actions and published as the `latest-build` release.

## Features

- **Offline LaTeX math** — MathJax 4 with the STIX Two fonts. `$...$`, `$$...$$`, `\(...\)` and `\[...\]` render in the live preview without internet; code blocks stay untouched. Exported HTML keeps a CDN fallback.
- **Local images** — images from any path or format are inlined as data URIs, so they display regardless of where the Markdown file lives.
- **Interactive documents** — document `style` and `script` blocks survive the sanitizer byte for byte, so widgets, sliders and charts work. A document with scripts reloads as a fresh page after an edit.
- **Reading panel** — table of contents, zoom, width and theme controls, following Notepad++'s light or dark mode.
- **Reading themes** — Vercel, light, neutral dark and the plugin default, with the theme switch in the panel.
- **Exports** — copy as Markdown or HTML, save as HTML, and print to PDF. Choose whether saved readers include the table of contents and the settings menu; saved pages carry only the CSS and runtimes they use.
- **Quarto** — `.qmd` files preview by default.
- **Paper layout** — print styling for PDF, a preview-only outline, and export switches under Plugins > Markdown Panel.

## Install

1. Download `NppMarkdownPanel-<version>-x64.zip` from the [latest-build release](https://github.com/piknockyou/NppMarkdownPanel-Enhanced/releases/tag/latest-build).
2. Close Notepad++.
3. Extract the zip into `C:\Program Files\Notepad++\plugins\NppMarkdownPanel` (create the folder if needed).
4. Start Notepad++ and open Plugins > Markdown Panel. The preview needs `RenderingEngine=EDGE` in the plugin settings.

The release is self-contained: the plugin, the reading themes, the reading panel, the saved-reader variants and the offline math assets are all in the zip. No Visual Studio and no separate installer are needed.

## Build

Pushing to `main` runs `.github/workflows/CI_build.yml` on `windows-latest`: it builds the plugin for x86 and x64, vendors MathJax 4.1.3 and the STIX Two font, assembles the release folder and updates the `latest-build` prerelease with the x64 zip.

## Credits and license

- The plugin is based on [Markdown Panel](https://github.com/mohzy83/NppMarkdownPanel) by mohzy83 and keeps its license (`License.txt`).
- The reading theme is derived from the Markdown Preview Enhanced / crossnote style and the Vercel palette; the reading panel is part of this build.
- MathJax and the STIX Two fonts are their own packages, used under their licenses.
