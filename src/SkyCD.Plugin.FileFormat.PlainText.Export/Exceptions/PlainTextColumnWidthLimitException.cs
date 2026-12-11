namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextColumnWidthLimitException(string name, int maxWidth)
    : PlainTextListExportException($"Width for column '{name}' exceeds the maximum column width of {maxWidth}.");
