using pk3DS.Core.CTR;
using pk3DS.Editors;

namespace pk3DS.Editors.Tests;

public sealed class XyWildRandomizerTests
{
    [Fact]
    public void CatalogAndTableReadCompressedXyAreasAndResolveZoneNames()
    {
        using var workspace = new SyntheticXyWorkspace(speciesCount: 18);
        workspace.WriteWildFixture(compressed: true);

        var catalog = WildGen6Editor.GetCatalog(new WildGen6CatalogRequest(workspace.RomFs, Language: 2));

        Assert.Equal("XY", catalog.Game);
        Assert.Equal(2, catalog.Areas.Length);
        Assert.Equal(0, catalog.Areas[0].FileIndex);
        Assert.Equal(0, catalog.Areas[0].LocationIndex);
        Assert.Equal("000 · Zona1", catalog.Areas[0].Name);
        Assert.True(catalog.Areas[0].HasEncounters);
        Assert.Equal(1, catalog.Areas[1].FileIndex);
        Assert.Equal(1, catalog.Areas[1].LocationIndex);
        Assert.Equal("001 · Zona2", catalog.Areas[1].Name);
        Assert.True(catalog.Areas[1].HasEncounters);

        var table = WildGen6Editor.GetTable(new WildGen6TableRequest(workspace.RomFs, FileIndex: 1, Language: 2));
        Assert.Equal("001 · Zona2", table.AreaName);
        Assert.Equal(94, table.Groups.Sum(group => group.Slots.Length));
        Assert.Equal(3, table.Groups[0].Slots[0].Species);
    }

    [Fact]
    public void ExportRecompressesEditedXyAreaInLayeredFsArchive()
    {
        using var workspace = new SyntheticXyWorkspace(speciesCount: 18);
        workspace.WriteWildFixture(compressed: true);
        var sourcePath = Path.Combine(workspace.RomFs, "a", "0", "1", "2");
        var sourceGarc = File.ReadAllBytes(sourcePath);

        var table = WildGen6Editor.GetTable(new WildGen6TableRequest(workspace.RomFs, FileIndex: 0, Language: 2));
        var updatedGroups = table.Groups.Select((group, groupIndex) => groupIndex == 0
            ? group with
            {
                Slots = group.Slots.Select((slot, slotIndex) => slotIndex == 0
                    ? new WildGen6Slot(Species: 12, Form: 0, MinLevel: 25, MaxLevel: 28)
                    : slot).ToArray(),
            }
            : group).ToArray();

        var result = WildGen6Editor.Export(new WildGen6ExportRequest(
            workspace.RomFs, workspace.OutputDirectory, SyntheticWorkspace.TitleId,
            FileIndex: 0, Groups: updatedGroups, Language: 2));

        Assert.Equal(sourceGarc, File.ReadAllBytes(sourcePath));
        Assert.Equal(["a/0/1/2"], result.ChangedFiles);
        ExportAssertions.AssertContentDiffersFromSource(result, workspace);

        var exported = ExportAssertions.ReadGarcArchive(result, "a/0/1/2");
        var rawGarc = new GARC.MemGARC(exported);
        Assert.Equal(3, rawGarc.FileCount);
        Assert.Equal(0x11, rawGarc.GetFile(0)[0]);
        Assert.Equal(0x11, rawGarc.GetFile(1)[0]);

        var decodedGarc = new GARC.LazyGARC(exported);
        var area0 = decodedGarc[0];
        Assert.True(WildGen6Editor.TryGetEncounterOffset(area0, oras: false, out var offset));
        var slots = WildGen6Editor.ReadSlots(area0, offset, WildGen6Editor.GetSlotCount(oras: false));
        Assert.Equal(new WildGen6Slot(Species: 12, Form: 0, MinLevel: 25, MaxLevel: 28), slots[0]);
    }

    [Fact]
    public void RandomizerUpdatesCompressedXyAreasAndPreservesLzssAndZoneData()
    {
        using var workspace = new SyntheticXyWorkspace(speciesCount: 18);
        workspace.WriteWildFixture(compressed: true);
        var sourcePath = Path.Combine(workspace.RomFs, "a", "0", "1", "2");
        var sourceGarc = File.ReadAllBytes(sourcePath);

        var result = RandomizerService.Randomize(new RandomizeRequest(
            workspace.RomFs, workspace.OutputDirectory, SyntheticWorkspace.TitleId, Language: 2,
            RandomizeAbilities: false, RandomizeHeldItems: false, RandomizeLearnsets: false,
            Wild: new WildRandomizerOptions(
                Enabled: true, RandomizeSpecies: true, RandomizeLevels: true,
                LevelMultiplier: 1.5m, HomogeneousHordes: true)));

        Assert.Equal(sourceGarc, File.ReadAllBytes(sourcePath));
        Assert.Equal(["a/0/1/2"], result.ChangedFiles);
        ExportAssertions.AssertContentDiffersFromSource(result, workspace);

        var exported = ExportAssertions.ReadGarcArchive(result, "a/0/1/2");
        var rawGarc = new GARC.MemGARC(exported);
        Assert.Equal(3, rawGarc.FileCount);
        Assert.Equal(0x11, rawGarc.GetFile(0)[0]);
        Assert.Equal(0x11, rawGarc.GetFile(1)[0]);
        Assert.Equal(new GARC.MemGARC(sourceGarc).GetFile(2), rawGarc.GetFile(2));

        var decodedGarc = new GARC.LazyGARC(exported);
        for (var areaIndex = 0; areaIndex < 2; areaIndex++)
        {
            var area = decodedGarc[areaIndex];
            Assert.True(WildGen6Editor.TryGetEncounterOffset(area, oras: false, out var offset));
            var slots = WildGen6Editor.ReadSlots(area, offset, WildGen6Editor.GetSlotCount(oras: false));
            Assert.All(slots, slot =>
            {
                Assert.InRange(slot.Species, 1, 17);
                Assert.Equal(slot.MaxLevel, slot.MinLevel);
            });
        }
    }
}
