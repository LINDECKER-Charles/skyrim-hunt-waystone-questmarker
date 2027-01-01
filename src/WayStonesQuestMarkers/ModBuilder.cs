using WayStonesQuestMarkers.Deployment;
using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Generation;
using WayStonesQuestMarkers.Packaging;
using WayStonesQuestMarkers.Papyrus;
using WayStonesQuestMarkers.Texts;
using WayStonesQuestMarkers.Verification;
using Mutagen.Bethesda.Skyrim;

namespace WayStonesQuestMarkers;

/// <summary>The commands: build, verify, package and deploy. Nothing leaves <c>work/</c> before it is verified.</summary>
internal sealed class ModBuilder(Workspace workspace, ModEnvironment environment)
{
    private readonly StoneTable _table = StoneTable.Load(workspace.StoneTable);

    /// <param name="recompile">Compile the scripts even when <c>dist/</c> holds scripts built from the current sources.</param>
    public void Build(bool recompile)
    {
        var texts = ModTexts.LoadAll(workspace.TextsDirectory, _table);
        Log.Step("Plugin et textes");
        using (var original = SkyrimMod.CreateFromBinaryOverlay(environment.WayStonesMod[0], SkyrimRelease.SkyrimSE))
        {
            WayStonesMod.Check(original, _table);
        }

        Directories.Recreate(workspace.StagingDirectory);
        StringTables.WritePlugin(new PluginBuilder(_table, texts).Build(), workspace.StagingDirectory, Path.Combine(workspace.WorkDirectory, "strings"));

        ModLayout.AddMenuTranslations(workspace.StagingDirectory, texts);
        Log.Step("Scripts Papyrus");
        var compiled = ScriptCompiler.Prepare(workspace, environment.Game, [workspace.DistDirectory], recompile);
        ModLayout.AddScripts(workspace.StagingDirectory, compiled, ScriptSources.Of(workspace));
        Log.Info(compiled.Origin);

        Log.Step("Vérification");
        var result = Verify(workspace.StagingDirectory);
        if (!result.Passed)
        {
            File.WriteAllText(workspace.StagedReport, result.Report());
            throw new ModException($"Vérification en échec, dist/ inchangé. Détail : {workspace.StagedReport}");
        }

        ModLayout.Publish(workspace.StagingDirectory, workspace.DistDirectory);
        File.WriteAllText(workspace.VerificationReport, result.Report());
        Log.Ok($"Publié dans {workspace.DistDirectory}");
    }

    public VerificationResult VerifyPublished()
    {
        Log.Step("Vérification de dist/");
        var result = Verify(workspace.DistDirectory);
        return result.Passed ? result : throw new ModException("dist/ ne passe pas la vérification.");
    }

    public void Package() => WriteArchive(workspace, VerifyPublished().Files, workspace.ReleaseDirectory);

    /// <summary>
    /// Archive of the committed <c>dist/</c>, without the game nor Hunt For The Way Stones: the files must be those of the
    /// committed verification report.
    /// </summary>
    public static void PackageFromDist(Workspace workspace)
    {
        var files = CommittedReport.VerifiedFiles(File.ReadAllText(workspace.VerificationReport), workspace.DistDirectory);
        Directories.Recreate(workspace.ArtifactsDirectory);
        WriteArchive(workspace, files, workspace.ArtifactsDirectory);
    }

    private static void WriteArchive(Workspace workspace, IReadOnlyList<ShippedFile> files, string directory)
    {
        if (!File.Exists(workspace.BannerPath))
        {
            throw new ModException($"{workspace.BannerPath} absent : bannière de l'installeur.");
        }

        Log.Step("Archive");
        var archive = Path.Combine(directory, ReleasePackager.ArchiveFileName);
        var sha256 = ReleasePackager.Write(workspace.DistDirectory, files, File.ReadAllBytes(workspace.BannerPath), archive);

        // Format of sha256sum --check: lower case, two spaces, line feed.
        File.WriteAllText(Path.Combine(directory, "SHA256SUMS.txt"), $"{sha256.ToLowerInvariant()}  {ReleasePackager.ArchiveFileName}\n");
        Log.Ok($"{archive} ({new FileInfo(archive).Length:N0} octets, SHA-256 {sha256})");
    }

    public void Deploy()
    {
        var result = VerifyPublished();
        Log.Step("Dépôt dans MO2");
        var deployment = Mo2Deployer.Deploy(workspace.DistDirectory, result.Files, environment.Mo2.ModsDirectory);
        Log.Ok($"{deployment.ModDirectory} : {deployment.Outcome}, {deployment.WrittenFiles.Count} fichier(s) écrit(s)");
        Log.Info($"Reste à faire dans MO2 : actualiser (F5), activer « {ModInfo.Name} », garder {ModInfo.PluginFileName} après {WayStonesMod.PluginFileName}.");
    }

    private VerificationResult Verify(string modDirectory)
    {
        var texts = ModTexts.LoadAll(workspace.TextsDirectory, _table);
        var result = new ModVerifier(_table, texts, ScriptSources.Of(workspace), modDirectory).Verify(environment.WayStonesMod, environment.Game.DataPath);
        foreach (var check in result.Checks)
        {
            if (check.Passed)
            {
                Log.Ok($"{check.Name} ({check.Scope})");
                continue;
            }

            Log.Error(check.Name);
            foreach (var problem in check.Problems)
            {
                Log.Info($"- {problem}");
            }
        }

        return result;
    }
}
