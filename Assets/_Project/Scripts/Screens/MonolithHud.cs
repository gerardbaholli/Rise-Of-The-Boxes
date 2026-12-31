using System;
using Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// The text around the tower: score and best, current and next ball, height of the tower, time to the next row. It reads the game and
    /// shows it; where things stand is decided by the style sheets. An element is touched only when its value changes.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class MonolithHud : MonoBehaviour
    {
        private const int Rows = 13;
        private const int AttentionRow = 10;
        private const int CriticalRow = 12;
        private const int LaunchesWithHint = 5;

        private const float EntranceDelay = 0.5f;
        private const float EntranceDuration = 0.6f;
        private const float ExitDuration = 0.25f;
        private const float GainDuration = 1.7f;
        private const float GainRise = 8f;
        private const float SwapDuration = 0.35f;
        private const float HintFade = 0.8f;

        // A part of its own size: how far on the right a new ball comes from.
        private const float SwapDistance = 48f;

        // All the digits have the same width, so the numbers do not shake. It depends on the font.
        private const float ScoreDigit = 0.568f;
        private const float TextDigit = 0.58f;

        private static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");
        private static readonly int GlyphId = Shader.PropertyToID("_Glyph");

        /// <summary>A flat ball: coloured disc and symbol, both read from the material of the real one.</summary>
        private sealed class BallIcon
        {
            public readonly VisualElement Disc;
            public readonly VisualElement Glyph;
            public float Age = SwapDuration;

            public BallIcon(VisualElement disc)
            {
                Disc = disc;
                Glyph = disc.Q(className: "ball__symbol");
                disc.usageHints = UsageHints.DynamicTransform;
            }
        }

        [Tooltip("I sei simboli, nell'ordine dei materiali: cerchio, triangolo, rombo, croce, stella, esagono.")]
        [SerializeField] private Sprite[] glyphs;

        private readonly VisualElement[] ticks = new VisualElement[Rows];

        private BulletManager bulletManager;
        private ScoreKeeper scoreKeeper;

        private VisualElement whole;
        private VisualElement score;
        private VisualElement balls;
        private VisualElement height;
        private VisualElement row;
        private VisualElement rowBar;
        private VisualElement rowFill;
        private VisualElement hint;
        private Label scoreNumber;
        private Label scoreBest;
        private Label scoreGain;
        private Label heightNumber;
        private Label rowNumber;
        private BallIcon ballNow;
        private BallIcon ballNext;

        // Written by the listeners, used in LateUpdate.
        private bool hasNewQueue = true;
        private int launches;
        private int gainedPoints;
        private int gainedBlocks;

        private float opacity;
        private float rowOpacity = 1f;
        private float hintOpacity = 1f;
        private float age;
        private float gainAge = GainDuration;
        private float shownScore;
        private int writtenScore = -1;
        private int writtenBest = -1;
        private int writtenTop = -1;
        private int writtenSeconds = -1;
        private int writtenDanger = -1;

        public static MonolithHud Active { get; private set; }

        /// <summary>False while a page is open: the HUD leaves, and comes back when the game goes on.</summary>
        public bool IsShown { get; set; } = true;

        private void Awake() => Active = this;

        private void Start()
        {
            Bind();

            MonolithDirector director = MonolithDirector.Active;

            if (director != null && director.Palette != null)
                whole.Query(className: "haze").ForEach(haze => haze.style.unityBackgroundImageTintColor = director.Palette.mistColour);

            scoreKeeper = ScoreKeeper.Active;

            if (scoreKeeper != null)
                scoreKeeper.Gained += ScoreKeeper_Gained;

            if (!ServiceLocator.IsRegistered<BulletManager>())
                return;

            bulletManager = ServiceLocator.Get<BulletManager>();
            bulletManager.OnBulletSpawned += BulletManager_OnBulletSpawned;
            bulletManager.OnBallQueueChanged += BulletManager_OnBallQueueChanged;
        }

        private void OnDestroy()
        {
            if (Active == this)
                Active = null;

            if (scoreKeeper is not null)
                scoreKeeper.Gained -= ScoreKeeper_Gained;

            if (bulletManager is null)
                return;

            bulletManager.OnBulletSpawned -= BulletManager_OnBulletSpawned;
            bulletManager.OnBallQueueChanged -= BulletManager_OnBallQueueChanged;
        }

        private void Bind()
        {
            whole = GetComponent<UIDocument>().rootVisualElement.Q("hud");
            score = whole.Q("score");
            scoreNumber = whole.Q<Label>("scoreNumber");
            scoreBest = whole.Q<Label>("scoreBest");
            scoreGain = whole.Q<Label>("scoreGain");
            balls = whole.Q("balls");
            ballNow = new BallIcon(whole.Q("ballNow"));
            ballNext = new BallIcon(whole.Q("ballNext"));
            height = whole.Q("height");
            heightNumber = whole.Q<Label>("heightNumber");
            row = whole.Q("row");
            rowNumber = whole.Q<Label>("rowNumber");
            rowBar = whole.Q("rowBar");
            rowFill = whole.Q("rowFill");
            rowFill.usageHints = UsageHints.DynamicTransform;
            hint = whole.Q("hint");
            whole.style.opacity = 0f;

            VisualElement scale = whole.Q("ticks");

            for (int i = 0; i < Rows; i++)
            {
                ticks[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                ticks[i].AddToClassList("tick");
                ticks[i].EnableInClassList("tick--high", i + 1 >= AttentionRow);
                ticks[i].EnableInClassList("tick--top", i + 1 >= CriticalRow);
                scale.Add(ticks[i]);
            }
        }

        private void ScoreKeeper_Gained(int points, int blocks)
        {
            gainedPoints += points;
            gainedBlocks = Mathf.Max(gainedBlocks, blocks);
        }

        private void BulletManager_OnBulletSpawned(object sender, BaseBullet bullet) => launches++;

        private void BulletManager_OnBallQueueChanged(object sender, EventArgs e) => hasNewQueue = true;

        private void LateUpdate()
        {
            MonolithDirector director = MonolithDirector.Active;

            if (director == null || !director.IsPlaying)
                return;

            float deltaTime = MonolithMath.DeltaTime;
            age = IsShown ? age + deltaTime : 0f;
            Fade(whole, ref opacity, IsShown
                ? Mathf.Clamp01((age - EntranceDelay) / EntranceDuration)
                : Mathf.MoveTowards(opacity, 0f, MonolithMath.UnscaledDeltaTime / ExitDuration));

            ShowScore(deltaTime);
            ShowGain(deltaTime);
            ShowBalls(deltaTime);
            ShowHeight(director);
            ShowNextRow(director, deltaTime);
            ShowHint(director, deltaTime);
        }

        private void ShowScore(float deltaTime)
        {
            bool hasScore = scoreKeeper != null && scoreKeeper.isActiveAndEnabled;
            score.EnableInClassList("is-absent", !hasScore);

            if (!hasScore)
                return;

            shownScore += (scoreKeeper.Score - shownScore) * Mathf.Min(1f, 9f * deltaTime);

            if (scoreKeeper.Score - shownScore < 0.6f)
                shownScore = scoreKeeper.Score;

            int number = Mathf.RoundToInt(shownScore);

            if (number != writtenScore)
            {
                writtenScore = number;
                scoreNumber.text = ScreenTexts.SteadyNumber(number, ScoreDigit);
            }

            if (scoreKeeper.Best != writtenBest)
            {
                writtenBest = scoreKeeper.Best;
                scoreBest.text = "Record " + ScreenTexts.SteadyNumber(writtenBest, TextDigit);
            }
        }

        /// <summary>Points just gained: they come up quickly, stay for a second and leave.</summary>
        private void ShowGain(float deltaTime)
        {
            if (gainedPoints > 0)
            {
                scoreGain.text = ScreenTexts.Gain(gainedPoints, gainedBlocks);
                gainedPoints = 0;
                gainedBlocks = 0;
                gainAge = 0f;
            }

            if (gainAge >= GainDuration)
                return;

            gainAge += deltaTime;
            float t = gainAge / GainDuration;
            float presence = t < 0.7f ? MonolithMath.OutCubic(t / 0.12f) : 1f - MonolithMath.OutCubic((t - 0.7f) / 0.3f);
            scoreGain.style.opacity = presence;
            scoreGain.style.translate = new Translate(0f, GainRise * (1f - presence));
        }

        private void ShowBalls(float deltaTime)
        {
            bool isKnown = bulletManager != null && bulletManager.CurrentBallMaterial != null;
            balls.EnableInClassList("is-absent", !isKnown);

            if (!isKnown)
                return;

            if (hasNewQueue)
            {
                hasNewQueue = false;
                Paint(ballNow, bulletManager.CurrentBallMaterial);
                Paint(ballNext, bulletManager.NextBallMaterial);
            }

            Swap(ballNow, deltaTime);
            Swap(ballNext, deltaTime);
        }

        private void Paint(BallIcon icon, Material material)
        {
            icon.Age = 0f;

            if (material == null)
                return;

            Color enamel = material.HasProperty(BaseColourId) ? material.GetColor(BaseColourId) : Color.white;
            int glyph = material.HasProperty(GlyphId) ? Mathf.RoundToInt(material.GetFloat(GlyphId)) - 1 : -1;
            bool hasGlyph = glyph >= 0 && glyph < glyphs.Length;

            enamel.a = 1f;
            icon.Disc.style.unityBackgroundImageTintColor = enamel;
            icon.Glyph.style.unityBackgroundImageTintColor = InkFor(enamel);
            icon.Glyph.style.backgroundImage = hasGlyph ? new StyleBackground(glyphs[glyph]) : new StyleBackground(StyleKeyword.None);
        }

        /// <summary>Light enamels carry a dark engraving, dark enamels a light inlay: the same rule as on the blocks.</summary>
        internal static Color InkFor(Color enamel)
        {
            Color linear = enamel.linear;
            float luminance = 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;

            return luminance > 0.22f
                ? Color.Lerp(new Color32(0x1B, 0x14, 0x08, 255), enamel, 0.38f)
                : Color.Lerp(new Color32(0xFF, 0xF3, 0xDC, 255), enamel, 0.22f);
        }

        private static void Swap(BallIcon icon, float deltaTime)
        {
            if (icon.Age >= SwapDuration)
                return;

            icon.Age += deltaTime;
            float t = MonolithMath.OutCubic(icon.Age / SwapDuration);
            icon.Disc.style.translate = new Translate(Length.Percent(SwapDistance * (1f - t)), 0f);
            icon.Disc.style.scale = Vector2.one * Mathf.Lerp(0.6f, 1f, t);
            icon.Disc.style.opacity = t;
        }

        private void ShowHeight(MonolithDirector director)
        {
            int top = director.Board.Top;

            if (top != writtenTop)
            {
                writtenTop = top;
                heightNumber.text = ScreenTexts.SteadyNumber(top, TextDigit);

                for (int i = 0; i < ticks.Length; i++)
                    ticks[i].EnableInClassList("tick--on", i < top);
            }

            if (director.DangerLevel == writtenDanger)
                return;

            // Colour and weight together: the warning does not rest on colour alone.
            writtenDanger = director.DangerLevel;
            height.EnableInClassList("height--attention", writtenDanger == 1);
            height.EnableInClassList("height--critical", writtenDanger == 2);
        }

        private void ShowNextRow(MonolithDirector director, float deltaTime)
        {
            float before = rowOpacity;
            Fade(row, ref rowOpacity, Mathf.MoveTowards(rowOpacity, director.IsOver ? 0f : 1f, deltaTime / 0.4f));

            if (!Mathf.Approximately(before, rowOpacity))
                rowBar.style.opacity = rowOpacity;

            rowFill.style.scale = new Vector2(Mathf.Clamp01(director.RowFill), 1f);

            int seconds = Mathf.Max(1, Mathf.CeilToInt(director.TimeToNextRow));

            if (seconds == writtenSeconds)
                return;

            writtenSeconds = seconds;
            rowNumber.text = ScreenTexts.SteadyNumber(seconds, TextDigit);
        }

        private void ShowHint(MonolithDirector director, float deltaTime)
        {
            bool isNeeded = launches < LaunchesWithHint && !director.IsOver;
            Fade(hint, ref hintOpacity, Mathf.MoveTowards(hintOpacity, isNeeded ? 1f : 0f, deltaTime / HintFade));
        }

        private static void Fade(VisualElement element, ref float current, float wanted)
        {
            if (Mathf.Approximately(current, wanted))
                return;

            current = wanted;
            element.style.opacity = wanted;
        }
    }
}
