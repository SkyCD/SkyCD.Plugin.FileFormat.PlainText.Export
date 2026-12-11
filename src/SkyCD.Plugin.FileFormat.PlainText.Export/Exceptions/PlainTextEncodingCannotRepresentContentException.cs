namespace SkyCD.Plugin.FileFormat.PlainText.Export.Exceptions;

public sealed class PlainTextEncodingCannotRepresentContentException()
    : PlainTextListExportException("The selected text encoding cannot represent all export characters. Choose UTF-8 and retry.");
