using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// Builds everything of the Monolith slice that is not made by hand: fonts, palette, materials, prefabs, lists, pictures of the HUD
    /// and the scene itself, always through the Editor API.
    ///   Menu:  "Rise Of The Boxes/Ricostruisci scena Monolith"
    ///   Batch: -executeMethod RiseOfTheBoxes.Monolith.EditorTools.MonolithSceneBuilder.BuildFromCommandLine, WITHOUT -quit: the import of the
    ///          TextMesh Pro resources ends some frames later, and the builder closes the Editor by itself.
    ///          Exit code: 0 built and checked, 1 the check found problems, 2 the build stopped.
    /// It can run again at any time and gives the same result: assets are updated in place, so their GUIDs stay, and the scene is made again
    /// from a fresh copy of SampleScene. Changes made by hand to the generated assets are lost: the numbers are in MonolithLook.
    /// SampleScene, the existing prefabs, lists and profiles, the project settings and the build list are only read.
    /// This file: entry points and assets. The scene is in MonolithSceneBuilder.Scene.cs, the HUD in MonolithSceneBuilder.Hud.cs,
    /// the pages and the sounds in MonolithSceneBuilder.Screens.cs.
    /// </summary>
    public static partial class MonolithSceneBuilder
    {
        private const string BuildMenu = "Rise Of The Boxes/Ricostruisci scena Monolith";

        private const string ArtFolder = "Assets/_Project/Art/Monolith/";
        private const string ShadersFolder = ArtFolder + "Shaders/";
        private const string MaterialsFolder = ArtFolder + "Materials/";
        private const string PalettesFolder = ArtFolder + "Palettes/";
        private const string FontsFolder = ArtFolder + "Fonts/";
        private const string TexturesFolder = ArtFolder + "Textures/";
        private const string SettingsFolder = ArtFolder + "Settings/";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Monolith/";
        private const string ListsFolder = "Assets/_Project/ScriptableObjects/Monolith/";

        private const string OldBlobPath = "Assets/_Project/Prefabs/Blobs/ColoredBlob.prefab";
        private const string OldBulletPath = "Assets/_Project/Prefabs/Bullets/ColoredBullet.prefab";

        internal const string PalettePath = PalettesFolder + "Palette_Valle.asset";
        internal const string BlobPath = PrefabsFolder + "MonolithBlob.prefab";
        internal const string BulletPath = PrefabsFolder + "MonolithBullet.prefab";
        internal const string ColourListPath = ListsFolder + "MonolithColoredMaterialListSO.asset";
        internal const string BlobListPath = ListsFolder + "MonolithBlobListSO.asset";
        internal const string BulletListPath = ListsFolder + "MonolithBulletListSO.asset";
        internal const string LookProfilePath = SettingsFolder + "Volume_Valle.asset";
        internal const string DangerProfilePath = SettingsFolder + "Volume_Pericolo.asset";

        internal const string LightFont = "Jost-Light";
        internal const string RegularFont = "Jost-Regular";
        internal const string MediumFont = "Jost-Medium";

        // Signed distance fields of 90 pixels with a margin of 9: the characters below fill a bit more than half of this atlas.
        private const int FontSize = 90;
        private const int FontPadding = 9;
        private const int AtlasSize = 1024;

        /// <summary>Everything the HUD can write: Latin letters, Italian accents, digits, signs and typographic punctuation.</summary>
        internal const string Characters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\u00A0" +
            "\u00C0\u00C8\u00C9\u00CC\u00CD\u00CE\u00D2\u00D3\u00D9\u00DA\u00E0\u00E8\u00E9\u00EC\u00ED\u00EE\u00F2\u00F3\u00F9\u00FA" +
            "\u00A9\u00AB\u00B0\u00B1\u00B7\u00BB\u00D7\u00F7\u2013\u2014\u2018\u2019\u201C\u201D\u2022\u2026\u20AC\u2212";

        internal const string LogPrefix = "[Monolith] ";
        private const int Stopped = -1;

        private const string RebuildWarning =
            "MonolithScene viene rifatta da zero partendo da SampleScene, insieme a tavolozza, materiali, prefab, caratteri e profili di resa.\n\n" +
            "Le modifiche fatte a mano su questi file si perdono. Per renderle stabili, cambia i numeri in MonolithLook.cs.";

        private const double ImportTimeout = 300.0;

        [MenuItem(BuildMenu, false, 10)]
        private static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Ricostruisci scena Monolith", RebuildWarning, "Ricostruisci", "Annulla"))
                return;

            // The build opens other scenes: work that is not saved must not be lost.
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Begin(null);
        }

        [MenuItem(BuildMenu, true)]
        private static bool CanBuildFromMenu() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        /// <summary>For -executeMethod. It closes the Editor when everything is done.</summary>
        public static void BuildFromCommandLine()
        {
            if (!HasTextResources() && Environment.GetCommandLineArgs().Contains("-quit"))
            {
                // Unity would close before the resources arrive, with exit code 0 and nothing built.
                Debug.LogError(LogPrefix + "togli -quit dalla riga di comando: la costruzione chiude Unity da sola quando ha finito.");
                EditorApplication.Exit(2);
                return;
            }

            Begin(problems => EditorApplication.Exit(problems == 0 ? 0 : problems > 0 ? 1 : 2));
        }

        /// <summary>Imports the TextMesh Pro resources when they are missing, then builds. The number of problems goes to "whenDone", -1 = stopped.</summary>
        private static void Begin(Action<int> whenDone)
        {
            if (HasTextResources())
            {
                Build(whenDone);
                return;
            }

            Debug.Log(LogPrefix + "importo le risorse di TextMesh Pro (TMP Essential Resources), poi comincio.");

            double limit = EditorApplication.timeSinceStartup + ImportTimeout;
            string failure = null;

            void ImportFailed(string package, string error) => failure = error;

            void Continue()
            {
                bool isReady = !EditorApplication.isUpdating && !EditorApplication.isCompiling && HasTextResources();

                if (!isReady && failure == null && EditorApplication.timeSinceStartup < limit)
                    return;

                EditorApplication.update -= Continue;
                AssetDatabase.importPackageFailed -= ImportFailed;

                if (isReady)
                {
                    Build(whenDone);
                    return;
                }

                Debug.LogError(LogPrefix + "le risorse di TextMesh Pro non sono arrivate (" + (failure ?? "tempo scaduto") +
                               "). Importale con Window > TextMeshPro > Import TMP Essential Resources e riprova.");
                whenDone?.Invoke(Stopped);
            }

            AssetDatabase.importPackageFailed += ImportFailed;
            EditorApplication.update += Continue;

            // Not interactive, and not immediate: the files arrive during one of the next updates.
            TMP_PackageResourceImporter.ImportResources(true, false, false);
        }

        // TMP_Settings.instance is not used on purpose: when the asset is missing it opens the window of the importer.
        private static bool HasTextResources() => AssetDatabase.FindAssets("t:" + nameof(TMP_Settings), new[] { "Assets" }).Length > 0;

        private static void Build(Action<int> whenDone)
        {
            int problems;

            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Esci dalla modalità Play prima di ricostruire la scena.");

                // An empty scene to work in: prefabs are prepared here, and no open scene holds the files that are about to change.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                Step("1/9 cartelle", CreateFolders);
                Step("2/9 font", BuildFonts);
                Step("3/9 palette", BuildPalette);
                Step("4/9 materiali", BuildMaterials);
                Step("5/9 prefab e liste", BuildPrefabs);
                BuildSceneOrPutBack();

                Debug.Log(LogPrefix + "9/9 controllo");
                problems = MonolithSceneCheck.Run(true);
            }
            catch (Exception exception)
            {
                Debug.LogError(LogPrefix + "costruzione interrotta: " + exception.Message);
                Debug.LogException(exception);
                problems = Stopped;
            }

            if (problems == 0)
                Debug.Log(LogPrefix + "scena pronta: " + ScenePath);

            whenDone?.Invoke(problems);
        }

        /// <summary>The scene starts as a plain copy of SampleScene: a build that stops halfway must not cost the scene that worked.</summary>
        private static void BuildSceneOrPutBack()
        {
            byte[] oldScene = File.Exists(ScenePath) ? File.ReadAllBytes(ScenePath) : null;

            try
            {
                Step("6/9 scena", BuildScene);
                Step("7/9 HUD", BuildHud);
                Step("8/9 schermate", BuildScreens);
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                if (oldScene != null)
                {
                    File.WriteAllBytes(ScenePath, oldScene);
                    AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
                }
                else
                {
                    AssetDatabase.DeleteAsset(ScenePath);
                }

                throw;
            }
        }

        private static void Step(string name, Action work)
        {
            Stopwatch watch = Stopwatch.StartNew();
            work();
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + name + ": fatto in " + (watch.ElapsedMilliseconds / 1000f).ToString("0.0") + " s");
        }

        // 1. Folders

        private static void CreateFolders()
        {
            foreach (string folder in new[] { MaterialsFolder, PalettesFolder, FontsFolder, TexturesFolder, SettingsFolder, PrefabsFolder, ListsFolder })
                EnsureFolder(folder.TrimEnd('/'));
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');

            if (string.IsNullOrEmpty(parent))
                throw new DirectoryNotFoundException("Non trovo la cartella \"" + folder + "\".");

            EnsureFolder(parent);

            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(folder))))
                throw new IOException("Non riesco a creare la cartella \"" + folder + "\".");
        }

        // 2. Fonts

        /// <summary>
        /// Browsers blend text in sRGB, this project blends it in linear light, where dark letters on a light picture look thinner: about an
        /// eighth of a pixel on every edge. The small sizes get it back by growing the letters a little ("face dilate" of the material).
        /// </summary>
        private static void BuildFonts()
        {
            BuildFont(LightFont, 0.025f);
            BuildFont(RegularFont, 0.11f);
            BuildFont(MediumFont, 0.15f);
        }

        internal static string FontPath(string name) => FontsFolder + name + " SDF.asset";

        private static void BuildFont(string name, float growth)
        {
            var source = Load<Font>(FontsFolder + name + ".ttf");
            string path = FontPath(name);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);

            // Glyphs are drawn again only when something is missing: references to the atlas and to the material stay good.
            if (font == null || !IsComplete(font))
                font = GenerateFont(source, font, path);

            font.material.SetFloat(ShaderUtilities.ID_FaceDilate, growth);

            // TextMesh Pro writes these ratios by itself when a text is drawn: saved now, the file does not change later.
            ShaderUtilities.UpdateShaderRatios(font.material);
            EditorUtility.SetDirty(font.material);
            EditorUtility.SetDirty(font);
        }

        private static bool IsComplete(TMP_FontAsset font)
        {
            return font.atlasPopulationMode == AtlasPopulationMode.Static && font.atlasTexture != null && font.material != null &&
                   font.material.GetTexture(ShaderUtilities.ID_MainTex) == font.atlasTexture &&
                   font.atlasWidth == AtlasSize && font.atlasHeight == AtlasSize && font.atlasPadding == FontPadding &&
                   Mathf.Approximately(font.faceInfo.pointSize, FontSize) && FindUndrawable(font, Characters).Length == 0;
        }

        private static TMP_FontAsset GenerateFont(Font source, TMP_FontAsset old, string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, FontSize, FontPadding, GlyphRenderMode.SDFAA, AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, false);

            if (font == null)
                throw new InvalidOperationException("TextMesh Pro non riesce a leggere \"" + AssetDatabase.GetAssetPath(source) + "\".");

            // The last argument also reads the kerning of these characters.
            font.TryAddCharacters(Characters, out string missing, true);
            string undrawable = FindUndrawable(font, Characters);

            if (undrawable.Length > 0)
                throw new InvalidOperationException("Il font " + name + " non ha tutti i caratteri: mancano \"" + undrawable + "\" (dichiarati mancanti: \"" + missing + "\").");

            // From here on nothing is added while the game runs, and the build does not carry the .ttf file.
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            font.name = name;
            font.creationSettings = DescribeFont(source);
            font.atlasTexture.name = name + " Atlas";
            font.material.name = name + " Material";

            if (old == null)
            {
                AssetDatabase.CreateAsset(font, path);
                AddFontParts(font, font);
                return font;
            }

            // Same file and same main object: whoever points to this font keeps pointing to it.
            foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (part == null || part == old)
                    continue;

                AssetDatabase.RemoveObjectFromAsset(part);
                Object.DestroyImmediate(part, true);
            }

            EditorUtility.CopySerialized(font, old);
            AddFontParts(font, old);
            old.ReadFontAssetDefinition();

            // A font asset takes its atlas and its material with it when it is destroyed. These two now belong to the asset on disk.
            font.atlasTextures = null;
            font.material = null;
            Object.DestroyImmediate(font);
            return old;
        }

        private static void AddFontParts(TMP_FontAsset parts, TMP_FontAsset asset)
        {
            AssetDatabase.AddObjectToAsset(parts.atlasTexture, asset);
            AssetDatabase.AddObjectToAsset(parts.material, asset);
            EditorUtility.SetDirty(asset);
        }

        /// <summary>What the Font Asset Creator shows when someone opens this font again.</summary>
        private static FontAssetCreationSettings DescribeFont(Font source)
        {
            string path = AssetDatabase.GetAssetPath(source);

            return new FontAssetCreationSettings
            {
                sourceFontFileName = Path.GetFileName(path),
                sourceFontFileGUID = AssetDatabase.AssetPathToGUID(path),
                pointSizeSamplingMode = 1,
                pointSize = FontSize,
                padding = FontPadding,
                atlasWidth = AtlasSize,
                atlasHeight = AtlasSize,
                characterSetSelectionMode = 7,
                characterSequence = Characters,
                renderMode = (int)GlyphRenderMode.SDFAA,
                includeFontFeatures = true
            };
        }

        /// <summary>The characters of "text" that this font cannot draw by itself, without the help of a fallback font.</summary>
        internal static string FindUndrawable(TMP_FontAsset font, string text)
        {
            var missing = new List<char>();

            foreach (char letter in text)
            {
                if (!CanDraw(font, letter) && !missing.Contains(letter))
                    missing.Add(letter);
            }

            return new string(missing.ToArray());
        }

        private static bool CanDraw(TMP_FontAsset font, char letter)
        {
            // The table also remembers characters borrowed from other fonts: those do not count.
            if (!font.characterLookupTable.TryGetValue(letter, out TMP_Character character) || character?.glyph == null || character.textAsset != font)
                return false;

            if (char.IsWhiteSpace(letter))
                return true;

            GlyphRect rect = character.glyph.glyphRect;
            Texture2D atlas = font.atlasTexture;

            if (atlas == null || rect.width <= 0 || rect.height <= 0 || rect.x + rect.width > atlas.width || rect.y + rect.height > atlas.height)
                return false;

            // In a distance field the inside of a letter is above one half. One byte for each pixel.
            if (!atlas.isReadable || atlas.format != TextureFormat.Alpha8)
                return true;

            var pixels = atlas.GetPixelData<byte>(0);

            for (int y = rect.y; y < rect.y + rect.height; y++)
            {
                for (int x = rect.x; x < rect.x + rect.width; x++)
                {
                    if (pixels[y * atlas.width + x] > 128)
                        return true;
                }
            }

            return false;
        }

        // 3. Palette

        private static void BuildPalette()
        {
            MonolithPalette palette = LoadOrCreate<MonolithPalette>(PalettePath);
            MonolithLook.FillPalette(palette);
            EditorUtility.SetDirty(palette);
        }

        // 4. Materials

        internal static string MaterialPath(string name) => MaterialsFolder + name + ".mat";

        internal static string EnamelPath(int index) => MaterialPath("Block_" + MonolithLook.Enamels[index].Name);

        /// <summary>
        /// All colours are set as they are written in MonolithLook, in sRGB: Unity converts material colours to linear when it sends them to
        /// the GPU. "_Glyph" is a plain number. The other shaders have no properties: their look comes from the vertices and from the director.
        /// </summary>
        private static void BuildMaterials()
        {
            foreach (string name in new[] { "Stone", "Water", "Backdrop", "Mark", "Chip" })
                SaveMaterial(name, name);

            // The particles are drawn with procedural instancing: without this flag a build could throw that version of the shader away.
            Load<Material>(MaterialPath("Chip")).enableInstancing = true;

            for (int i = 0; i < MonolithLook.Enamels.Length; i++)
            {
                MonolithLook.Enamel enamel = MonolithLook.Enamels[i];
                Material material = SaveMaterial(Path.GetFileNameWithoutExtension(EnamelPath(i)), "Block");
                SetColour(material, "_BaseColor", enamel.Colour);
                SetColour(material, "_StoneColor", MonolithLook.BlockStone);
                NeedProperty(material, "_Glyph");
                material.SetFloat("_Glyph", enamel.Glyph);
                EditorUtility.SetDirty(material);
            }
        }

        private static Material SaveMaterial(string name, string shaderName)
        {
            var shader = Load<Shader>(ShadersFolder + "Monolith " + shaderName + ".shader");

            if (ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Lo shader \"" + shader.name + "\" ha errori: guarda la Console.");

            string path = MaterialPath(name);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetColour(Material material, string property, Color colour)
        {
            NeedProperty(material, property);
            material.SetColor(property, colour);
        }

        private static void NeedProperty(Material material, string property)
        {
            if (!material.HasProperty(property))
                throw new InvalidOperationException("Lo shader \"" + material.shader.name + "\" non ha più la proprietà " + property + ".");
        }

        // 5. Prefabs and lists

        /// <summary>
        /// Variants of the prefabs that the game already has: rigidbody, colliders and scripts stay those of the originals. Only the visual child
        /// changes. Blob and bullet read the same list, so they carry the very same material instances: two blocks have the same colour when
        /// their sharedMaterial is the same object.
        /// </summary>
        private static void BuildPrefabs()
        {
            var first = Load<Material>(EnamelPath(0));

            ColoredMaterialListSO colours = LoadOrCreate<ColoredMaterialListSO>(ColourListPath);
            colours.coloredMaterialList = Enumerable.Range(0, MonolithLook.ColoursInPlay).Select(i => Load<Material>(EnamelPath(i))).ToList();
            EditorUtility.SetDirty(colours);

            SaveVariant(OldBlobPath, BlobPath, root =>
            {
                Dress<BlockView>(root, "BlobVisual", "Block", first);
                Assign(NeedComponent<ColoredBlob>(root), "coloredMaterialListSO", colours);
            });

            var blob = NeedComponent<ColoredBlob>(Load<GameObject>(BlobPath));

            SaveVariant(OldBulletPath, BulletPath, root =>
            {
                Dress<SphereView>(root, "BulletVisual", "Sphere", first);
                var bullet = NeedComponent<ColoredBullet>(root);
                Assign(bullet, "coloredMaterialListSO", colours);
                Assign(bullet, "coloredBlobPrefab", blob);
            });

            BlobListSO blobs = LoadOrCreate<BlobListSO>(BlobListPath);
            blobs.blobList = new List<BaseBlob> { blob };
            EditorUtility.SetDirty(blobs);

            BulletListSO bullets = LoadOrCreate<BulletListSO>(BulletListPath);
            bullets.bulletList = new List<BaseBullet> { NeedComponent<ColoredBullet>(Load<GameObject>(BulletPath)) };
            EditorUtility.SetDirty(bullets);
        }

        private static void SaveVariant(string originalPath, string path, Action<GameObject> change)
        {
            var original = Load<GameObject>(originalPath);
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            // A variant that exists is opened and changed in place, so its objects keep their identity inside the file.
            bool isInPlace = saved != null && PrefabUtility.GetPrefabAssetType(saved) == PrefabAssetType.Variant &&
                             PrefabUtility.GetCorrespondingObjectFromSource(saved) == original;

            GameObject root = isInPlace ? PrefabUtility.LoadPrefabContents(path) : (GameObject)PrefabUtility.InstantiatePrefab(original);

            try
            {
                root.name = Path.GetFileNameWithoutExtension(path);
                PrefabUtility.RecordPrefabInstancePropertyModifications(root);
                change(root);
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool isSaved);

                if (!isSaved)
                    throw new IOException("Non riesco a salvare il prefab \"" + path + "\".");
            }
            finally
            {
                if (isInPlace)
                    PrefabUtility.UnloadPrefabContents(root);
                else
                    Object.DestroyImmediate(root);
            }
        }

        /// <summary>New mesh, material and view on the visual child. The child is not moved: the old mesh was a cube of one unit too.</summary>
        private static void Dress<TView>(GameObject root, string childName, string model, Material material) where TView : MonoBehaviour
        {
            Transform child = root.transform.Find(childName);

            if (child == null)
                throw new InvalidOperationException("Il prefab \"" + root.name + "\" non ha più il figlio \"" + childName + "\".");

            var filter = NeedComponent<MeshFilter>(child.gameObject);
            filter.sharedMesh = LoadModel(model);
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);

            var meshRenderer = NeedComponent<MeshRenderer>(child.gameObject);
            DressRenderer(meshRenderer, material, ShadowCastingMode.On);
            PrefabUtility.RecordPrefabInstancePropertyModifications(meshRenderer);

            if (!child.TryGetComponent(out TView _))
                child.gameObject.AddComponent<TView>();
        }

        /// <summary>Probes and motion vectors are never read by the shaders of this scene: asking for them would only cost time.</summary>
        private static void DressRenderer(Renderer target, Material material, ShadowCastingMode shadows)
        {
            target.sharedMaterials = new[] { material };
            target.shadowCastingMode = shadows;
            target.receiveShadows = shadows != ShadowCastingMode.Off;
            target.lightProbeUsage = LightProbeUsage.Off;
            target.reflectionProbeUsage = ReflectionProbeUsage.Off;
            target.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        }

        // Tools

        internal static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);

            if (asset == null)
                throw new FileNotFoundException("Manca \"" + path + "\" (" + typeof(T).Name + "), oppure Unity non è riuscito a importarlo.");

            return asset;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);

            if (asset != null)
                return asset;

            asset = ScriptableObject.CreateInstance<T>();
            asset.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>The mesh of a model, with a check of the vertex data: without it the shaders would draw nonsense and give no error.</summary>
        internal static Mesh LoadModel(string name)
        {
            string path = MonolithModelPostprocessor.ModelsFolder + name + ".fbx";
            var mesh = Load<Mesh>(path);

            foreach (VertexAttribute attribute in new[] { VertexAttribute.Normal, VertexAttribute.Color, VertexAttribute.TexCoord0, VertexAttribute.TexCoord1 })
            {
                if (!mesh.HasVertexAttribute(attribute))
                    throw new InvalidOperationException("Il modello \"" + path + "\" ha perso " + attribute + " durante l'importazione: reimportalo (tasto destro, Reimport).");
            }

            return mesh;
        }

        private static T NeedComponent<T>(GameObject target) where T : Component
        {
            if (!target.TryGetComponent(out T component))
                throw new InvalidOperationException("\"" + target.name + "\" non ha il componente " + typeof(T).Name + ".");

            return component;
        }

        /// <summary>Fills a serialized reference. A wrong type or a field that changed its name is an error here, and not a surprise in the game.</summary>
        private static void Assign(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            SetReference(serialized, property, value);
            Apply(serialized);
        }

        private static void Assign(Object target, string property, IReadOnlyList<Object> values)
        {
            var serialized = new SerializedObject(target);
            NeedField(serialized, property).arraySize = values.Count;

            for (int i = 0; i < values.Count; i++)
                SetReference(serialized, property + ".Array.data[" + i + "]", values[i]);

            Apply(serialized);
        }

        private static void Assign(Object target, string property, float value)
        {
            var serialized = new SerializedObject(target);
            NeedField(serialized, property).floatValue = value;
            Apply(serialized);
        }

        /// <summary>A variant only keeps the changes that are recorded on its instance. For any other object the second call does nothing.</summary>
        private static void Apply(SerializedObject serialized)
        {
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(serialized.targetObject);
        }

        private static void SetReference(SerializedObject serialized, string property, Object value)
        {
            string owner = serialized.targetObject.GetType().Name;

            if (value == null)
                throw new ArgumentNullException(property, "Niente da assegnare a " + owner + "." + property + ".");

            SerializedProperty field = NeedField(serialized, property);
            field.objectReferenceValue = value;

            if (field.objectReferenceValue != value)
                throw new InvalidOperationException(owner + "." + property + " non accetta un " + value.GetType().Name + ".");
        }

        private static SerializedProperty NeedField(SerializedObject serialized, string property)
        {
            SerializedProperty field = serialized.FindProperty(property);

            if (field == null)
                throw new MissingFieldException(serialized.targetObject.GetType().Name, property);

            return field;
        }
    }
}
