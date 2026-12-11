namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextInvalidWidthException(string name)
    : PlainTextListExportException($"{name} must be between 2 and 10000 characters.");
