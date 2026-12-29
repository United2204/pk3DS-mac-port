using System.IO.Compression;
using pk3DS.Core;
using pk3DS.Core.CTR;

namespace pk3DS.Editors;

/// <summary>
/// Shared scaffolding for every editor.
/// <para>
/// Editing never touches the source dump. An export copies the GARCs it needs into a scratch
/// RomFS, mutates that copy, and packs only the changed files into a LayeredFS ZIP. Each editor
/// supplies just the mutation; this class owns the workspace, Title ID, scratch directory and
/// archive so the individual editors cannot drift apart on any of it.
/// </para>
/// </summary>
public static class EditorSession
{
    private const int CodeAlignment = 0x200;

    /// <summary>
    /// Language variant used by the supported Gen. VI/VII dumps for English names and text.
    /// Variants 0 and 1 are Japanese in the X/Y and ORAS dumps tested with this port.
    /// </summary>
    internal const int DefaultLanguage = 2;

    /// <summary>
    /// GARCs that <see cref="GameConfig.Initialize"/> always reads, regardless of the editor.
    /// They must exist in the scratch RomFS even when the editor does not modify them.
    /// </summary>
    internal static readonly string[] RequiredGarcs = ["personal", "levelup", "gametext", "move", "evolution", "eggmove"];

    /// <summary>
    /// Gen VII picks between the Sun and Moon GARC tables by checking whether <c>encdata</c> is
    /// empty, which means <see cref="GameConfig.Initialize"/> stats that file before reading
    /// anything. A scratch RomFS without it fails with <see cref="FileNotFoundException"/>, so it
    /// has to be copied even when the editor never touches encounters.
    /// </summary>
    private static readonly string[] Gen7RequiredGarcs = ["encdata"];

    /// <summary>Opens the workspace and builds a config that reads straight from the source dump.</summary>
    public static (GameWorkspace Workspace, GameConfig Config) OpenReadOnly(string workspacePath, int? language)
    {
        var workspace = GameWorkspace.Open(workspacePath);
        return (workspace, OpenReadOnly(workspace, language));
    }

    public static GameConfig OpenReadOnly(GameWorkspace workspace, int? language)
    {
        var config = new GameConfig(workspace.Version);
        config.Initialize(workspace.RomFsPath, workspace.RootPath, NormalizeLanguage(language));
        return config;
    }

    internal static int NormalizeLanguage(int? language)
    {
        var value = language ?? DefaultLanguage;
        if (value is < 0 or > 11)
            throw new WorkspaceException("El idioma debe estar entre 0 y 11.");
        return value;
    }

    /// <summary>
    /// Resolves the Title ID to write the LayeredFS tree under, preferring an explicit request
    /// over the one detected from <c>exheader.bin</c>.
    /// </summary>
    internal static string ResolveTitleId(GameWorkspace workspace, string? requested)
    {
        var titleId = requested ?? workspace.TitleId;
        if (string.IsNullOrWhiteSpace(titleId) || titleId.Length != 16 || titleId.Any(c => !Uri.IsHexDigit(c)))
            throw new WorkspaceException("No pude detectar un Title ID válido. Seleccioná la carpeta completa que contiene exheader.bin.");
        return titleId;
    }

    /// <summary>Creates a unique batch-export destination outside the source RomFS/ExeFS.</summary>
    internal static string ResolveBatchExportDirectory(GameWorkspace workspace, string? requested, string folderName)
    {
        var baseDirectory = string.IsNullOrWhiteSpace(requested)
            ? workspace.RootPath
            : Path.GetFullPath(requested.Trim());
        if (File.Exists(baseDirectory))
            throw new WorkspaceException("La carpeta base de exportación ya existe como archivo.");
        if (IsPathInside(baseDirectory, workspace.RomFsPath)
            || (workspace.ExeFsPath is not null && IsPathInside(baseDirectory, workspace.ExeFsPath)))
            throw new WorkspaceException("La exportación no puede guardarse dentro del RomFS ni del ExeFS de origen.");

        Directory.CreateDirectory(baseDirectory);
        var name = $"{folderName}-{DateTime.Now:yyyyMMdd-HHmmss}";
        var output = Path.Combine(baseDirectory, name);
        if (Directory.Exists(output) || File.Exists(output))
            output = Path.Combine(baseDirectory, $"{name}-{Guid.NewGuid():N}");
        return output;
    }

