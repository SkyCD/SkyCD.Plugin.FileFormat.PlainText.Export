namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextUnsupportedEncodingException(string name)
    : PlainTextListExportException($"Unsupported text encoding '{name}'.");
