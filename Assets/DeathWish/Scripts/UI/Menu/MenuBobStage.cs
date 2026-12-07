using System.Collections.Generic;
using DeathWish.Protocol;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace DeathWish.Client
{
    [DisallowMultipleComponent]
    public sealed class MenuBobStage : MonoBehaviour
    {
        private const float PELVIS_HEIGHT_METERS = 0.9514f;
        private const float CAMERA_DISTANCE_METERS = 4.5f;
        private const float BOB_VIEWPORT_X = 0.70f;
        private const float BOB_YAW_DEGREES = 32f;

        private readonly List<Material> _materials = new List<Material>();
        private readonly List<(Transform bone, Quaternion neutral)> _torso = new List<(Transform, Quaternion)>();
        private Camera _camera;
        private Material _skinMaterial;
        private GameObject _previewPrefab;
        private ShooterAimView _idleAim;
        private PlayableGraph _standGraph;
        private Transform _feet;
        private Transform _leftArm;
        private Transform _rightArm;
        private float _aspect;

        private void Awake()
        {
            var cameraObject = new GameObject("Lobby camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform, false);
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.GetComponent<Camera>();
            _camera.fieldOfView = 29f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 90f;
            _camera.backgroundColor = new Color32(101, 133, 156, 255);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.transform.localRotation = Quaternion.Euler(3f, 180f, 0f);
            FrameBob();

            var sky = Resources.Load<Texture2D>("SkyPanorama");
            var skyShader = Resources.Load<Shader>("PanoramaSky");
            if (sky != null && skyShader != null && skyShader.isSupported)
            {
                var material = new Material(skyShader) { mainTexture = sky };
                material.SetFloat("_UOffset", 0.60f);
                material.SetFloat("_Saturation", 0.75f);
                material.SetFloat("_Exposure", 0.92f);
                _materials.Add(material);
                cameraObject.AddComponent<Skybox>().material = material;
                _camera.clearFlags = CameraClearFlags.Skybox;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(166, 187, 216, 255);
            RenderSettings.ambientEquatorColor = new Color32(113, 122, 140, 255);
            RenderSettings.ambientGroundColor = new Color32(69, 62, 66, 255);
            AddLight("Sun", new Vector3(42f, -153f, 0f), new Color32(255, 224, 191, 255), 1.18f, LightShadows.Soft);
            AddLight("Cool rim", new Vector3(15f, 45f, 0f), new Color32(154, 216, 255, 255), 0.95f, LightShadows.None);

            var matte = Resources.Load<Material>("CharacterMatte");
            if (matte == null)
            {
                Debug.LogError("The menu requires the CharacterMatte material.", this);
                return;
            }
            BuildDeck(matte);
            _skinMaterial = Tint(matte, Color.white);
            Preview(CharacterId.Bob);
        }

        public void Preview(CharacterId id)
        {
            if (_skinMaterial == null) return;
            var appearance = CharacterAppearanceCatalog.Get(id);
            _skinMaterial.color = appearance.Tint;
            var prefab = appearance.Model != null ? appearance.Model : Resources.Load<GameObject>("bob_rigged");
            if (_feet != null && prefab == _previewPrefab) return;
            if (_standGraph.IsValid()) _standGraph.Destroy();
            if (_feet != null)
            {
                _feet.gameObject.SetActive(false);
                Destroy(_feet.gameObject);
            }
            _torso.Clear();
            _leftArm = _rightArm = null;
            _idleAim = null;
            _previewPrefab = prefab;
            if (prefab == null)
            {
                Debug.LogError("The menu requires the Bob character model.", this);
                return;
            }
            var feet = new GameObject("Bob display").transform;
            _feet = feet;
            feet.SetParent(transform, false);
            feet.localRotation = Quaternion.Euler(0f, BOB_YAW_DEGREES, 0f);
            GameObject model = Instantiate(prefab, feet, false);
            model.name = "Bob";
            model.transform.localPosition = Vector3.up * PELVIS_HEIGHT_METERS;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin != null)
            {
                skin.sharedMaterial = _skinMaterial;
            }

            // Capture the rig's bind rotations before sampling the standing pose.
            _idleAim = ShooterAimView.TryCreate(model.transform, feet);
            foreach (Transform bone in model.GetComponentsInChildren<Transform>())
            {
                switch (bone.name.Substring(bone.name.LastIndexOf(':') + 1))
                {
                    case "Spine": case "Spine1": case "Spine2": case "Neck": case "Head":
                        _torso.Add((bone, bone.localRotation));
                        break;
                    case "LeftArm": _leftArm = bone; break;
                    case "RightArm": _rightArm = bone; break;
                }
            }
            var stand = Resources.Load<AnimationClip>("ShooterStand");
            if (stand != null)
            {
                var animator = model.GetComponent<Animator>();
                if (animator == null)
                {
                    animator = model.AddComponent<Animator>();
                }
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _standGraph = PlayableGraph.Create("Bob lobby stance");
                _standGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(_standGraph, "Stand", animator);
                output.SetSourcePlayable(AnimationClipPlayable.Create(_standGraph, stand));
                _standGraph.Play();
                _standGraph.Evaluate(0f);
            }
        }

        private void BuildDeck(Material matte)
        {
            var graphite = Tint(matte, new Color32(52, 68, 81, 255));
            var steel = Tint(matte, new Color32(107, 126, 138, 255));
            var amber = Tint(matte, new Color32(247, 161, 59, 255));
            var skyline = Tint(matte, new Color32(138, 156, 168, 255));
            var block = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            Place("Observation deck", block, new Vector3(0f, -0.51f, 2.5f), new Vector3(28f, 0.46f, 11f), steel);
            Place("Podium base", cylinder, new Vector3(0f, -0.18f, 0f), new Vector3(2.65f, 0.1f, 2.65f), graphite);
            Place("Podium trim", cylinder, new Vector3(0f, -0.085f, 0f), new Vector3(2.58f, 0.018f, 2.58f), amber);
            Place("Podium surface", cylinder, new Vector3(0f, -0.035f, 0f), new Vector3(2.58f, 0.035f, 2.58f), steel);
            Place("Deck edge", block, new Vector3(0f, -0.18f, -3f), new Vector3(28f, 0.20f, 0.12f), graphite);

            // The low rooflines leave open sky around the character's head and shoulders.
            float[] roofHeights = { 1.4f, 2.7f, 2.0f, 1.55f, 2.1f, 1.3f, 2.5f, 3.2f };
            for (int i = 0; i < roofHeights.Length; i++)
            {
                float x = (i - 3.5f) * 4.5f;
                float z = -24f - (i % 3) * 2f;
                Place("Harbor roof", block, new Vector3(x, roofHeights[i] - 6f, z), new Vector3(3.8f, 12f, 4f), skyline);
            }
        }

        private void LateUpdate()
        {
            if (!Mathf.Approximately(_aspect, _camera.aspect))
            {
                FrameBob();
            }
            if (_idleAim == null || _leftArm == null || _rightArm == null)
            {
                return;
            }
            _idleAim.Apply(Time.unscaledTimeAsDouble, _feet.rotation, -1d);
            foreach (var (bone, neutral) in _torso)
            {
                bone.localRotation = neutral;
            }
            // Both arm pivots lie on this axis, so lowering the rifle preserves the two hand grips.
            Vector3 shoulderAxis = (_rightArm.position - _leftArm.position).normalized;
            Vector3 muzzle = Vector3.ProjectOnPlane(_idleAim.Muzzle.forward, shoulderAxis);
            Vector3 lowered = Vector3.ProjectOnPlane(_feet.forward - _feet.up * 1.2f, shoulderAxis);
            Quaternion tilt = Quaternion.AngleAxis(Vector3.SignedAngle(muzzle, lowered, shoulderAxis), shoulderAxis);
            _rightArm.rotation = tilt * _rightArm.rotation;
            _leftArm.rotation = tilt * _leftArm.rotation;
        }

        private void FrameBob()
        {
            _aspect = _camera.aspect;
            float halfWidth = CAMERA_DISTANCE_METERS * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * 0.5f) * _aspect;
            _camera.transform.localPosition = new Vector3((BOB_VIEWPORT_X * 2f - 1f) * halfWidth, 1.16f, CAMERA_DISTANCE_METERS);
        }

        private void AddLight(string objectName, Vector3 angles, Color color, float intensity, LightShadows shadows)
        {
            var light = new GameObject(objectName).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localRotation = Quaternion.Euler(angles);
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
        }

        private Material Tint(Material source, Color color)
        {
            var material = new Material(source) { color = color };
            _materials.Add(material);
            return material;
        }

        private void Place(string objectName, Mesh mesh, Vector3 position, Vector3 scale, Material material)
        {
            var shape = new GameObject(objectName, typeof(MeshFilter), typeof(MeshRenderer));
            shape.transform.SetParent(transform, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void OnDestroy()
        {
            if (_standGraph.IsValid())
            {
                _standGraph.Destroy();
            }
            foreach (Material material in _materials)
            {
                Destroy(material);
            }
        }
    }
}
