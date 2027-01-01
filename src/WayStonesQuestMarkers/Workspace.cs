namespace WayStonesQuestMarkers;

/// <summary>Well-known paths of the repository.</summary>
internal sealed record Workspace(string RepoRoot)
{
    public const string SolutionFileName = "WayStonesQuestMarkers.slnx";

    /// <summary>Git-ignored scratch area: script imports, staged build, release archives.</summary>
    public string WorkDirectory => Path.Combine(RepoRoot, "work");

    public string StoneTable => Path.Combine(RepoRoot, "data", "waystones.csv");

    public string TextsDirectory => Path.Combine(RepoRoot, "data", "texts");

    public string PapyrusSourceDirectory => Path.Combine(RepoRoot, "src", "Papyrus");

    public string PapyrusWorkDirectory => Path.Combine(WorkDirectory, "papyrus");

    /// <summary>Mod folder being built; published to <see cref="DistDirectory"/> once verified.</summary>
    public string StagingDirectory => Path.Combine(WorkDirectory, "build");

    /// <summary>Verified mod folder, versioned: exact content of the archive and of the MO2 mod folder.</summary>
    public string DistDirectory => Path.Combine(RepoRoot, "dist");

    public string VerificationReport => Path.Combine(RepoRoot, "docs", "verification.md");

    public string StagedReport => Path.Combine(WorkDirectory, "verification.md");

    public string ReleaseDirectory => Path.Combine(WorkDirectory, "release");

    /// <summary>Git-ignored output of <c>package --from-dist</c>, the archive that CI publishes.</summary>
    public string ArtifactsDirectory => Path.Combine(RepoRoot, "artifacts");

    /// <summary>Banner shown by the FOMOD installer.</summary>
    public string BannerPath => Path.Combine(RepoRoot, "docs", "images", "banner.png");

    /// <summary>GPL text shipped next to the script sources.</summary>
    public string LicensePath => Path.Combine(RepoRoot, "LICENSE");

    public static Workspace Locate()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, SolutionFileName)))
                {
                    return new Workspace(dir.FullName);
                }
            }
        }

        throw new ModException($"Racine du dépôt introuvable ({SolutionFileName}) depuis le dossier courant.");
    }
}
