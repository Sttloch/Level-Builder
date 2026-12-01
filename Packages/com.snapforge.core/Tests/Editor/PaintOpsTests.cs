using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using SnapForge;
using SnapForge.Editor;
using SnapForge.Geometry;

public class PaintOpsTests
{
    GameObject go;
    Building b;
    Material m;

    [SetUp] public void SetUp()
    {
        go = new GameObject("PaintBuilding");
        b = go.AddComponent<Building>();
        m = new Material(Shader.Find("Hidden/Internal-Colored"));
    }

    [TearDown] public void TearDown()
    {
        if (go != null) Object.DestroyImmediate(go);
        if (m != null) Object.DestroyImmediate(m);
    }

    FloorData Room()
    {
        var f = b.data.AddFloor();
        b.data.AddSegment(f, new Vector2(0, 0), new Vector2(4, 0));
        b.data.AddSegment(f, new Vector2(4, 0), new Vector2(4, 4));
        b.data.AddSegment(f, new Vector2(4, 4), new Vector2(0, 4));
        b.data.AddSegment(f, new Vector2(0, 4), new Vector2(0, 0));
        return f;
    }

    static string RegionKey(FloorData f) => "region:" + PlanarFaces.Compute(f).regions.First(r => !r.open).key;

    [Test] public void PaintFace_SetsOnlyThatSide()
    {
        var f = Room();
        var s = f.segments[0];
        PaintOps.PaintFace(b, f, s.id + "/L", m, new Vector3(2, 1, 0));
        Assert.AreSame(m, s.materials.left);
        Assert.IsNull(s.materials.right);
        Assert.IsNull(s.materials.caps);
        Assert.IsNull(s.materials.top);
    }

    [Test] public void PaintPiece_Wall_SetsAllWallFaces()
    {
        var f = Room();
        var s = f.segments[0];
        PaintOps.PaintPiece(b, f, s.id + "/L", m, new Vector3(2, 1, 0));
        Assert.AreSame(m, s.materials.left);
        Assert.AreSame(m, s.materials.right);
        Assert.AreSame(m, s.materials.caps);
        Assert.AreSame(m, s.materials.top);
        Assert.IsNull(f.segments[1].materials?.left);
    }

    [Test] public void PaintPiece_Region_SetsFloorCeilingEdge()
    {
        var f = Room();
        var key = RegionKey(f);
        PaintOps.PaintPiece(b, f, key + "/floor", m, new Vector3(1, 0, 1));
        Assert.AreEqual(1, f.regionPaints.Count);
        var p = f.regionPaints[0];
        Assert.AreSame(m, p.floor);
        Assert.AreSame(m, p.ceiling);
        Assert.AreSame(m, p.edge);
        Assert.AreEqual(new Vector2(1, 1), p.seed); // seed = plan point of the hit
    }

    [Test] public void Sample_ReturnsFaceMaterial()
    {
        var f = Room();
        var s = f.segments[0];
        Assert.IsNull(PaintOps.Sample(b, f, s.id + "/R"));
        PaintOps.PaintFace(b, f, s.id + "/R", m, Vector3.zero);
        Assert.AreSame(m, PaintOps.Sample(b, f, s.id + "/R"));
        Assert.IsNull(PaintOps.Sample(b, f, s.id + "/L"));
    }

    [Test] public void Paint_IsOneUndoStep()
    {
        var f = Room();
        var s = f.segments[0];
        string sid = s.id;
        Undo.IncrementCurrentGroup();
        PaintOps.PaintPiece(b, f, sid + "/L", m, new Vector3(2, 1, 0));
        Assert.AreSame(m, s.materials.right);
        Undo.PerformUndo();
        var s2 = b.data.floors[0].GetSegment(sid);
        Assert.IsNull(s2.materials?.left);
        Assert.IsNull(s2.materials?.right);
        Assert.IsNull(s2.materials?.top);
    }

    [Test] public void FaceNames_ReadableEnglish()
    {
        Assert.AreEqual("Wall – left side", FaceNames.Of("abc/L"));
        Assert.AreEqual("Wall – right side", FaceNames.Of("abc/R"));
        Assert.AreEqual("Wall – end", FaceNames.Of("abc/start"));
        Assert.AreEqual("Wall – top", FaceNames.Of("abc/top"));
        Assert.AreEqual("Junction", FaceNames.Of("node:n1/side"));
        Assert.AreEqual("Floor", FaceNames.Of("region:k/1/floor"));
        Assert.AreEqual("Floor – underside", FaceNames.Of("region:k/floor/under"));
        Assert.AreEqual("Slab edge", FaceNames.Of("region:k/floor/edge"));
        Assert.AreEqual("Ceiling", FaceNames.Of("region:k/ceiling"));
        Assert.AreEqual("Roof", FaceNames.Of("region:k/roof"));
        Assert.AreEqual("Roof edge", FaceNames.Of("region:k/roof/edge"));
        Assert.AreEqual("Jamb", FaceNames.Of("o1/jamb"));
        Assert.AreEqual("Sill", FaceNames.Of("o1/sill"));
        Assert.AreEqual("Threshold", FaceNames.Of("o1/threshold"));
        Assert.AreEqual("Step – tread", FaceNames.Of("stair:s/tread"));
        Assert.AreEqual("Step – riser", FaceNames.Of("stair:s/riser"));
        Assert.AreEqual("Step – side", FaceNames.Of("stair:s/side"));
        Assert.AreEqual("Landing", FaceNames.Of("stair:s/landing"));
        Assert.AreEqual("Railing", FaceNames.Of("stair:s/rail"));
    }

    [Test] public void PaintFace_NodeTop_PaintsTopOfEveryIncidentSegment()
    {
        var f = Room();
        string nodeId = f.segments[0].startNodeId;
        PaintOps.PaintFace(b, f, "node:" + nodeId + "/top", m, Vector3.zero);
        foreach (var s in f.segments)
        {
            bool incident = s.startNodeId == nodeId || s.endNodeId == nodeId;
            if (incident) Assert.AreSame(m, s.materials.top);
            else Assert.IsNull(s.materials?.top);
        }
    }

    [Test] public void PaintFace_NodeSide_IsNoOpWithoutUndoStep()
    {
        var f = Room();
        string nodeId = f.segments[0].startNodeId;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        PaintOps.PaintFace(b, f, "node:" + nodeId + "/side", m, Vector3.zero);
        Assert.AreEqual(group, Undo.GetCurrentGroup());
        foreach (var s in f.segments) Assert.IsNull(s.materials?.top);
    }
}
