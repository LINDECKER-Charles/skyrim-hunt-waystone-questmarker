namespace WayStonesQuestMarkers.Verification;

/// <param name="Scope">What the check covered when it passes.</param>
internal sealed record CheckResult(string Name, string Scope, IReadOnlyList<string> Problems)
{
    public bool Passed => Problems.Count == 0;
}

/// <summary>Checks of a built mod folder, and the files they vouch for.</summary>
internal sealed record VerificationResult(IReadOnlyList<CheckResult> Checks, IReadOnlyList<ShippedFile> Files)
{
    public bool Passed => Checks.All(c => c.Passed);

    public string Report()
    {
        var lines = new List<string>
        {
            $"# Vérification de {ModInfo.Name} {ModInfo.Version}",
            string.Empty,
            "Rapport écrit par la commande `build`. Il relit les fichiers produits ; il ne prouve rien du comportement en jeu.",
            string.Empty,
            $"**Résultat : {Checks.Count(c => c.Passed)}/{Checks.Count} contrôles OK.**",
            string.Empty,
            "| Contrôle | Portée | Résultat |",
            "|---|---|---|",
        };
        lines.AddRange(Checks.Select(c => $"| {c.Name} | {c.Scope} | {(c.Passed ? "OK" : "ÉCHEC")} |"));
        foreach (var failed in Checks.Where(c => !c.Passed))
        {
            lines.AddRange([string.Empty, $"## Échec : {failed.Name}", string.Empty, .. failed.Problems.Select(p => $"- {p}")]);
        }

        lines.AddRange([string.Empty, "## Fichiers", string.Empty, "| Fichier | Octets | SHA-256 |", "|---|---|---|"]);
        lines.AddRange(Files.Select(f => $"| `{f.RelativePath}` | {f.Size} | `{f.Sha256}` |"));
        return string.Join('\n', lines) + "\n";
    }
}
