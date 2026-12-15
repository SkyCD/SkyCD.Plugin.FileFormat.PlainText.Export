using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.AutoTranslation;
using SkyCD.SDK.Services;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.PlainText.Export.Tests;

internal sealed class RecordingTranslationService : ITranslationService
{
    public EmbeddedTranslationCatalog? Catalog { get; private set; }

    public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;

    public IReadOnlyList<ConfiguredAutomaticTranslator> ConfiguredAutomaticTranslators => [];

    public Task<string> DoAutomaticTranslatationAsync(string serviceId, string text, string? langFrom,
        string langTo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
