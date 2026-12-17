using System.Text;
using Acrol.Gta5.Cli;

namespace Acrol.Gta5.Formats.Tests;

/// <summary>A game folder and a stand-in for OpenRAGE. Every file in it is made here; nothing comes from the game.</summary>
internal sealed class FakeGame : IArchiveTool
{
    public const string Hud = "x64/data/cdimages/scaleform_generic.rpf/hud.gfx", List = "common/data/dlclist.xml";
    public const string DlcList = "<SMandatoryPacksData>\r\n\t<Paths>\r\n\t\t<Item>dlcpacks:/one/</Item>\r\n\t</Paths>\t\r\n</SMandatoryPacksData>\r\n";
    private const string Update = "update/update.rpf/";
    private readonly Dictionary<string, byte[]> _files = new() { [Hud] = Movie(), [List] = Encoding.UTF8.GetBytes(DlcList) };

    public FakeGame(string folder, GameEdition? edition = null)
    {
        Folder = folder;
        Directory.CreateDirectory(Path.Combine(folder, "update"));
        File.WriteAllText(Path.Combine(folder, (edition ?? GameEdition.Enhanced).Executable), "game");
        File.WriteAllText(Original, "original");
    }

    public string Folder { get; }
    public string Original => Path.Combine(Folder, "update", "update.rpf");
    public string Copy => Path.Combine(Folder, "mods", "update", "update.rpf");
    public int Puts { get; private set; }

    /// <summary>The game was updated: its files are as new again.</summary>
    public void Reset() => (_files[Hud], _files[List]) = (Movie(), Encoding.UTF8.GetBytes(DlcList));

    public byte[] Extract(string path) => _files[path[Update.Length..]];

    public void Put(string path, byte[] content)
    {
        Puts++;
        if (File.Exists(Copy))
            foreach (string name in _files.Keys.ToList()) _files[name] = ReadCopy(name);
        _files[path[Update.Length..]] = content;

        var inner = new Rpf7Writer();
        inner.AddFile("hud.gfx", _files[Hud]);
        inner.AddFile("other.gfx", [1, 2, 3]);
        var outer = new Rpf7Writer();
        outer.AddFile(List, _files[List]);
        outer.AddFile("common/other.txt", [4, 5, 6]);
        outer.AddFile("x64/data/cdimages/scaleform_generic.rpf", inner.ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(Copy)!);
        File.WriteAllBytes(Copy, outer.ToArray());
    }

    public byte[] ReadCopy(string path)
    {
        using FileStream s = File.OpenRead(Copy);
        return new Rpf7Archive(s).Read(path)!;
    }

    public static byte[] Tag(int type, params byte[] body) => [.. BitConverter.GetBytes((ushort)(type << 6 | 63)), .. BitConverter.GetBytes(body.Length), .. body];

    /// <summary>A movie with one station icon, number 8, showing shape 7. Its highest number in use is 40.</summary>
    public static byte[] Movie()
    {
        byte[] b =
        [
            .. "GFX"u8, 8, 0, 0, 0, 0, 0x08, 0, 0, 30, 1, 0,        // a frame of 5 + 4 bits, then speed and number of frames
            .. Tag(9, 0, 0, 0), .. Tag(2, 7, 0, 99, 99), .. Tag(39, 8, 0, 1, 0, 0x40, 0, 0, 0),
            .. Tag(56, [1, 0, 8, 0, .. "RADIO_01_CLASS_ROCK"u8, 0]),
            .. Tag(37, 40, 0, 1), .. Tag(56, [1, 0, 40, 0, .. "SOMETHING_ELSE"u8, 0]), .. Tag(1), 0, 0
        ];
        BitConverter.GetBytes(b.Length).CopyTo(b, 4);
        return b;
    }
}
