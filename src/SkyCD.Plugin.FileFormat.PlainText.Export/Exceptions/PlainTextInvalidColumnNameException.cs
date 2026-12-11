namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextInvalidColumnNameException(string column)
    : PlainTextListExportException($"Column name '{column}' must not contain line breaks or tabs.");