    private static bool IsPathInside(string candidate, string root)
    {
        var fullRoot = Path.GetFullPath(root);
        var fullPath = Path.GetFullPath(candidate);
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (string.Equals(fullPath, fullRoot, comparison))
            return true;
        var rootPrefix = Path.EndsInDirectorySeparator(fullRoot)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(rootPrefix, comparison);
    }

    /// <summary>
    /// Runs <paramref name="apply"/> against a scratch copy of the RomFS and packs the result.
    /// </summary>
    /// <param name="extraGarcs">GARCs this editor needs on top of <see cref="RequiredGarcs"/>.</param>
    /// <param name="apply">Mutates the scratch config and returns the relative paths it changed.</param>
    public static ExportResult Export(
        string workspacePath,
        string? outputDirectory,
        string? requestedTitleId,
        int? language,
        string label,
        IEnumerable<string> extraGarcs,
        Func<GameConfig, IEnumerable<string>> apply)
    {
        var workspace = GameWorkspace.Open(workspacePath);
        var titleId = ResolveTitleId(workspace, requestedTitleId);
        var languageId = NormalizeLanguage(language);

        return InScratchRomFs(label, scratchRomFs =>
        {
            // The probe reads the untouched source dump; it exists to resolve GARC paths for the
            // copy below, which is what makes the scratch config initialisable in the first place.
            var probe = new GameConfig(workspace.Version);
            probe.Initialize(workspace.RomFsPath, Directory.GetParent(scratchRomFs)!.FullName, languageId);

            var needed = RequiredGarcs
                .Concat(probe.Generation == 7 ? Gen7RequiredGarcs : [])
                .Concat(extraGarcs)
                .Distinct(StringComparer.Ordinal);
            foreach (var name in needed)
                CopyRelativeFile(workspace.RomFsPath, scratchRomFs, probe.GetGARCFileName(name));

            var config = new GameConfig(workspace.Version);
            config.Initialize(scratchRomFs, Directory.GetParent(scratchRomFs)!.FullName, languageId);

            var changed = apply(config);
            return CreateLayeredFsArchive(outputDirectory, workspace.RomFsPath, scratchRomFs, titleId, "romfs", changed, label);
        });
    }

    /// <summary>
    /// Variant for editors that patch loose RomFS files instead of GARCs (currently
    /// <c>DllField.cro</c>). The config still reads from the source dump, because the loose file
    /// is copied on its own and no GARC is involved.
    /// </summary>
    public static ExportResult ExportLooseFiles(
        string workspacePath,
        string? outputDirectory,
        string? requestedTitleId,
        int? language,
        string label,
        IEnumerable<string> files,
        Action<GameWorkspace, GameConfig, string> apply)
    {
        var workspace = GameWorkspace.Open(workspacePath);
        var titleId = ResolveTitleId(workspace, requestedTitleId);
        var config = OpenReadOnly(workspace, language);
        var copied = files.Distinct(StringComparer.Ordinal).ToArray();

        return InScratchRomFs(label, scratchRomFs =>
        {
            foreach (var file in copied)
                CopyRelativeFile(workspace.RomFsPath, scratchRomFs, file);
            apply(workspace, config, scratchRomFs);
            var changed = copied.ToList();
            RebuildCrrIfPresent(workspace.RomFsPath, scratchRomFs, copied, changed);
            return CreateLayeredFsArchive(outputDirectory, workspace.RomFsPath, scratchRomFs, titleId, "romfs", changed, label);
        });
    }

