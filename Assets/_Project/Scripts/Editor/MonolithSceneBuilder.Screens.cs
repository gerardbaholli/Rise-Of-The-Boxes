using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// Pages and sounds. The pages themselves are written by hand, in UI/MonolithScreens.uxml and .uss: here they only get their panel and
    /// their place in the scene. No EventSystem is needed: UI Toolkit reads mouse, keys and gamepad from the Input System by itself.
    /// </summary>
    public static partial class MonolithSceneBuilder
    {
        private const string PagesFolder = "Assets/_Project/UI/";
        private const string SoundsFolder = "Assets/_Project/Audio/";
        private const int ChainSounds = 8;
        private const int MusicNotes = 6;

        // Over the HUD, that is a canvas with order 0.
        private const float PagesOrder = 10f;

        /// <summary>Everything that MonolithScreens and TutorialGuide look for by name.</summary>
        internal static readonly string[] PageElements =
        {
            "screens", "veil", "curtain", "pauseButton", "menuPage", "pausePage", "settingsPage", "overPage", "tutorialPage",
            "menuPlay", "menuSettings", "menuQuit", "menuBest", "pauseResume", "pauseRestart", "pauseSettings", "pauseMenu",
            "musicSetting", "musicVolume", "musicValue", "effectsSetting", "effectsVolume", "effectsValue",
            "qualitySetting", "qualityLow", "qualityMedium", "qualityHigh", "settingsTutorial", "settingsBack",
            "overScore", "overNew", "overBest", "overRestart", "overMenu",
            "lessonSteps", "lesson", "lessonTitle", "lessonText", "lessonDemo", "lessonNext", "lessonNextKey", "lessonSkip", "lessonSkipKey"
        };

        // 8. Pages and sounds

        private static void BuildScreens()
        {
            Scene scene = SceneManager.GetActiveScene();
            Transform root = Need(scene, InterfaceRoot);
            ImportLogo();

            NewPart<UIDocument>("Screens", root, document =>
            {
                document.panelSettings = BuildPanel();
                document.visualTreeAsset = Load<VisualTreeAsset>(PagesFolder + "MonolithScreens.uxml");

                var screens = document.gameObject.AddComponent<MonolithScreens>();
                Assign(screens, "view", NeedVirtualCamera(scene).transform);
                Assign(screens, "colours", Load<ColoredMaterialListSO>(ColourListPath));
                Assign(screens, "glyphs", SymbolNames.Select(symbol => LoadPicture("Hud_" + symbol)).ToArray<Object>());
            });

            NewPart<MonolithSounds>("Sounds", root, sounds =>
            {
                Assign(sounds, "effects", NewSource("Effects", sounds.transform, null));
                Assign(sounds, "wind", NewSource("Wind", sounds.transform, LoadSound("Vento")));
                Assign(sounds, "notes", NewSource("Notes", sounds.transform, null));
                Assign(sounds, "fifths", NewSource("Fifths", sounds.transform, null));

                Assign(sounds, "launch", LoadSound("Lancio"));
                Assign(sounds, "column", LoadSound("Colonna"));
                Assign(sounds, "stack", LoadSound("Cubo"));
                Assign(sounds, "floor", LoadSound("Pavimento"));
                Assign(sounds, "newRow", LoadSound("Riga"));
                Assign(sounds, "danger", LoadSound("Pericolo"));
                Assign(sounds, "over", LoadSound("Fine"));
                Assign(sounds, "command", LoadSound("Tocco"));
                Assign(sounds, "chains", Enumerable.Range(1, ChainSounds).Select(i => LoadSound("Catena_" + i)).ToArray<Object>());
                Assign(sounds, "musicNotes", Enumerable.Range(1, MusicNotes).Select(i => LoadSound("Nota_" + i)).ToArray<Object>());
            });

            SaveScene(scene);
        }

        /// <summary>The text keeps its size on the picture: it grows with the screen, and on narrow ones it follows the width.</summary>
        private static PanelSettings BuildPanel()
        {
            var panel = LoadOrCreate<PanelSettings>(PagesFolder + "MonolithPanel.asset");
            panel.themeStyleSheet = Load<ThemeStyleSheet>(PagesFolder + "MonolithTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1500, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            panel.sortingOrder = PagesOrder;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static AudioSource NewSource(string name, Transform parent, AudioClip loop)
        {
            var source = NewObject(name, parent).AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = loop;
            source.loop = loop != null;
            return source;
        }

        private static AudioClip LoadSound(string name) => Load<AudioClip>(SoundsFolder + name + ".wav");

        /// <summary>Drawn at more than twice its size, so it stays sharp up to 4K.</summary>
        private static void ImportLogo()
        {
            const string path = PagesFolder + "Logo.png";

            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new InvalidOperationException("Manca \"" + path + "\".");

            importer.textureType = TextureImporterType.GUI;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
