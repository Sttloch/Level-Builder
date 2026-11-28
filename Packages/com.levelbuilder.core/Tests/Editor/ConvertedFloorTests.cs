using NUnit.Framework;
using UnityEngine;
using LevelBuilder;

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
}
