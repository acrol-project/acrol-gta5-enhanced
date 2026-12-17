using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Acrol.Backends;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>
/// The two changes ACROL makes in the "mods" copy of update.rpf: a line in dlclist.xml that makes the game load our
/// pack, and one icon per station in hud.gfx. Both can be taken out again without a trace.
/// </summary>
internal sealed class GameSetup(GameInstall game, Func<IArchiveTool> tool)
{
    private const string Update = "update/update.rpf/";
    private const string HudPath = "x64/data/cdimages/scaleform_generic.rpf/hud.gfx";
    private const string ListPath = "common/data/dlclist.xml";
    private const string Line = "<Item>dlcpacks:/acrol/</Item>";

    /// <summary>
    /// Room kept for later logos. Each time OpenRAGE moves the HUD, the archive grows by the 83 MB around it, and it
    /// must stay under 4 GB. So we have it stored once with room to spare, and from then on replace it in place.
    /// </summary>
    private const int SpareBytes = 400_000;

    private byte[]? _hud, _list, _newHud, _newList;

    /// <summary>Whether the copy does not exist yet. Making it takes 2 to 3 GB.</summary>
    public bool NeedsCopy => ReplaceCopy || !File.Exists(game.UpdateCopy);

    /// <summary>Treat the copy as if it did not exist. Apply deletes it and has a new one made.</summary>
    public bool ReplaceCopy { get; set; }

    /// <summary>Reads both files and works out what has to change. Changes nothing yet.</summary>
    /// <param name="icons">All our stations' icons, or null to remove everything of ours.</param>
    public bool Prepare(IReadOnlyDictionary<string, IReadOnlyList<LogoOutline.Point[]>>? icons)
    {
        _hud = Read(HudPath);
        _list = Read(ListPath);
        try
        {
            _newHud = HudMovie.SetIcons(_hud, icons ?? new Dictionary<string, IReadOnlyList<LogoOutline.Point[]>>());
        }
        catch (InvalidDataException e)
        {
            throw new BackendException($@"The HUD in update.rpf cannot be used: {e.Message} If you changed the mods copy, delete mods\update\update.rpf and run sync again.");
        }
        string list = Encoding.Latin1.GetString(_list);      // keeps every byte as it is
        _newList = Encoding.Latin1.GetBytes(icons != null ? AddLine(list) : RemoveLine(list));
        // Find out now whether OpenRAGE is missing, not when half of the work is done.
        if (ListChanges && !TryReplace(ListPath, _newList, onlyCheck: true) || HudChanges && !TryReplace(HudPath, _newHud, onlyCheck: true)) tool();
        return ListChanges || HudChanges;
    }

    /// <summary>Whether our changes are still in the copy; another mod or tool may have replaced the files. Needs no OpenRAGE.</summary>
    /// <returns>What is wrong, or null.</returns>
    public static string? Check(GameInstall game, IEnumerable<int> places)
    {
        if (!File.Exists(game.UpdateCopy)) return @"mods\update\update.rpf is missing, so the game does not load the stations.";
        try
        {
            using FileStream s = File.OpenRead(game.UpdateCopy);
            var archive = new Rpf7Archive(s);
            if (archive.Read(ListPath) is not { } list || AddLine(Encoding.Latin1.GetString(list)) != Encoding.Latin1.GetString(list))
                return @"mods\update\update.rpf does not name the ACROL pack, so the game does not load the stations.";
            List<string> icons = archive.Read(HudPath) is { } hud ? HudMovie.StationIcons(hud) : [];
            return places.All(p => icons.Contains(HudMovie.StationName(p))) ? null : @"Station icons are missing from mods\update\update.rpf. Another HUD mod may have replaced them.";
        }
        catch (Exception e) when (e is EncryptedArchiveException or InvalidDataException or BackendException)
        {
            return $@"mods\update\update.rpf cannot be checked: {e.Message}";
        }
    }

    private bool HudChanges => !_newHud!.AsSpan().SequenceEqual(_hud);
    private bool ListChanges => !_newList!.AsSpan().SequenceEqual(_list);

    public void Apply()
    {
        if (ReplaceCopy) File.Delete(game.UpdateCopy);
        ReplaceCopy = false;
        if (ListChanges && !TryReplace(ListPath, _newList!)) tool().Put(Update + ListPath, _newList!);
        if (HudChanges && !TryReplace(HudPath, _newHud!))
        {
            // Noise after the end of the movie is ignored, so the file is usable even if we are interrupted here.
            tool().Put(Update + HudPath, [.. _newHud!, .. RandomNumberGenerator.GetBytes(SpareBytes)]);
            TryReplace(HudPath, _newHud!);
        }
        if (!Read(ListPath).AsSpan().SequenceEqual(_newList) || !Read(HudPath).AsSpan(0, _newHud!.Length).SequenceEqual(_newHud))
            throw new BackendException(@"mods\update\update.rpf does not contain what was written to it. Delete that file and run sync again.");
    }

    private byte[] Read(string path)
    {
        if (NeedsCopy) return tool().Extract(Update + path);
        try
        {
            using FileStream s = File.OpenRead(game.UpdateCopy);
            return new Rpf7Archive(s).Read(path) ?? throw new BackendException($@"mods\update\update.rpf has no {path}. Delete that file and run sync again.");
        }
        catch (EncryptedArchiveException)
        {
            return tool().Extract("mods/" + Update + path);
        }
        catch (InvalidDataException e)
        {
            throw new BackendException($@"mods\update\update.rpf cannot be read: {e.Message} Delete that file and run sync again.");
        }
    }

    private bool TryReplace(string path, byte[] content, bool onlyCheck = false)
    {
        if (NeedsCopy) return false;
        try
        {
            using FileStream s = File.Open(game.UpdateCopy, FileMode.Open, onlyCheck ? FileAccess.Read : FileAccess.ReadWrite, FileShare.Read);
            return new Rpf7Archive(s).TryReplace(path, content, onlyCheck);
        }
        catch (EncryptedArchiveException)
        {
            return false;
        }
    }

    internal static string AddLine(string list)
    {
        if (list.Contains("dlcpacks:/acrol/", StringComparison.OrdinalIgnoreCase)) return list;
        int end = list.LastIndexOf("</Paths>", StringComparison.OrdinalIgnoreCase);
        if (end < 0) throw new BackendException("dlclist.xml in update.rpf does not look as expected. Nothing was changed.");
        int start = list.LastIndexOf('\n', end) + 1;
        if (list[start..end].Trim().Length > 0) start = end;        // everything on one line
        string newline = list.Contains("\r\n") ? "\r\n" : "\n";
        return list.Insert(start, "\t\t" + Line + newline);
    }

    internal static string RemoveLine(string list) =>
        Regex.Replace(list, @"[ \t]*<Item>\s*dlcpacks:/acrol/\s*</Item>[ \t]*(\r?\n)?", "", RegexOptions.IgnoreCase);
}
