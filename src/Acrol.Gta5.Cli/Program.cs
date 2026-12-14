using System.Reflection;

var version = Assembly.GetExecutingAssembly()
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

Console.WriteLine($"acrol-gta5 {version} (GTA V Enhanced backend)");
Console.WriteLine("No commands are implemented yet.");
return 0;
