using System;
using Services;
using TMPro;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// The text on the borders: score and best, current and next ball, height of the tower, time to the next row.
    /// It reads the game and shows it. An element is touched only when its value changes, and numbers never create strings.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [DisallowMultipleComponent]
    public sealed class MonolithHud : MonoBehaviour
    {
        private const int AttentionRow = 10;
        private const int CriticalRow = 12;
        private const int LaunchesWithHint = 5;

        private const float EntranceDelay = 0.5f;
        private const float EntranceDuration = 0.6f;
        private const float ExitDuration = 0.25f;
        private const float GainDuration = 1.7f;
        private const float GainRise = 8f;
        private const float SwapDuration = 0.35f;
        private const float SwapDistance = 40f;
        private const float HintFade = 0.8f;

        private const float FaintOpacity = 0.45f;
        private const float TickOff = 26f;
        private const float TickOn = 44f;
        private const float HighTickOff = 34f;
        private const float AttentionTickOn = 56f;
        private const float CriticalTickOn = 64f;

        private static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");
        private static readonly int GlyphId = Shader.PropertyToID("_Glyph");

        /// <summary>A flat ball: coloured disc and symbol, both read from the material of the real one.</summary>
        [Serializable]
        private sealed class BallIcon
        {
            public RectTransform root;
            public CanvasGroup group;
            public UnityEngine.UI.Image disc;
            public UnityEngine.UI.Image glyph;

            [NonSerialized] public Vector2 RestPosition;
            [NonSerialized] public float Age = SwapDuration;
        }

        /// <summary>Builds a text in a buffer. Thousands are separated by a dot, as in Italian.</summary>
        private sealed class TextWriter
        {
            private readonly char[] buffer = new char[96];
            private int length;

            public TextWriter Clear()
            {
                length = 0;
                return this;
            }

            public TextWriter Add(string text)
            {
                for (int i = 0; i < text.Length; i++)
                    buffer[length++] = text[i];

                return this;
            }

            public TextWriter Add(int number)
            {
                int rest = Mathf.Max(0, number);
                int digits = 1;

                for (int probe = rest; probe >= 10; probe /= 10)
                    digits++;

                int end = length + digits + (digits - 1) / 3;
                length = end;

                for (int i = 0; i < digits; i++)
                {
                    if (i > 0 && i % 3 == 0)
                        buffer[--end] = '.';

                    buffer[--end] = (char)('0' + rest % 10);
                    rest /= 10;
                }

                return this;
            }

            public void Show(TMP_Text label) => label.SetText(buffer, 0, length);
        }

        [Header("Tutto l'HUD")]
        [SerializeField] private CanvasGroup whole;
        [Tooltip("Foschia dietro i testi: prende il colore dalla palette.")]
        [SerializeField] private UnityEngine.UI.Image[] mist;

        [Header("Punteggio")]
        [SerializeField] private CanvasGroup scoreGroup;
        [SerializeField] private TMP_Text scoreLabel;
        [SerializeField] private TMP_Text bestLabel;
        [SerializeField] private TMP_Text gainLabel;

        [Header("Sfere")]
        [SerializeField] private CanvasGroup ballsGroup;
        [SerializeField] private BallIcon currentBall;
        [SerializeField] private BallIcon nextBall;
        [Tooltip("I sei simboli, nell'ordine dei materiali: cerchio, triangolo, rombo, croce, stella, esagono.")]
        [SerializeField] private Sprite[] glyphs;

        [Header("Altezza e nuova riga")]
        [Tooltip("Tredici tacche, dalla riga più bassa alla più alta.")]
        [SerializeField] private UnityEngine.UI.Image[] ticks;
        [SerializeField] private RectTransform nextRowFill;
        [SerializeField] private TMP_Text heightLabel;
        [SerializeField] private TMP_Text heightTotalLabel;
        [SerializeField] private CanvasGroup rowGroup;
        [SerializeField] private TMP_Text rowLabel;

        [Header("Comandi")]
        [SerializeField] private CanvasGroup playHint;

        [Header("Colori e pesi")]
        [SerializeField] private Color ink = new Color32(34, 48, 47, 255);
        [SerializeField] private Color attention = new Color32(0x8A, 0x4B, 0x00, 255);
        [SerializeField] private Color critical = new Color32(0xA5, 0x32, 0x1E, 255);
        [SerializeField] private TMP_FontAsset regularFont;
        [SerializeField] private TMP_FontAsset mediumFont;

        [Tooltip("Rende le cifre tutte larghe uguali, così i numeri non ballano. Dipende dal carattere.")]
        [SerializeField] private string scoreDigits = "<mspace=0.568em duospace=1>";
        [SerializeField] private string textDigits = "<mspace=0.58em duospace=1>";

        private readonly TextWriter writer = new TextWriter();

        private BulletManager bulletManager;
        private ScoreKeeper scoreKeeper;
        private float[] tickWidths = Array.Empty<float>();
        private float[] tickOpacities = Array.Empty<float>();

        // Written by the listeners, used in LateUpdate.
        private bool hasNewQueue = true;
        private int launches;
        private int gainedPoints;
        private int gainedBlocks;

        private float age;
        private float gainAge = GainDuration;
        private Vector2 gainPosition;
        private float shownScore;
        private int writtenScore = -1;
        private int writtenBest = -1;
        private int writtenTop = -1;
        private int writtenSeconds = -1;
        private int writtenDanger = -1;

        public static MonolithHud Active { get; private set; }

        /// <summary>False while a page is open: the HUD leaves, and comes back when the game goes on.</summary>
        public bool IsShown { get; set; } = true;

        private void Awake()
        {
            Active = this;
            currentBall.RestPosition = currentBall.root.anchoredPosition;
            nextBall.RestPosition = nextBall.root.anchoredPosition;
            gainPosition = gainLabel.rectTransform.anchoredPosition;

            tickWidths = new float[ticks.Length];
            tickOpacities = new float[ticks.Length];

            for (int i = 0; i < ticks.Length; i++)
            {
                tickWidths[i] = TickOff;
                tickOpacities[i] = FaintOpacity;
            }

            whole.alpha = 0f;
            gainLabel.alpha = 0f;
        }

        private void Start()
        {
            MonolithDirector director = MonolithDirector.Active;

            if (director != null && director.Palette != null)
            {
                foreach (UnityEngine.UI.Image corner in mist)
                    corner.color = director.Palette.mistColour;
            }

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
            SetOpacity(whole, IsShown
                ? Mathf.Clamp01((age - EntranceDelay) / EntranceDuration)
                : Mathf.MoveTowards(whole.alpha, 0f, MonolithMath.UnscaledDeltaTime / ExitDuration));

            ShowScore(deltaTime);
            ShowGain(deltaTime);
            ShowBalls(deltaTime);
            ShowHeight(director, deltaTime);
            ShowNextRow(director, deltaTime);
            ShowHints(director, deltaTime);
        }

        private void ShowScore(float deltaTime)
        {
            bool hasScore = scoreKeeper != null && scoreKeeper.isActiveAndEnabled;
            SetOpacity(scoreGroup, hasScore ? 1f : 0f);

            if (!hasScore)
                return;

            shownScore += (scoreKeeper.Score - shownScore) * Mathf.Min(1f, 9f * deltaTime);

            if (scoreKeeper.Score - shownScore < 0.6f)
                shownScore = scoreKeeper.Score;

            int score = Mathf.RoundToInt(shownScore);

            if (score != writtenScore)
            {
                writtenScore = score;
                writer.Clear().Add(scoreDigits).Add(score).Show(scoreLabel);
            }

            if (scoreKeeper.Best != writtenBest)
            {
                writtenBest = scoreKeeper.Best;
                writer.Clear().Add("Record ").Add(textDigits).Add(writtenBest).Show(bestLabel);
            }
        }

        /// <summary>Points just gained: they come up quickly, stay for a second and leave.</summary>
        private void ShowGain(float deltaTime)
        {
            if (gainedPoints > 0)
            {
                writer.Clear().Add("+").Add(gainedPoints);

                if (gainedBlocks > 1)
                    writer.Add(" catena di ").Add(gainedBlocks);

                writer.Show(gainLabel);
                gainedPoints = 0;
                gainedBlocks = 0;
                gainAge = 0f;
            }

            if (gainAge >= GainDuration)
                return;

            gainAge += deltaTime;
            float t = gainAge / GainDuration;
            float presence = t < 0.7f ? MonolithMath.OutCubic(t / 0.12f) : 1f - MonolithMath.OutCubic((t - 0.7f) / 0.3f);
            gainLabel.alpha = presence;
            gainLabel.rectTransform.anchoredPosition = gainPosition + Vector2.down * (GainRise * (1f - presence));
        }

        private void ShowBalls(float deltaTime)
        {
            bool isKnown = bulletManager != null && bulletManager.CurrentBallMaterial != null;
            SetOpacity(ballsGroup, isKnown ? 1f : 0f);

            if (!isKnown)
                return;

            if (hasNewQueue)
            {
                hasNewQueue = false;
                Paint(currentBall, bulletManager.CurrentBallMaterial);
                Paint(nextBall, bulletManager.NextBallMaterial);
            }

            Swap(currentBall, deltaTime);
            Swap(nextBall, deltaTime);
        }

        private void Paint(BallIcon icon, Material material)
        {
            icon.Age = 0f;

            if (material == null)
                return;

            Color enamel = material.HasProperty(BaseColourId) ? material.GetColor(BaseColourId) : Color.white;
            int glyph = material.HasProperty(GlyphId) ? Mathf.RoundToInt(material.GetFloat(GlyphId)) - 1 : -1;

            enamel.a = 1f;
            icon.disc.color = enamel;
            icon.glyph.color = InkFor(enamel);
            icon.glyph.enabled = glyph >= 0 && glyph < glyphs.Length;

            if (icon.glyph.enabled)
                icon.glyph.sprite = glyphs[glyph];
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
            icon.root.anchoredPosition = icon.RestPosition + Vector2.right * (SwapDistance * (1f - t));
            icon.root.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, t);
            icon.group.alpha = t;
        }

        private void ShowHeight(MonolithDirector director, float deltaTime)
        {
            int top = director.Board.Top;

            for (int i = 0; i < ticks.Length; i++)
            {
                int row = i + 1;
                bool isOn = row <= top;
                float width = row >= CriticalRow ? (isOn ? CriticalTickOn : HighTickOff)
                    : row >= AttentionRow ? (isOn ? AttentionTickOn : HighTickOff)
                    : isOn ? TickOn : TickOff;

                tickWidths[i] = Approach(tickWidths[i], width, 0.09f, 0.05f, deltaTime);
                tickOpacities[i] = Approach(tickOpacities[i], isOn ? 1f : FaintOpacity, 0.08f, 0.004f, deltaTime);

                Color colour = !isOn || row < AttentionRow ? ink : row >= CriticalRow ? critical : attention;
                colour.a = tickOpacities[i];

                if (ticks[i].color != colour)
                    ticks[i].color = colour;

                SetWidth(ticks[i].rectTransform, tickWidths[i]);
            }

            if (top != writtenTop)
            {
                writtenTop = top;
                writer.Clear().Add(textDigits).Add(top).Show(heightLabel);
            }

            if (director.DangerLevel == writtenDanger)
                return;

            // Colour and weight together: the warning does not rest on colour alone.
            writtenDanger = director.DangerLevel;
            Color text = writtenDanger == 2 ? critical : writtenDanger == 1 ? attention : ink;
            heightLabel.color = text;
            heightTotalLabel.color = text;
            heightTotalLabel.font = writtenDanger == 2 ? mediumFont : regularFont;
        }

        private void ShowNextRow(MonolithDirector director, float deltaTime)
        {
            SetOpacity(rowGroup, Mathf.MoveTowards(rowGroup.alpha, director.IsOver ? 0f : 1f, deltaTime / 0.4f));

            // Steps of a quarter of a unit: the bar looks continuous and the canvas is rebuilt far less often.
            SetWidth(nextRowFill, Mathf.Round(TickOn * director.RowFill * 4f) * 0.25f);

            int seconds = Mathf.Max(1, Mathf.CeilToInt(director.TimeToNextRow));

            if (seconds == writtenSeconds)
                return;

            writtenSeconds = seconds;
            writer.Clear().Add(textDigits).Add(seconds).Show(rowLabel);
        }

        private void ShowHints(MonolithDirector director, float deltaTime)
        {
            bool isPlayHintNeeded = launches < LaunchesWithHint && !director.IsOver;
            SetOpacity(playHint, Mathf.MoveTowards(playHint.alpha, isPlayHintNeeded ? 1f : 0f, deltaTime / HintFade));
        }

        private static float Approach(float value, float target, float tau, float precision, float deltaTime)
        {
            float next = MonolithMath.Damp(value, target, tau, deltaTime);
            return Mathf.Abs(next - target) < precision ? target : next;
        }

        private static void SetOpacity(CanvasGroup group, float opacity)
        {
            if (!Mathf.Approximately(group.alpha, opacity))
                group.alpha = opacity;
        }

        private static void SetWidth(RectTransform rect, float width)
        {
            Vector2 size = rect.sizeDelta;

            if (Mathf.Approximately(size.x, width))
                return;

            size.x = width;
            rect.sizeDelta = size;
        }
    }
}