    /// <summary>
    /// Rehashes every top-level CRO and rebuilds <c>.crr/static.crr</c> when the workspace has a
    /// CRR table. Only files whose bytes actually change are included in the LayeredFS patch.
    /// </summary>
    public static ExportResult ExportCrr(
        string workspacePath,
        string? outputDirectory,
        string? requestedTitleId,
        string label)
    {
        var workspace = GameWorkspace.Open(workspacePath);
        var titleId = ResolveTitleId(workspace, requestedTitleId);
        const string crrRelative = ".crr/static.crr";
        var sourceCrr = GetChildPath(workspace.RomFsPath, crrRelative);
        if (!File.Exists(sourceCrr))
            throw new WorkspaceException("No encuentro RomFS/.crr/static.crr en el workspace.");

        var sourceCros = EnumerateCroFiles(workspace.RomFsPath);
        if (sourceCros.Length == 0)
            throw new WorkspaceException("No encuentro archivos CRO en la raíz del RomFS.");

        return InScratchRomFs(label, scratchRomFs =>
        {
            var changed = new List<string>();
            var prepared = new List<byte[]>(sourceCros.Length);
            foreach (var sourceCro in sourceCros)
            {
                var relative = Path.GetFileName(sourceCro);
                var original = File.ReadAllBytes(sourceCro);
                var fixedCro = CRO.Rehash(original);
                prepared.Add(fixedCro);
                if (fixedCro.SequenceEqual(original))
                    continue;

                var destination = GetChildPath(scratchRomFs, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.WriteAllBytes(destination, fixedCro);
                changed.Add(relative);
            }

            var rebuilt = CRO.RebuildCRR(File.ReadAllBytes(sourceCrr), prepared);
            if (rebuilt.Changed)
            {
                CopyRelativeFile(workspace.RomFsPath, scratchRomFs, crrRelative);
                File.WriteAllBytes(GetChildPath(scratchRomFs, crrRelative), rebuilt.Crr);
                changed.Add(crrRelative);
            }

            return CreateLayeredFsArchive(outputDirectory, workspace.RomFsPath, scratchRomFs, titleId,
                "romfs", changed, label);
        });
    }

    /// <summary>
    /// Runs an ExeFS editor against a scratch copy of <c>code.bin</c> and emits an ExeFS
    /// LayeredFS patch. The loaded ROM config is supplied so the editor can validate IDs against
    /// the game's own text tables.
    /// </summary>
    public static ExportResult ExportExeFs(
        string workspacePath,
        string? outputDirectory,
        string? requestedTitleId,
        int? language,
        string label,
        Func<GameWorkspace, GameConfig, byte[], byte[]> apply)
    {
        var workspace = GameWorkspace.Open(workspacePath);
        var titleId = ResolveTitleId(workspace, requestedTitleId);
        var languageId = NormalizeLanguage(language);
        var sourceCode = ReadCode(workspace);
        var config = OpenReadOnly(workspace, languageId);
        var scratch = Path.Combine(Path.GetTempPath(), $"pk3ds-{label}-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(scratch);
            var edited = apply(workspace, config, sourceCode);
            if (edited is null || edited.Length == 0)
                throw new WorkspaceException("El editor no produjo un code.bin válido.");
            const string outputCodeName = "code.bin";
            File.WriteAllBytes(Path.Combine(scratch, outputCodeName), edited);
            return CreateLayeredFsArchive(outputDirectory, workspace.ExeFsPath!, scratch, titleId,
                "", [outputCodeName], label);
        }
        finally
        {
            if (Directory.Exists(scratch))
                Directory.Delete(scratch, recursive: true);
        }
    }

    private static ExportResult InScratchRomFs(string label, Func<string, ExportResult> body)
    {
        var root = Path.Combine(Path.GetTempPath(), $"pk3ds-{label}-{Guid.NewGuid():N}");
        var scratchRomFs = Path.Combine(root, "romfs");
        try
        {
            Directory.CreateDirectory(scratchRomFs);
            return body(scratchRomFs);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private static string FindCodeBin(GameWorkspace workspace)
    {
        if (workspace.ExeFsPath is null)
            throw new WorkspaceException("Falta ExeFS. Extraé el code.bin del dump para editar este módulo.");
        return GameWorkspace.FindCodeFile(workspace.ExeFsPath)
            ?? throw new WorkspaceException("No encuentro code.bin dentro de ExeFS.");
    }

    /// <summary>
    /// Reads code.bin in the format expected by the ExeFS editors. CXI extraction preserves the
    /// original BLZ-compressed payload, so decode it in memory and leave the source workspace
    /// untouched. Already decompressed files are returned as-is.
    /// </summary>
    internal static byte[] ReadCode(GameWorkspace workspace)
    {
        var code = File.ReadAllBytes(FindCodeBin(workspace));
        if (BLZCoder.TryDecode(code, out var decoded))
            code = decoded;
        if (code.Length == 0 || code.Length % CodeAlignment != 0)
            throw new WorkspaceException("El code.bin debe estar descomprimido y alineado a 0x200 bytes.");
        return code;
    }

    private static ExportResult CreateLayeredFsArchive(
        string? outputDirectory, string sourceRomFs, string scratchRomFs,
        string titleId, string layer, IEnumerable<string> changedFiles, string labelPrefix)
    {
        var outputBase = ResolveOutputBase(outputDirectory, sourceRomFs);
        var label = $"pk3ds-mac-{labelPrefix}-{DateTime.Now:yyyyMMdd-HHmmss}";
        var outputRoot = Path.Combine(outputBase, label);
        var titleRoot = Path.Combine(outputRoot, "luma", "titles", titleId.ToUpperInvariant());
        var layeredRoot = string.IsNullOrEmpty(layer)
            ? titleRoot
            : Path.Combine(titleRoot, layer);
        Directory.CreateDirectory(layeredRoot);
        var changed = changedFiles.Distinct(StringComparer.Ordinal).ToArray();
        foreach (var relativePath in changed)
            CopyRelativeFile(scratchRomFs, layeredRoot, relativePath);

        var zipPath = Path.Combine(outputBase, $"{label}-LayeredFS.zip");
        ZipFile.CreateFromDirectory(outputRoot, zipPath, CompressionLevel.Fastest, includeBaseDirectory: false);
        return new ExportResult(outputRoot, zipPath, changed.Select(path => path.Replace(Path.DirectorySeparatorChar, '/')).ToArray());
    }

    private static string ResolveOutputBase(string? outputDirectory, string romfs)
    {
        var target = string.IsNullOrWhiteSpace(outputDirectory)
            ? Path.Combine(Directory.GetParent(romfs)!.FullName, "pk3ds-mac-output")
            : Path.GetFullPath(outputDirectory.Trim());
        Directory.CreateDirectory(target);
        return target;
    }

    internal static void CopyRelativeFile(string sourceRoot, string destinationRoot, string relativePath)
    {
        var source = GetChildPath(sourceRoot, relativePath);
        if (!File.Exists(source))
            throw new WorkspaceException($"Falta un archivo necesario en el RomFS: {relativePath}");
        var destination = GetChildPath(destinationRoot, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite: true);
    }

    /// <summary>
    /// CRO edits normally need the matching static CRR hash table. If the source dump contains
    /// one, rebuild it in the scratch output together with the changed CROs; the source dump is
    /// never touched. Dumps without a CRR continue to produce the ordinary CRO-only patch.
    /// </summary>
    private static void RebuildCrrIfPresent(string sourceRoot, string scratchRoot, string[] copiedFiles, ICollection<string> changed)
    {
        const string crrRelative = ".crr/static.crr";
        var sourceCrr = GetChildPath(sourceRoot, crrRelative);
        if (!File.Exists(sourceCrr))
            return;

        var croPaths = EnumerateCroFiles(sourceRoot);
        if (croPaths.Length == 0)
            return;

        var copiedNames = copiedFiles
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var prepared = new List<byte[]>(croPaths.Length);
        foreach (var sourceCro in croPaths)
        {
            var name = Path.GetFileName(sourceCro);
            var input = copiedNames.Contains(name) ? GetChildPath(scratchRoot, name) : sourceCro;
            var original = File.ReadAllBytes(input);
            var fixedCro = CRO.Rehash(original);
            prepared.Add(fixedCro);
            if (copiedNames.Contains(name) || !fixedCro.SequenceEqual(original))
            {
                File.WriteAllBytes(GetChildPath(scratchRoot, name), fixedCro);
                if (!changed.Contains(name, StringComparer.OrdinalIgnoreCase))
                    changed.Add(name);
            }
        }

        var rebuilt = CRO.RebuildCRR(File.ReadAllBytes(sourceCrr), prepared);
        if (!rebuilt.Changed)
            return;
        CopyRelativeFile(sourceRoot, scratchRoot, crrRelative);
        File.WriteAllBytes(GetChildPath(scratchRoot, crrRelative), rebuilt.Crr);
        if (!changed.Contains(crrRelative, StringComparer.OrdinalIgnoreCase))
            changed.Add(crrRelative);
    }

    /// <summary>
    /// Enumerates real top-level CRO binaries in <paramref name="romFsPath"/>, ignoring macOS
    /// AppleDouble sidecar files (<c>._*.cro</c>) that appear on exFAT/SD transfers.
    /// </summary>
    internal static string[] EnumerateCroFiles(string romFsPath) =>
        Directory.EnumerateFiles(romFsPath, "*.cro", SearchOption.TopDirectoryOnly)
            .Where(path => !Path.GetFileName(path).StartsWith("._", StringComparison.Ordinal))
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToArray();

    /// <summary>
    /// Resolves <paramref name="relativePath"/> under <paramref name="root"/>, refusing any path
    /// that escapes it. Relative paths reach here from request payloads, so this is a trust boundary.
    /// </summary>
    internal static string GetChildPath(string root, string relativePath)
    {
        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(normalizedRoot, relativePath));
        if (!path.StartsWith(normalizedRoot, StringComparison.Ordinal))
            throw new WorkspaceException("La ruta de archivo no es válida.");
        return path;
    }
}
