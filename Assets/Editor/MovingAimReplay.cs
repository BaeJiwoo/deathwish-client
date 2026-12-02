using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DeathWish.Protocol;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace DeathWish.Client.Editor
{
#if UNITY_EDITOR
    [InitializeOnLoad]
#endif
    internal static class MovingAimReplay
    {
        private const string PENDING = "DeathWish.MovingAimReplay.Pending";
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;
        private const double TICKS_PER_SECOND = 30;
#if UNITY_EDITOR
        private static string DirectoryPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/MovingAimReplay"));
        static MovingAimReplay()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PENDING, false))
                {
                    SessionState.EraseBool(PENDING);
                    EditorApplication.delayCall += Capture;
                }
            };
        }

        [MenuItem("Tools/DeathWish/Replay Moving Aim")]
        private static void StartReplay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "SyncTestScene" ||
                !File.Exists(Path.Combine(DirectoryPath, "click-ticks.txt")))
            {
                Debug.LogWarning("Open SyncTestScene in Edit mode and prepare the moving-aim frames first.");
                return;
            }
            SessionState.SetBool(PENDING, true);
            EditorApplication.isPlaying = true;
        }
#else
        private static string DirectoryPath => Environment.GetEnvironmentVariable("DEATHWISH_AIM_REPLAY_DIR");
