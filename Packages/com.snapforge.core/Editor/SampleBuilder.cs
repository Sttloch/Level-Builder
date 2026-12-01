using System.Collections.Generic;
using UnityEngine;
using SnapForge.Geometry;

namespace SnapForge.Editor
{
    /// <summary>
    /// Builds the sample building of Samples~/EdificioDeEjemplo by code (deterministic layout): floor 0 of 10x8 m
    /// with an interior wall at x = 5 (door), an exterior door and two north windows; floor 1 copied from the
    /// exterior with a south balcony (1 m parapet), its door and a window; an L stair from floor 0 to 1 in the
    /// west room. Undo registration is the caller's.
    /// </summary>
    public static class SampleBuilder
    {
        public static Building Build(Transform parent) => Build(parent, null);

        public static Building Build(Transform parent, MaterialLibrary lib)
        {
            var go = new GameObject("Sample Building");
            if (parent != null) go.transform.SetParent(parent, false);
            var b = go.AddComponent<Building>();
            b.library = lib;
            var d = b.data;

            var f0 = d.AddFloor();
            d.AddSegment(f0, new Vector2(0, 0), new Vector2(10, 0));
            d.AddSegment(f0, new Vector2(10, 0), new Vector2(10, 8));
            d.AddSegment(f0, new Vector2(10, 8), new Vector2(0, 8));
            d.AddSegment(f0, new Vector2(0, 8), new Vector2(0, 0));
            d.AddSegment(f0, new Vector2(5, 0), new Vector2(5, 8));
            Open(d, f0, new Vector2(2.5f, 0), OpeningType.Door);
            Open(d, f0, new Vector2(5, 6), OpeningType.Door);
            Open(d, f0, new Vector2(2.5f, 8), OpeningType.Window);
            Open(d, f0, new Vector2(7.5f, 8), OpeningType.Window);

            var f1 = d.AddFloor();
            foreach (var (a, c) in new[] { (new Vector2(6, 0), new Vector2(6, -2)), (new Vector2(6, -2), new Vector2(9, -2)), (new Vector2(9, -2), new Vector2(9, 0)) })
                foreach (var s in d.AddSegment(f1, a, c)) s.heightOverride = 1f;
            Open(d, f1, new Vector2(7.5f, 0), OpeningType.Door);
            Open(d, f1, new Vector2(3f, 0), OpeningType.Window);

            d.AddStair(0, new List<StairPoint> { P(1, 1.8f), P(1, 6.6f), P(3.6f, 6.6f) });

            if (lib != null) Paint(d, lib);
            b.activeFloor = 0;

            var r = go.AddComponent<BuildingRenderer>();
            if (r.defaultMaterial == null) r.defaultMaterial = BuildingRenderer.EditorDefaultMaterial();
            r.Regenerate();
            return b;
        }

        static StairPoint P(float x, float y) => new StairPoint { position = new Vector2(x, y), kind = StairPointKind.Corner };

        /// <summary>Adds the first preset of type t on the full-height segment passing through p, centred at p.</summary>
        static void Open(BuildingData d, FloorData f, Vector2 p, OpeningType t)
        {
            foreach (var s in f.segments)
            {
                if (!s.IsFullHeight(f)) continue;
                var a = f.GetNode(s.startNodeId).position;
                var c = f.GetNode(s.endNodeId).position;
                var len = (c - a).magnitude;
                var u = Vector2.Dot(p - a, (c - a) / len);
                if (u <= 0f || u >= len) continue;
                if ((a + (c - a) / len * u - p).magnitude > 0.01f) continue;
                d.AddOpening(f, s.id, OpeningPresets.Create(OpeningPresets.For(t)[0], u));
                return;
            }
            Debug.LogError($"SampleBuilder: no wall through {p}");
        }

        static Material M(MaterialLibrary lib, string name, string legacyName) =>
            (lib.entries.Find(e => e.name == name) ?? lib.entries.Find(e => e.name == legacyName))?.material;

        static void Paint(BuildingData d, MaterialLibrary lib)
        {
            var light = M(lib, "Light Grey", "Gris claro");
            var dark = M(lib, "Dark Grey", "Gris oscuro");
            var floor = M(lib, "Floor", "Suelo");
            var accent = M(lib, "Accent", "Acento");
            foreach (var f in d.floors)
            {
                var regions = PlanarFaces.Compute(f).regions;
                foreach (var reg in regions)
                {
                    var c = Vector2.zero;
                    foreach (var q in reg.polygon) c += q;
                    c /= Mathf.Max(1, reg.polygon.Count);
                    FaceMaterialRules.Set(d, f, "region:" + reg.key + "/floor", floor, regions, c);
                }
                var ext = PlanarFaces.Compute(f).exteriorSegmentIds;
                foreach (var s in f.segments)
                {
                    var m = ext.Contains(s.id) ? dark : light;
                    FaceMaterialRules.Set(d, f, s.id + "/L", m);
                    FaceMaterialRules.Set(d, f, s.id + "/R", m);
                    foreach (var o in s.openings)
                        if (o.type == OpeningType.Door) FaceMaterialRules.Set(d, f, o.id + "/jamb", accent);
                }
            }
            foreach (var st in d.stairs)
            {
                FaceMaterialRules.Set(d, d.floors[d.FloorIndex(st.fromFloorId)], "stair:" + st.id + "/tread", accent);
                FaceMaterialRules.Set(d, d.floors[d.FloorIndex(st.fromFloorId)], "stair:" + st.id + "/landing", accent);
            }
        }
    }
}
