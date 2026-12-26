using System.Runtime.CompilerServices;
using Xunit;

namespace Pharaoh.Core.Tests;

/// <summary>What an exported game depends on (see addons/vfs_plugin/README.md).</summary>
public class ExportSettingsTests
{
	private static string Read(string name, [CallerFilePath] string here = "") =>
		File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", name));

	[Fact]
	public void ScenesStayAsTextSoThatTheyKeepTheImagesOfTheGame() =>
		Assert.Contains("export/convert_text_resources_to_binary=false", Read("project.godot"));

	[Fact]
	public void NoPresetPacksOriginalFiles()
	{
		var filters = Read("export_presets.cfg").Split('\n').Where(line => line.StartsWith("exclude_filter=")).ToList();
		Assert.NotEmpty(filters);
		Assert.All(filters, filter => Assert.All(new[] { "Assets/*", "Data/*", "icon.png", "*.txt" }, each => Assert.Contains(each, filter)));
	}
}
