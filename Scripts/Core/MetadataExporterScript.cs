using Godot;
using Pharaoh.Scripts.Core;

[Tool]
public partial class MetadataExporterScript : EditorScript
{
    public override void _Run()
    {
        GD.Print("Starting metadata export...");
        MetadataExporter.Export("Data/assets.ini", "Data/metadata.json");
        GD.Print("Export finished.");
    }
}
