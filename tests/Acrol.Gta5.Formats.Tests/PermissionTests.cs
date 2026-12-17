using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Acrol.Gta5.Cli;

namespace Acrol.Gta5.Formats.Tests;

/// <summary>A game folder in which only administrators may write, as the Rockstar Games Launcher makes it.</summary>
[SupportedOSPlatform("windows")]
public sealed class PermissionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "acrol-permission-tests-" + Guid.NewGuid().ToString("N"));
    private readonly SecurityIdentifier _me = WindowsIdentity.GetCurrent().User!;
    private readonly FakeGame _fake;
    private GameInstall Game => GameInstall.Find(_fake.Folder, null);
    private string Mods => Path.Combine(_fake.Folder, "mods");

    public PermissionTests() => _fake = new FakeGame(Path.Combine(_root, "game"));

    public void Dispose()
    {
        Protect(_fake.Folder, FileSystemRights.FullControl);
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>The owner of a folder may always change who can use it, so this needs no administrator.</summary>
    private void Protect(string folder, FileSystemRights rights = FileSystemRights.ReadAndExecute)
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(_me, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(folder).SetAccessControl(security);
    }

    private void GiveAsRequested(IReadOnlyList<string> request)
    {
        Assert.Equal([ModsPermission.Command, "--game", _fake.Folder, "--edition", "enhanced", "--user", _me.Value], request);
        ModsPermission.Give(Game, _me.Value);
    }

    private bool Uninstall(bool answer, Action<IReadOnlyList<string>> windows, Func<Question, bool>? ask = null) => new SyncCommand(TextWriter.Null, _ => answer)
    {
        StationsFolder = Path.Combine(_root, "stations"), GameFolder = _fake.Folder, Tool = _fake, AskWindows = windows, Ask = ask
    }.Uninstall();

    private string InstalledPack()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Game.PackFile)!);
        File.WriteAllText(Game.PackFile, "pack");
        return Game.PackFile;
    }

    [Fact]
    public void An_open_folder_needs_nothing()
    {
        Assert.False(ModsPermission.IsMissing(Game));
        Assert.False(Directory.Exists(Mods));       // looking makes nothing
    }

    [Fact]
    public void Only_the_mods_folder_is_opened()
    {
        Protect(_fake.Folder);
        Assert.True(ModsPermission.IsMissing(Game));
        Assert.Throws<UnauthorizedAccessException>(() => Directory.CreateDirectory(Mods));

        Protect(_fake.Folder, FileSystemRights.FullControl);      // what being an administrator comes down to
        ModsPermission.Give(Game, _me.Value);
        Protect(_fake.Folder);

        Assert.False(ModsPermission.IsMissing(Game));
        File.WriteAllText(InstalledPack(), "new");
        Game.RemovePack();
        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(_fake.Original, "x"));
        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(_fake.Folder, "new.txt"), "x"));
    }

    [Fact]
    public void Files_that_an_administrator_put_there_earlier_are_opened_too()
    {
        string pack = InstalledPack();
        Protect(_fake.Folder);
        Assert.True(ModsPermission.IsMissing(Game));
        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(pack, "x"));

        int asked = 0;
        Assert.False(Uninstall(answer: false, _ => asked++));
        Assert.Equal(0, asked);                                     // Windows comes after the player
        Assert.Throws<SyncException>(() => Uninstall(answer: true, _ => asked++));     // Windows said yes, but it did not help
        Assert.Equal(1, asked);
        Assert.True(File.Exists(pack));

        Assert.True(Uninstall(answer: true, r => { asked++; GiveAsRequested(r); }));
        Assert.False(File.Exists(pack));
        InstalledPack();
        Assert.True(Uninstall(answer: true, _ => throw new InvalidOperationException("Asked again")));
        Assert.Equal(2, asked);
    }

    [Fact]
    public void Programs_get_the_request_with_the_question()
    {
        string pack = InstalledPack();
        Protect(_fake.Folder);
        Action<IReadOnlyList<string>> never = _ => throw new InvalidOperationException("The program asks Windows, not this one");
        SyncException e = Assert.Throws<SyncException>(() => Uninstall(true, never, _ => true));
        Assert.Equal("access-denied", e.Code);
        Assert.True(File.Exists(pack));
        Assert.True(Uninstall(true, never, q => { GiveAsRequested(q.Permission!); return true; }));
        InstalledPack();
        Assert.True(Uninstall(true, never, q => q.Permission == null));
    }

    [Theory]
    [InlineData("S-1-1-0")]         // everyone
    [InlineData("S-1-5-32-545")]    // all users
    [InlineData("nobody")]
    public void Only_a_person_can_get_it(string user)
    {
        Assert.Throws<SyncException>(() => ModsPermission.Give(Game, user));
        Assert.False(Directory.Exists(Mods));
    }

    [Theory]
    [InlineData("mods")]
    [InlineData(@"mods\update\x64")]
    public void Links_are_not_followed(string link)
    {
        string outside = Path.Combine(_root, "outside"), at = Path.Combine(_fake.Folder, link);
        Directory.CreateDirectory(outside);
        Directory.CreateDirectory(Path.GetDirectoryName(at)!);
        using (Process p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{at}\" \"{outside}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!) p.WaitForExit();
        Assert.True(Directory.Exists(at));
        Assert.Contains("link", Assert.Throws<SyncException>(() => ModsPermission.Give(Game, _me.Value)).Message);
        Directory.Delete(at);
    }
}
