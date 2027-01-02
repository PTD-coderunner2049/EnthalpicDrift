using System.Globalization;
using DeltaEnthalpy.ThermaSys.Shared;
using Keen.Game2.Simulation.GameSystems.GridId;
using Keen.Game2.Simulation.RuntimeSystems.Saves;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.DCS.Components;
using SE2Core;

namespace DeltaEnthalpy.Game.ThermaSys;

/// <summary>Tracks initialized thermal values and saves them in a sidecar keyed to the world GUID.</summary>
internal static class ThermalTracer
{
    private static Guid? _worldId;
    private static string? _path;
    private static bool _loaded;
    private static bool _hadSnapshot;
    private static int _savedRevision = -1;
    private static int _scan;

    public static void Tick()
    {
        // The server session owns authoritative blocks in single-player and dedicated-server worlds.
        var session = Sessions.Server ?? Sessions.Client;
        if (session == null)
        {
            Reset();
            return;
        }

        var saveInfo = session.SessionComponents.TryGet<GameSaveInfoSessionComponent>();
        if (saveInfo == null || saveInfo.PersistentID == Guid.Empty)
            return; // world identity is not ready yet
        if (_worldId != saveInfo.PersistentID)
            StartWorld(saveInfo.PersistentID);

        if (!_loaded)
        {
            _hadSnapshot = ThermalEnergySnapshotFile.TryRead(_path!, _worldId!.Value.ToString("D"), out var snapshot);
            if (!_hadSnapshot)
                Log.Write($"No usable thermal-energy snapshot for world {_worldId:D}; initializing live blocks as discovered.");
            else
            {
                BlockThermalStateStore.Restore(snapshot.Blocks);
                Log.Write($"Restored {snapshot.Blocks.Count} thermal-energy values for world {_worldId:D}.");
            }
            _loaded = true;
            _savedRevision = BlockThermalStateStore.Revision;
        }

        if (++_scan < 1) return;
        _scan = 0;
        var active = new HashSet<string>(StringComparer.Ordinal);
        var loadedGridIds = new HashSet<int>();
        foreach (Entity entity in session.Entities)
        {
            var grid = entity.TryGet<CubeGridComponent>();
            if (grid == null || !entity.Data.Has<GridIdData>())
                continue;
            int gridId = entity.Data.Get<GridIdData>().Id;
            loadedGridIds.Add(gridId);
            grid.VisitAllBlocksWithComponent<CubeBlockComponent>(block =>
            {
                string key = BlockKey(gridId, block);
                active.Add(key);
                if (!BlockThermalProfileStore.TryGet(block.Definition.Guid.ToString(), out var profile))
                    return;
                if (BlockThermalStateStore.TryGet(key, out var restored) && restored.IsInitialized)
                    return;
                if (!_hadSnapshot || block.BuildProgress >= block.Definition.MinFunctionalBuildProgress)
                    BlockThermalStateStore.TryInitialize(key, profile.InitialThermalEnergy);
                else
                    BlockThermalStateStore.GetOrCreate(key);
            }, includeSubgrids: false);
        }

        BlockThermalStateStore.KeepOnlyInLoadedGrids(active, loadedGridIds);
        bool profilesReady = RawBakerStore.Revision > 0 && BlockThermalProfileStore.Revision > 0;
        if (!_hadSnapshot && profilesReady)
            _hadSnapshot = true; // the first complete enumeration seeds every already-present block
        if (profilesReady && _savedRevision != BlockThermalStateStore.Revision)
            Save();
    }

    private static string BlockKey(int gridId, CubeBlockComponent block)
    {
        var cell = block.AABB.Min;
        return string.Create(CultureInfo.InvariantCulture,
            $"{gridId}/{cell.X},{cell.Y},{cell.Z}/{block.Definition.Guid:D}");
    }

    internal static bool TryGetBlockKey(CubeBlockComponent block, out string key)
    {
        var gridEntity = block.Grid?.Entity;
        if (gridEntity == null || !gridEntity.Data.Has<GridIdData>())
        {
            key = string.Empty;
            return false;
        }

        key = BlockKey(gridEntity.Data.Get<GridIdData>().Id, block);
        return true;
    }

    private static void StartWorld(Guid worldId)
    {
        Reset();
        _worldId = worldId;
        string logRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SpaceEngineers2", Log.Short);
        string root = Path.Combine(logRoot, "Tracers", "ThermalTracer");
        Directory.CreateDirectory(root);
        _path = Path.Combine(root, worldId.ToString("N") + ".jsonc");

        // Carry over snapshots written under earlier folder names. The originals are kept.
        string name = worldId.ToString("N") + ".json";
        string[] legacyPaths =
        [
            Path.ChangeExtension(_path, ".json"),
            Path.Combine(logRoot, "Traccers", "ThermalTracer", name),
            Path.Combine(logRoot, "Trackers", "ThermalTracer", name),
            Path.Combine(logRoot, "Trackers", "ThermalWatcher", name),
            Path.Combine(logRoot, "Watcher", "ThermalWatcher", name),
            Path.Combine(logRoot, "ThermalEnergy", name),
        ];
        try
        {
            string? source = ThermalEnergySnapshotFile.Migrate(_path, worldId.ToString("D"), legacyPaths);
            if (source != null)
                Log.Write($"Migrated thermal-energy snapshot from {source}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Could not migrate legacy thermal-energy snapshot: {ex.Message}");
        }
    }

    private static void Save()
    {
        var snapshot = ThermalEnergySnapshotFile.Create(_worldId!.Value.ToString("D"), BlockThermalStateStore.Snapshot());
        try
        {
            ThermalEnergySnapshotFile.WriteAtomic(_path!, snapshot);
            _savedRevision = BlockThermalStateStore.Revision;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Could not save thermal-energy values: {ex.Message}");
        }
    }

    private static void Reset()
    {
        if (_worldId == null && !_loaded) return;
        BlockThermalStateStore.Clear();
        _worldId = null;
        _path = null;
        _loaded = false;
        _hadSnapshot = false;
        _savedRevision = -1;
        _scan = 0;
    }
}
