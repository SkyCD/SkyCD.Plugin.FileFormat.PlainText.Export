# Plain Text List Export for SkyCD

Exports SkyCD catalog data using the Plain Text List Export plugin.

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **Plain Text List Export**, and install the plugin. Restart SkyCD to load it.

## Build

Use the .NET 10 SDK and read access to SkyCD GitHub Packages.

    dotnet build src/SkyCD.Plugin.FileFormat.PlainText.Export/SkyCD.Plugin.FileFormat.PlainText.Export.csproj -c Release

## License

[MIT](LICENSE).
