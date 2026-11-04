using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using Runtime.Game.Board;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Runtime.Game.Presentation
{
    public sealed class DicePresentationView : MonoBehaviour
    {
        [SerializeField] private Transform diePivot;
        [SerializeField] private Rigidbody dieBody;
        [SerializeField] private BoxCollider dieCollider;
        [SerializeField] private BoxCollider landingCollider;
        [SerializeField] private Transform detachedRollSurface;
        [SerializeField] private DiceRollContact rollContact;
        [SerializeField] private BoardGeneratorView boardGenerator;
        [SerializeField] private CameraTracker cameraTracker;
        [SerializeField] private TMP_Text resultText;
        [Tooltip("1~6 순서. 각 마커의 위쪽(Y+)이 해당 면의 바깥쪽을 향해야 합니다.")]
        [SerializeField] private Transform[] faceMarkers = new Transform[6];
        [SerializeField, Min(0.01f)] private float rollDuration = 2.5f;
        [SerializeField, Min(0.01f)] private float flightDuration = 0.65f;
        [SerializeField, Min(0.01f)] private float adjustmentDuration = 0.35f;
        [SerializeField, Min(0.1f)] private float throwHeight = 1.5f;
        [SerializeField, Min(0.1f)] private float bounceHeight = 0.35f;
        [SerializeField, Min(0f)] private float resultHoldDuration = 1.5f;
        [Tooltip("가장 높은 타일로부터 투척 시작점까지의 높이 여유입니다.")]
        [SerializeField, Min(0f)] private float landingHeight = 0.6f;
        [SerializeField, Min(0.1f)] private float presentationCameraDistanceScale = 0.65f;

        public event Action<int> Started;
        public event Action<int> Landed;
        public event Action<int> Completed;
        public event Action<int> Adjusted;
        public bool IsPlaying { get; private set; }
        public bool UsesDetachedRollSurface { get; private set; }

        private bool _skipRequested;
        private int _presentationDiceCount = 1;
        private float _rollCameraDistanceScale;

        public void Skip()
        {
            if (IsPlaying)
                _skipRequested = true;
        }

        public UniTask PlayAsync(int result) => PlayAsync(new[] { result });

        public async UniTask PlayAsync(int[] results)
        {
            if (IsPlaying || dieBody == null || dieCollider == null || landingCollider == null || rollContact == null ||
                results == null || results.Length == 0)
                return;
            foreach (int result in results)
                if (!TryGetTargetRotation(result, out _)) return;

            IsPlaying = true;
            _presentationDiceCount = results.Length;
            _skipRequested = false;
            Vector3 restPosition = diePivot.localPosition;
            Transform previousFocus = null;
            var pivots = new Transform[results.Length];
            pivots[0] = diePivot;

            try
            {
                diePivot.gameObject.SetActive(false);
                gameObject.SetActive(true);
                PositionOnBoard();
                if (cameraTracker != null)
                    previousFocus = await cameraTracker.FocusOnPresentationAsync(transform, _rollCameraDistanceScale);

                // 카메라가 갱신된 뒤 주사위 전체가 화면 밖에 있는 시작점을 구합니다.
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, destroyCancellationToken);
                // autoSyncTransforms가 꺼져 있어도 이동·확대된 바닥의 최신 경계를 사용합니다.
                Physics.SyncTransforms();
                var trajectories = new List<Pose>[results.Length];
                var landingFrames = new int[results.Length];
                float radius = Vector3.Scale(dieCollider.size, diePivot.lossyScale).magnitude * 0.5f;
                float spacing = radius * 4f;
                int columns = Mathf.CeilToInt(Mathf.Sqrt(results.Length));
                int rows = Mathf.CeilToInt((float)results.Length / columns);
                Camera viewCamera = Camera.main;
                bool fromLeft = UnityEngine.Random.value < 0.5f;
                float playbackDuration = 0f;
                for (int i = 0; i < results.Length; i++)
                {
                    Vector3 landingWorld = transform.TransformPoint(new Vector3(
                        (i % columns - (columns - 1) * 0.5f) * spacing + UnityEngine.Random.Range(-radius * 0.3f, radius * 0.3f), 0f,
                        (i / columns - (rows - 1) * 0.5f) * spacing + UnityEngine.Random.Range(-radius * 0.3f, radius * 0.3f)));
                    landingWorld.y = landingCollider.bounds.max.y + radius;
                    Vector3 startWorld = landingWorld + Vector3.up * throwHeight;
                    if (boardGenerator != null)
                        startWorld.y = Mathf.Max(startWorld.y, boardGenerator.BoardTopHeight + landingHeight + radius);
                    if (viewCamera != null)
                    {
                        Plane side = GeometryUtility.CalculateFrustumPlanes(viewCamera)[fromLeft ? 0 : 1];
                        Vector3 outward = viewCamera.transform.right * (fromLeft ? -1f : 1f);
                        float distance = side.GetDistanceToPoint(startWorld) + radius * Mathf.Sqrt(3f) + 0.1f;
                        startWorld += outward * (Mathf.Max(0f, distance) / -Vector3.Dot(side.normal, outward));
                    }
                    for (int attempt = 0; attempt < 8 && trajectories[i] == null; attempt++)
                    {
                        List<Pose> candidate = SimulateRoll(startWorld, landingWorld, results[i], out landingFrames[i]);
                        if (candidate == null) continue;
                        bool overlaps = false;
                        for (int previous = 0; previous < i; previous++)
                        {
                            Vector3 delta = candidate[candidate.Count - 1].position -
                                trajectories[previous][trajectories[previous].Count - 1].position;
                            if (Vector3.ProjectOnPlane(delta, Vector3.up).magnitude < radius * 2f + 0.2f)
                                overlaps = true;
                        }
                        if (!overlaps) trajectories[i] = candidate;
                    }
                    if (trajectories[i] == null)
                    {
                        Debug.LogWarning("[DicePresentationView] 안정적인 착지 궤적을 얻지 못해 투척 연출을 생략합니다.", this);
                        return;
                    }
                    playbackDuration = Mathf.Max(playbackDuration,
                        Mathf.Min((trajectories[i].Count - 1) * SimulationStep, rollDuration));
                }
                dieBody.isKinematic = true;
                for (int i = 0; i < results.Length; i++)
                {
                    // 추가 주사위는 Inspector에 설정된 동일 모델을 복제하여 함께 보여줍니다.
                    if (i > 0) pivots[i] = Instantiate(diePivot, diePivot.parent);
                    Pose first = trajectories[i][0];
                    pivots[i].SetPositionAndRotation(first.position, first.rotation);
                }
                foreach (Transform pivot in pivots) pivot.gameObject.SetActive(true);

                foreach (int result in results) Started?.Invoke(result);
                float elapsed = 0f;
                var landed = new bool[results.Length];
                while (elapsed < playbackDuration && !_skipRequested)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
                    elapsed = Mathf.Min(elapsed + Time.deltaTime, playbackDuration);
                    for (int i = 0; i < results.Length; i++)
                    {
                        List<Pose> poses = trajectories[i];
                        float duration = Mathf.Min((poses.Count - 1) * SimulationStep, rollDuration);
                        float frame = Mathf.Min(elapsed / duration, 1f) * (poses.Count - 1);
                        int index = Mathf.Min(Mathf.FloorToInt(frame), poses.Count - 2);
                        Pose from = poses[index];
                        Pose to = poses[index + 1];
                        pivots[i].SetPositionAndRotation(
                            Vector3.Lerp(from.position, to.position, frame - index),
                            Quaternion.Slerp(from.rotation, to.rotation, frame - index));
                        if (!landed[i] && frame >= landingFrames[i])
                        {
                            landed[i] = true;
                            Landed?.Invoke(results[i]);
                        }
                    }
                }

                for (int i = 0; i < results.Length; i++)
                {
                    Pose finalPose = trajectories[i][trajectories[i].Count - 1];
                    pivots[i].SetPositionAndRotation(finalPose.position, finalPose.rotation);
                    if (!landed[i]) Landed?.Invoke(results[i]);
                }
                restPosition = diePivot.localPosition;

                int total = 0;
                foreach (int result in results) total += result;
                await HoldResultAsync(total);
            }
            finally
            {
                if (resultText != null) resultText.gameObject.SetActive(false);
                if (!dieBody.isKinematic)
                {
                    dieBody.linearVelocity = Vector3.zero;
                    dieBody.angularVelocity = Vector3.zero;
                    dieBody.isKinematic = true;
                }
                diePivot.localPosition = restPosition;
                diePivot.gameObject.SetActive(true);
                for (int i = 1; i < pivots.Length; i++)
                {
                    if (pivots[i] == null) continue;
                    pivots[i].gameObject.SetActive(false);
                    Destroy(pivots[i].gameObject);
                }
                try
                {
                    if (cameraTracker != null)
                        await cameraTracker.RestorePresentationFocusAsync(previousFocus);
                }
                finally
                {
                    IsPlaying = false;
                    gameObject.SetActive(false);
                    foreach (int result in results) Completed?.Invoke(result);
                }
            }
        }

        public async UniTask AdjustAsync(int result)
        {
            if (IsPlaying || !TryGetTargetRotation(result, out Quaternion targetRotation))
                return;

            IsPlaying = true;
            _skipRequested = false;
            Transform previousFocus = null;
            try
            {
                gameObject.SetActive(true);
                PositionOnBoard();
                if (cameraTracker != null)
                    previousFocus = await cameraTracker.FocusOnPresentationAsync(transform, _rollCameraDistanceScale);
                targetRotation = Quaternion.Inverse(diePivot.parent.rotation) *
                    Quaternion.FromToRotation(faceMarkers[result - 1].up, Vector3.up) * diePivot.rotation;
                Quaternion startRotation = diePivot.localRotation;
                float elapsed = 0f;
                while (elapsed < adjustmentDuration && !_skipRequested)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
                    elapsed = Mathf.Min(elapsed + Time.deltaTime, adjustmentDuration);
                    float t = Mathf.SmoothStep(0f, 1f, elapsed / adjustmentDuration);
                    diePivot.localRotation = Quaternion.Slerp(startRotation, targetRotation, t);
                }

                diePivot.localRotation = targetRotation;
                Adjusted?.Invoke(result);
                await HoldResultAsync(result);
            }
            finally
            {
                if (resultText != null) resultText.gameObject.SetActive(false);
                try
                {
                    if (cameraTracker != null)
                        await cameraTracker.RestorePresentationFocusAsync(previousFocus);
                }
                finally
                {
                    IsPlaying = false;
                    gameObject.SetActive(false);
                }
            }
        }

        private async UniTask HoldResultAsync(int result)
        {
            MotionHandle resultMotion = default;
            Vector3 originalScale = resultText != null ? resultText.transform.localScale : Vector3.one;
            float originalAlpha = resultText != null ? resultText.alpha : 1f;
            Color originalColor = resultText != null ? resultText.color : Color.white;
            try
            {
                if (resultText != null)
                {
                    if (UsesDetachedRollSurface) resultText.color = new Color(.98f, .9f, .68f, originalColor.a);
                    resultText.SetText("{0}", result);
                    resultText.transform.localScale = originalScale * 0.7f;
                    resultText.alpha = 0f;
                    resultText.gameObject.SetActive(true);

                    // 표시 시간 안에 진입·퇴장을 넣어 기존 턴 진행 속도를 유지합니다.
                    float enterDuration = Mathf.Min(0.25f, resultHoldDuration * 0.5f);
                    float exitDuration = Mathf.Min(0.2f, resultHoldDuration * 0.5f);
                    resultMotion = LSequence.Create()
                        .Append(LMotion.Create(originalScale * 0.7f, originalScale, enterDuration)
                            .WithEase(Ease.OutBack)
                            .BindToLocalScale(resultText.transform))
                        .Join(LMotion.Create(0f, originalAlpha, enterDuration)
                            .WithEase(Ease.OutQuad)
                            .Bind(alpha => resultText.alpha = alpha))
                        .AppendInterval(Mathf.Max(0f, resultHoldDuration - enterDuration - exitDuration))
                        .Append(LMotion.Create(originalAlpha, 0f, exitDuration)
                            .WithEase(Ease.InQuad)
                            .Bind(alpha => resultText.alpha = alpha))
                        .Run();
                }

                float elapsed = 0f;
                while (elapsed < resultHoldDuration && !_skipRequested)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
                    elapsed += Time.deltaTime;
                }
            }
            finally
            {
                resultMotion.TryCancel();
                if (resultText != null)
                {
                    resultText.gameObject.SetActive(false);
                    resultText.transform.localScale = originalScale;
                    resultText.alpha = originalAlpha;
                    resultText.color = originalColor;
                }
            }
        }

        private void PositionOnBoard()
        {
            _rollCameraDistanceScale = presentationCameraDistanceScale;
            if (boardGenerator == null)
                return;

            float radius = Vector3.Scale(dieCollider.size, diePivot.lossyScale).magnitude * 0.5f;
            int columns = Mathf.CeilToInt(Mathf.Sqrt(_presentationDiceCount));
            int rows = Mathf.CeilToInt((float)_presentationDiceCount / columns);
            // 여러 주사위의 배치와 착지 후 잔굴림까지 들어갈 여유가 필요합니다.
            float requiredSpan = Mathf.Max(10f, (Mathf.Max(columns, rows) - 1) * radius * 4f + radius * 2f + 6f);
            UsesDetachedRollSurface = boardGenerator.CourtyardSize < requiredSpan;
            // 넓게 흩어진 다중 주사위도 화면에 모두 들어오게 촬영 범위를 넓힙니다.
            if (UsesDetachedRollSurface || _presentationDiceCount > 1)
                _rollCameraDistanceScale *= Mathf.Max(1f, requiredSpan / 8f);
            Vector3 landingCenter = boardGenerator.BoardCenter + Vector3.up * 0.1f;
            float surfaceSpan = boardGenerator.CourtyardSize;
            if (UsesDetachedRollSurface)
            {
                surfaceSpan = requiredSpan;
                // 맵 밖으로 빼고 보드보다 높게 두어 어느 카메라 방향에서도 트랙에 가리지 않습니다.
                landingCenter += Vector3.right * (boardGenerator.FieldSize * 0.5f + surfaceSpan * 0.5f + 4f);
                landingCenter.y = boardGenerator.BoardTopHeight + landingHeight;
            }
            transform.position = landingCenter;
            detachedRollSurface.gameObject.SetActive(UsesDetachedRollSurface);
            if (UsesDetachedRollSurface)
            {
                detachedRollSurface.position = landingCenter;
                Vector3 parentScale = detachedRollSurface.parent.lossyScale;
                detachedRollSurface.localScale = new Vector3(surfaceSpan / Mathf.Abs(parentScale.x),
                    1f / Mathf.Abs(parentScale.y), surfaceSpan / Mathf.Abs(parentScale.z));
            }
            if (landingCollider != null)
            {
                Vector3 surface = landingCollider.transform.TransformPoint(
                    landingCollider.center + Vector3.up * (landingCollider.size.y * 0.5f));
                landingCollider.transform.position += landingCenter - surface;
            }
            if (landingCollider != null && surfaceSpan > 0f)
            {
                Vector3 scale = landingCollider.transform.lossyScale;
                landingCollider.size = new Vector3(surfaceSpan / Mathf.Abs(scale.x),
                    landingCollider.size.y, surfaceSpan / Mathf.Abs(scale.z));
            }
        }

        public bool TryGetTargetRotation(int result, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            if (diePivot == null || faceMarkers == null || faceMarkers.Length != 6 ||
                result is < 1 or > 6 || faceMarkers[result - 1] == null ||
                !faceMarkers[result - 1].IsChildOf(diePivot))
            {
                Debug.LogError("[DicePresentationView] Die Pivot과 1~6 Face Markers를 설정하세요.", this);
                return false;
            }

            // 마커의 Y+를 면 법선으로 사용해 부모 회전과 무관하게 세계 Y+에 맞춥니다.
            Vector3 faceNormal = diePivot.InverseTransformDirection(faceMarkers[result - 1].up);
            Vector3 upInParent = diePivot.parent != null
                ? diePivot.parent.InverseTransformDirection(Vector3.up)
                : Vector3.up;
            rotation = Quaternion.FromToRotation(faceNormal, upInParent);
            return true;
        }

        // 빠른 회전은 선형 CCD만으로 모서리 관통을 막을 수 없어 작은 물리 간격을 사용합니다.
        private const float SimulationStep = 0.002f;

        private List<Pose> SimulateRoll(Vector3 start, Vector3 landing, int result, out int landingFrame)
        {
            // 별도 PhysX 공간에서 기존 물리 오브젝트의 복사본만 계산하여 게임 월드에 영향을 주지 않습니다.
            Scene simulation = SceneManager.CreateScene($"DiceRollSimulation_{Guid.NewGuid():N}",
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            landingFrame = -1;
            var poses = new List<Pose>();
            try
            {
                GameObject floor = Instantiate(landingCollider.gameObject);
                SceneManager.MoveGameObjectToScene(floor, simulation);
                floor.transform.SetPositionAndRotation(landingCollider.transform.position, landingCollider.transform.rotation);
                floor.transform.localScale = landingCollider.transform.lossyScale;
                GameObject die = Instantiate(dieBody.gameObject);
                SceneManager.MoveGameObjectToScene(die, simulation);
                die.transform.localScale = diePivot.lossyScale;
                die.transform.SetPositionAndRotation(start, UnityEngine.Random.rotationUniform);
                foreach (Renderer renderer in floor.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                foreach (Renderer renderer in die.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                floor.SetActive(true);
                die.SetActive(true);
                Rigidbody body = die.GetComponent<Rigidbody>();
                BoxCollider collider = die.GetComponent<BoxCollider>();
                DiceRollContact contact = die.GetComponent<DiceRollContact>();
                contact.LandingCollider = floor.GetComponent<Collider>();
                contact.ResetContact();
                body.isKinematic = false;
                body.useGravity = true;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.maxAngularVelocity = 40f;
                body.position = start;
                body.rotation = die.transform.rotation;
                Physics.SyncTransforms();
                body.linearVelocity = (landing - start - 0.5f * Physics.gravity * flightDuration * flightDuration) / flightDuration;
                body.angularVelocity = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(18f, 26f);
                PhysicsScene physics = simulation.GetPhysicsScene();
                poses.Add(new Pose(body.position, body.rotation));
                float stillTime = 0f;
                bool settled = false;
                Bounds floorBounds = contact.LandingCollider.bounds;
                // 긴 잔굴림도 끝까지 계산하고 재생 시간만 제한하여 중간 자세에서 자르지 않습니다.
                for (float elapsed = 0f; elapsed < Mathf.Max(rollDuration * 2f, 8f); elapsed += SimulationStep)
                {
                    physics.Simulate(SimulationStep);
                    poses.Add(new Pose(body.position, body.rotation));
                    if (landingFrame < 0 && contact.HasLanded)
                    {
                        landingFrame = poses.Count - 1;
                        Vector3 velocity = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up) * 0.25f, 1f);
                        velocity.y = Mathf.Sqrt(2f * -Physics.gravity.y * bounceHeight);
                        body.linearVelocity = velocity;
                    }
                    Bounds dieBounds = collider.bounds;
                    // 착지 후 광장을 벗어나는 궤적은 재생하지 않습니다.
                    if (contact.HasLanded && (dieBounds.min.x < floorBounds.min.x || dieBounds.max.x > floorBounds.max.x ||
                        dieBounds.min.z < floorBounds.min.z || dieBounds.max.z > floorBounds.max.z)) return null;
                    if (dieBounds.min.y < floorBounds.max.y - 0.04f) return null;
                    bool supported = contact.IsGrounded && Mathf.Abs(dieBounds.min.y - floorBounds.max.y) < 0.04f &&
                        dieBounds.min.x >= floorBounds.min.x && dieBounds.max.x <= floorBounds.max.x &&
                        dieBounds.min.z >= floorBounds.min.z && dieBounds.max.z <= floorBounds.max.z;
                    if (dieBounds.max.y < floorBounds.min.y) return null;
                    stillTime = supported && body.linearVelocity.sqrMagnitude < 0.0025f &&
                        body.angularVelocity.sqrMagnitude < 0.0025f ? stillTime + SimulationStep : 0f;
                    if (stillTime >= 0.15f) { settled = true; break; }
                }
                // 시간 제한에 걸린 공중 자세나 바닥 밖의 궤적은 재생하지 않습니다.
                if (!settled) return null;

                Vector3 topNormal = Vector3.up;
                float bestDot = -1f;
                foreach (Transform marker in faceMarkers)
                {
                    Vector3 normal = diePivot.InverseTransformDirection(marker.up);
                    float dot = Vector3.Dot(body.rotation * normal, Vector3.up);
                    if (dot > bestDot) { bestDot = dot; topNormal = normal; }
                }
                if (bestDot < 0.999f) return null;
                Vector3 resultNormal = diePivot.InverseTransformDirection(faceMarkers[result - 1].up);
                Quaternion symmetry = Quaternion.FromToRotation(resultNormal, topNormal);
                // 정육면체의 대칭 회전을 전체 궤적에 동일하게 적용: 착지 직전 회전 보정이 필요 없습니다.
                for (int i = 0; i < poses.Count; i++)
                    poses[i] = new Pose(poses[i].position, poses[i].rotation * symmetry);
                return poses;
            }
            finally
            {
                SceneManager.UnloadSceneAsync(simulation);
            }
        }
    }
}
