using SkyCD.Testing;
using SkyCD.SDK.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;
using SkyCD.Plugin.FileFormat.PlainText.Export.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using Xunit;

namespace SkyCD.Plugin.FileFormat.PlainText.Export.Tests;

public sealed class ExportFormatTests : IDisposable
{
    private readonly DirectoryInfo workspace = Directory.CreateTempSubdirectory("skycd-text-export-");

    public void Dispose() => workspace.Delete(recursive: true);

    [Fact]
    public void ExposesOnlyTheExporterRole()
    {
        var plugin = new PlainTextListExportPlugin(new RecordingTranslationService());
        Assert.IsAssignableFrom<IFileExporter>(plugin);
        Assert.IsNotAssignableFrom<IFileReader>(plugin);
        Assert.Equal("skycd-txt-list", plugin.SupportedFormat.FormatId);
        Assert.False(plugin.SupportedFormat.CanRead);
        Assert.True(plugin.SupportedFormat.CanWrite);
    }

    [Fact]
    public async Task WritesProvidedModificationTimeAndClosesOutput()
    {
        var path = Path.Combine(workspace.FullName, "export.txt");
        var entry = new CatalogRecord("track", "Track.mp3", CatalogRecordKind.File)
        {
            Path = @"C:\Music\Track.mp3",
            Size = 12345,
            Properties = new SkyCD.SDK.Properties.PropertiesCollection { [KnownPropertyKeys.LastWriteTime] = "2024-07-14T09:30:45Z" }
        };

        IFileExporter plugin = new PlainTextListExportPlugin(new RecordingTranslationService());
        var length = await plugin.WriteAsync(path, new InMemoryCatalogRepository(new[] { entry }));

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(stream.Length, length);
        using var reader = new StreamReader(stream);
        var text = await reader.ReadToEndAsync();
        Assert.Contains("2024-07-14T09:30:45", text);
        Assert.Contains(@"C:\Music\Track.mp3", text);
    }

    [Fact]
    public async Task BuiltInColumnsIgnoreAlternateProperties()
    {
        var path = Path.Combine(workspace.FullName, "columns.txt");
        var record = new CatalogRecord("track", "Track.mp3", CatalogRecordKind.File)
        {
            Properties = new SkyCD.SDK.Properties.PropertiesCollection
            {
                ["Path"] = "/wrong-path",
                ["fullpath"] = "/wrong-full-path",
                ["date"] = "2024-01-05",
                [KnownPropertyKeys.Comment] = "a comment",
                ["media"] = "a media name",
                ["custom_field"] = "custom value"
            }
        };
        var options = new PlainTextListExportOptions
        {
            Layout = PlainTextListLayout.TabDelimited,
            Columns = ["Path", "Modified", "Description", "Disk", "custom_field"],
            IncludeHeader = false
        };

        await new PlainTextListExportPlugin(new RecordingTranslationService()).WriteAsync(path, new InMemoryCatalogRepository(new[] { record }), options);

        Assert.Equal("\t\t\t\tcustom value\r\n", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task FixedWidthMeasuresOnePrefixAndContinuesInInputOrder()
    {
        var path = Path.Combine(workspace.FullName, "export.txt");
        var enumerations = 0;
        async IAsyncEnumerable<CatalogRecord> Records()
        {
            Assert.Equal(1, ++enumerations);
            yield return GroupedRecord("a", "first");
            await Task.Yield();
            yield return GroupedRecord("extra long", "second");
        }

        await new PlainTextListExportPlugin(new RecordingTranslationService()).WriteAsync(path, new StreamingCatalogRepository(Records()), new PlainTextListExportOptions
        {
            Columns = ["Name"],
            IncludeHeader = false,
            MaxWidthSampleRows = 1,
            GroupBy = "Disk"
        });

        Assert.Equal(["a   ", "", "ext…"], await File.ReadAllLinesAsync(path));
        Assert.Equal(1, enumerations);
    }

    [Fact]
    public async Task TabDelimitedUsesLocalizationAndNormalizesControlCharacters()
    {
        var path = Path.Combine(workspace.FullName, "tab.txt");
        var record = new CatalogRecord("track", "name\nline\tend", CatalogRecordKind.File) { Size = 12345 };
        await new PlainTextListExportPlugin(new RecordingTranslationService()).WriteAsync(path, new InMemoryCatalogRepository(new[] { record }),
            new PlainTextListExportOptions
            {
                Layout = PlainTextListLayout.TabDelimited,
                Columns = ["Name", "SizeBytes"],
                CultureName = "de-DE"
            });

        Assert.Equal("Name\tSizeBytes\r\nname line end\t12.345\r\n", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task FailingEncodingDoesNotPublishOrLeaveAStagingFile()
    {
        var path = Path.Combine(workspace.FullName, "unsupported.txt");
        var record = new CatalogRecord("track", "夏祭り", CatalogRecordKind.File);
        var exception = await Assert.ThrowsAnyAsync<PlainTextListExportException>(() =>
            new PlainTextListExportPlugin(new RecordingTranslationService()).WriteAsync(path, new InMemoryCatalogRepository(new[] { record }),
                new PlainTextListExportOptions { EncodingName = "windows-1252" }));

        Assert.Contains("UTF-8", exception.Message, StringComparison.Ordinal);
        Assert.Empty(workspace.EnumerateFiles());
    }

    [Fact]
    public async Task DoesNotReplaceAnExistingFile()
    {
        var path = Path.Combine(workspace.FullName, "existing.txt");
        await File.WriteAllTextAsync(path, "existing");
        await Assert.ThrowsAsync<IOException>(() => new PlainTextListExportPlugin(new RecordingTranslationService()).WriteAsync(
            path, new InMemoryCatalogRepository()));

        Assert.Equal("existing", await File.ReadAllTextAsync(path));
        Assert.Single(workspace.EnumerateFiles());
    }

    [Fact]
    public async Task CancellationDoesNotPublishOrLeaveAStagingFile()
    {
        var path = Path.Combine(workspace.FullName, "cancelled.txt");
        using var cancellation = new CancellationTokenSource();
        async IAsyncEnumerable<CatalogRecord> Records()
        {
            yield return new CatalogRecord("first", "First", CatalogRecordKind.File);
            await cancellation.CancelAsync();
            yield return new CatalogRecord("second", "Second", CatalogRecordKind.File);
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new PlainTextListExportPlugin(new RecordingTranslationService()).WriteAsync(path, new StreamingCatalogRepository(Records()), cancellationToken: cancellation.Token));
        Assert.Empty(workspace.EnumerateFiles());
    }

    private static CatalogRecord GroupedRecord(string name, string disk) =>
        new(name, name, CatalogRecordKind.File)
        {
            Properties = new SkyCD.SDK.Properties.PropertiesCollection { [KnownPropertyKeys.VolumeLabel] = disk }
        };
}
