[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export/plugin-tests.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export/actions/workflows/plugin-tests.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Plain Text List Export

Writes the catalog open in SkyCD to a plain-text (`.txt`) file: one line per item, with aligned columns for its name, path, type, size and date. Plain text needs no special program to read, so the file opens in any editor and pastes cleanly into an email or a bug report, which lets you show what a catalog holds to someone who does not run SkyCD. The export only writes; SkyCD cannot open the file again.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Plain Text List Export" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.PlainText.Export.<version>.nupkg` from the [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the plugin files into a new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Exporting a catalog

1. Open the catalog you want to share.
2. Choose **File → Export...**.
3. In the save dialog pick **Catalog List Text Export (*.txt)** and choose a file name, for example `my-collection.txt`. SkyCD writes the file, reports the name in the status bar, and remembers the format for your next export.

The file holds every entry in the catalog, in the order the catalog lists them.

## What this export produces

The default layout is a fixed-width table: a header row, a line of dashes under it, then one row per item.

```text
Name       Path                Kind    SizeBytes  Modified                           Description         Disk
---------  ------------------  ------  ---------  ---------------------------------  ------------------  ----
Music      D:\Music            folder          0  2025-11-02T08:15:00.0000000+00:00  Rips and purchases  Data
Track.mp3  D:\Music\Track.mp3  file      8421376  2024-07-14T09:30:45.0000000+00:00                      Data
```

The seven default columns and what each one carries:

- **Name**: the item name.
- **Path**: the full path recorded for the item.
- **Kind**: the item type in lowercase, one of `file`, `folder`, `media`, `networkfolder` or `networkresource`.
- **SizeBytes**: the size in bytes, written without thousands separators and right-aligned so the numbers line up.
- **Modified**: the last write time stored for the item, as an ISO-8601 timestamp.
- **Description**: the item description, left blank when the item has none.
- **Disk**: the label of the disc or drive the item sits on.

A column is as wide as the widest header or value in the first 20,000 rows, capped at 120 characters. A value wider than its column gets cut short and ends with an ellipsis, so one long entry cannot push the table apart. Line breaks and tabs inside a value become spaces, which keeps every item on a single line. Rows end with a carriage return and line feed pair, and the file is written as UTF-8 text.

SkyCD fills a temporary file next to the destination and moves it into place only after writing finished, and it refuses to replace a file that already exists. Pick a name that is not taken yet.

## What this export does not include

- Item identifiers, parent links, status marks and properties you defined yourself. The text keeps the seven columns listed above.
- The catalog tree. The file is a flat list, so folder nesting only shows up inside the path column.
- A file SkyCD can read back. This is a one-way export for reading and sharing.
- A layout you pick yourself. The plugin adds no settings page, so the export command always writes the aligned layout with the seven default columns. Code that calls the plugin can ask for other columns, another encoding, grouping or a tab-delimited layout (see API).
- Extra metadata carried by the catalog format you opened. When the catalog file holds sections of its own that plain text cannot hold, SkyCD asks before writing.

## API

Code that embeds the plugin can change the shape of the output. `PlainTextListExportPlugin.WriteAsync` takes a `PlainTextListExportOptions` record:

- `Columns`: the columns to write, in order. Defaults to `Name`, `Path`, `Kind`, `SizeBytes`, `Modified`, `Description`, `Disk`. Names are matched case-insensitively, and any other name is read from the item's stored properties, so a custom property can become a column.
- `Layout`: `FixedWidth` for the aligned table, or `TabDelimited` for one tab between fields and no padding.
- `ColumnWidths`: a fixed width per column name, overriding the measured width.
- `MaxColumnWidth`: the width cap in characters, 2 to 10,000, default 120.
- `MaxWidthSampleRows`: how many leading rows the width measurement reads, default 20,000.
- `EncodingName`: `utf-8` with a byte order mark (default), `utf-8-nobom`, or the Windows code pages `windows-1250`, `windows-1251` and `windows-1252`.
- `IncludeHeader`: write the column names on the first line, default `true`.
- `GroupBy`: a column whose value starts a new block separated by one blank line. Off by default.
- `CultureName`: a locale such as `de-DE` for sizes and timestamps. Unset writes culture-invariant text.

```csharp
var options = new PlainTextListExportOptions
{
    Layout = PlainTextListLayout.TabDelimited,
    Columns = ["Name", "SizeBytes", "Modified"],
    GroupBy = "Disk",
    CultureName = "de-DE"
};
```

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.PlainText.Export/issues).
- To add a feature or fix a bug, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK and access to the SkyCD GitHub Packages feed. This repository builds from published packages only, so no SkyCD host checkout is needed.
- Build and test:
  ```sh
  dotnet build src/SkyCD.Plugin.FileFormat.PlainText.Export/SkyCD.Plugin.FileFormat.PlainText.Export.csproj -c Release
  dotnet test tests/SkyCD.Plugin.FileFormat.PlainText.Export.Tests/SkyCD.Plugin.FileFormat.PlainText.Export.Tests.csproj -c Release
  ```

The plugin is licensed under the MIT license; see [LICENSE](LICENSE).