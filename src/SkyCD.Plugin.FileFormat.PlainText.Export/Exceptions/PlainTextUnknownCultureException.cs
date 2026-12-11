namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextUnknownCultureException(string name)
    : PlainTextListExportException($"Unknown culture '{name}'.");
