# HTML Catalog Export for SkyCD

Exports SkyCD catalog data using the HTML Catalog Export plugin.

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **HTML Catalog Export**, and install the plugin. Restart SkyCD to load it.

## Build

Use the .NET 10 SDK and read access to SkyCD GitHub Packages.

    dotnet build src/SkyCD.Plugin.FileFormat.Html.Export/SkyCD.Plugin.FileFormat.Html.Export.csproj -c Release

## License

[MIT](LICENSE).
