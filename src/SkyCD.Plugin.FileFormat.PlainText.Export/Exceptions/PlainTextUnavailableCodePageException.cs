namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextUnavailableCodePageException(int codePage)
    : PlainTextListExportException($"Code page {codePage} is not available on this platform.");
