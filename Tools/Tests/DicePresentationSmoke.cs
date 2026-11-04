using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Runtime.Game.Presentation;
using UnityEditor;
using UnityEngine;

// Run with Unity CLI command run_script --file Tools/Tests/DicePresentationSmoke.cs in Play Mode.
public static class DicePresentationSmoke
{
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var view = UnityEngine.Object.FindFirstObjectByType<DicePresentationView>(FindObjectsInactive.Include);
        var settings = new SerializedObject(view);
        var body = (Rigidbody)settings.FindProperty("dieBody").objectReferenceValue;
        var floor = (BoxCollider)settings.FindProperty("landingCollider").objectReferenceValue;
        var board = (Runtime.Game.Board.BoardGeneratorView)settings.FindProperty("boardGenerator").objectReferenceValue;
        var markers = settings.FindProperty("faceMarkers");
        float worstEndStep = 0f;
        for (int result = 1; result <= 6; result++)
        {
            var marker = (Transform)markers.GetArrayElementAtIndex(result - 1).objectReferenceValue;
            float started = Time.realtimeSinceStartup;
            bool bounced = false;
            bool outside = false;
            string startInfo = "";
            Bounds floorBounds = default;
            bool clearance = false;
            bool landed = false;
            float previousY = 0f;
            Quaternion previousRotation = body.transform.rotation;
            float endStep = 0f;
            float lastMotion = 0f;
            void OnStarted(int value)
            {
                floorBounds = floor.bounds;
                bool correctArena = board == null || (view.UsesDetachedRollSurface
                    ? floorBounds.min.x > board.BoardCenter.x + board.FieldSize * .5f &&
                      floorBounds.max.y >= board.BoardTopHeight && floorBounds.size.x >= 10f
                    : Mathf.Abs(floorBounds.max.y - board.BoardCenter.y - .1f) < .01f &&
                      Vector2.Distance(new Vector2(floorBounds.center.x, floorBounds.center.z),
                          new Vector2(board.BoardCenter.x, board.BoardCenter.z)) < .01f &&
                      Mathf.Abs(floorBounds.size.x - board.CourtyardSize) < .01f);
                clearance = correctArena && (board == null || body.GetComponent<Renderer>().bounds.min.y > board.BoardTopHeight);
                outside = !GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(Camera.main),
                    body.GetComponent<Renderer>().bounds);
                startInfo = $"viewport={Camera.main.WorldToViewportPoint(body.transform.position)}, bounds={body.GetComponent<Renderer>().bounds}";
                previousY = body.transform.position.y;
                previousRotation = body.transform.rotation;
            }
            void OnLanded(int value) => landed = true;
            view.Started += OnStarted;
            view.Landed += OnLanded;
            try
            {
                var play = view.PlayAsync(result);
                while (play.Status == UniTaskStatus.Pending)
                {
                    await UniTask.Yield();
                    bounced |= landed && body.transform.position.y > previousY + 0.005f;
                    previousY = body.transform.position.y;
                    float step = Quaternion.Angle(previousRotation, body.transform.rotation);
                    if (step > 0.001f) { endStep = step; lastMotion = Time.realtimeSinceStartup; }
                    previousRotation = body.transform.rotation;
                    if (Time.realtimeSinceStartup - started > 6.5f)
                        throw new Exception("Roll exceeded the network presentation deadline.");
                }
                await play;
            }
            finally
            {
                view.Started -= OnStarted;
                view.Landed -= OnLanded;
            }
            worstEndStep = Mathf.Max(worstEndStep, endStep);
            Bounds dieBounds = body.GetComponent<Renderer>().bounds;
            bool onFloor = dieBounds.min.x >= floorBounds.min.x && dieBounds.max.x <= floorBounds.max.x &&
                dieBounds.min.z >= floorBounds.min.z && dieBounds.max.z <= floorBounds.max.z &&
                Mathf.Abs(dieBounds.min.y - floorBounds.max.y) < 0.04f;
            if (!clearance || !onFloor || !outside || !bounced || Vector3.Dot(marker.up, Vector3.up) < 0.999f ||
                endStep > 1f || Time.realtimeSinceStartup - lastMotion < 1f)
                throw new Exception($"Roll {result}: clearance={clearance}, onFloor={onFloor}, outside={outside}, bounced={bounced}, up={Vector3.Dot(marker.up, Vector3.up)}, endStep={endStep}, {startInfo}.");
        }
        await view.AdjustAsync(1);
        var first = (Transform)markers.GetArrayElementAtIndex(0).objectReferenceValue;
        if (Vector3.Dot(first.up, Vector3.up) < 0.999f)
            throw new Exception("Card adjustment face failed.");
        return $"Six rolls cleared the board, stayed on the floor, started outside, bounced and settled on requested faces; card adjustment passed. Largest last motion: {worstEndStep:F2} degrees.";
    }
}