#endif

        private static object Invoke(SyncTestClient client, string name, params object[] args) =>
            typeof(SyncTestClient).GetMethod(name, PRIVATE).Invoke(client, args);
        private static FieldInfo Field(string name) => typeof(SyncTestClient).GetField(name, PRIVATE);

        [Serializable]
        private sealed class CaptureRow
        {
            public string scenario, frame, scenePixelWithBody, scenePixelWithoutBody;
            public int tick;
            public double renderTimeSeconds;
            public Vector3 shooter, target, camera, aim;
            public int bodyPixelAlpha, clearPixelAlpha;
            public float errorPx;
        }

        internal static void Capture()
        {
            bool completed = false;
            try
            {
                var client = UnityEngine.Object.FindAnyObjectByType<SyncTestClient>();
                var output = new List<string>();
                int[] ticks = File.ReadAllLines(Path.Combine(DirectoryPath, "click-ticks.txt")).Select(int.Parse).ToArray();
                foreach (string path in Directory.GetFiles(DirectoryPath, "*.frames").OrderBy(p => p, StringComparer.Ordinal))
                {
                    client.Disconnect();
                    Invoke(client, "SelectMap", GameMaps.FLAT, 0u);
                    Field("_usesServerAnimation").SetValue(client, true);
                    Field("_playerId").SetValue(client, 1L);
                    var hud = (GameObject)Field("_aimHud").GetValue(client);
                    hud.SetActive(true);
                    Canvas.ForceUpdateCanvases();
                    var snapshots = new Queue<GaitWorldSnapshot>(File.ReadLines(path).Select(line =>
                    {
                        byte[] frame = Convert.FromBase64String(line);
                        return GaitSnapshotCodec.DecodeCombat(frame.Skip(PacketCodec.HEADER_SIZE).ToArray());
                    }));
                    foreach (int tick in ticks)
                    {
                        double nowSeconds = tick / TICKS_PER_SECOND;
                        while (snapshots.Count > 0 && snapshots.Peek().Positions.ServerTick <= tick)
                        {
                            GaitWorldSnapshot snapshot = snapshots.Dequeue();
                            Invoke(client, "ApplyGaitSnapshot", snapshot, snapshot.Positions.ServerTick / TICKS_PER_SECOND);
                        }
                        var row = CaptureShot(client, hud.transform, nowSeconds);
                        row.tick = tick;
                        row.scenario = Path.GetFileNameWithoutExtension(path);
                        output.Add(JsonUtility.ToJson(row));
                    }
                }
                File.WriteAllLines(Path.Combine(DirectoryPath, "unity-rays.jsonl"), output);
                Debug.Log($"Moving aim replay captured {output.Count} center-screen shots through Bob's skinned mesh.");
                completed = true;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
#if UNITY_EDITOR
                if (!completed)
                {
                    Debug.LogWarning("Moving aim replay did not complete.");
                }
                EditorApplication.isPlaying = false;
#else
                Application.Quit(completed ? 0 : 1);
#endif
            }
        }

        private static CaptureRow CaptureShot(SyncTestClient client, Transform hud, double time)
        {
            var camera = (Camera)Field("_sceneCamera").GetValue(client);
            var markers = (Dictionary<long, Transform>)Field("_markers").GetValue(client);
            Invoke(client, "RenderWorld", time);
            Transform shooter = markers[1], target = markers[2];
            var skin = target.GetComponentInChildren<SkinnedMeshRenderer>();
            Transform chest = skin.bones.Single(b => b.name == "Spine1" || b.name.EndsWith(":Spine1", StringComparison.Ordinal));
            Vector3 aim = chest.position;
            // Center the real shoulder camera, including whichever shoulder settings this scene has loaded.
            for (int i = 0; i < 16; i++)
            {
                Vector3 desired = aim - camera.transform.position;
                Quaternion look = Quaternion.LookRotation(desired);
                Field("_yawDegrees").SetValue(client, look.eulerAngles.y);
                Field("_pitchDegrees").SetValue(client, Mathf.DeltaAngle(0, look.eulerAngles.x));
                Invoke(client, "RenderWorld", time);
            }
            Invoke(client, "QueueLocalShot", shooter, time);
            object actions = Field("_actions").GetValue(client);
            object shot = actions.GetType().GetMethod("Dequeue").Invoke(actions, null);
            var ray = (Ray)shot.GetType().GetField("Aim").GetValue(shot);
            var request = (CameraRay)shot.GetType().GetField("Request").GetValue(shot);
            var timeline = Field("_animationTimeline").GetValue(client);
            object[] sampleArgs = { time, null };
            timeline.GetType().GetMethod("TrySample", PRIVATE).Invoke(timeline, sampleArgs);
            object sample = sampleArgs[1];
            var left = (RectTransform)hud.Find("CrosshairLeft");
            var right = (RectTransform)hud.Find("CrosshairRight");
            Vector2 crosshair = RectTransformUtility.WorldToScreenPoint(null,
                (left.TransformPoint(left.rect.center) + right.TransformPoint(right.rect.center)) * 0.5f);
            Vector3 projected = camera.WorldToScreenPoint(aim);
            float errorPx = Vector2.Distance(crosshair, projected);
            if (projected.z <= 0 || errorPx >= 0.5f)
            {
                throw new InvalidOperationException($"Target is {errorPx:F3} px from the HUD center, depth {projected.z:F3}.");
            }
            var row = new CaptureRow
            {
                renderTimeSeconds = (double)sample.GetType().GetProperty("ServerTimeSeconds", PRIVATE).GetValue(sample),
                shooter = shooter.position, target = target.position, camera = ray.origin, aim = aim, errorPx = errorPx,
                frame = Convert.ToBase64String(ActionCodec.EncodeRay(request))
            };
            CheckBodyPixel(camera, skin, row);
            return row;
        }

        private static void CheckBodyPixel(Camera camera, SkinnedMeshRenderer skin, CaptureRow row)
        {
            const int BODY_LAYER = 31;
            const int SIZE = 129;
            var probe = new GameObject("Body pixel probe").AddComponent<Camera>();
            var texture = RenderTexture.GetTemporary(SIZE, SIZE, 24, RenderTextureFormat.ARGB32);
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            int previousLayer = skin.gameObject.layer;
            bool wasEnabled = skin.enabled;
            try
            {
                probe.CopyFrom(camera);
                probe.enabled = false;
                probe.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                probe.targetTexture = texture;
                probe.projectionMatrix = camera.projectionMatrix;
                probe.allowHDR = false;
                Color32 Sample(int mask)
                {
                    probe.cullingMask = mask;
                    probe.Render();
                    RenderTexture.active = texture;
                    pixel.ReadPixels(new Rect(SIZE / 2, SIZE / 2, 1, 1), 0, 0);
                    return pixel.GetPixel(0, 0);
                }
                row.scenePixelWithBody = ColorUtility.ToHtmlStringRGB(Sample(camera.cullingMask));
                skin.enabled = false;
                row.scenePixelWithoutBody = ColorUtility.ToHtmlStringRGB(Sample(camera.cullingMask));
                skin.enabled = wasEnabled;
                probe.clearFlags = CameraClearFlags.SolidColor;
                probe.backgroundColor = Color.clear;
                skin.gameObject.layer = BODY_LAYER;
                row.clearPixelAlpha = Sample(0).a;
                row.bodyPixelAlpha = Sample(1 << BODY_LAYER).a;
                if (row.clearPixelAlpha != 0 || row.bodyPixelAlpha != 255 || row.scenePixelWithBody == row.scenePixelWithoutBody)
                {
                    throw new InvalidOperationException($"Body visibility check failed. Mask {row.clearPixelAlpha}/{row.bodyPixelAlpha}," +
                        $" scene {row.scenePixelWithBody}/{row.scenePixelWithoutBody}.");
                }
            }
            finally
            {
                skin.gameObject.layer = previousLayer;
                skin.enabled = wasEnabled;
                probe.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(texture);
                UnityEngine.Object.DestroyImmediate(probe.gameObject);
                UnityEngine.Object.DestroyImmediate(pixel);
            }
        }
    }
}
