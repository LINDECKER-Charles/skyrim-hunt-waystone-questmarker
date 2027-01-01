using System.IO.Compression;

namespace WayStonesQuestMarkers.Packaging;

/// <summary>
/// Release archive of the verified mod folder, ready for Nexus and mod managers: the files at the archive root, in
/// layout order, exactly the verified bytes, then the <c>fomod/</c> installer. Entries carry a fixed timestamp, so the
/// same files give the same archive with a given .NET runtime.
/// </summary>
internal static class ReleasePackager
{
    public const string ArchiveFileName = $"{ModInfo.FilePrefix}-{ModInfo.Version}.zip";

    public static readonly DateTimeOffset EntryTimestamp = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Writes the archive, reads it back, then replaces <paramref name="archivePath"/> with it.</summary>
    /// <param name="banner">PNG shown by the installer.</param>
    /// <returns>Upper-case SHA-256 of the archive.</returns>
    public static string Write(string modDirectory, IReadOnlyList<ShippedFile> verifiedFiles, byte[] banner, string archivePath)
    {
        List<(string RelativePath, byte[] Content)> entries =
            [.. verifiedFiles.Select(f => (f.RelativePath, f.ReadVerified(modDirectory))), .. FomodInstaller.Entries(banner)];
        var archive = Zip(entries);
        var problems = Check(archive, entries);
        if (problems.Count > 0)
        {
            throw ModException.WithDetails($"{Path.GetFileName(archivePath)} ne restitue pas les fichiers vérifiés :", problems);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
        AtomicFile.Write(archivePath, archive);
        return FileHash.Sha256(archive);
    }

    private static byte[] Zip(List<(string RelativePath, byte[] Content)> files)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (relativePath, content) in files)
            {
                var entry = zip.CreateEntry(relativePath, CompressionLevel.SmallestSize);
                entry.LastWriteTime = EntryTimestamp;
                using var stream = entry.Open();
                stream.Write(content);
            }
        }

        return buffer.ToArray();
    }

    private static List<string> Check(byte[] archive, List<(string RelativePath, byte[] Content)> expected)
    {
        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
        var problems = new List<string>();
        if (!zip.Entries.Select(e => e.FullName).SequenceEqual(expected.Select(f => f.RelativePath), StringComparer.Ordinal))
        {
            problems.Add("liste des entrées différente");
        }

        foreach (var (entry, file) in zip.Entries.Zip(expected))
        {
            using var content = entry.Open();
            if (FileHash.Sha256(content) != FileHash.Sha256(file.Content))
            {
                problems.Add($"{entry.FullName} : contenu différent du fichier d'origine");
            }
        }

        return problems;
    }
}
