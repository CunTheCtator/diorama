using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class MacPackage
{
    private const string FolderName = "app.pkg";

    public static void Write(string path, MacBundle bundle, IReadOnlyList<PackedFile> app)
    {
        IReadOnlyList<PackageEntry> entries = PackageEntry.Create(app);
        uint date = (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long size = entries.Sum(entry => (entry.Size + 1023L) / 1024);

        XarFile.Write(path, new[]
        {
            new PackedFile("Distribution", CreateDistribution(bundle, size)),
            new PackedFile($"{FolderName}/Bom", BillOfMaterials.Create(entries, date)),
            new PackedFile($"{FolderName}/PackageInfo", CreateInformation(bundle, entries.Count, size)),
            new PackedFile($"{FolderName}/Payload", PackagePayload.Create(entries, date))
        });
    }

    private static byte[] CreateDistribution(MacBundle bundle, long size) => CreateText($"""
        <?xml version="1.0" encoding="utf-8"?>
        <installer-gui-script minSpecVersion="2">
            <title>{SecurityElement.Escape(bundle.Name)}</title>
            <options customize="never" require-scripts="false" hostArchitectures="arm64"/>
            <domains enable_anywhere="false" enable_currentUserHome="true" enable_localSystem="true"/>
            <allowed-os-versions><os-version min="{MacBundle.MinimumSystem}"/></allowed-os-versions>
            <choices-outline><line choice="app"/></choices-outline>
            <choice id="app" visible="false" title="{SecurityElement.Escape(bundle.Name)}"><pkg-ref id="{bundle.Identifier}"/></choice>
            <pkg-ref id="{bundle.Identifier}" version="{SecurityElement.Escape(bundle.Version)}" onConclusion="none" installKBytes="{size}">#{FolderName}</pkg-ref>
        </installer-gui-script>

        """);

    private static byte[] CreateInformation(MacBundle bundle, int count, long size) => CreateText($"""
        <?xml version="1.0" encoding="utf-8"?>
        <pkg-info overwrite-permissions="true" relocatable="false" identifier="{bundle.Identifier}" postinstall-action="none" version="{SecurityElement.Escape(bundle.Version)}" format-version="2" install-location="/Applications" auth="root">
            <payload numberOfFiles="{count}" installKBytes="{size}"/>
            <relocate/>
        </pkg-info>

        """);

    private static byte[] CreateText(string text) => Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n"));
}
