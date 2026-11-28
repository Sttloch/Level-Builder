#if LEVELBUILDER_PROBUILDER
using NUnit.Framework;
using UnityEngine;
using UnityEngine.ProBuilder;
using LevelBuilder;
using LevelBuilder.Editor;

public class ProBuilderConverterTests
{
    GameObject go;

    [TearDown] public void TearDown()
    {
        if (go != null) Object.DestroyImmediate(go);
    }

    [Test] public void ConvertFloor_CreatesProBuilderMeshWithSameMaterials()
    {
        go = new GameObject("TestBuilding");
        var r = go.AddComponent<BuildingRenderer>();
        var b = go.GetComponent<Building>();
        var f = b.data.AddFloor();
        var south = b.data.AddSegment(f, new Vector2(0, 0), new Vector2(4, 0))[0];
        var o = b.data.AddOpening(f, south.id, new WallOpening { type = OpeningType.Door, center = 2f, width = 0.9f, height = 2.1f });
        b.data.AddSegment(f, new Vector2(4, 0), new Vector2(4, 4));
        b.data.AddSegment(f, new Vector2(4, 4), new Vector2(0, 4));
        b.data.AddSegment(f, new Vector2(0, 4), new Vector2(0, 0));
        r.Regenerate();
        var gen = go.transform.Find("Floor 0/Walls");
        int mats = gen.GetComponent<MeshRenderer>().sharedMaterials.Length;
        int subs = gen.GetComponent<MeshFilter>().sharedMesh.subMeshCount;

        var root = ProBuilderConverter.ConvertFloor(b, 0);
        Assert.IsNotNull(root);
        Assert.AreEqual("Planta 0 (ProBuilder)", root.name);
        Assert.AreEqual(HideFlags.None, root.hideFlags & HideFlags.DontSave);
        var walls = root.transform.Find("Walls");
        var pb = walls.GetComponent<ProBuilderMesh>();
        Assert.IsNotNull(pb);
        Assert.Greater(pb.faceCount, 0);
        Assert.AreEqual(mats, walls.GetComponent<MeshRenderer>().sharedMaterials.Length);
        Assert.AreEqual(subs, walls.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
        Assert.Contains(f.id, b.convertedFloors);
        Assert.AreEqual(f.id, root.GetComponent<ConvertedFloorMarker>().floorId);
        var door = root.transform.Find("Doors/" + o.id).GetComponent<Door>();
        Assert.IsNotNull(door);
        Assert.IsNotNull(door.GetComponent<DoorEventRelay>());
        r.Regenerate();
        Assert.IsNull(go.transform.Find("Floor 0"));
        Assert.IsNotNull(go.transform.Find("Planta 0 (ProBuilder)"));
        Assert.AreSame(door, r.FindDoor(o.id));
    }
}
#endif
