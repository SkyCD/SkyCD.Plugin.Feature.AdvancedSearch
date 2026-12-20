[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Advanced Search

Filter your catalog with several conditions at once (by name, path, extension, document type, size, status, stored metadata or a custom property) instead of one quick keyword. Matching entries appear in a list beside the catalog: click one to select it in SkyCD's Contents view while the window stays open. Results refresh on their own every few seconds, so they follow additions, renames and deletions, and the same filters can list duplicate or unique files.

Dynamic collections save a search query and evaluate it against the current catalog whenever opened. The [Collections plugin](https://github.com/SkyCD/SkyCD.Plugin.Feature.Collections) is required and provides the shared collection manager.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Advanced Search" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Install the Collections plugin first. Download the latest `SkyCD.Plugin.Feature.AdvancedSearch.<version>.nupkg` from the [releases page](https://github.com/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the contents of `lib/` into a new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

1. Choose **Edit → Advanced find...** (or **Advanced find** on the toolbar). A window opens next to the catalog and stays modeless.
2. Press **Add filter** for each condition. For example pick **Name**, **Contains**, `Invoice`; a second row with **Size (bytes)**, **Greater than**, `5 MB` narrows the same search. Sizes accept plain bytes or `KB`, `MB`, `GB` and `TB`.
3. Switch **Match** to **Any** when you want entries satisfying at least one row instead of all of them, and use the scope picker to limit the search to one document type.
4. Press **Search**. The result list shows name, path, type and status, and the status line reports how many entries matched; **Previous** and **Next** page through more than 100 matches.
5. Click a result to select it in the catalog, or press **Enter** to open it. Keep the window open and it refreshes as the catalog changes; **Esc** closes it.

To find duplicate or unique files, set **File comparison** to **Duplicates** (or **Uniques**) and pick a **Comparison algorithm** (SHA-256 or CRC32) before searching.

Save the current advanced search with **Save search as collection**, or choose **Tools → Manage dynamic collections** to create, edit, rename, and delete saved searches. You can also save a QuickFind query from the Tools menu.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Feature.AdvancedSearch/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK; check out [SkyCD](https://github.com/SkyCD/SkyCD) at `main` under `.host/SkyCD` (or point the MSBuild property `SkyCDHostRoot` at that checkout); restore requires access to the SkyCD GitHub Packages feed.
- Build and test: `dotnet build SkyCD.slnx -c Release` and `dotnet test SkyCD.slnx -c Release --no-build`.