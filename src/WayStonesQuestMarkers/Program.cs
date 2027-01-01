using System.CommandLine;
using WayStonesQuestMarkers;

var mo2Ini = new Option<string?>("--mo2-ini")
{
    Description = "ModOrganizer.ini à lire (défaut : instance globale de MO2 contenant Hunt For The Way Stones).",
    Recursive = true,
};
var wayStonesMod = new Option<string?>("--way-stones")
{
    Description = "HuntForTheWayStones.esp à lire à la place de ceux fournis par MO2.",
    Recursive = true,
};
var recompile = new Option<bool>("--recompile")
{
    Description = "Recompile les scripts même si dist/ contient des scripts issus des sources actuelles (le compilateur ne produit jamais deux fois les mêmes octets).",
};
var fromDist = new Option<bool>("--from-dist")
{
    Description = "Archive le dist/ commité dans artifacts/, sans le jeu ni Hunt For The Way Stones : ses fichiers doivent être ceux de docs/verification.md.",
};

var root = new RootCommand("Construit Way Stones Quest Markers : quêtes et marqueurs pour les way stones de Hunt For The Way Stones.");
root.Options.Add(mo2Ini);
root.Options.Add(wayStonesMod);

ModBuilder Builder(ParseResult parse) =>
    new(Workspace.Locate(), ModEnvironment.Resolve(parse.GetValue(mo2Ini), parse.GetValue(wayStonesMod)));

void Verb(string name, string description, Action<ParseResult> run, params Option[] options)
{
    var command = new Command(name, description);
    foreach (var option in options)
    {
        command.Options.Add(option);
    }

    command.SetAction(parse =>
    {
        try
        {
            run(parse);
            return 0;
        }
        catch (ModException ex)
        {
            Log.Error(ex.Message);
            return 1;
        }
    });
    root.Subcommands.Add(command);
}

Verb("build", "Génère le mod, le vérifie puis le publie dans dist/ avec docs/verification.md.", parse => Builder(parse).Build(parse.GetValue(recompile)), recompile);
Verb("verify", "Revérifie dist/ contre les fichiers installés, sans rien écrire.", parse => Builder(parse).VerifyPublished());
Verb("package", "Revérifie dist/ puis écrit l'archive dans work/release/.", Package, fromDist);
Verb("deploy", "Revérifie dist/ puis le copie dans son dossier de mod MO2, sans l'activer.", parse => Builder(parse).Deploy());
Verb("version", "Affiche la version du mod, source unique du nom de l'archive, du tag et de la version Nexus.", _ => Console.WriteLine(ModInfo.Version));

void Package(ParseResult parse)
{
    if (parse.GetValue(fromDist))
    {
        ModBuilder.PackageFromDist(Workspace.Locate());
    }
    else
    {
        Builder(parse).Package();
    }
}

return root.Parse(args).Invoke();
