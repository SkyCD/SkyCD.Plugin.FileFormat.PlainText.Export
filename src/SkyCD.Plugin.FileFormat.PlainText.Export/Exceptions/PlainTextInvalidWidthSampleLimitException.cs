namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextInvalidWidthSampleLimitException()
    : PlainTextListExportException("MaxWidthSampleRows must be positive.");
