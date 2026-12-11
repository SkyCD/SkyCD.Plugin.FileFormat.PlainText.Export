using System;

namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public abstract class PlainTextListExportException(string? reason = null)
    : InvalidOperationException(
        string.IsNullOrWhiteSpace(reason)
            ? "Catalog plain-text list export failed."
            : $"Catalog plain-text list export failed: {reason}")
{
}
