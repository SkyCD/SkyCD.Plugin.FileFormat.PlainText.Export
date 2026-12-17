using SkyCD.SDK.Services;
using SkyCD.SDK.Properties;
using SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;
using SkyCD.Plugin.FileFormat.PlainText.Export.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.SDK.Localization;
using SkyCD.Text.Encodings;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Threading;
using System;
using Wcwidth;
using SkyCD.Text.Formatting;

namespace SkyCD.Plugin.FileFormat.PlainText.Export;

/// <summary>
/// Export-only human-readable catalog-list writer (format id <c>skycd-txt-list</c>).
/// The default layout is aligned fixed-width text: one header row, one separator
/// row of dashes, one row per item, CRLF endings, and a blank line between groups
/// only when grouping is enabled. An optional tab-delimited layout writes
/// machine-friendly text.
/// </summary>
/// <remarks>
/// Column width is the maximum of header and rendered values capped by the
/// configured limit; longer values truncate with an ellipsis and embedded
/// CR/LF/tab characters normalize to spaces. Size columns right-align, other
/// columns left-align. Widths are measured over a bounded prefix of the record stream.
/// The completed output is published from a temporary sibling without replacing an existing file.
/// </remarks>
public sealed class PlainTextListExportPlugin : IFileExporter
{
    private static readonly string[] TimestampFormats =
    [
        "o", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd",
        "yyyy/MM/dd HH:mm:ss", "yyyy/MM/dd", "MM/dd/yyyy HH:mm:ss", "MM/dd/yyyy",
        "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy"
    ];

