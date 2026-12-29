using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace TypingGame.Tests.PlayMode
{
    /// <summary>
    /// Loads each level scene at runtime through <see cref="SceneManager"/> (the same way the game does
    /// from the _Start flow) and checks that its tilemaps contain the intended layout.
    /// </summary>
    /// <remarks>
    /// This guards against level layouts stored as prefab-instance overrides on a prefab being silently
    /// dropped when Unity changes how a component is serialized (for example Tilemap's move from
    /// <c>m_Tiles</c> to <c>m_TileChunks</c>). The editor's Scene view can look correct while a runtime
    /// scene load falls back to the base prefab's tiles, because opening a scene in the editor upgrades
    /// legacy data in memory.
    ///
    /// The expected hashes are computed from the intended layouts (as seen in the editor). If a level
    /// layout is changed on purpose, update its expected values here; the failure message reports the
    /// actual count, bounds and hash.
    ///
    /// Hash = FNV-1a 64-bit over the ordinal-sorted lines "x,y,z|tileAssetName\n".
    /// </remarks>
    public class LevelTilemapTests
    {
        private sealed class ExpectedTilemap
        {
            public readonly string Name;
            public readonly int Count;
            public readonly BoundsInt Bounds;
            public readonly ulong Hash;

            public ExpectedTilemap(string name, int count, int xMin, int yMin, int width, int height, ulong hash)
            {
                Name = name;
                Count = count;
                Bounds = new BoundsInt(xMin, yMin, 0, width, height, 1);
                Hash = hash;
            }
        }

        private sealed class ExpectedLevel
        {
            public readonly string SceneName;
            public readonly ExpectedTilemap[] Tilemaps;

            public ExpectedLevel(string sceneName, params ExpectedTilemap[] tilemaps)
            {
                SceneName = sceneName;
                Tilemaps = tilemaps;
            }
        }

        private static readonly ExpectedLevel[] Levels =
        {
            new ExpectedLevel("Early1",
                new ExpectedTilemap("BackgroundTiles", 79, -9, -8, 15, 9, 0x1D6DDC453D05892AUL),
                new ExpectedTilemap("PathTiles", 56, -8, -7, 13, 7, 0x5A793B9EA7AE3937UL)),
            new ExpectedLevel("Mid1",
                new ExpectedTilemap("BackgroundTiles", 114, -9, -11, 15, 15, 0x42761883DF274F2EUL),
                new ExpectedTilemap("PathTiles", 111, -8, -10, 13, 13, 0x981927703782DA1AUL)),
            new ExpectedLevel("Later1",
                new ExpectedTilemap("BackgroundTiles", 236, -16, -12, 23, 21, 0x3C7E603167680E4DUL),
                new ExpectedTilemap("PathTiles", 247, -15, -11, 21, 19, 0x80F8EA8B609CF6FBUL)),
        };

        [UnityTest]
        public IEnumerator Levels_loaded_at_runtime_have_expected_tilemaps()
        {
            var failures = new StringBuilder();

            foreach (var level in Levels)
            {
                var loadOperation = SceneManager.LoadSceneAsync(level.SceneName, LoadSceneMode.Single);
                Assert.That(loadOperation, Is.Not.Null, $"Could not start loading scene '{level.SceneName}'. Is it in Build Settings?");

                while (!loadOperation.isDone)
                    yield return null;

                // Give Awake/OnEnable/Start and any tilemap refresh a frame to run.
                yield return null;
                yield return null;

                var tilemaps = new Dictionary<string, Tilemap>();
                foreach (var tilemap in UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include))
                {
                    if (tilemap == null || tilemap.gameObject.scene.name != level.SceneName) continue;
                    tilemaps[tilemap.name] = tilemap;
                }

                foreach (var expected in level.Tilemaps)
                {
                    if (!tilemaps.TryGetValue(expected.Name, out var tilemap))
                    {
                        failures.AppendLine(
                            $"{level.SceneName}: expected Tilemap '{expected.Name}' was not found (found: {string.Join(", ", tilemaps.Keys)}).");
                        continue;
                    }

                    int count = 0;
                    foreach (var position in tilemap.cellBounds.allPositionsWithin)
                        if (tilemap.HasTile(position)) count++;

                    var bounds = tilemap.cellBounds;
                    var hash = ComputeHash(tilemap);

                    bool matches = count == expected.Count
                                   && bounds == expected.Bounds
                                   && hash == expected.Hash;

                    if (!matches)
                    {
                        failures.AppendLine(
                            $"{level.SceneName}/{expected.Name}: expected count={expected.Count}, bounds={expected.Bounds}, hash=0x{expected.Hash:X16}; " +
                            $"but runtime load produced count={count}, bounds={bounds}, hash=0x{hash:X16}. " +
                            "The level's serialized tile overrides were probably not applied at runtime; " +
                            "re-save the scene and its prefab in the current Unity version.");
                    }
                }
            }

            Assert.That(failures.Length, Is.Zero, failures.ToString());
        }

        private static ulong ComputeHash(Tilemap tilemap)
        {
            var entries = new List<string>();
            foreach (var position in tilemap.cellBounds.allPositionsWithin)
            {
                if (!tilemap.HasTile(position)) continue;
                var tile = tilemap.GetTile(position);
                entries.Add($"{position.x},{position.y},{position.z}|{(tile == null ? "<null>" : tile.name)}");
            }

            entries.Sort(StringComparer.Ordinal);

            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;

            foreach (var entry in entries)
            {
                foreach (var character in entry)
                {
                    hash ^= (byte)character;
                    hash *= prime;
                }

                hash ^= (byte)'\n';
                hash *= prime;
            }

            return hash;
        }
    }
}
