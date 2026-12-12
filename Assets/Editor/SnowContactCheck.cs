using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

static class SnowContactCheck
{
    // Use the vertices of the posed equipment and animal meshes as an independent
    // reference. Keep only the lowest vertex in each footprint cell for the sweep.
    static Vector3[] Underside(Transform root, bool animal)
    {
        var cells = new Dictionary<Vector2Int, Vector3>();
        void Add(Transform mesh, Vector3[] vertices)
        {
            var toRoot = root.worldToLocalMatrix * mesh.localToWorldMatrix;
            foreach (var v in vertices)
            {
                var p = toRoot.MultiplyPoint3x4(v);
                var cell = new Vector2Int(Mathf.FloorToInt(p.x * 12), Mathf.FloorToInt(p.z * 12));
                if (!cells.TryGetValue(cell, out var current) || p.y < current.y) cells[cell] = p;
            }
        }
        if (animal)
        {
            foreach(var part in root.GetComponentsInChildren<MeshFilter>())
                if(part.GetComponent<Renderer>().enabled) Add(part.transform,part.sharedMesh.vertices);
            var baked = new Mesh();
            try
            {
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled) continue;
                    skin.BakeMesh(baked);
                    Add(skin.transform, baked.vertices);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }
        else Add(root, root.GetComponent<MeshFilter>().sharedMesh.vertices);
        var result = new Vector3[cells.Count];
        cells.Values.CopyTo(result, 0);
        return result;
    }

    internal static void Run(DownhillRun run, AlpineCourse course, MountainEncounters animals, Action<bool,string> check)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(DownhillRun);
        void Set(string name, object v) => type.GetField(name, flags).SetValue(run, v);
        void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(run, args);
        var skier = (Transform)type.GetField("rider", flags).GetValue(run);
        foreach (bool resort in new[] { false, true })
        foreach (MountainEncounters.Ride ride in Enum.GetValues(typeof(MountainEncounters.Ride)))
        {
            Set("testRide", ride); Set("testResort", resort); Call("ApplyTrial", true);
            bool animal = ride == MountainEncounters.Ride.Penguin || ride == MountainEncounters.Ride.Yeti;
            Transform support = animal ? animals.AnimalRoot(ride == MountainEncounters.Ride.Penguin ? 0 : 1) :
                ride == MountainEncounters.Ride.Both ? animals.Sled : skier.Find("RaceSkis");
            float min = float.PositiveInfinity;
            Vector3 worst = Vector3.zero;
            int poses = 0;
            foreach (float edge in new[] { -1f, 1f })
            {
                Set("steer", edge); Set("heading", 42f * edge);
                // Let the animation finish blending into a real bank, then check
                // more than one point in the penguin slide or the yeti's stride.
                for (int frame = 0; frame < 12; frame++) {
                    animals.Advance(1f / 60f, 28, 0);
                    Call("Pose", 1f / 60f, true);
                }
                for (int phase = 0; phase < (animal ? 3 : 1); phase++) {
                    animals.Advance(.09f, 28, 0); Call("Pose", .09f, true);
                    var points = Underside(support, animal);
                    if (points.Length == 0) throw new Exception("No contact mesh for " + ride);
                    foreach (float z in new[] { 35.1f, 85.4f, 99.6f, 100.2f, 155.3f, 214.7f, 220.1f, 455.2f })
                    foreach (float lane in new[] { -7f, 0f, 7f })
                    {
                        Set("z", z); Set("x", course.Center(z) + lane); Call("Pose", 0f, true);
                        poses++;
                        foreach (var v in points)
                        {
                            Vector3 p = support.TransformPoint(v);
                            if (course.IsSheer(z) && (course.LipDistance(z) < 0) != (course.LipDistance(p.z) < 0)) continue;
                            float clearance = p.y - course.SnowHeight(p.x, p.z);
                            if (clearance < min) { min = clearance; worst = p; }
                        }
                    }
                }
            }
            check(min >= -.0002f, $"Snow clearance {(resort ? "Chairlift" : "Original")}/{ride}: {poses} angled poses, minimum {min:F3} m at {worst}");
        }
    }
}
