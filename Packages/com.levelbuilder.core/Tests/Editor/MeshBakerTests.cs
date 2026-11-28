using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using LevelBuilder;
using LevelBuilder.Editor;

public class MeshBakerTests
{
    const string Folder = "Assets/LevelBuilderTestsTmp/Horneado";
    const string Root = "Assets/LevelBuilderTestsTmp";
    GameObject go;
    BuildingRenderer r;
    Building b;
    GameObject instance;

    [SetUp] public void SetUp()
    {
        go = new GameObject("TestBuilding");
        r = go.AddComponent<BuildingRenderer>();
        b = go.GetComponent<Building>();
    }

    [TearDown] public void TearDown()
    {
        if (instance != null) Object.DestroyImmediate(instance);
        if (go != null) Object.DestroyImmediate(go);
        AssetDatabase.DeleteAsset(Root);
    }

    void Build()
    {
        var f = b.data.AddFloor();
        var south = b.data.AddSegment(f, new Vector2(0, 0), new Vector2(4, 0))[0];
        b.data.AddSegment(f, new Vector2(4, 0), new Vector2(4, 4));
        var north = b.data.AddSegment(f, new Vector2(4, 4), new Vector2(0, 4))[0];
        b.data.AddSegment(f, new Vector2(0, 4), new Vector2(0, 0));
        b.data.AddOpening(f, south.id, new WallOpening { type = OpeningType.Door, center = 2f, width = 0.9f, height = 2.1f });
        b.data.AddOpening(f, north.id, new WallOpening { type = OpeningType.Window, center = 2f, width = 1f, height = 1f, sill = 1f });
        r.Regenerate();
    }

    bool HasGenerated()
    {
        for (int c = 0; c < go.transform.childCount; c++)
            if (BuildingRenderer.IsGeneratedFloor(go.transform.GetChild(c), out _)) return true;
        return false;
    }

    [Test] public void Bake_CreatesAssetsAndPersistentObjects()
    {
        Build();
        MeshBaker.Bake(b, Folder);
        Assert.IsTrue(b.baked);
        Assert.AreEqual(Folder, b.bakedFolder);
        Assert.IsFalse(HasGenerated());
        var roots = go.GetComponentsInChildren<BakedFloorMarker>(true);
        Assert.AreEqual(1, roots.Length);
        Assert.AreEqual("Planta 0 (horneada)", roots[0].name);
        var filters = go.GetComponentsInChildren<MeshFilter>(true);
        Assert.Greater(filters.Length, 0);
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            Assert.AreEqual(HideFlags.None, t.gameObject.hideFlags & (HideFlags.DontSave | HideFlags.HideInHierarchy), t.name);
        foreach (var mf in filters)
        {
            Assert.IsNotNull(mf.sharedMesh, mf.name);
            Assert.IsTrue(EditorUtility.IsPersistent(mf.sharedMesh), mf.name);
            StringAssert.StartsWith(Folder + "/Planta0_", AssetDatabase.GetAssetPath(mf.sharedMesh));
        }
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in mr.sharedMaterials)
                Assert.IsTrue(m == null || (m.hideFlags & HideFlags.DontSave) == 0, mr.name);
        Assert.IsTrue(AssetDatabase.FindAssets("t:Material", new[] { Folder }).Length > 0, "glass saved as .mat");
    }

    [Test] public void Baked_IsNotRegenerated()
    {
        Build();
        MeshBaker.Bake(b, Folder);
        var before = go.GetComponentsInChildren<Transform>(true).ToArray();
        r.Regenerate();
        r.Regenerate(0);
        var after = go.GetComponentsInChildren<Transform>(true).ToArray();
        CollectionAssert.AreEqual(before, after);
        Assert.IsFalse(HasGenerated());
    }

    [Test] public void Baked_DoorsStillHaveDoorComponent()
    {
        Build();
        var id = b.data.floors[0].segments.SelectMany(s => s.openings).First(o => o.type == OpeningType.Door).id;
        MeshBaker.Bake(b, Folder);
        var door = b.FindDoor(id);
        Assert.IsNotNull(door);
        Assert.IsNotNull(door.GetComponent<DoorEventRelay>());
        Assert.IsNotNull(door.leaf);
    }

    [Test] public void Unbake_RestoresParametricAndDeletesAssets()
    {
        Build();
        MeshBaker.Bake(b, Folder);
        MeshBaker.Unbake(b, true);
        Assert.IsFalse(b.baked);
        Assert.AreEqual(0, go.GetComponentsInChildren<BakedFloorMarker>(true).Length);
        Assert.IsTrue(HasGenerated());
        Assert.IsFalse(AssetDatabase.IsValidFolder(Folder) && AssetDatabase.FindAssets("", new[] { Folder }).Length > 0);
    }

    [Test] public void UndoBake_RestoresParametric()
    {
        Build();
        MeshBaker.Bake(b, Folder);
        Undo.PerformUndo();
        Assert.IsFalse(b.baked);
        r.Regenerate();
        Assert.IsTrue(HasGenerated());
        Assert.AreEqual(0, go.GetComponentsInChildren<BakedFloorMarker>(true).Length);
    }

    [Test] public void UnbakeKeepingAssets_KeepsAssets()
    {
        Build();
        MeshBaker.Bake(b, Folder);
        int n = AssetDatabase.FindAssets("", new[] { Folder }).Length;
        Assert.Greater(n, 0);
        MeshBaker.Unbake(b, false);
        Assert.IsFalse(b.baked);
        Assert.IsTrue(HasGenerated());
        Assert.AreEqual(n, AssetDatabase.FindAssets("", new[] { Folder }).Length);
    }

    [Test] public void BakedPrefab_ReferencesAssets()
    {
        Build();
        MeshBaker.Bake(b, Folder);
        var path = Folder + "/Edificio.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Assert.IsNotNull(prefab);
        instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var filters = instance.GetComponentsInChildren<MeshFilter>(true);
        Assert.Greater(filters.Length, 0);
        foreach (var mf in filters)
        {
            Assert.IsNotNull(mf.sharedMesh, mf.name);
            Assert.IsTrue(EditorUtility.IsPersistent(mf.sharedMesh), mf.name);
        }
    }
}
