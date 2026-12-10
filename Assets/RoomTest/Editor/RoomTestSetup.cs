using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace RoomTest.EditorTools
{
    /// <summary>
    /// Deja el proyecto listo para las Meta Quest sin tocar nada a mano:
    /// Android (IL2CPP, ARM64, Vulkan, API 32+), OpenXR como cargador XR en Android, las funciones de Meta
    /// (sesión, passthrough, planos y cajas) y la escena de prueba. Menú: RoomTest › Reconfigurar proyecto.
    /// </summary>
    public static class RoomTestSetup
    {
        public const string ScenePath = "Assets/RoomTest/RoomTest.unity";
        const string LineMatPath = "Assets/RoomTest/Line.mat";

        static readonly HashSet<string> s_Features = new HashSet<string>
        {
            "MetaQuestFeature",                 // Meta Quest Support
            "ARSessionFeature",                 // Meta Quest: Session
            "ARCameraFeature",                  // Meta Quest: Camera (passthrough)
            "ARPlaneFeature",                   // Meta Quest: Planes (suelo, paredes, techo, mesas…)
            "ARBoundingBoxFeature",             // Meta Quest: Bounding Boxes (muebles)
            "OculusTouchControllerProfile",     // perfil de mandos (OpenXR exige al menos uno)
        };

        [MenuItem("RoomTest/Reconfigurar proyecto")]
        public static void Run()
        {
            ConfigurePlayer();
            ConfigureXR();
            CreateScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ROOMTEST] Proyecto configurado");
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ------------------------------------------------------------------ Android

        static void ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "UPC SGI";
            PlayerSettings.productName = "RoomTest";
            PlayerSettings.SetApplicationIdentifier(android, "com.upc.sgi.roomtest");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;

            // Input System y el antiguo a la vez (OpenXR usa el nuevo)
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps != null)
            {
                var so = new SerializedObject(ps);
                var p = so.FindProperty("activeInputHandler");
                if (p != null) { p.intValue = 2; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        // ------------------------------------------------------------------ XR

        static void ConfigureXR()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }

            var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            if (general == null)
            {
                general = ScriptableObject.CreateInstance<XRGeneralSettings>();
                general.name = "Android Settings";
                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = "Android Providers";
                general.Manager = manager;
                AssetDatabase.AddObjectToAsset(general, perTarget);
                AssetDatabase.AddObjectToAsset(manager, perTarget);
                perTarget.SetSettingsForBuildTarget(BuildTargetGroup.Android, general);
            }
            general.InitManagerOnStart = true;
            if (general.Manager == null)
            {
                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = "Android Providers";
                AssetDatabase.AddObjectToAsset(manager, perTarget);
                general.Manager = manager;
            }
            XRPackageMetadataStore.AssignLoader(general.Manager, typeof(OpenXRLoader).FullName, BuildTargetGroup.Android);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);
            EditorUtility.SetDirty(perTarget);

            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var enabled = new List<string>();
            foreach (var f in openxr.GetFeatures())
            {
                if (f == null || !s_Features.Contains(f.GetType().Name)) continue;
                f.enabled = true;
                EditorUtility.SetDirty(f);
                enabled.Add(f.GetType().Name);
            }
            EditorUtility.SetDirty(openxr);
            Debug.Log("[ROOMTEST] Funciones OpenXR activadas en Android: " + string.Join(", ", enabled));
            var missing = s_Features.Except(enabled).ToList();
            if (missing.Count > 0) Debug.LogError("[ROOMTEST] No se encontraron estas funciones OpenXR: " + string.Join(", ", missing));
        }

        // ------------------------------------------------------------------ escena

        static void CreateScene()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(LineMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(mat, LineMatPath);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sessionGo = new GameObject("AR Session");
            var session = sessionGo.AddComponent<ARSession>();

            var originGo = new GameObject("XR Origin");
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);   // transparente: deja ver el passthrough
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<HeadPose>();
            var cameraManager = camGo.AddComponent<ARCameraManager>();

            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = 0f;

            var planes = originGo.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal | UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Vertical;
            var boxes = originGo.AddComponent<ARBoundingBoxManager>();

            var probe = originGo.AddComponent<RoomProbe>();
            probe.session = session;
            probe.cameraManager = cameraManager;
            probe.planeManager = planes;
            probe.boxManager = boxes;
            probe.head = cam;
            probe.lineMaterial = mat;

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }

    /// <summary>
    /// Asegura el permiso de escena en el AndroidManifest final (sin él, Meta no entrega la sala a la app).
    /// </summary>
    public class ScenePermissionManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 999;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) return;
            string xml = File.ReadAllText(manifest);
            const string perm = "com.oculus.permission.USE_SCENE";
            if (xml.Contains(perm)) return;
            int i = xml.IndexOf("<application", System.StringComparison.Ordinal);
            if (i < 0) return;
            xml = xml.Insert(i, $"<uses-permission android:name=\"{perm}\" />\n  ");
            File.WriteAllText(manifest, xml);
            Debug.Log("[ROOMTEST] Permiso USE_SCENE añadido al AndroidManifest");
        }
    }
}
