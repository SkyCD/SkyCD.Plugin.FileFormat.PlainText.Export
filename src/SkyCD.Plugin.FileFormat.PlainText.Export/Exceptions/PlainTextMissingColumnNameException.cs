namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextMissingColumnNameException()
    : PlainTextListExportException("Explicit column widths require a column name.");
