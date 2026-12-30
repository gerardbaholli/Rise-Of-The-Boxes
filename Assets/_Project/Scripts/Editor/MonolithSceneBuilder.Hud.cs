using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// The interface that MonolithHud drives. All the numbers below are pixels of the 1920x1080 picture of the approved prototype, measured
    /// from its top left corner; texts are placed by their baseline. The canvas follows the height of the screen, as the orthographic
    /// camera does, and every group hangs from its own corner: on wider or narrower screens the groups keep their size and their margins.
    /// Nothing here can be clicked, so there is no GraphicRaycaster and no EventSystem.
    /// </summary>
    public static partial class MonolithSceneBuilder
    {
        internal const string HudPath = InterfaceRoot + "/Hud";
        internal const int Rows = 13;

        private const int IconSize = 256;
        private const int MistSize = 128;
        private const float PixelsPerUnit = 100f;

        // Rows that MonolithHud paints as attention and critical have longer signs, also when they are empty.
        private const int LongTicksFrom = 10;

        // The same opacity that MonolithHud gives to the empty rows of the scale.
        private const float FaintOpacity = 0.45f;

        // How MonolithHud writes numbers: every digit as wide as the tabular figures of the font. Only for the preview in the Editor.
        private const string ScoreDigits = "<mspace=0.568em duospace=1>";
        private const string TextDigits = "<mspace=0.58em duospace=1>";

        private static readonly string[] SymbolNames = { "Cerchio", "Triangolo", "Rombo", "Croce", "Stella", "Esagono" };

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        private static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);

        /// <summary>A rectangle of the 1920x1080 picture, from its top left corner, y pointing down.</summary>
        private readonly struct Area
        {
            public readonly float X;
            public readonly float Y;
            public readonly float Width;
            public readonly float Height;

            public Area(float x, float y, float width, float height)
            {
                X = x;
                Y = y;
                Width = width;
                Height = height;
            }

            /// <summary>A point of the rectangle, in the way anchors and pivots say it: (0, 0) is the bottom left corner.</summary>
            public Vector2 At(Vector2 fraction) => new Vector2(X + fraction.x * Width, Y + (1f - fraction.y) * Height);
        }

        /// <summary>A rectangle of the interface with its place on the picture: children are placed with the same coordinates.</summary>
        private readonly struct Panel
        {
            public readonly RectTransform Rect;
            public readonly Area Area;
            public readonly Vector2 Corner;

            public Panel(RectTransform rect, Area area, Vector2 corner)
            {
                Rect = rect;
                Area = area;
                Corner = corner;
            }
        }

        // 7. HUD

        private static void BuildHud()
        {
            BuildPictures();

            Scene scene = SceneManager.GetActiveScene();

            if (scene.path != ScenePath)
                throw new InvalidOperationException("La scena aperta è \"" + scene.path + "\", non \"" + ScenePath + "\".");

            Transform root = NewObject(InterfaceRoot, null).transform;
            Panel screen = NewCanvas("Hud", root);

            // From here on the order is the order of drawing: the mist lies under everything.
            UnityEngine.UI.Image leftMist = NewMist("MistLeft", screen, "Hud_FoschiaSinistra", BottomLeft, new Vector2(0.406f, 0.648f));
            UnityEngine.UI.Image rightMist = NewMist("MistRight", screen, "Hud_FoschiaDestra", BottomRight, new Vector2(0.36f, 0.62f));

            var hud = screen.Rect.gameObject.AddComponent<MonolithHud>();
            Assign(hud, "whole", NeedComponent<CanvasGroup>(screen.Rect.gameObject));
            Assign(hud, "mist", new Object[] { leftMist, rightMist });
            Assign(hud, "regularFont", Load<TMP_FontAsset>(FontPath(RegularFont)));
            Assign(hud, "mediumFont", Load<TMP_FontAsset>(FontPath(MediumFont)));
            Assign(hud, "glyphs", SymbolNames.Select(symbol => LoadPicture("Hud_" + symbol)).ToArray<Object>());

            BuildScore(hud, screen);
            BuildBalls(hud, screen);
            BuildHeightScale(hud, screen);
            BuildHints(hud, screen);

            int layer = LayerMask.NameToLayer("UI");

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;

            SaveScene(scene);
        }

        private static Panel NewCanvas(string name, Transform parent)
        {
            var holder = new GameObject(name, typeof(RectTransform));
            holder.transform.SetParent(parent, false);

            var canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            // TextMesh Pro needs these. The colours stay in sRGB down to the shaders: converted to 8 bit linear before, dark inks would shift.
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            canvas.vertexColorAlwaysGammaSpace = true;

            var scaler = holder.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = PixelsPerUnit;

            SetGroup(holder.AddComponent<CanvasGroup>(), 1f);
            return new Panel((RectTransform)holder.transform, new Area(0f, 0f, 1920f, 1080f), Middle);
        }

        /// <summary>Score, best score and the points just gained. The groups fade as one, each with its own CanvasGroup.</summary>
        private static void BuildScore(MonolithHud hud, Panel screen)
        {
            Panel group = NewGroup("Score", screen, new Area(60f, 44f, 420f, 168f), TopLeft, 1f);
            const float width = 420f;

            TextMeshProUGUI score = NewLabel("ScoreLabel", group, HorizontalAlignmentOptions.Left, 60f, 108f, width, 76f, LightFont, ScoreDigits + "0");
            score.characterSpacing = -1f;

            Assign(hud, "scoreGroup", NeedComponent<CanvasGroup>(group.Rect.gameObject));
            Assign(hud, "scoreLabel", score);
            Assign(hud, "bestLabel", NewLabel("BestLabel", group, HorizontalAlignmentOptions.Left, 60f, 146f, width, 22f, RegularFont, "Record " + TextDigits + "0"));
            Assign(hud, "gainLabel", NewLabel("GainLabel", group, HorizontalAlignmentOptions.Left, 60f, 189.69f, width, 26f, RegularFont, string.Empty));
        }

        /// <summary>The ball in play and the next one, flat, with their symbols.</summary>
        private static void BuildBalls(MonolithHud hud, Panel screen)
        {
            Panel group = NewGroup("Balls", screen, new Area(60f, 913.7f, 178f, 124f), BottomLeft, 1f);

            NewBallIcon(hud, "currentBall", "CurrentBall", group, new Area(60f, 913.7f, 84f, 84f), 0);
            NewBallIcon(hud, "nextBall", "NextBall", group, new Area(170f, 943.7f, 54f, 54f), 2);
            NewLabel("CurrentLabel", group, HorizontalAlignmentOptions.Left, 60f, 1021.7f, 84f, 18f, RegularFont, "Sfera");
            NewLabel("NextLabel", group, HorizontalAlignmentOptions.Left, 170f, 1021.7f, 68f, 18f, RegularFont, "Prossima");
            Assign(hud, "ballsGroup", NeedComponent<CanvasGroup>(group.Rect.gameObject));
        }

        /// <summary>Disc and symbol are two pictures of the same square. MonolithHud moves and scales the root around its middle.</summary>
        private static void NewBallIcon(MonolithHud hud, string field, string name, Panel parent, Area area, int enamel)
        {
            Panel root = NewGroup(name, parent, area, parent.Corner, 1f, Middle);
            UnityEngine.UI.Image disc = NewImage("Disc", root, area, Middle, LoadPicture("Hud_Disco"), MonolithLook.Enamels[enamel].Colour);
            UnityEngine.UI.Image glyph = NewImage("Glyph", root, area, Middle, LoadPicture("Hud_" + SymbolNames[enamel]), MonolithLook.Ink);

            Assign(hud, field + ".root", root.Rect);
            Assign(hud, field + ".group", NeedComponent<CanvasGroup>(root.Rect.gameObject));
            Assign(hud, field + ".disc", disc);
            Assign(hud, field + ".glyph", glyph);
        }

        /// <summary>
        /// One sign for each row, the lowest first, then the bar of the next row and the two lines of text. Signs and bar grow towards the left:
        /// their right edge is their pivot, on the margin of the screen.
        /// </summary>
        private static void BuildHeightScale(MonolithHud hud, Panel screen)
        {
            const float right = 1860f;
            const float baseline = 985.11f;
            Panel scale = NewPanel("HeightScale", screen, new Area(1740f, 802f, 120f, 236f), BottomRight);
            var ticks = new Object[Rows];

            for (int i = 0; i < Rows; i++)
            {
                float width = i + 1 < LongTicksFrom ? 26f : 34f;
                var area = new Area(right - width, 922f - 10f * i, width, 3f);
                ticks[i] = NewImage("Row" + (i + 1).ToString("00"), scale, area, new Vector2(1f, 0.5f), null, Faint(MonolithLook.Ink));
            }

            Assign(hud, "ticks", ticks);
            Assign(hud, "heightLabel", NewLabel("HeightLabel", scale, HorizontalAlignmentOptions.Right, 1816.33f, baseline, 60f, 30f, RegularFont, TextDigits + "0"));
            Assign(hud, "heightTotalLabel", NewLabel("HeightTotalLabel", scale, HorizontalAlignmentOptions.Right, right, baseline, 60f, 18f, RegularFont, "di " + Rows));

            Panel row = NewGroup("NextRow", scale, new Area(1740f, 938f, 120f, 100f), BottomRight, 1f);
            var bar = new Area(right - 44f, 938f, 44f, 3f);
            var barPivot = new Vector2(1f, 0.5f);
            NewImage("Track", row, bar, barPivot, null, Faint(MonolithLook.Ink));

            const float line = 1019.61f;
            Assign(hud, "nextRowFill", NewImage("Fill", row, bar, barPivot, null, MonolithLook.Ink).rectTransform);
            NewLabel("RowText", row, HorizontalAlignmentOptions.Right, 1826.34f, line, 86f, 18f, RegularFont, "Nuova riga");
            Assign(hud, "rowLabel", NewLabel("RowLabel", row, HorizontalAlignmentOptions.Right, 1852.73f, line, 26f, 24f, RegularFont, TextDigits + "6"));
            NewLabel("RowUnit", row, HorizontalAlignmentOptions.Left, 1852.73f, line, 8f, 18f, RegularFont, "s");
            Assign(hud, "rowGroup", NeedComponent<CanvasGroup>(row.Rect.gameObject));
        }

        /// <summary>The keys of the first launches, and what to press when the game is over: the two take turns in the same place.</summary>
        private static void BuildHints(MonolithHud hud, Panel screen)
        {
            const float top = 850f;
            const float baseline = 873.5f;

            Panel play = NewGroup("PlayHint", screen, new Area(60f, top, 310f, 34f), BottomLeft, 1f);
            NewKey("KeyA", play, new Area(60f, top, 34f, 34f), "A");
            NewKey("KeyD", play, new Area(103f, top, 34f, 34f), "D");
            NewLabel("TurnLabel", play, HorizontalAlignmentOptions.Left, 146f, baseline, 34f, 20f, RegularFont, "gira");
            NewKey("KeySpace", play, new Area(200.09f, top, 80.8f, 34f), "Spazio");
            NewLabel("LaunchLabel", play, HorizontalAlignmentOptions.Left, 289.89f, baseline, 80f, 20f, RegularFont, "accelera");
            Assign(hud, "playHint", NeedComponent<CanvasGroup>(play.Rect.gameObject));

            // The prototype has a whole page here, with the final score and two buttons. This is its title and the key that works today.
            Panel restart = NewGroup("RestartHint", screen, new Area(60f, 784f, 420f, 100f), BottomLeft, 0f);
            NewLabel("OverTitle", restart, HorizontalAlignmentOptions.Left, 60f, 824f, 420f, 46f, TitleFont, "La torre è colma");
            NewKey("KeyR", restart, new Area(60f, top, 34f, 34f), "R");
            NewLabel("RestartLabel", restart, HorizontalAlignmentOptions.Left, 103f, baseline, 110f, 20f, RegularFont, "ricomincia");
            Assign(hud, "restartHint", NeedComponent<CanvasGroup>(restart.Rect.gameObject));
        }

        private static void NewKey(string name, Panel parent, Area area, string letter)
        {
            UnityEngine.UI.Image frame = NewImage(name, parent, area, parent.Corner, LoadPicture("Hud_Tasto"), MonolithLook.Ink);
            frame.type = UnityEngine.UI.Image.Type.Sliced;
            frame.fillCenter = false;

            // Centred by its own line height, the text of 17 pixels has its baseline 22.9 pixels under the top of the key.
            var key = new Panel(frame.rectTransform, area, Middle);
            NewLabel("Letter", key, HorizontalAlignmentOptions.Center, area.X + area.Width * 0.5f, area.Y + 22.9f, area.Width, 17f, MediumFont, letter);
        }

        private static Color Faint(Color colour)
        {
            colour.a = FaintOpacity;
            return colour;
        }

        // Pieces of the interface

        private static RectTransform NewRect(string name, Panel parent, Area area, Vector2 pivot)
        {
            var holder = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)holder.transform;
            rect.SetParent(parent.Rect, false);

            // Anchors and pivot first: position and size are measured from them.
            rect.anchorMin = parent.Corner;
            rect.anchorMax = parent.Corner;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(area.Width, area.Height);

            Vector2 offset = area.At(pivot) - parent.Area.At(parent.Corner);
            rect.anchoredPosition = new Vector2(offset.x, -offset.y);
            return rect;
        }

        /// <summary>A panel that hangs from a corner of the screen, or of its parent. Its children hang from the same corner.</summary>
        private static Panel NewPanel(string name, Panel parent, Area area, Vector2 corner)
        {
            RectTransform rect = NewRect(name, new Panel(parent.Rect, parent.Area, corner), area, corner);
            return new Panel(rect, area, corner);
        }

        private static Panel NewGroup(string name, Panel parent, Area area, Vector2 corner, float opacity, Vector2? pivot = null)
        {
            RectTransform rect = NewRect(name, new Panel(parent.Rect, parent.Area, corner), area, pivot ?? corner);
            SetGroup(rect.gameObject.AddComponent<CanvasGroup>(), opacity);
            return new Panel(rect, area, pivot ?? corner);
        }

        private static void SetGroup(CanvasGroup group, float opacity)
        {
            group.alpha = opacity;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private static UnityEngine.UI.Image NewImage(string name, Panel parent, Area area, Vector2 pivot, Sprite sprite, Color colour)
        {
            return SetImage(NewRect(name, parent, area, pivot).gameObject.AddComponent<UnityEngine.UI.Image>(), sprite, colour);
        }

        private static UnityEngine.UI.Image SetImage(UnityEngine.UI.Image image, Sprite sprite, Color colour)
        {
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            image.maskable = false;
            return image;
        }

        /// <summary>The mist takes a part of the screen, and not a number of pixels: it follows the shape of the screen, as in the prototype.</summary>
        private static UnityEngine.UI.Image NewMist(string name, Panel screen, string picture, Vector2 corner, Vector2 share)
        {
            var holder = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)holder.transform;
            rect.SetParent(screen.Rect, false);
            rect.pivot = corner;
            rect.anchorMin = new Vector2(corner.x * (1f - share.x), 0f);
            rect.anchorMax = new Vector2(corner.x + (1f - corner.x) * share.x, share.y);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return SetImage(holder.AddComponent<UnityEngine.UI.Image>(), LoadPicture(picture), Load<MonolithPalette>(PalettePath).mistColour);
        }

        /// <summary>"edge" is where the text starts, ends or has its middle, depending on the side. TextMesh Pro puts the baseline in the middle of the rectangle.</summary>
        private static TextMeshProUGUI NewLabel(string name, Panel parent, HorizontalAlignmentOptions side, float edge, float baseline, float width, float size, string font, string text)
        {
            float pivot = side == HorizontalAlignmentOptions.Left ? 0f : side == HorizontalAlignmentOptions.Right ? 1f : 0.5f;
            float height = Mathf.Ceil(size * 1.4f);
            var area = new Area(edge - width * pivot, baseline - height * 0.5f, width, height);

            // The font comes while the object is switched off: a text that wakes up without one takes the default font of TextMesh Pro, and that
            // asset is dynamic, so two characters would be drawn into it. The other defaults are read when it wakes up: its own values follow.
            GameObject holder = NewRect(name, parent, area, new Vector2(pivot, 0.5f)).gameObject;
            holder.SetActive(false);
            var label = holder.AddComponent<TextMeshProUGUI>();
            label.font = Load<TMP_FontAsset>(FontPath(font));
            holder.SetActive(true);
            label.fontSize = size;
            label.enableAutoSizing = false;
            label.fontStyle = FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.horizontalAlignment = side;
            label.verticalAlignment = VerticalAlignmentOptions.Baseline;
            label.margin = Vector4.zero;
            label.richText = true;
            label.color = MonolithLook.Ink;
            label.raycastTarget = false;
            label.maskable = false;
            label.text = text;
            return label;
        }

        // Pictures

        private static string PicturePath(string name) => TexturesFolder + name + ".png";

        private static Sprite LoadPicture(string name) => Load<Sprite>(PicturePath(name));

        private static void BuildPictures()
        {
            SavePicture("Hud_Disco", MonolithDrawing.Disc(IconSize), true, PixelsPerUnit, 0f);

            for (int i = 0; i < SymbolNames.Length; i++)
                SavePicture("Hud_" + SymbolNames[i], MonolithDrawing.Glyph(i + 1, IconSize), true, PixelsPerUnit, 0f);

            SavePicture("Hud_Tasto", MonolithDrawing.KeyFrame(), true, PixelsPerUnit * MonolithDrawing.KeyTexelsPerPixel, MonolithDrawing.KeyBorder);
            SavePicture("Hud_FoschiaSinistra", MonolithDrawing.Mist(MistSize, 0.46f, 0.76f, 0.88f, false), false, PixelsPerUnit, 0f);
            SavePicture("Hud_FoschiaDestra", MonolithDrawing.Mist(MistSize, 0.38f, 0.74f, 0.82f, true), false, PixelsPerUnit, 0f);
        }

        /// <summary>A square white picture with its shape in the alpha channel, imported as a sprite. The file is written only when it changes.</summary>
        private static void SavePicture(string name, Color32[] pixels, bool isDrawnSmaller, float pixelsPerUnit, float border)
        {
            string path = PicturePath(name);
            int size = Mathf.RoundToInt(Mathf.Sqrt(pixels.Length));
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            byte[] file = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(file))
            {
                File.WriteAllBytes(path, file);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new IOException("Unity non ha importato \"" + path + "\" come immagine.");

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteExtrude = 0;
            settings.spriteGenerateFallbackPhysicsOutline = false;
            settings.spritePixelsPerUnit = pixelsPerUnit;
            settings.spriteBorder = Vector4.one * border;
            settings.sRGBTexture = true;
            settings.alphaSource = TextureImporterAlphaSource.FromInput;
            settings.alphaIsTransparency = true;
            settings.readable = false;
            settings.npotScale = TextureImporterNPOTScale.None;
            settings.wrapMode = TextureWrapMode.Clamp;

            // Symbols and keys are drawn larger than they appear, the mist smaller.
            settings.mipmapEnabled = isDrawnSmaller;
            settings.filterMode = isDrawnSmaller ? FilterMode.Trilinear : FilterMode.Bilinear;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
