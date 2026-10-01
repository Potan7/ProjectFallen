using System;
using System.Collections.Generic;
using System.Reflection;
using Runtime.Game.Presentation;
using UnityEditor;
using UnityEngine;

// Unity CLI: command run_script --file Tools/Tests/DiceTrajectoryRegression.cs (Play Mode).
public static class DiceTrajectoryRegression
{
    public static string Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var view = UnityEngine.Object.FindFirstObjectByType<DicePresentationView>(FindObjectsInactive.Include);
        var settings = new SerializedObject(view);
        var floor = (BoxCollider)settings.FindProperty("landingCollider").objectReferenceValue;
        var die = (BoxCollider)settings.FindProperty("dieCollider").objectReferenceValue;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var simulate = typeof(DicePresentationView).GetMethod("SimulateRoll", flags);
        Vector3 half = Vector3.Scale(die.size, die.transform.lossyScale) * 0.5f;
        Vector3 center = Vector3.Scale(die.center, die.transform.lossyScale);
        bool active = view.gameObject.activeSelf;
        var random = UnityEngine.Random.state;
        int rejected = 0;
        try
        {
            view.gameObject.SetActive(true);
            typeof(DicePresentationView).GetMethod("PositionOnBoard", flags).Invoke(view, null);
            Physics.SyncTransforms();
            Bounds ground = floor.bounds;
            Vector3 target = new Vector3(ground.center.x, ground.max.y + half.magnitude, ground.center.z);
            for (int seed = 0; seed < 72; seed++)
            {
                UnityEngine.Random.InitState(seed);
                Vector3 start = target + new Vector3((seed % 2 == 0 ? -1 : 1) * (12f + seed % 4 * 10f),
                    3f + seed % 3 * 6f, 0f);
                List<Pose> poses = null;
                for (int attempt = 0; attempt < 3 && poses == null; attempt++)
                {
                    object[] args = { start, target, seed % 6 + 1, -1 };
                    try { poses = (List<Pose>)simulate.Invoke(view, args); }
                    catch (TargetInvocationException error) { throw error.InnerException ?? error; }
                    if (poses == null) rejected++;
                }
                if (poses == null) throw new Exception($"No valid trajectory for seed {seed}.");
                foreach (Pose pose in poses)
                {
                    Vector3 extents = Abs(pose.rotation * Vector3.right) * half.x +
                        Abs(pose.rotation * Vector3.up) * half.y + Abs(pose.rotation * Vector3.forward) * half.z;
                    Vector3 min = pose.position + pose.rotation * center - extents;
                    if (min.y < ground.max.y - 0.04f)
                        throw new Exception($"Floor penetration at seed {seed}: {min.y - ground.max.y}.");
                }
                Pose last = poses[poses.Count - 1];
                Pose previous = poses[Mathf.Max(0, poses.Count - 51)];
                if (Vector3.Distance(last.position, previous.position) > 0.01f ||
                    Quaternion.Angle(last.rotation, previous.rotation) > 0.2f)
                    throw new Exception($"Airborne or moving final pose at seed {seed}.");
            }
            return $"PASS: 72 seeded trajectories across both sides, 12–42 horizontal distance and 3–15 extra height; no floor penetration or moving final pose. Rejected attempts: {rejected}.";
        }
        finally
        {
            UnityEngine.Random.state = random;
            view.gameObject.SetActive(active);
        }
    }

    private static Vector3 Abs(Vector3 value) => new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
}
