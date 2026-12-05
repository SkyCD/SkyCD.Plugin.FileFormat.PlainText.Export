using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SkyCD.Documents;
using SkyCD.Documents.Collections;
using SkyCD.Documents.Enum;
using SkyCD.Plugin.Runtime.Managers;
using SkyCD.Presentation.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.FileFormat.PlainText.Export.Tests;

public sealed class ExportFormatTests
{
    [Fact]
    public async Task WritesTheProvidedModificationTime()
    {
        using var workspace = new TestWorkspace();
        var documents = BuildDocuments();
        documents[1].Properties["LastWriteTime"] = "2024-07-14T09:30:45Z";
        var writer = new FormatExportTestWriter(new FileFormatManager([new PlainTextListExportPlugin()]));
        var output = workspace.GetPath("export.txt");
        await writer.ExportAsync(output, "skycd-txt-list", documents, []);
        Assert.Contains("2024-07-14T09:30:45", await File.ReadAllTextAsync(output));
    }

    private static List<CatalogDocument> BuildDocuments() =>
    [
        new()
        {
            Id = "root-1",
            Name = "Root Folder",
            Type = CatalogDocumentType.Folder,
            ChildrenCount = 1,
            Properties = new PropertiesCollection { ["Path"] = @"C:\Music" }
        },
        new()
        {
            Id = "file-1",
            ParentId = "root-1",
            Name = "Track.mp3",
            Type = CatalogDocumentType.File,
            Size = 12345,
            Properties = new PropertiesCollection { ["Path"] = @"C:\Music\Track.mp3" }
        }
    ];

    private sealed class FormatExportTestWriter(FileFormatManager formats)
    {
        public Task ExportAsync(string path, string? formatId, IReadOnlyList<CatalogDocument> documents,
            IReadOnlyList<FileFormatDataLossItem> scope)
        {
            var rows = CatalogSaveSnapshot.BuildRows(documents);
            for (var index = 0; index < documents.Count; index++)
            {
                if (documents[index].Properties.TryGetValue("LastWriteTime", out var value))
                {
                    rows[index]["modified"] = value;
                }
            }

            return formats.WriteFileAsync(formatId ?? "skycd-txt-list", path, rows, overwrite: true,
                catalogScopeItems: scope);
        }
    }
}
