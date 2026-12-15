using System.Reflection;

var version = Assembly.GetExecutingAssembly()
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

if (args.Length > 0 && args[0] == "spike-pack")
    return Acrol.Gta5.Cli.SpikePack.Run(args[1..]);

Console.WriteLine($"acrol-gta5 {version} (GTA V Enhanced backend)");
Console.WriteLine("Commands:");
Console.WriteLine("  spike-pack <output-folder> <dj-clip-folder> <song-names.txt>   Build test stations from generated tones and your own DJ clips (temporary).");
return 0;
