using System.IO.Compression;
using System.Text;
using Pharaoh.Core.GameData;
using Xunit;

namespace Core.Tests;

/// <summary>Copies of the game in other languages. All of it is made up here, in the formats of the original.</summary>
public class EditionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("edition").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private static byte[] Texts(params (int Section, string[] Lines)[] sections)
    {
        var index = new byte[8000];
        var data  = new MemoryStream();
        foreach (var (section, lines) in sections)
        {
            BitConverter.TryWriteBytes(index.AsSpan(section * 8), (int)data.Length);
            index[section * 8 + 4] = 1;
            foreach (string line in lines) data.Write([.. CompiledTexts.Letters.GetBytes(line), 0]);
        }
        return [.. "Pharaoh textfile"u8, .. new byte[12], .. index, .. data.ToArray()];
    }

    private static byte[] Messages(int number, string title, string text)
    {
        var entries = new byte[80000];
        byte[] first = [0, .. CompiledTexts.Letters.GetBytes(title), 0];
        BitConverter.TryWriteBytes(entries.AsSpan(number * 80 + 28 + 40), 1);
        BitConverter.TryWriteBytes(entries.AsSpan(number * 80 + 28 + 48), first.Length);
        return [.. "Pharaoh MM file."u8, .. new byte[8], .. entries, .. first, .. CompiledTexts.Letters.GetBytes(text), 0];
    }

    private static readonly byte[] Portuguese = Texts((1, ["Água", "Pão"]), (3, ["a", "b", "c", "d", "e", "f", "g", "gone", "gone", "About", "Guide"]));

    /// <summary>An InstallShield 5 cabinet with one file, in two pieces.</summary>
    private static (byte[] List, byte[] Data) Cabinet(string name, byte[] content)
    {
        var data = new MemoryStream();
        data.Write(new byte[512]);
        foreach (var piece in new[] { content[..100], content[100..] })
        {
            var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, true)) deflate.Write(piece);
            data.Write(BitConverter.GetBytes((ushort)packed.Length));
            data.Write(packed.ToArray());
        }
        var list = new byte[1024];
        void Put(int at, int value) => BitConverter.TryWriteBytes(list.AsSpan(at), value);
        const int descriptor = 512, table = 100;
        Put(12, descriptor);
        Put(descriptor + 12, table);
        Put(descriptor + 28, 1); // folders
        Put(descriptor + 40, 1); // files
        int start = descriptor + table;
        Put(start + 4, 20);
        Put(start + 20, 100);
        Put(start + 28, 4); // compressed
        Put(start + 30, content.Length);
        Put(start + 34, (int)data.Length - 512);
        Put(start + 58, 512);
        Encoding.ASCII.GetBytes(name).CopyTo(list, start + 100);
        byte[] all = data.ToArray();
        foreach (var file in new[] { list, all })
        {
            BitConverter.TryWriteBytes(file, 0x28635349);
            BitConverter.TryWriteBytes(file.AsSpan(4), 0x01005201);
        }
        return (list, all);
    }

    /// <summary>The image of a CD with these files in a folder.</summary>
    private static byte[] Disc(string folder, int sector, int start, int before, params (string Name, byte[] Content)[] files)
    {
        var blocks = new List<byte[]>();
        byte[] Record(string name, int block, int size, bool isFolder)
        {
            var record = new byte[33 + name.Length + (name.Length + 1) % 2];
            record[0] = (byte)record.Length;
            BitConverter.TryWriteBytes(record.AsSpan(2), block);
            BitConverter.TryWriteBytes(record.AsSpan(10), size);
            record[25] = (byte)(isFolder ? 2 : 0);
            record[32] = (byte)name.Length;
            Encoding.Latin1.GetBytes(name).CopyTo(record, 33);
            return record;
        }
        for (int i = 0; i < 19; i++) blocks.Add(new byte[2048]);
        "CD001"u8.CopyTo(blocks[16].AsSpan(1));
        Record("\0", 17, 2048, true).CopyTo(blocks[16], 156);
        byte[] top = [.. Record("\0", 17, 2048, true), .. Record("\u0001", 17, 2048, true), .. Record(folder, 18, 2048, true)];
        top.CopyTo(blocks[17], 0);
        int at = 0;
        foreach (var (name, content) in files)
        {
            byte[] record = Record(name + ";1", blocks.Count, content.Length, false);
            record.CopyTo(blocks[18], at);
            at += record.Length;
            blocks.AddRange(content.Chunk(2048).Select(chunk => chunk.Concat(new byte[2048 - chunk.Length]).ToArray()));
        }
        return [.. new byte[before * sector], .. blocks.SelectMany(block => (byte[])[.. new byte[start], .. block, .. new byte[sector - start - 2048]])];
    }

    private string Write(string name, byte[] content)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    [Fact]
    public void AnInstalledGame_HasAllItsTexts()
    {
        Write("PHARAOH_TEXT.ENG", Portuguese);
        Write("Pharaoh_MM.eng", Messages(200, "Aldeia", "@POlá"));
        Write("eventmsg.txt", CompiledTexts.Letters.GetBytes("PHRASE_route_title \"Rota\"\r\n"));
        Write("campaign.txt", CompiledTexts.Letters.GetBytes("[MISSION_NAMES]\r\nTínis\r\n"));
        var all = Edition.Open(_folder)!.All;
        Assert.Equal("Pão", all["text/1/1"]);
        Assert.Equal(("Aldeia", "@POlá"), (all["message/200/title"], all["message/200/text"]));
        Assert.Equal(("Rota", "Tínis"), (all["event/route_title"], all["mission/0"]));
    }

    [Theory]
    [InlineData(2048, 0, 0)]
    [InlineData(2352, 16, 0)]
    [InlineData(2048, 0, 150)]
    public void TheImageOfACd_IsReadThroughItsInstaller(int sector, int start, int before)
    {
        var (list, data) = Cabinet("Pharaoh_Text.eng", Portuguese);
        string path = Write("cd.iso", Disc("GAME", sector, start, before, ("DATA1.HDR", list), ("DATA1.CAB", data)));
        Assert.Equal("Água", Edition.Open(path)?.All["text/1/0"]);
    }

    /// <summary>The CD has the short names of old systems, and the installed game the whole ones.</summary>
    [Fact]
    public void TheVideos_AreCopiedFromACdOrAFolder()
    {
        string to = Directory.CreateDirectory(Path.Combine(_folder, "to")).FullName;
        byte[] large = new byte[3_000_000];
        new Random(1).NextBytes(large);
        string image = Write("cd.iso", Disc("BINKS/HIGH", 2352, 16, 0, ("WIN_GR~1.BIK", large), ("INTRO_~1.BIK", [1, 2, 3])));
        var copied = new List<string>();
        EditionVideos.Copy(image, ["Intro", "Archaic", "win_grand"], to, () => true, copied.Add);
        Assert.Equal(["Intro.bik", "win_grand.bik"], copied.Select(Path.GetFileName));
        Assert.Equal(large, File.ReadAllBytes(Path.Combine(to, "win_grand.bik")));

        Directory.CreateDirectory(Path.Combine(_folder, "BINKS", "High"));
        Write(Path.Combine("BINKS", "High", "Intro_big.bik"), [4, 5]);
        EditionVideos.Copy(_folder, ["Intro", "Archaic"], to, () => true, copied.Add);
        Assert.Equal([4, 5], File.ReadAllBytes(Path.Combine(to, "Intro.bik")));
        Assert.Equal(2, Directory.GetFiles(to).Length); // nothing half done
        Assert.Equal((true, true, false), (EditionVideos.AreIn(image, ["Intro"]), EditionVideos.AreIn(_folder, ["Intro"]), EditionVideos.AreIn(_folder, ["Archaic"])));
    }

    [Fact]
    public void ThatWhichIsNotTheGame_HasNoTexts()
    {
        Assert.Null(Edition.Open(_folder));
        Assert.Null(Edition.Open(Path.Combine(_folder, "none.iso")));
        Assert.Null(Edition.Open(Write("other.iso", new byte[70000])));
        Assert.Null(Edition.Open(Write("empty.iso", [])));
    }

    [Fact]
    public void TheFirstEdition_HasItsLinesWhereTheyAreNow()
    {
        Write("Pharaoh_Text.eng", Portuguese);
        var all = Edition.Open(_folder)!.All;
        Assert.Equal(("About", "Guide"), (all["text/3/7"], all["text/3/8"]));
        Assert.Equal(15, FirstEdition.LineNow(14, 15, 50));
        Assert.Equal(17, FirstEdition.LineNow(14, 16, 50));
        Assert.Equal(16, FirstEdition.LineNow(14, 16, 52)); // it already has the new line
        Assert.Equal(12, FirstEdition.LineNow(37, 8, 30));
        Assert.Equal(41, FirstEdition.LineNow(37, 29, 30));
        Assert.Equal(-1, FirstEdition.LineNow(248, 0, 1));
    }

    [Fact]
    public void WhatTheCopyLacks_StaysAsItWas()
    {
        Write("Pharaoh_Text.eng", Texts((1, ["Water", "Bread", "Oil", "12", "Explore"]), (307, ["0,0 // mission"])));
        var english = Edition.Open(_folder)!;
        Write("Pharaoh_Text.eng", Texts((1, ["Água", "Pão", "", "12", "História de [player_name]"])));
        var texts = english.With(Edition.Open(_folder)!, new Dictionary<string, string> { ["text/1/1"] = "old", ["text/1/2"] = "Óleo" });
        Assert.Equal(["Água", "Pão", "Óleo", ""], texts.Select(text => text.Translated));
    }

    [Fact]
    public void ACopyInTheSameLanguage_IsKnown()
    {
        Write("Pharaoh_Text.eng", Texts((1, ["Water", "Bread", "Oil"])));
        var english = Edition.Open(_folder)!;
        Write("Pharaoh_Text.eng", Texts((1, ["Water", "Bread", "Lamp oil"])));
        Assert.True(Edition.Open(_folder)!.IsSameLanguageAs(english));
        Write("Pharaoh_Text.eng", Texts((1, ["Água", "Pão", "Óleo"])));
        Assert.False(Edition.Open(_folder)!.IsSameLanguageAs(english));
    }

    [Fact]
    public void TheFileOfTheTranslation_IsReadAsItWasWritten()
    {
        TranslatedText[] texts = [new("text/1/0", "A \"b\" \\ c", "Á\n\"b\""), new("text/1/1", "Bread", "")];
        var file = new StringWriter();
        TranslationFile.Write(file, "pt_BR", texts);
        Assert.Equal(texts, TranslationFile.Read(file.ToString()));
        // Editors break the long lines, and add notes.
        Assert.Equal([new("text/2/0", "One two", "Um dois")],
            TranslationFile.Read("# note\nmsgctxt \"text/2/0\"\nmsgid \"\"\n\"One \"\n\"two\"\nmsgstr \"\"\n\"Um \"\n\"dois\"\n"));
    }

    [Fact]
    public void ThePhrasesOfTheEvents_KeepTheirNumbersInAnotherLanguage()
    {
        var phrases = EventPhrases.Parse("PHRASE_a \"One\"\nPHRASE_b \"Two\"\n");
        var others  = phrases.In(name => name == "b" ? "Dois" : null);
        Assert.Equal(("One", "Dois", 1), (others["a"], others["b"], others.NumberOf("b")));
    }
}
