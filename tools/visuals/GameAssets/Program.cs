using GameAssets;

// Reads the installed Skyrim Special Edition and Hunt For The Way Stones, read-only, for the visuals of tools/visuals/.
//   world      --game DIR --out DIR                    Tamriel heightmap, water levels and map markers of Skyrim.esm
//   waystones  --game DIR --out DIR --way-stones DIR   way stones and chests placed by Hunt For The Way Stones, and their models
//   extract    --game DIR --out DIR REGEX...           copies the matching archive files under DIR, keeping their archive paths

const string Usage = "usage: GameAssets world|waystones|extract --game DIR --out DIR [--way-stones DIR] [REGEX...]";

try
{
    if (args.Length == 0)
    {
        throw new UsageException("missing command");
    }
    var options = Options.Parse(args.Skip(1));
    return args[0] switch
    {
        "world" => World.Export(options.Data, options.Out),
        "waystones" => WayStones.Export(options.WayStones ?? throw new UsageException("waystones needs --way-stones DIR"), options.Out),
        "extract" => Archives.Extract(options.Data, options.Out, options.Patterns),
        _ => throw new UsageException($"unknown command: {args[0]}"),
    };
}
catch (UsageException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine(Usage);
    return 2;
}
