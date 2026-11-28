using NUnit.Framework;
using UnityEngine;
using LevelBuilder;
using LevelBuilder.Editor;

public class ConvertedFloorTests
{
    GameObject go;
    BuildingRenderer r;
    Building b;

    [SetUp] public void SetUp()
    {
        go = new GameObject("TestBuilding");
        r = go.AddComponent<BuildingRenderer>();
        b = go.GetComponent<Building>();
    }

    [TearDown] public void TearDown()
    {
        if (go != null) Object.DestroyImmediate(go);
    }

    FloorData Square()
    {
        var f = b.data.AddFloor();
        b.data.AddSegment(f, new Vector2(0, 0), new Vector2(4, 0));
        b.data.AddSegment(f, new Vector2(4, 0), new Vector2(4, 4));
        b.data.AddSegment(f, new Vector2(4, 4), new Vector2(0, 4));
        b.data.AddSegment(f, new Vector2(0, 4), new Vector2(0, 0));
        return f;
    }

    bool HasGenerated(int index)
    {
        for (int c = 0; c < go.transform.childCount; c++)
            if (BuildingRenderer.IsGeneratedFloor(go.transform.GetChild(c), out int i) && i == index) return true;
        return false;
    }

    [Test] public void ConvertedFloor_IsNotRegenerated()
    {
        Square();
        var f1 = Square();
        r.Regenerate();
        Assert.IsTrue(HasGenerated(1));
        b.convertedFloors.Add(f1.id);
        r.Regenerate();
        Assert.IsTrue(HasGenerated(0));
        Assert.IsFalse(HasGenerated(1));
        r.Regenerate(1);
        Assert.IsFalse(HasGenerated(1));
        Assert.IsTrue(HasGenerated(0));
    }

    [Test] public void ConvertedFloor_UserObjectsUntouched()
    {
        var f = Square();
        b.convertedFloors.Add(f.id);
        var user = new GameObject("Planta 0 (ProBuilder)");
        user.transform.SetParent(go.transform, false);
        r.Regenerate();
        r.Regenerate(0);
        Assert.IsTrue(user != null);
        Assert.AreSame(go.transform, user.transform.parent);
        Assert.IsFalse(HasGenerated(0));
    }

    [Test] public void UnconvertingRestoresGeneration()
    {
        var f = Square();
        b.convertedFloors.Add(f.id);
        r.Regenerate();
        Assert.IsFalse(HasGenerated(0));
        b.convertedFloors.Remove(f.id);
        r.Regenerate(0);
        Assert.IsTrue(HasGenerated(0));
        Assert.IsTrue(b.IsConverted(0) == false);
    }

    WallOpening SquareWithDoor(out FloorData f)
    {
        f = b.data.AddFloor();
        var south = b.data.AddSegment(f, new Vector2(0, 0), new Vector2(4, 0))[0];
        b.data.AddSegment(f, new Vector2(4, 0), new Vector2(4, 4));
        b.data.AddSegment(f, new Vector2(4, 4), new Vector2(0, 4));
        b.data.AddSegment(f, new Vector2(0, 4), new Vector2(0, 0));
        return b.data.AddOpening(f, south.id, new WallOpening { type = OpeningType.Door, center = 2f, width = 0.9f, height = 2.1f });
    }

    [Test] public void CopyFloor_DoorIsPersistentAndForwardsEvents()
    {
        var o = SquareWithDoor(out var f);
        int fired = 0;
        o.door.onOpened.AddListener(() => fired++);
        var root = GeneratedCopy.CopyFloor(b, 0, go.transform);
        Assert.IsNotNull(root);
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            Assert.AreEqual(HideFlags.None, t.gameObject.hideFlags & HideFlags.DontSave);
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            Assert.AreEqual(HideFlags.None, mf.sharedMesh.hideFlags & HideFlags.DontSave);
        var dt = root.transform.Find("Doors/" + o.id);
        var door = dt.GetComponent<Door>();
        Assert.IsNotNull(door);
        var relay = dt.GetComponent<DoorEventRelay>();
        Assert.IsNotNull(relay);
        Assert.AreEqual(o.id, relay.openingId);
        Assert.AreSame(dt.Find("Leaf"), door.leaf);
        Assert.IsTrue(door.leaf.GetComponent<Rigidbody>().isKinematic);
        door.Open();
        door.Tick(10f);
        Assert.AreEqual(1, fired);
    }

    [Test] public void FindDoor_FindsPersistentCopyWhenNotGenerated()
    {
        var o = SquareWithDoor(out var f);
        var root = GeneratedCopy.CopyFloor(b, 0, go.transform);
        root.name = "Planta 0 (ProBuilder)";
        b.convertedFloors.Add(f.id);
        r.Regenerate();
        Assert.IsFalse(HasGenerated(0));
        var door = r.FindDoor(o.id);
        Assert.IsNotNull(door);
        Assert.IsTrue(door.transform.IsChildOf(root.transform));
    }

    [Test] public void PruneConvertedFloors_DropsRemovedFloors()
    {
        Square();
        var top = Square();
        b.convertedFloors.Add(top.id);
        b.convertedFloors.Add(b.data.floors[0].id);
        b.data.RemoveTopFloor();
        b.PruneConvertedFloors();
        CollectionAssert.AreEqual(new[] { b.data.floors[0].id }, b.convertedFloors);
    }
}