    public PlainTextListExportPlugin(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(PlainTextListExportPlugin).Assembly,
            "SkyCD.Plugin.FileFormat.PlainText.Export.Translations."));
    }

    public static readonly IReadOnlyList<string> DefaultColumns =
        ["Name", "Path", "Kind", "SizeBytes", "Modified", "Description", "Disk"];

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-txt-list",
            DisplayName: "Catalog List Text Export (*.txt)",
            Extensions: [".txt"],
            MimeTypes: ["text/plain"],
            CanRead: false,
            CanWrite: true);

    public async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        ICatalogReadRepository catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.ReadDocumentsAsync(cancellationToken);
        var entries = await records.Select(static record => new FileFormatDataLossEntry(record.Id, record.ParentId,
                record.Name, record.Kind.ToString(), record.Size, record.Status,
                record.Properties.ToDictionary(static pair => pair.Key, static _ => (string?)null)))
            .ToArrayAsync(cancellationToken);
        var request = new FileFormatDataLossRequest(SupportedFormat.FormatId, fileName, entries, [], "en");
        var items = FileFormatDataLossAssessmentBuilder.AssessEntries(request,
            FileFormatEntryFieldSupport.Kind | FileFormatEntryFieldSupport.Size);
        return items;
    }

    public Task<long> WriteAsync(string destinationPath, ICatalogReadRepository catalog,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default) =>
        WriteAsync(destinationPath, catalog, new PlainTextListExportOptions(), cancellationToken);

    /// <summary>Writes the record stream using the selected list export settings.</summary>
    public async Task<long> WriteAsync(string destinationPath, ICatalogReadRepository catalog,
        PlainTextListExportOptions export,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.ReadDocumentsAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var encoding = ResolveEncoding(export.EncodingName);
        var culture = ResolveCulture(export.CultureName);
        var maxWidth = ValidateColumnWidth(export.MaxColumnWidth, nameof(export.MaxColumnWidth));
        var sampleLimit = export.MaxWidthSampleRows <= 0
            ? throw new PlainTextInvalidWidthSampleLimitException()
            : export.MaxWidthSampleRows;
        var columns = export.Columns is { Count: > 0 } ? export.Columns.ToArray() : DefaultColumns.ToArray();
        ValidateNoControlSeparator(columns);
        var explicitWidths = NormalizeExplicitWidths(export.ColumnWidths, maxWidth);

        var destination = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(destination)!;
        var staging = Path.Combine(directory, $".skycd-text-{Guid.NewGuid():N}.tmp");
        long length;
        var ownsStaging = false;
        try
        {
            await using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             bufferSize: 4096, useAsync: true))
            {
                ownsStaging = true;
                await WriteContentAsync(output, records, export, columns, explicitWidths, maxWidth, sampleLimit,
                    encoding, culture, cancellationToken);
                await output.FlushAsync(cancellationToken);
                length = output.Length;
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(staging, destination, overwrite: false);
            ownsStaging = false;
        }
        catch (EncoderFallbackException)
        {
            throw new PlainTextEncodingCannotRepresentContentException();
        }
        finally
        {
            if (ownsStaging)
            {
                try
                {
                    File.Delete(staging);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                }
            }
        }

        return length;
    }

    private static async Task WriteContentAsync(
        Stream target,
        IAsyncEnumerable<CatalogRecord> records,
        PlainTextListExportOptions export,
        string[] columns,
        Dictionary<string, int> explicitWidths,
        int maxWidth,
        int sampleLimit,
        Encoding encoding,
        CultureInfo? culture,
        CancellationToken cancellationToken)
    {
        var formatter = new FieldFormatter(culture);
        using var writer = new StreamWriter(target, encoding, leaveOpen: true)
        {
            NewLine = "\r\n"
        };

        if (export.Layout == PlainTextListLayout.TabDelimited)
        {
            await WriteTabDelimitedAsync(writer, records, export, columns, formatter, cancellationToken);
            await writer.FlushAsync(cancellationToken);
            return;
        }

        var measured = new int[columns.Length];
        var sample = new List<CatalogRecord>();
        await using var enumerator = records.GetAsyncEnumerator(cancellationToken);
        while (sample.Count < sampleLimit && await enumerator.MoveNextAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var record = enumerator.Current;
            sample.Add(record);
            MeasureRow(measured, columns, formatter, explicitWidths, record);
        }

        var widths = new int[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            widths[i] = explicitWidths.TryGetValue(columns[i], out var configured)
                ? configured
                : Math.Max(1, Math.Min(maxWidth, Math.Max(MeasureCells(columns[i]), measured[i])));
        }

        if (export.IncludeHeader)
        {
            await writer.WriteLineAsync(JoinFixed(columns.Select((column, i) => Pad(Truncate(column, widths[i]), widths[i], rightAlign: false))));
            await writer.WriteLineAsync(JoinFixed(widths.Select(width => new string('-', Math.Max(1, width)))));
        }

        string? group = null;
        foreach (var record in sample)
        {
            cancellationToken.ThrowIfCancellationRequested();
            group = await WriteFixedRowAsync(writer, record, columns, formatter, widths, export, group);
        }

        if (sample.Count == sampleLimit)
        {
            while (await enumerator.MoveNextAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();
                group = await WriteFixedRowAsync(writer, enumerator.Current, columns, formatter, widths, export, group);
            }
        }

        await writer.FlushAsync(cancellationToken);
    }

    private static async Task WriteTabDelimitedAsync(
        StreamWriter writer,
        IAsyncEnumerable<CatalogRecord> records,
        PlainTextListExportOptions export,
        string[] columns,
        FieldFormatter formatter,
        CancellationToken cancellationToken)
    {
        if (export.IncludeHeader)
        {
            await writer.WriteLineAsync(string.Join('\t', columns));
        }

        string? group = null;
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            group = await WriteGroupSeparatorAsync(writer, record, export.GroupBy, formatter, group);
            await writer.WriteLineAsync(string.Join('\t',
                columns.Select(column => formatter.FormatPlain(ResolveValue(record, column), column) ?? string.Empty)));
        }
    }

    private static async Task<string?> WriteGroupSeparatorAsync(StreamWriter writer, CatalogRecord record,
        string? groupBy, FieldFormatter formatter, string? group)
    {
        if (groupBy is null)
        {
            return group;
        }

        var key = formatter.FormatPlain(ResolveValue(record, groupBy), groupBy) ?? string.Empty;
        if (group is not null && !string.Equals(group, key, StringComparison.Ordinal))
        {
            await writer.WriteLineAsync(string.Empty);
        }

        return key;
    }

    private static async Task<string?> WriteFixedRowAsync(
        StreamWriter writer,
        CatalogRecord row,
        string[] columns,
        FieldFormatter formatter,
        int[] widths,
        PlainTextListExportOptions export,
        string? group)
    {
        group = await WriteGroupSeparatorAsync(writer, row, export.GroupBy, formatter, group);

        var fields = new string[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            fields[i] = Pad(
                Truncate(formatter.FormatPlain(ResolveValue(row, columns[i]), columns[i]) ?? string.Empty, widths[i]),
                widths[i],
                rightAlign: columns[i].Equals("SizeBytes", StringComparison.OrdinalIgnoreCase));
        }

        await writer.WriteLineAsync(JoinFixed(fields));
        return group;
    }

    private static void MeasureRow(
        int[] widths,
        string[] columns,
        FieldFormatter formatter,
        Dictionary<string, int> explicitWidths,
        CatalogRecord row)
    {
        for (var i = 0; i < columns.Length; i++)
        {
            if (explicitWidths.ContainsKey(columns[i]))
            {
                continue;
            }

            var text = formatter.FormatPlain(ResolveValue(row, columns[i]), columns[i]) ?? string.Empty;
            widths[i] = Math.Max(widths[i], MeasureCells(text));
        }
    }

    private static object? ResolveValue(CatalogRecord record, string column)
    {
        var normalized = column.ToLowerInvariant();
        switch (normalized)
        {
            case "name":
                return record.Name;
            case "path":
                return record.Path;
            case "kind":
                return record.Kind.ToString().ToLowerInvariant();
            case "type":
                return record.Kind.ToString();
            case "size":
            case "sizebytes":
                return record.Size;
            case "id":
            case "nodeid":
                return record.Id;
            case "parentid":
                return record.ParentId;
            case "status":
                return record.Status;
            case "childrencount":
                return record.ChildrenCount;
            case "contentsstate":
                return record.ContentsState.ToString();
            case "modified":
                column = KnownPropertyKeys.LastWriteTime;
                break;
            case "description":
                column = KnownPropertyKeys.Description;
                break;
            case "disk":
                column = KnownPropertyKeys.VolumeLabel;
                break;
        }

        return TryReadProperty(record.Properties, column, out var value) ? value : null;
    }

    private static bool TryReadProperty(IReadOnlyDictionary<string, object?> properties, string name, out object? value)
    {
        if (!properties.TryGetValue(name, out value))
        {
            var match = properties.FirstOrDefault(property => property.Key.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match.Key is null)
            {
                return false;
            }

            value = match.Value;
        }

        if (value is JsonElement json)
        {
            value = json.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.String => json.GetString(),
                JsonValueKind.True => bool.TrueString,
                JsonValueKind.False => bool.FalseString,
                _ => json.GetRawText()
            };
        }

        return true;
    }

    private static string Pad(string text, int width, bool rightAlign)
    {
        var paddedLength = text.Length + Math.Max(0, width - MeasureCells(text));
        return rightAlign ? text.PadLeft(paddedLength) : text.PadRight(paddedLength);
    }

    private static int MeasureCells(ReadOnlySpan<char> text)
    {
        var width = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            width += Math.Max(0, UnicodeCalculator.GetWidth(rune.Value));
        }

        return width;
    }

    private static string JoinFixed(IEnumerable<string> fields) =>
        string.Join("  ", fields);

    private static string Truncate(string value, int maxWidth)
    {
        if (MeasureCells(value) <= maxWidth)
        {
            return value;
        }

        var limit = maxWidth - 1;
        var end = 0;
        var width = 0;
        while (end < value.Length)
        {
            var elementLength = StringInfo.GetNextTextElementLength(value.AsSpan(end));
            var elementWidth = MeasureCells(value.AsSpan(end, elementLength));
            if (elementWidth > limit - width)
            {
                break;
            }

            end += elementLength;
            width += elementWidth;
        }

        return value[..end] + "…";
    }

    private static void ValidateNoControlSeparator(string[] columns)
    {
        foreach (var column in columns)
        {
            if (column.IndexOfAny(['\r', '\n', '\t']) >= 0)
            {
                throw new PlainTextInvalidColumnNameException(column);
            }
        }
    }

    private static int ValidateColumnWidth(int value, string name)
    {
        if (value is < 2 or > 10000)
        {
            throw new PlainTextInvalidWidthException(name);
        }

        return value;
    }

    private static Dictionary<string, int> NormalizeExplicitWidths(
        IReadOnlyDictionary<string, int>? explicitWidths, int maxWidth)
    {
        var normalized = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (explicitWidths is null)
        {
            return normalized;
        }

        foreach (var (name, width) in explicitWidths)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new PlainTextMissingColumnNameException();
            }

            normalized[name] = ValidateColumnWidth(width, $"Width for column '{name}'");
            if (width > maxWidth)
            {
                throw new PlainTextColumnWidthLimitException(name, maxWidth);
            }
        }

        return normalized;
    }

    private static Encoding ResolveEncoding(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLowerInvariant();
        return normalized switch
        {
            "utf-8" or "utf8" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            "utf-8-nobom" or "utf8-nobom" or "utf-8-no-bom" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            "windows-1252" or "cp1252" or "1252" => ResolveCodePage(1252),
            "windows-1250" or "cp1250" or "1250" => ResolveCodePage(1250),
            "windows-1251" or "cp1251" or "1251" => ResolveCodePage(1251),
            _ => throw new PlainTextUnsupportedEncodingException(name)
        };
    }

    private static Encoding ResolveCodePage(int codePage)
    {
        try
        {
            return LegacyEncoding.GetStrict(codePage);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw new PlainTextUnavailableCodePageException(codePage);
        }
    }

    private static CultureInfo? ResolveCulture(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        try
        {
            return CultureInfo.GetCultureInfo(name.Trim());
        }
        catch (CultureNotFoundException)
        {
            throw new PlainTextUnknownCultureException(name);
        }
    }

    /// <summary>
    /// Replaces carriage returns, line feeds and tabs with single spaces, keeping every
    /// other character so single-line layouts such as plain text cannot be broken apart.
    /// </summary>
    /// <param name="text">The text to normalize.</param>
    /// <returns>The normalized text.</returns>
    private static string NormalizeControls(string text)
    {
        if (text.IndexOfAny(['\r', '\n', '\t']) < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            builder.Append(character is '\r' or '\n' or '\t' ? ' ' : character);
        }

        return builder.ToString();
    }

    private sealed class FieldFormatter(CultureInfo? culture)
    {
        public string? FormatPlain(object? value, string column)
        {
            if (value is null)
            {
                return null;
            }

            var text = column.Equals("SizeBytes", StringComparison.OrdinalIgnoreCase)
                ? ExportValueFormatting.FormatNumber(value, culture)
                : column.Equals("Modified", StringComparison.OrdinalIgnoreCase)
                    ? ExportValueFormatting.FormatTimestamp(value, culture, TimestampFormats)
                    : ExportValueFormatting.ToInvariantText(value);
            return text is null ? null : NormalizeControls(text);
        }
    }
}
