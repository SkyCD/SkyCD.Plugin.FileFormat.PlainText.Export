using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.FileFormat.PlainText.Export.Tests;

internal sealed class StreamingCatalogRepository(IAsyncEnumerable<CatalogRecord> records) : ICatalogReadRepository
{
    public IQueryable<CatalogRecord> QueryDocuments() => throw new NotSupportedException();
    public IAsyncEnumerable<CatalogRecord> ReadDocumentsAsync(CancellationToken cancellationToken = default) => records;
}
