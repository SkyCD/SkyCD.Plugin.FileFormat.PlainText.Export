using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Models;
using SkyCD.SDK.Properties;

namespace SkyCD.Plugin.FileFormat.PlainText.Export.Tests;

internal sealed class StreamingCatalogRepository(IAsyncEnumerable<CatalogItem> records) : ICatalog, ICatalogItemsCollection
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public PropertiesCollection Properties { get; } = new();
    public ICatalogItemsCollection Items => this;
    public Type ElementType => typeof(CatalogItem);
    public Expression Expression => throw new NotSupportedException();
    public IQueryProvider Provider => throw new NotSupportedException();
    public IEnumerator<CatalogItem> GetEnumerator() => throw new NotSupportedException();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public IAsyncEnumerable<CatalogItem> GetAll(CancellationToken cancellationToken = default) => records;
    public Task SaveAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task ReplaceAsync(IAsyncEnumerable<CatalogItem> documents, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task UpsertAsync(ICatalogMediaToken token, CatalogItem record, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task DeleteAsync(ICatalogMediaToken token, string sourceRecordId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public void Dispose() { }
}
