using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// Checks MonolithScene and its assets: what is missing, what points to the wrong thing, what would break a rule of the game.
    /// It only reads. Every problem is an error in the Console, and the number of problems is the result.
    ///   Menu:  "Rise Of The Boxes/Controlla scena Monolith"
    ///   Batch: -quit -executeMethod RiseOfTheBoxes.Monolith.EditorTools.MonolithSceneCheck.CheckFromCommandLine
    ///          Exit code: 0 no problem, 1 problems, 2 the check stopped.
    /// </summary>
    public static class MonolithSceneCheck
    {
        private const string CheckMenu = "Rise Of The Boxes/Controlla scena Monolith";
        private const int MaximumTriangles = 400000;

        private static readonly Regex Tags = new Regex("<[^>]+>");
        private static readonly List<string> Problems = new List<string>();

        /// <summary>Scripts of the game that stay in the scene as they are in SampleScene, where none of their references is empty.</summary>
        private static readonly Type[] GameScripts = { typeof(GameManager), typeof(GridSystem), typeof(BlobManager), typeof(BulletManager), typeof(CameraController) };

        /// <summary>One of each, and exactly one, has to be in the scene.</summary>
        private static readonly Type[] PresentationScripts =
        {
            typeof(MonolithDirector), typeof(ImpactDirector), typeof(CrownSpheres), typeof(AimGuide), typeof(MarkBatch), typeof(ScoreKeeper), typeof(MonolithHud),
            typeof(MonolithScreens), typeof(MonolithSounds)
        };

        [MenuItem(CheckMenu, false, 11)]
        private static void CheckFromMenu()
        {
            // The open scene is checked as it is, also with changes that are not saved. Another scene has to be put away first.
            if (IsOpen() || EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Run(false);
        }

        [MenuItem(CheckMenu, true)]
        private static bool CanCheckFromMenu() => !EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary>For -executeMethod. It closes the Editor.</summary>
        public static void CheckFromCommandLine()
        {
            int code;

            try
            {
                code = Run(true) == 0 ? 0 : 1;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                code = 2;
            }

            EditorApplication.Exit(code);
        }

        /// <summary>Returns the number of problems. With "reload" the scene is read again from its file.</summary>
        public static int Run(bool reload)
        {
            Problems.Clear();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MonolithSceneBuilder.ScenePath) == null)
            {
                Need(false, "la scena \"" + MonolithSceneBuilder.ScenePath + "\" non esiste: usa Ricostruisci scena Monolith");
                return Finish("niente da controllare");
            }

            if (reload || !IsOpen())
                EditorSceneManager.OpenScene(MonolithSceneBuilder.ScenePath, OpenSceneMode.Single);

            Scene scene = SceneManager.GetActiveScene();
            var colours = AssetDatabase.LoadAssetAtPath<ColoredMaterialListSO>(MonolithSceneBuilder.ColourListPath);

            CheckMaterials();
            CheckColours(colours);
            CheckPrefabs(colours);
            CheckScripts(scene);
            string references = CheckReferences(scene);
            int triangles = CheckScenery(scene);
            CheckPresentation(scene, colours);
            CheckColliders(scene);
            CheckCamera(scene);
            CheckLight(scene);
            CheckManagers(scene, colours);
            int texts = CheckInterface(scene);
            CheckPages(scene);

            return Finish("riferimenti controllati: " + references + "\ntriangoli della scena: " + triangles + ", testi: " + texts);
        }

        private static bool IsOpen() => SceneManager.GetActiveScene().path == MonolithSceneBuilder.ScenePath;

        private static int Finish(string details)
        {
            foreach (string problem in Problems)
                Debug.LogError(MonolithSceneBuilder.LogPrefix + "PROBLEMA: " + problem);

            string result = Problems.Count == 0 ? "controllo superato, nessun problema" : "controllo: " + Problems.Count + " problemi";
            Debug.Log(MonolithSceneBuilder.LogPrefix + result + "\n" + details);
            return Problems.Count;
        }

        private static bool Need(bool isGood, string problem)
        {
            if (!isGood)
                Problems.Add(problem);

            return isGood;
        }

        private static void NeedNear(float value, float expected, string what, float tolerance = 0.002f)
        {
            Need(Mathf.Abs(value - expected) <= tolerance, what + " è " + value + ", doveva essere " + expected);
        }

        private static T Read<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Need(asset != null, "manca \"" + path + "\"");
            return asset;
        }

        private static IEnumerable<T> All<T>(Scene scene) => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        private static Object ReferenceOf(Object owner, string property)
        {
            if (owner == null)
                return null;

            SerializedProperty field = new SerializedObject(owner).FindProperty(property);
            Need(field != null, owner.GetType().Name + " non ha più il campo " + property);
            return field?.objectReferenceValue;
        }

        private static float NumberOf(Object owner, string property)
        {
            SerializedProperty field = new SerializedObject(owner).FindProperty(property);
            return Need(field != null, owner.GetType().Name + " non ha più il campo " + property) ? field.floatValue : float.NaN;
        }

        // Assets

        private static void CheckMaterials()
        {
            foreach (string name in new[] { "Stone", "Water", "Backdrop", "Mark", "Chip" })
                CheckShader(Read<Material>(MonolithSceneBuilder.MaterialPath(name)), "Rise Of The Boxes/Monolith/" + name);

            for (int i = 0; i < MonolithLook.Enamels.Length; i++)
            {
                MonolithLook.Enamel enamel = MonolithLook.Enamels[i];
                var material = Read<Material>(MonolithSceneBuilder.EnamelPath(i));

                if (!CheckShader(material, "Rise Of The Boxes/Monolith/Block"))
                    continue;

                Need(Mathf.RoundToInt(material.GetFloat("_Glyph")) == enamel.Glyph, material.name + " non ha il simbolo numero " + enamel.Glyph);
                Need(IsSame(material.GetColor("_BaseColor"), enamel.Colour), material.name + " non ha il colore previsto");
                Need(IsSame(material.GetColor("_StoneColor"), MonolithLook.BlockStone), material.name + " non ha la pietra prevista");
            }
        }

        private static bool CheckShader(Material material, string shader)
        {
            if (material == null)
                return false;

            Need(!ShaderUtil.ShaderHasError(material.shader), "lo shader di " + material.name + " ha errori");
            return Need(material.shader.name == shader, material.name + " usa lo shader \"" + material.shader.name + "\" e non \"" + shader + "\"");
        }

        private static bool IsSame(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.005f;

        /// <summary>The colour of a block is the material object it carries: the list must hold the generated ones, each of them once.</summary>
        private static void CheckColours(ColoredMaterialListSO colours)
        {
            if (!Need(colours != null, "manca la lista dei colori"))
                return;

            List<Material> list = colours.coloredMaterialList;

            if (!Need(list != null && list.Count == MonolithLook.ColoursInPlay, "la lista dei colori deve averne " + MonolithLook.ColoursInPlay))
                return;

            for (int i = 0; i < list.Count; i++)
                Need(list[i] != null && AssetDatabase.GetAssetPath(list[i]) == MonolithSceneBuilder.EnamelPath(i), "il colore numero " + (i + 1) + " della lista non è " + MonolithLook.Enamels[i].Name);

            Need(list.Distinct().Count() == list.Count, "la lista dei colori ha un materiale ripetuto");
        }

        private static void CheckPrefabs(ColoredMaterialListSO colours)
        {
            var blob = Read<GameObject>(MonolithSceneBuilder.BlobPath);
            var bullet = Read<GameObject>(MonolithSceneBuilder.BulletPath);
            ColoredBlob coloredBlob = CheckPrefab<ColoredBlob, BlockView>(blob, "BlobVisual", "blobVisual", "Block", colours);
            ColoredBullet coloredBullet = CheckPrefab<ColoredBullet, SphereView>(bullet, "BulletVisual", "bulletVisual", "Sphere", colours);

            if (coloredBullet != null)
                Need(ReferenceOf(coloredBullet, "coloredBlobPrefab") == coloredBlob, "MonolithBullet non crea MonolithBlob quando si ferma");

            var blobs = Read<BlobListSO>(MonolithSceneBuilder.BlobListPath);
            var bullets = Read<BulletListSO>(MonolithSceneBuilder.BulletListPath);

            if (blobs != null)
                Need(blobs.blobList != null && blobs.blobList.Count == 1 && blobs.blobList[0] == coloredBlob, "la lista dei blocchi non contiene solo MonolithBlob");

            if (bullets != null)
                Need(bullets.bulletList != null && bullets.bulletList.Count == 1 && bullets.bulletList[0] == coloredBullet, "la lista delle sfere non contiene solo MonolithBullet");
        }

        private static TScript CheckPrefab<TScript, TView>(GameObject prefab, string childName, string field, string model, ColoredMaterialListSO colours)
            where TScript : MonoBehaviour where TView : MonoBehaviour
        {
            if (prefab == null)
                return null;

            string name = prefab.name;
            Need(PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Variant, name + " non è una variante del prefab originale");
            Need(prefab.GetComponentsInChildren<Transform>(true).Sum(child => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject)) == 0, name + " ha uno script mancante");
            Need(prefab.GetComponentsInChildren<Collider>(true).Length == 1 && prefab.TryGetComponent(out Collider _), name + " deve avere un solo collider, sulla radice");

            var script = prefab.GetComponent<TScript>();
            Transform visual = prefab.transform.Find(childName);

            if (!Need(script != null, name + " non ha " + typeof(TScript).Name) || !Need(visual != null, name + " non ha il figlio " + childName))
                return script;

            Need(ReferenceOf(script, field) == visual, name + ": il campo " + field + " non è il figlio " + childName);
            Need(ReferenceOf(script, "coloredMaterialListSO") == colours && colours != null, name + " non usa la lista dei colori comune");
            Need(visual.GetComponents<TView>().Length == 1, name + ": sul figlio serve un solo " + typeof(TView).Name);
            Need(visual.localPosition == Vector3.up * 0.5f && visual.localScale == Vector3.one && visual.localRotation == Quaternion.identity, name + ": il figlio " + childName + " è stato spostato");
            CheckModel(visual.gameObject, name, ModelMesh(model), visual.TryGetComponent(out MeshRenderer drawn) ? drawn.sharedMaterial : null, true);
            Need(drawn != null && colours != null && colours.coloredMaterialList.Contains(drawn.sharedMaterial), name + ": il materiale iniziale non è nella lista dei colori");
            return script;
        }

        private static Mesh ModelMesh(string model) => Read<Mesh>(MonolithModelPostprocessor.ModelsFolder + model + ".fbx");

        private static void CheckModel(GameObject target, string name, Mesh mesh, Material material, bool castsShadows)
        {
            bool isDrawn = target.TryGetComponent(out MeshFilter filter) & target.TryGetComponent(out MeshRenderer drawn);

            if (!Need(isDrawn, name + " non ha MeshFilter e MeshRenderer"))
                return;

            Need(mesh != null && filter.sharedMesh == mesh, name + " non ha il modello previsto");
            Need(material != null && drawn.sharedMaterials.Length == 1 && drawn.sharedMaterial == material, name + " non ha il materiale previsto");
            Need(drawn.enabled, name + " ha il renderer spento");
            Need((drawn.shadowCastingMode != ShadowCastingMode.Off) == castsShadows, name + (castsShadows ? " deve" : " non deve") + " proiettare ombre");
        }

        // Scene

        private static void CheckScripts(Scene scene)
        {
            foreach (Transform child in All<Transform>(scene))
                Need(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0, "script mancante su \"" + PathOf(child) + "\"");

            foreach (Type type in PresentationScripts.Concat(GameScripts))
            {
                int count = All<MonoBehaviour>(scene).Count(script => script != null && script.GetType() == type);
                Need(count == 1, "nella scena deve esserci un solo " + type.Name + ", ce ne sono " + count);
            }
        }

        /// <summary>No empty reference in the scripts of the presentation, nor in the ones of the game. The result lists what was looked at.</summary>
        private static string CheckReferences(Scene scene)
        {
            var seen = new List<string>();

            foreach (MonoBehaviour script in All<MonoBehaviour>(scene))
            {
                if (script == null)
                    continue;

                Type type = script.GetType();

                if (type.Namespace != typeof(MonolithDirector).Namespace && !GameScripts.Contains(type))
                    continue;

                int references = 0;
                SerializedProperty property = new SerializedObject(script).GetIterator();

                while (property.NextVisible(property.propertyType != SerializedPropertyType.String))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.propertyPath == "m_Script")
                        continue;

                    references++;
                    Need(property.objectReferenceValue != null, "riferimento vuoto: " + type.Name + "." + property.propertyPath + " su \"" + PathOf(script.transform) + "\"");
                }

                seen.Add(type.Name + " " + references);
            }

            return string.Join(", ", seen);
        }

        private static int CheckScenery(Scene scene)
        {
            foreach (MonolithSceneBuilder.Piece piece in MonolithSceneBuilder.Scenery)
            {
                Transform found = MonolithSceneBuilder.Find(scene, piece.Path);

                if (!Need(found != null, "manca \"" + piece.Path + "\""))
                    continue;

                CheckModel(found.gameObject, piece.Path, ModelMesh(piece.Model), Read<Material>(MonolithSceneBuilder.MaterialPath(piece.Material)), piece.CastsShadows);

                bool isPointer = piece.Name == MonolithSceneBuilder.PointerName;
                Vector3 place = isPointer ? Vector3.up * MonolithMath.CrownTop : Vector3.zero;
                bool isInPlace = (found.position - place).magnitude < 0.001f && (isPointer || Quaternion.Angle(found.rotation, Quaternion.identity) < 0.01f);
                Need(isInPlace && found.lossyScale == Vector3.one, piece.Path + " non è al suo posto");
            }

            Transform backdrop = MonolithSceneBuilder.Find(scene, MonolithSceneBuilder.BackdropPath);

            if (Need(backdrop != null, "manca \"" + MonolithSceneBuilder.BackdropPath + "\""))
                CheckModel(backdrop.gameObject, "Backdrop", MonolithSceneBuilder.NeedQuad(), Read<Material>(MonolithSceneBuilder.MaterialPath("Backdrop")), false);

            // Nothing of the old scenery may come back: these are all the renderers that belong to the environment.
            Transform environment = MonolithSceneBuilder.Find(scene, MonolithSceneBuilder.EnvironmentRoot);

            if (environment != null)
            {
                int renderers = environment.GetComponentsInChildren<Renderer>(true).Length;
                Need(renderers == MonolithSceneBuilder.Scenery.Length + 1, "nell'ambiente ci sono " + renderers + " renderer invece di " + (MonolithSceneBuilder.Scenery.Length + 1));
            }

            Need(RenderSettings.skybox == null && !RenderSettings.fog, "il cielo e la nebbia di Unity devono restare spenti");

            // A still board of 20 columns, 9 blocks high, is what a normal game shows.
            Mesh block = ModelMesh("Block");
            long triangles = All<MeshFilter>(scene).Where(filter => filter.sharedMesh != null).Sum(filter => Triangles(filter.sharedMesh)) + (block != null ? 180 * Triangles(block) : 0);
            Need(triangles <= MaximumTriangles, "la scena supera " + MaximumTriangles + " triangoli: " + triangles);
            return (int)triangles;
        }

        /// <summary>What the presentation scripts draw: the two balls over the tower, the chips of enamel and the marks.</summary>
        private static void CheckPresentation(Scene scene, ColoredMaterialListSO colours)
        {
            Need(IsAsset(ReferenceOf(All<MonolithDirector>(scene).FirstOrDefault(), "palette"), MonolithSceneBuilder.PalettePath), "MonolithDirector non usa la tavolozza della valle");
            Need(ReferenceOf(All<ImpactDirector>(scene).FirstOrDefault(), "blockMesh") == ModelMesh("Block"), "ImpactDirector non ha il modello del blocco");

            foreach (string field in new[] { "currentBall", "nextBall" })
            {
                var ball = ReferenceOf(All<CrownSpheres>(scene).FirstOrDefault(), field) as MeshRenderer;

                if (ball == null)
                    continue;

                CheckModel(ball.gameObject, "CrownSpheres." + field, ModelMesh("Sphere"), ball.sharedMaterial, true);
                Need(colours != null && colours.coloredMaterialList.Contains(ball.sharedMaterial), "CrownSpheres." + field + ": il materiale non è nella lista dei colori");
            }

            var chips = All<ParticleSystemRenderer>(scene).FirstOrDefault();

            if (Need(chips != null, "mancano le schegge di smalto"))
            {
                Need(chips.renderMode == ParticleSystemRenderMode.Mesh && chips.mesh == ModelMesh("Mark_Chip"), "le schegge non hanno il loro modello");
                Need(IsAsset(chips.sharedMaterial, MonolithSceneBuilder.MaterialPath("Chip")) && chips.sharedMaterial.enableInstancing, "le schegge non hanno il loro materiale, con le istanze attive");
            }

            MarkBatch marks = All<MarkBatch>(scene).FirstOrDefault();

            if (marks != null)
                Need(marks.TryGetComponent(out MeshRenderer drawn) && IsAsset(drawn.sharedMaterial, MonolithSceneBuilder.MaterialPath("Mark")), "i segni di luce non hanno il loro materiale");
        }

        private static long Triangles(Mesh mesh)
        {
            long indices = 0;

            for (int i = 0; i < mesh.subMeshCount; i++)
                indices += mesh.GetIndexCount(i);

            return indices / 3;
        }

        /// <summary>The bullet hits whatever has a collider: in this scene, before the game starts, only the floor has one.</summary>
        private static void CheckColliders(Scene scene)
        {
            Transform floor = MonolithSceneBuilder.Find(scene, MonolithSceneBuilder.EnvironmentRoot + "/Floor");

            foreach (Collider collider in All<Collider>(scene))
                Need(collider.transform == floor, "collider di troppo su \"" + PathOf(collider.transform) + "\"");

            if (!Need(floor != null, "manca il pavimento"))
                return;

            Need(floor.TryGetComponent(out Collider surface) && surface.enabled && floor.gameObject.activeInHierarchy, "il pavimento non ha più il suo collider");
            Need(!floor.TryGetComponent(out Renderer _), "il pavimento si vede ancora");
            NeedNear(floor.position.y, 0f, "l'altezza del pavimento");
        }

        private static void CheckCamera(Scene scene)
        {
            Transform holder = MonolithSceneBuilder.Find(scene, MonolithSceneBuilder.CameraRoot);

            if (!Need(holder != null && holder.TryGetComponent(out Camera _), "manca la camera principale"))
                return;

            var camera = holder.GetComponent<Camera>();
            Need(camera.orthographic, "la camera principale non è ortografica");
            NeedNear(camera.orthographicSize, MonolithLook.ViewSize, "la dimensione della camera");
            NeedNear(camera.nearClipPlane, MonolithLook.NearPlane, "il piano vicino della camera");
            NeedNear(camera.farClipPlane, MonolithLook.FarPlane, "il piano lontano della camera");
            Need(camera.TryGetComponent(out UniversalAdditionalCameraData data) && data.renderPostProcessing, "la camera non usa il post-processing");

            GameManager game = All<GameManager>(scene).FirstOrDefault();
            var virtualCamera = ReferenceOf(game, "virtualCamera") as Component;

            if (!Need(virtualCamera != null, "GameManager non ha la camera virtuale"))
                return;

            NeedNear(NumberOf(virtualCamera, "m_Lens.OrthographicSize"), MonolithLook.ViewSize, "la dimensione della camera virtuale");
            NeedNear(NumberOf(virtualCamera, "m_Lens.NearClipPlane"), MonolithLook.NearPlane, "il piano vicino della camera virtuale");
            NeedNear(NumberOf(virtualCamera, "m_Lens.FarClipPlane"), MonolithLook.FarPlane, "il piano lontano della camera virtuale");

            // The azimuth may change, the player turns the camera. The rest of the framing may not.
            Transform view = virtualCamera.transform;
            Vector3 position = view.position;
            NeedNear(Mathf.Asin(-view.forward.y) * Mathf.Rad2Deg, MonolithLook.ViewPitch, "l'inclinazione della camera", 0.02f);
            NeedNear(Vector3.Dot(position, -view.forward), MonolithLook.ViewDistance, "la distanza della camera", 0.01f);
            NeedNear(Vector3.Dot(position, view.up), MonolithLook.ViewCentre, "il centro dell'inquadratura", 0.01f);
            NeedNear(Vector3.Dot(position, view.right), 0f, "lo scarto laterale della camera", 0.01f);
            Need((holder.position - position).magnitude < 0.01f && Quaternion.Angle(holder.rotation, view.rotation) < 0.05f, "camera principale e camera virtuale non coincidono");

            CameraController controller = All<CameraController>(scene).FirstOrDefault();
            Transform tower = MonolithSceneBuilder.Find(scene, MonolithSceneBuilder.EnvironmentRoot + "/Tower");
            Need(controller != null && controller.transform == view && tower != null && ReferenceOf(controller, "tower") == tower.gameObject, "CameraController non gira più attorno alla torre");
        }

        private static void CheckLight(Scene scene)
        {
            Light[] lights = All<Light>(scene).ToArray();

            if (!Need(lights.Length == 1, "nella scena deve esserci una sola luce, ce ne sono " + lights.Length))
                return;

            Light sun = lights[0];
            Need(sun.type == LightType.Directional && sun.lightmapBakeType == LightmapBakeType.Realtime, "il sole deve essere una luce direzionale in tempo reale");
            Need(sun.shadows == LightShadows.Soft, "il sole deve avere ombre morbide");

            Volume[] volumes = All<Volume>(scene).ToArray();
            CheckVolume(volumes, MonolithSceneBuilder.LookProfilePath, 1f);
            CheckVolume(volumes, MonolithSceneBuilder.DangerProfilePath, 0f);
            Need(volumes.Length == 2, "i volumi devono essere due, sono " + volumes.Length);

            var look = Read<VolumeProfile>(MonolithSceneBuilder.LookProfilePath);

            if (look == null)
                return;

            Need(look.TryGet(out Tonemapping tone) && tone.mode.overrideState && tone.mode.value == TonemappingMode.Neutral, "il profilo di resa non usa la curva Neutral");
            Need(look.Has<ColorAdjustments>() && look.Has<Bloom>() && look.Has<Vignette>(), "al profilo di resa manca un effetto");

            // IsSubAsset does not count them: the effects of a profile are hidden inside its file.
            Need(look.components.All(effect => effect != null && AssetDatabase.GetAssetPath(effect) == MonolithSceneBuilder.LookProfilePath), "un effetto del profilo di resa non è stato salvato");
        }

        private static void CheckVolume(Volume[] volumes, string profile, float weight)
        {
            Volume volume = volumes.FirstOrDefault(candidate => candidate.sharedProfile != null && AssetDatabase.GetAssetPath(candidate.sharedProfile) == profile);

            if (Need(volume != null, "nessun volume usa \"" + profile + "\""))
                Need(volume.isGlobal && Mathf.Approximately(volume.weight, weight), "il volume \"" + volume.name + "\" deve essere globale, con peso " + weight);
        }

        private static void CheckManagers(Scene scene, ColoredMaterialListSO colours)
        {
            GameManager game = All<GameManager>(scene).FirstOrDefault();
            BlobManager blobs = All<BlobManager>(scene).FirstOrDefault();
            BulletManager bullets = All<BulletManager>(scene).FirstOrDefault();

            if (game != null)
                NeedNear(NumberOf(game, "updateActiveColumnTimerMax"), 0f, "l'intervallo di aggiornamento della colonna attiva", 0f);

            if (blobs != null)
                Need(IsAsset(ReferenceOf(blobs, "blobListSO"), MonolithSceneBuilder.BlobListPath), "BlobManager non usa la nuova lista dei blocchi");

            if (bullets == null)
                return;

            Need(IsAsset(ReferenceOf(bullets, "bulletListSO"), MonolithSceneBuilder.BulletListPath), "BulletManager non usa la nuova lista delle sfere");
            Need(colours != null && ReferenceOf(bullets, "previewColorList") == colours, "BulletManager non estrae i colori dalla lista comune: l'anteprima mentirebbe");
        }

        private static bool IsAsset(Object asset, string path) => asset != null && AssetDatabase.GetAssetPath(asset) == path;

        private static int CheckInterface(Scene scene)
        {
            Transform hud = MonolithSceneBuilder.Find(scene, MonolithSceneBuilder.HudPath);

            if (!Need(hud != null && hud.TryGetComponent(out UnityEngine.UI.CanvasScaler _), "manca \"" + MonolithSceneBuilder.HudPath + "\" con il suo CanvasScaler"))
                return 0;

            var scaler = hud.GetComponent<UnityEngine.UI.CanvasScaler>();
            Need(scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize && scaler.referenceResolution == new Vector2(1920f, 1080f), "l'HUD non è disegnato per 1920x1080");

            // When the script is missing, CheckScripts has already said it.
            if (hud.TryGetComponent(out MonolithHud driver))
            {
                var script = new SerializedObject(driver);
                Need(script.FindProperty("ticks")?.arraySize == MonolithSceneBuilder.Rows, "la scala dell'altezza deve avere " + MonolithSceneBuilder.Rows + " tacche");
                Need(script.FindProperty("glyphs")?.arraySize == MonolithDrawing.GlyphCount, "i simboli dell'HUD devono essere " + MonolithDrawing.GlyphCount);
            }

            foreach (UnityEngine.UI.Graphic graphic in hud.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                Need(!graphic.raycastTarget, PathOf(graphic.transform) + " intercetta il mouse senza motivo");

                // The mist is sized by the screen, the rest by its own numbers.
                RectTransform rect = graphic.rectTransform;
                Vector2 size = rect.sizeDelta + (rect.anchorMax - rect.anchorMin) * scaler.referenceResolution;
                Need(size.x > 0f && size.y > 0f, PathOf(graphic.transform) + " non ha dimensioni");
            }

            foreach (string font in new[] { MonolithSceneBuilder.LightFont, MonolithSceneBuilder.RegularFont, MonolithSceneBuilder.MediumFont })
                CheckText(Read<TMP_FontAsset>(MonolithSceneBuilder.FontPath(font)), MonolithSceneBuilder.Characters, font);

            TMP_Text[] labels = All<TMP_Text>(scene).ToArray();

            foreach (TMP_Text label in labels)
            {
                if (Need(label.font != null, PathOf(label.transform) + " non ha un font"))
                    CheckText(label.font, Tags.Replace(label.text ?? string.Empty, string.Empty), PathOf(label.transform));
            }

            return labels.Length;
        }

        /// <summary>The names that the code looks for in the pages, and what a page needs to be drawn at all.</summary>
        private static void CheckPages(Scene scene)
        {
            UIDocument document = All<UIDocument>(scene).FirstOrDefault();

            if (!Need(document != null, "mancano le schermate"))
                return;

            Need(document.panelSettings != null && document.panelSettings.themeStyleSheet != null, "le schermate non hanno il loro pannello con il tema");
            Need(document.visualTreeAsset != null, "le schermate non hanno le loro pagine");

            if (document.visualTreeAsset == null)
                return;

            VisualElement pages = document.visualTreeAsset.CloneTree();

            foreach (string name in MonolithSceneBuilder.PageElements)
                Need(pages.Q(name) != null, "nelle schermate manca l'elemento \"" + name + "\"");
        }

        private static void CheckText(TMP_FontAsset font, string text, string name)
        {
            if (font == null)
                return;

            string missing = MonolithSceneBuilder.FindUndrawable(font, text);
            Need(missing.Length == 0, name + ": il font " + font.name + " non sa disegnare \"" + missing + "\"");
            Need(font.atlasPopulationMode == AtlasPopulationMode.Static, "il font " + font.name + " non è statico");
            Need(font.material != null && font.material.GetTexture(ShaderUtilities.ID_MainTex) == font.atlasTexture, "il materiale del font " + font.name + " non usa il suo atlante");
        }

        private static string PathOf(Transform target) => target.parent == null ? target.name : PathOf(target.parent) + "/" + target.name;
    }
}
