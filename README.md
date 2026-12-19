[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.Html.Export?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.Html.Export?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Html.Export/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.Html.Export/plugin-tests.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Html.Export/actions/workflows/plugin-tests.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.Html.Export/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Html.Export/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# HTML Catalog Export

This plugin saves your SkyCD catalog as a single HTML page that opens in any web browser. HTML is the standard format web pages are written in, so you can read, print, or share the export without SkyCD installed. The output is for viewing only: SkyCD does not read the HTML page back.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "HTML Catalog Export" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.Html.Export.<version>.nupkg` from the [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Html.Export/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the plugin files into a new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

1. Open SkyCD and load a catalog.
2. Choose **File → Export...**.
3. Pick the HTML file type and choose a location, for example `my-collection.html`. The page is written there. The export always contains every entry of the open catalog.

## What the export contains

- A single HTML page titled "SkyCD Catalog Export", written as UTF-8. Every entry of the open catalog appears once.
- A navigation list at the top links to each entry, so you can jump straight to it in the browser.
- One section per entry with the entry name as its heading and four fields: ID, Kind (`folder` or `file`), ParentId, and SizeBytes. The ParentId values preserve the folder hierarchy as references; the page does not nest folders.
- Entries are sorted by their ID.
- All names and values are HTML-escaped, so entry names containing characters like less-than signs, ampersands, or quotes display correctly and cannot inject markup.

## Not supported

- Entry status and user-defined properties are not written to the page.
- The export does not overwrite an existing file: if the target file already exists, the export fails and leaves the file untouched.
- There are no export options; the format is fixed.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [Scriban](third-party-licenses/Scriban) (BSD-2-Clause)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Html.Export/issues).
- To add a feature or fix a bug, fork the repository and open a pull request against `main`.
- The document layout lives in the embedded `Parsing/Catalog.html.scriban` template, rendered with Scriban. Every interpolated value is automatically HTML-escaped by the rendering context; do not apply an additional escape filter. The migration preserves the previous output byte-for-byte, including platform line endings and UTF-8 without a BOM.
- Development setup: the current .NET SDK and access to the SkyCD GitHub Packages feed. This repository builds from published packages only, so no SkyCD host checkout is needed.
- Build and test:
  ```sh
  dotnet build src/SkyCD.Plugin.FileFormat.Html.Export/SkyCD.Plugin.FileFormat.Html.Export.csproj -c Release
  dotnet test tests/SkyCD.Plugin.FileFormat.Html.Export.Tests/SkyCD.Plugin.FileFormat.Html.Export.Tests.csproj -c Release
  ```