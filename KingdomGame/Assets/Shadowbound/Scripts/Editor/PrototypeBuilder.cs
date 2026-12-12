using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Shadowbound.EditorTools
{
    public static class PrototypeBuilder
    {
        const string Root = "Assets/Shadowbound";
        const string ConfigPath = Root + "/Config/GameConfig.asset";
        const string ScenePath = Root + "/Scenes/Main.unity";

        [MenuItem("Shadowbound/Sahneyi yeniden kur")]
        public static void BuildScene()
        {
            // Yeni sahne, sahnede kullanılmayan asset'leri bellekten atar; ayarı sonra yükle.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            var camera = new GameObject("Kamera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.farClipPlane = 140f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.rotation = Quaternion.Euler(ViewUtil.CameraPitch, ViewUtil.CameraYaw, 0);
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            // Renkleri oynanan odanın RoomView'ı verir.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            var sun = new GameObject("Ana ışık", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;

            var volume = new GameObject("Görüntü efektleri", typeof(Volume)).GetComponent<Volume>();
            volume.sharedProfile = LoadOrCreateProfile();

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var game = new GameObject("Oyun");
            GameObject board = PrefabInstance("Board", game.transform, go =>
                Assign(go.AddComponent<BoardView>(), ("line", LoadOrCreateMaterial("BondLine", "Universal Render Pipeline/2D/Sprite-Unlit-Default"))));
            GameObject hud = PrefabInstance("Hud", game.transform, go =>
                Assign(go.AddComponent<HudView>(), ("font", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"))));
            GameObject audio = PrefabInstance("Audio", game.transform, go =>
            {
                new GameObject("Sfx", typeof(Sfx)).transform.SetParent(go.transform, false);
                new GameObject("Music", typeof(Music)).transform.SetParent(go.transform, false);
            });
            Assign(game.AddComponent<GameDirector>(),
                ("config", config), ("view", camera), ("sun", sun),
                ("board", board.GetComponent<BoardView>()), ("hud", hud.GetComponent<HudView>()),
                ("sfx", audio.GetComponentInChildren<Sfx>()), ("music", audio.GetComponentInChildren<Music>()));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        // Prefab varsa dokunmadan sahneye koyar; elle yapılan ayarlar kaybolmasın.
        static GameObject PrefabInstance(string name, Transform parent, Action<GameObject> build)
        {
            string path = $"{Root}/Prefabs/{name}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                var source = new GameObject(name);
                build(source);
                prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
                UnityEngine.Object.DestroyImmediate(source);
            }
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        }

        static void Assign(UnityEngine.Object target, params (string field, UnityEngine.Object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach ((string field, UnityEngine.Object value) in values) so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material LoadOrCreateMaterial(string name, string shader)
        {
            string path = $"{Root}/Config/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static VolumeProfile LoadOrCreateProfile()
        {
            const string path = Root + "/Config/PostFx.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1f);
            bloom.intensity.Override(.6f);
            profile.Add<Vignette>().intensity.Override(.28f);
            foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }

    class CharacterArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Shadowbound/Resources/Characters/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 512;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            // Karakterin pivotu ayak tabanında. Ayrı çizilen parçalar kendi ortalarından döner:
            // kılıç ve ogrenin sopası kabzasından, goblinin taşı kendi merkezinden.
            settings.spritePivot = assetPath.EndsWith("_sword.png") ? new Vector2(.517f, .326f)
                : assetPath.EndsWith("_club.png") ? new Vector2(.4995f, .365f)
                : assetPath.Contains("_staff") ? new Vector2(.4995f, .3164f)
                : assetPath.EndsWith("_rock.png") ? new Vector2(.3545f, .6655f)
                : new Vector2(.5f, .125f);
            importer.SetTextureSettings(settings);
        }
    }
}
