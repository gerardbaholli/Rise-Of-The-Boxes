using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// The scene. It starts from a copy of SampleScene, so the managers, the grid and their references are the ones of the game: the old
    /// scenery goes, the new one comes in, camera and light change, and the presentation objects are added.
    /// Nothing of the new scenery has a collider: the only surfaces the game touches are the floor (its renderer goes, its collider stays with
    /// the surface at y = 0), the columns of the grid and the blocks.
    /// </summary>
    public static partial class MonolithSceneBuilder
    {
        internal const string ScenePath = "Assets/_Project/Scenes/MonolithScene.unity";
        private const string SourceScenePath = "Assets/_Project/Scenes/SampleScene.unity";

        // Roots and children that already exist in SampleScene.
        internal const string ManagersRoot = "--- MANAGERS";
        internal const string EnvironmentRoot = "--- ENVIRONMENT";
        internal const string CameraRoot = "Main Camera";
        private const string SunRoot = "Directional Light";
        private const string VolumeRoot = "Global Volume";
        private const string SpawnPoint = "BallSpawnPoint";
        private const string CameraPipeline = "cm";

        // New roots, named like the ones of the project.
        internal const string PresentationRoot = "--- PRESENTATION";
        internal const string InterfaceRoot = "--- INTERFACE";

        /// <summary>One piece of scenery: object, parent inside the environment, model, material and whether it casts shadows.</summary>
        internal readonly struct Piece
        {
            public readonly string Name;
            public readonly string Parent;
            public readonly string Model;
            public readonly string Material;
            public readonly bool CastsShadows;

            public Piece(string name, string parent, string model, string material, bool castsShadows)
            {
                Name = name;
                Parent = parent;
                Model = model;
                Material = material;
                CastsShadows = castsShadows;
            }

            public string Path => EnvironmentRoot + "/" + Parent + "/" + Name;
        }

        /// <summary>
        /// Every model is already in its place around the axis of the tower, so each object stays at the origin. Only the pointer is modelled
        /// around its own axis. The dormant row is made of blocks, and wears the first enamel: the shader paints it as bare stone.
        /// </summary>
        internal static readonly Piece[] Scenery =
        {
            new Piece("Shaft", "Tower", "Tower_Rocchio", "Stone", true),
            new Piece("Pointer", "Tower", "Tower_Pointer", "Stone", true),
            new Piece("DormantRow", "Tower", "Row_Dormant", "Block_" + MonolithLook.Enamels[0].Name, true),
            new Piece("Ground", "Valley", "Valley_Ground", "Stone", true),
            new Piece("Props", "Valley", "Valley_Props", "Stone", true),
            new Piece("Mountains", "Valley", "Valley_Far", "Stone", true),
            new Piece("Clouds", "Valley", "Valley_Clouds", "Stone", true),
            new Piece("Water", "Valley", "Water", "Water", false)
        };

        internal const string BackdropPath = EnvironmentRoot + "/Backdrop";
        internal const string PointerName = "Pointer";

        // 6. Scene

        private static void BuildScene()
        {
            BuildProfiles();

            Scene scene = OpenFreshCopy();
            var palette = Load<MonolithPalette>(PalettePath);

            RemoveOldScenery(scene);
            BuildScenery(scene);
            Transform view = PlaceCamera(scene, palette);
            Light sun = PlaceSun(scene, palette);
            ConnectManagers(scene);
            BuildPresentation(scene, palette, view, sun);
            SaveScene(scene);
        }

        /// <summary>Only the content of the file is replaced: its .meta stays, and with it the GUID of the scene.</summary>
        private static Scene OpenFreshCopy()
        {
            if (!File.Exists(SourceScenePath))
                throw new FileNotFoundException("Manca la scena di partenza \"" + SourceScenePath + "\".");

            File.Copy(SourceScenePath, ScenePath, true);
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!scene.IsValid() || !scene.isLoaded)
                throw new IOException("Non riesco ad aprire \"" + ScenePath + "\".");

            return scene;
        }

        private static void SaveScene(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Non riesco a salvare \"" + ScenePath + "\".");
        }

        private static void RemoveOldScenery(Scene scene)
        {
            Object.DestroyImmediate(Need(scene, EnvironmentRoot + "/Props").gameObject);

            // The tower itself stays: CameraController turns around it.
            RemoveChildrenExcept(Need(scene, EnvironmentRoot + "/Tower"), SpawnPoint);

            // The character stood in front of the camera, as a child of the virtual camera.
            RemoveChildrenExcept(NeedVirtualCamera(scene).transform, CameraPipeline);

            GameObject floor = Need(scene, EnvironmentRoot + "/Floor").gameObject;
            NeedComponent<Collider>(floor);
            Object.DestroyImmediate(NeedComponent<MeshRenderer>(floor));
            Object.DestroyImmediate(NeedComponent<MeshFilter>(floor));

            RenderSettings.skybox = null;
            RenderSettings.fog = false;
        }

        private static void RemoveChildrenExcept(Transform parent, string kept)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;

                if (child.name != kept)
                    Object.DestroyImmediate(child);
            }
        }

        private static void BuildScenery(Scene scene)
        {
            Transform environment = Need(scene, EnvironmentRoot);
            NewObject("Valley", environment);

            foreach (Piece piece in Scenery)
            {
                GameObject holder = NewModel(piece.Name, Need(scene, EnvironmentRoot + "/" + piece.Parent), LoadModel(piece.Model),
                    Load<Material>(MaterialPath(piece.Material)), piece.CastsShadows ? ShadowCastingMode.On : ShadowCastingMode.Off);

                if (piece.Name == PointerName)
                    holder.transform.SetPositionAndRotation(Vector3.up * MonolithMath.CrownTop, Quaternion.Euler(0f, -MonolithLook.ViewAzimuth, 0f));

                if (holder.transform.lossyScale != Vector3.one)
                    throw new InvalidOperationException("\"" + piece.Path + "\" è scalato: i genitori devono avere scala 1.");
            }

            // The shader stretches the corners of this square to the corners of the picture. The object only has to be in view, or Unity would
            // not draw it: it hides inside the shaft, that the camera always looks at.
            GameObject backdrop = NewModel("Backdrop", environment, NeedQuad(), Load<Material>(MaterialPath("Backdrop")), ShadowCastingMode.Off);
            backdrop.transform.position = Vector3.up * 5f;
        }

        internal static Mesh NeedQuad()
        {
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            if (quad == null)
                throw new InvalidOperationException("Unity non trova il suo quadrato predefinito (Quad.fbx).");

            return quad;
        }

        /// <summary>The virtual camera of the game turns around the tower; the real camera follows it, and here it already stands in the same place.</summary>
        private static Transform PlaceCamera(Scene scene, MonolithPalette palette)
        {
            MonolithLook.PlaceView(out Vector3 position, out Quaternion rotation);

            Component virtualCamera = NeedVirtualCamera(scene);
            virtualCamera.transform.SetPositionAndRotation(position, rotation);

            var serialized = new SerializedObject(virtualCamera);
            NeedField(serialized, "m_Lens.OrthographicSize").floatValue = MonolithLook.ViewSize;
            NeedField(serialized, "m_Lens.NearClipPlane").floatValue = MonolithLook.NearPlane;
            NeedField(serialized, "m_Lens.FarClipPlane").floatValue = MonolithLook.FarPlane;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Cinemachine writes size and planes, but leaves the projection to the camera: it has to be orthographic here.
            var camera = NeedComponent<Camera>(Need(scene, CameraRoot).gameObject);
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.orthographic = true;
            camera.orthographicSize = MonolithLook.ViewSize;
            camera.nearClipPlane = MonolithLook.NearPlane;
            camera.farClipPlane = MonolithLook.FarPlane;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = palette.mistColour;
            camera.allowHDR = true;
            camera.allowMSAA = true;

            var data = NeedComponent<UniversalAdditionalCameraData>(camera.gameObject);
            data.renderPostProcessing = true;
            data.renderShadows = true;

            // The background is a wide and soft gradient: without dithering its steps would show.
            data.dithering = true;
            return virtualCamera.transform;
        }

        private static Light PlaceSun(Scene scene, MonolithPalette palette)
        {
            var sun = NeedComponent<Light>(Need(scene, SunRoot).gameObject);
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sun.useColorTemperature = false;
            sun.color = palette.sun.colour;
            sun.intensity = palette.sun.strength;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.transform.rotation = MonolithLook.SunRotation(palette);

            // SampleScene asks for low quality shadows on this light. Here the quality level decides, with its own bias.
            var data = NeedComponent<UniversalAdditionalLightData>(sun.gameObject);
            data.usePipelineSettings = true;
            data.softShadowQuality = SoftShadowQuality.UsePipelineSettings;

            // The shaders of the slice have their own light from the sky. This one is for anything else that may be put in the scene later.
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = palette.ambientFront.colour;
            return sun;
        }

        /// <summary>The managers stay as they are, except for the new lists and the active column, now refreshed at every frame.</summary>
        private static void ConnectManagers(Scene scene)
        {
            var colours = Load<ColoredMaterialListSO>(ColourListPath);

            Assign(NeedInChildren<GameManager>(scene, ManagersRoot), "updateActiveColumnTimerMax", 0f);
            Assign(NeedInChildren<BlobManager>(scene, ManagersRoot), "blobListSO", Load<BlobListSO>(BlobListPath));

            var bullets = NeedInChildren<BulletManager>(scene, ManagersRoot);
            Assign(bullets, "bulletListSO", Load<BulletListSO>(BulletListPath));
            Assign(bullets, "previewColorList", colours);

            // The debug tool is switched off in SampleScene and stays so, but its letters must match these colours.
            foreach (Test test in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Test>(true)))
                Assign(test, "coloredMaterialListSO", colours);
        }

        private static void BuildPresentation(Scene scene, MonolithPalette palette, Transform view, Light sun)
        {
            var look = NeedComponent<Volume>(Need(scene, VolumeRoot).gameObject);
            look.isGlobal = true;
            look.priority = 0f;
            look.weight = 1f;
            look.sharedProfile = Load<VolumeProfile>(LookProfilePath);

            Transform root = NewObject(PresentationRoot, null).transform;

            // Over the first one, with a weight that the director raises when the tower gets close to its top.
            Volume danger = NewPart<Volume>("DangerVolume", root, volume =>
            {
                volume.isGlobal = true;
                volume.priority = 10f;
                volume.weight = 0f;
                volume.sharedProfile = Load<VolumeProfile>(DangerProfilePath);
            });

            NewPart<MonolithDirector>("Director", root, director =>
            {
                Assign(director, "palette", palette);
                Assign(director, "view", view);
                Assign(director, "sun", sun);
                Assign(director, "dangerVolume", danger);
            });

            NewPart<ImpactDirector>("Impacts", root, impacts =>
            {
                Assign(impacts, "blockMesh", LoadModel("Block"));
                Assign(impacts, "chips", NewChips(impacts.transform));
            });

            NewPart<CrownSpheres>("CrownSpheres", root, crown =>
            {
                Mesh sphere = LoadModel("Sphere");
                Vector3 front = MonolithMath.Outwards(MonolithLook.ViewAzimuth);
                Assign(crown, "currentBall", NewBall("CurrentBall", crown.transform, sphere, 0, front * MonolithMath.WallRadius, MonolithMath.CrownRest, 0.98f));
                Assign(crown, "nextBall", NewBall("NextBall", crown.transform, sphere, 2, Vector3.zero, MonolithMath.CrownRest - 0.42f, 0.84f));
                Assign(crown, "pointer", Need(scene, EnvironmentRoot + "/Tower/" + PointerName));
            });

            NewPart<AimGuide>("AimGuide", root, null);

            // Its mesh is made when the game starts: in the Editor this object is empty.
            NewPart<MarkBatch>("Marks", root, marks =>
                DressRenderer(NeedComponent<MeshRenderer>(marks.gameObject), Load<Material>(MaterialPath("Mark")), ShadowCastingMode.Off));

            NewPart<ScoreKeeper>("Score", root, null);
        }

        /// <summary>In the Editor the balls lie where the game will put them, with two of the colours: only for the look of the still scene.</summary>
        private static MeshRenderer NewBall(string name, Transform parent, Mesh mesh, int enamel, Vector3 place, float bottom, float size)
        {
            GameObject ball = NewModel(name, parent, mesh, Load<Material>(EnamelPath(enamel)), ShadowCastingMode.On);
            ball.transform.SetPositionAndRotation(place + Vector3.up * (bottom + 0.5f), Quaternion.LookRotation(MonolithMath.Outwards(MonolithLook.ViewAzimuth)));
            ball.transform.localScale = Vector3.one * size;
            return NeedComponent<MeshRenderer>(ball);
        }

        /// <summary>
        /// Chips of enamel of the broken blocks. ImpactDirector emits them one by one, with position, speed, size, turn and colour: here there
        /// are only gravity, the way they shrink and fade, and how they are drawn. The system never stops, so it is always ready.
        /// </summary>
        private static ParticleSystem NewChips(Transform parent)
        {
            GameObject holder = NewObject("Chips", parent);
            var chips = holder.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = chips.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startSpeed = 0f;
            main.startRotation3D = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = MonolithLook.ChipGravity / Mathf.Max(0.01f, -Physics.gravity.y);
            main.maxParticles = MonolithLook.MaximumChips;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            ParticleSystem.EmissionModule emission = chips.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = chips.shape;
            shape.enabled = false;

            // Size 1 - t^2: they keep it for a while, then vanish quickly.
            ParticleSystem.SizeOverLifetimeModule size = chips.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(1f, 0f, -2f, -2f)));

            // The alpha is not a transparency: the shader reads it as light of its own, 0.9 (1 - t)^2.
            ParticleSystem.ColorOverLifetimeModule colour = chips.colorOverLifetime;
            colour.enabled = true;
            colour.color = new ParticleSystem.MinMaxGradient(FadingLight());

            var chipRenderer = holder.GetComponent<ParticleSystemRenderer>();
            chipRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            chipRenderer.mesh = LoadModel("Mark_Chip");
            chipRenderer.alignment = ParticleSystemRenderSpace.Local;
            chipRenderer.enableGPUInstancing = true;
            chipRenderer.applyActiveColorSpace = true;
            DressRenderer(chipRenderer, Load<Material>(MaterialPath("Chip")), ShadowCastingMode.On);
            return chips;
        }

        private static Gradient FadingLight()
        {
            const int Keys = 6;
            var alpha = new GradientAlphaKey[Keys];

            for (int i = 0; i < Keys; i++)
            {
                float t = i / (Keys - 1f);
                alpha[i] = new GradientAlphaKey(0.9f * (1f - t) * (1f - t), t);
            }

            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alpha);
            return gradient;
        }

        // Volume profiles

        /// <summary>
        /// Exposure, tone curve, bloom, vignette and saturation of the prototype, in the terms of URP. Every parameter that counts is overridden:
        /// what the default profile of the project says about the others does not reach this scene. The second profile only has the vignette of
        /// the most dangerous moment.
        /// </summary>
        private static void BuildProfiles()
        {
            var palette = Load<MonolithPalette>(PalettePath);
            VolumeProfile look = LoadOrCreateProfile(LookProfilePath);

            // The curve of the prototype is this one.
            Tonemapping tone = Effect<Tonemapping>(look);
            tone.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments colour = Effect<ColorAdjustments>(look);
            colour.postExposure.Override(Mathf.Log(palette.exposure, 2f));
            colour.contrast.Override(0f);
            colour.colorFilter.Override(Color.white);
            colour.hueShift.Override(0f);
            colour.saturation.Override((palette.saturation - 1f) * 100f);

            Bloom bloom = Effect<Bloom>(look);
            bloom.threshold.Override(MonolithLook.BloomThreshold);
            bloom.intensity.Override(palette.bloom);
            bloom.scatter.Override(MonolithLook.BloomScatter);
            bloom.tint.Override(Color.white);
            bloom.highQualityFiltering.Override(true);
            bloom.filter.Override(BloomFilterMode.Gaussian);
            bloom.downscale.Override(BloomDownscaleMode.Half);
            bloom.maxIterations.Override(MonolithLook.BloomIterations);
            bloom.dirtIntensity.Override(0f);

            Vignette vignette = Effect<Vignette>(look);
            vignette.color.Override(Color.black);
            vignette.center.Override(new Vector2(0.5f, 0.5f));
            vignette.intensity.Override(MonolithLook.VignetteAtRest);
            vignette.smoothness.Override(MonolithLook.VignetteSmoothness);
            vignette.rounded.Override(true);

            // The occlusion is baked in the vertices and the shaders do not read the one on screen: at zero URP skips the whole pass.
            var occlusion = new SerializedObject(Effect<ScreenSpaceAmbientOcclusionVolumeOverride>(look));
            NeedField(occlusion, "m_Intensity.m_OverrideState").boolValue = true;
            NeedField(occlusion, "m_Intensity.m_Value").floatValue = 0f;
            occlusion.ApplyModifiedPropertiesWithoutUndo();

            VolumeProfile danger = LoadOrCreateProfile(DangerProfilePath);
            Effect<Vignette>(danger).intensity.Override(MonolithLook.VignetteAtCritical);

            foreach (VolumeProfile profile in new[] { look, danger })
            {
                foreach (VolumeComponent effect in profile.components)
                    EditorUtility.SetDirty(effect);

                EditorUtility.SetDirty(profile);
            }

            AssetDatabase.SaveAssets();
        }

        private static VolumeProfile LoadOrCreateProfile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            return profile != null ? profile : VolumeProfileFactory.CreateVolumeProfileAtPath(path);
        }

        private static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T effect))
            {
                effect.active = true;
                return effect;
            }

            return VolumeProfileFactory.CreateVolumeComponent<T>(profile);
        }

        // Tools for the objects of the scene

        /// <summary>An object by its path from the root, also when it is switched off.</summary>
        internal static Transform Find(Scene scene, string path)
        {
            string[] names = path.Split('/');
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(candidate => candidate.name == names[0]);

            if (root == null)
                return null;

            Transform current = root.transform;

            for (int i = 1; i < names.Length && current != null; i++)
                current = current.Cast<Transform>().FirstOrDefault(child => child.name == names[i]);

            return current;
        }

        private static Transform Need(Scene scene, string path)
        {
            Transform found = Find(scene, path);

            if (found == null)
                throw new InvalidOperationException("Nella scena manca \"" + path + "\": forse SampleScene è cambiata.");

            return found;
        }

        private static T NeedInChildren<T>(Scene scene, string path) where T : Component
        {
            var found = Need(scene, path).GetComponentInChildren<T>(true);

            if (found == null)
                throw new InvalidOperationException("Sotto \"" + path + "\" manca " + typeof(T).Name + ".");

            return found;
        }

        /// <summary>
        /// The virtual camera that the game uses. Its class is marked as obsolete by Cinemachine, so it is reached through the reference of
        /// GameManager and used as a plain component: naming it would add a warning to the project.
        /// </summary>
        private static Component NeedVirtualCamera(Scene scene)
        {
            var game = new SerializedObject(NeedInChildren<GameManager>(scene, ManagersRoot));
            var virtualCamera = NeedField(game, "virtualCamera").objectReferenceValue as Component;

            if (virtualCamera == null)
                throw new InvalidOperationException("GameManager non ha più la sua camera virtuale.");

            NeedComponent<CameraController>(virtualCamera.gameObject);
            return virtualCamera;
        }

        private static GameObject NewObject(string name, Transform parent)
        {
            var holder = new GameObject(name);

            if (parent != null)
                holder.transform.SetParent(parent, false);

            return holder;
        }

        private static GameObject NewModel(string name, Transform parent, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            GameObject holder = NewObject(name, parent);
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            DressRenderer(holder.AddComponent<MeshRenderer>(), material, shadows);
            return holder;
        }

        /// <summary>The object is switched on only when its references are in place: some of these scripts also run in the Editor.</summary>
        private static T NewPart<T>(string name, Transform parent, Action<T> setUp) where T : Component
        {
            GameObject holder = NewObject(name, parent);
            holder.SetActive(false);
            var part = holder.AddComponent<T>();
            setUp?.Invoke(part);
            holder.SetActive(true);
            return part;
        }
    }
}
