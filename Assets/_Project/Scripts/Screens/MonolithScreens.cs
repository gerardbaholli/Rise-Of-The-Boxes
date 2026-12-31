using System;
using System.Collections.Generic;
using Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Menu, pause, settings, end of the game and tutorial, made with UI Toolkit over the same scene. It decides when the game runs and
    /// when it waits; the rules stay in the managers. Without this component the scene starts playing at once.
    /// </summary>
    [DefaultExecutionOrder(40)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class MonolithScreens : MonoBehaviour
    {
        private const float OrbitSpeed = 3.2f;
        private const float ArrivalDuration = 1.2f;
        private const float ResumeDuration = 0.7f;
        private const float AsideDuration = 1.1f;
        private const float OverDuration = 1.4f;

        /// <summary>The tower turns to stone first, the text comes after.</summary>
        private const float OverDelay = 1.5f;

        private const float CurtainDuration = 0.4f;
        private const int FramesBeforeCurtain = 3;
        private const int VolumeStep = 5;

        // Height of the tower behind the menu and in the tutorial.
        private const float StagedHeight = 5f;
        private const float StagedLikeNeighbour = 0.4f;

        [Tooltip("La camera virtuale che gira intorno alla torre: dietro al menu gira piano da sola.")]
        [SerializeField] private Transform view;

        [Tooltip("I colori in gioco: il tutorial li mostra con il loro simbolo.")]
        [SerializeField] private ColoredMaterialListSO colours;

        [Tooltip("I sei simboli, nell'ordine dei materiali: cerchio, triangolo, rombo, croce, stella, esagono.")]
        [SerializeField] private Sprite[] glyphs;

        private readonly Dictionary<ScreenId, VisualElement> pages = new Dictionary<ScreenId, VisualElement>();
        private readonly Button[] qualityChoices = new Button[3];

        private GameManager gameManager;
        private BulletManager bulletManager;
        private BlobManager blobManager;
        private GridSystem gridSystem;
        private ScoreKeeper scoreKeeper;

        private VisualElement root;
        private VisualElement veil;
        private VisualElement curtain;
        private Button pauseButton;
        private Focusable lastFocus;

        private ScreenFraming framing;
        private TutorialGuide tutorial;

        private ScreenId behindSettings;
        private int frames;
        private bool isWaitingForView;
        private bool isLeaving;
        private float leavingTime;
        private int writtenScore = -1;
#if UNITY_EDITOR
        private static int editorQuality = -1;
#endif

        public static MonolithScreens Active { get; private set; }

        public ScreenId Current { get; private set; }

        /// <summary>True while the player is turning and aiming, in a game or in the tutorial.</summary>
        public bool IsPlaying => !isLeaving && (Current == ScreenId.Play || Current == ScreenId.Tutorial);

        /// <summary>A command of the interface was given: something to hear.</summary>
        public event Action CommandGiven;

        /// <summary>One of the two volumes changed. The argument is true for the effects.</summary>
        public event Action<bool> VolumeChanged;

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        private void Start()
        {
            if (!ServiceLocator.IsRegistered<GameManager>() || !ServiceLocator.IsRegistered<BulletManager>() ||
                !ServiceLocator.IsRegistered<BlobManager>() || !ServiceLocator.IsRegistered<GridSystem>() || ScreenLayout.Active == null)
            {
                Debug.LogWarning("MonolithScreens: the managers of the game or ScreenLayout are missing, there are no pages.", this);
                enabled = false;
                return;
            }

            gameManager = ServiceLocator.Get<GameManager>();
            bulletManager = ServiceLocator.Get<BulletManager>();
            blobManager = ServiceLocator.Get<BlobManager>();
            gridSystem = ServiceLocator.Get<GridSystem>();
            scoreKeeper = ScoreKeeper.Active;
            gameManager.IsRestartHandled = true;

            framing = ScreenLayout.Active.Framing;
            ApplyQuality(GamePreferences.Quality);
            BindPages();
            Open(ScreenSession.Opening);
        }

        private void OnDestroy()
        {
            tutorial?.End();
            Time.timeScale = 1f;
            GamePreferences.Save();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // In the Editor a click on the Inspector would pause the game every time.
            if (!hasFocus && !Application.isEditor && Current == ScreenId.Play)
                Pause();
        }

        // Pages

        private void BindPages()
        {
            root = GetComponent<UIDocument>().rootVisualElement.Q("screens");
            veil = root.Q("veil");
            curtain = root.Q("curtain");
            pauseButton = root.Q<Button>("pauseButton");

            pages[ScreenId.Menu] = root.Q("menuPage");
            pages[ScreenId.Pause] = root.Q("pausePage");
            pages[ScreenId.Settings] = root.Q("settingsPage");
            pages[ScreenId.Over] = root.Q("overPage");
            pages[ScreenId.Tutorial] = root.Q("tutorialPage");

            Bind("menuPlay", () => Leave(GamePreferences.HasSeenTutorial ? ScreenId.Play : ScreenId.Tutorial));
            Bind("menuSettings", OpenSettings);
            Bind("menuQuit", Quit);
            Bind("pauseResume", Resume);
            Bind("pauseRestart", () => Leave(ScreenId.Play));
            Bind("pauseSettings", OpenSettings);
            Bind("pauseMenu", () => Leave(ScreenId.Menu));
            Bind("settingsTutorial", () => Leave(ScreenId.Tutorial));
            Bind("settingsBack", CloseSettings);
            Bind("overRestart", () => Leave(ScreenId.Play));
            Bind("overMenu", () => Leave(ScreenId.Menu));
            Bind("lessonNext", () => tutorial.Next());
            Bind("lessonSkip", EndTutorial);
            Bind("pauseButton", Pause);

            BindVolume("musicVolume", "musicValue", false, GamePreferences.MusicVolume);
            BindVolume("effectsVolume", "effectsValue", true, GamePreferences.EffectsVolume);
            BindQuality();

            // A phone and a console close the game by themselves.
            root.Q("menuQuit").EnableInClassList("is-hidden", ScreenLayout.Active.Kind != DeviceKind.Desktop);

            foreach (string setting in new[] { "musicSetting", "effectsSetting", "qualitySetting" })
                MarkWhenFocused(root.Q(setting));

            root.RegisterCallback<FocusInEvent>(focus => lastFocus = focus.target as Focusable);

            tutorial = new TutorialGuide(pages[ScreenId.Tutorial], gameManager, bulletManager, blobManager, colours, glyphs,
                root.Q<GesturePicture>("lessonGesture"), StageBoard);
            tutorial.Finished += EndTutorial;
        }

        private void Bind(string buttonName, Action command)
        {
            var button = root.Q<Button>(buttonName);

            button.clicked += () =>
            {
                if (isLeaving)
                    return;

                CommandGiven?.Invoke();
                command();
            };

            if (button.focusable)
                FocusWhenPointed(button);
        }

        /// <summary>Mouse, keys and gamepad share one mark: the focus. Only a mouse that moves can take it: when a page opens under a still one,
        /// the mark stays on the first command.</summary>
        private static void FocusWhenPointed(VisualElement element)
        {
            element.RegisterCallback<PointerMoveEvent>(move =>
            {
                if (move.deltaPosition != Vector3.zero && element.focusController.focusedElement != element)
                    element.Focus();
            });
        }

        private static void MarkWhenFocused(VisualElement setting)
        {
            setting.RegisterCallback<FocusInEvent>(_ => setting.AddToClassList("setting--focused"));
            setting.RegisterCallback<FocusOutEvent>(_ => setting.RemoveFromClassList("setting--focused"));
        }

        private void BindVolume(string sliderName, string labelName, bool isEffects, int value)
        {
            var slider = root.Q<SliderInt>(sliderName);
            var label = root.Q<Label>(labelName);
            slider.SetValueWithoutNotify(value);
            label.text = value.ToString();

            slider.RegisterValueChangedCallback(change =>
            {
                label.text = change.newValue.ToString();

                if (isEffects)
                    GamePreferences.EffectsVolume = change.newValue;
                else
                    GamePreferences.MusicVolume = change.newValue;

                VolumeChanged?.Invoke(isEffects);
            });

            FocusWhenPointed(slider);

            // Left and right move by a round step, and never leave the slider.
            slider.RegisterCallback<NavigationMoveEvent>(move =>
            {
                int side = move.direction == NavigationMoveEvent.Direction.Left ? -1 : move.direction == NavigationMoveEvent.Direction.Right ? 1 : 0;

                if (side == 0)
                    return;

                slider.value = Mathf.Clamp(slider.value + side * VolumeStep, slider.lowValue, slider.highValue);
                move.StopImmediatePropagation();
                slider.focusController.IgnoreEvent(move);
            }, TrickleDown.TrickleDown);

            slider.RegisterCallback<KeyDownEvent>(key =>
            {
                if (key.keyCode is KeyCode.LeftArrow or KeyCode.RightArrow)
                    key.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
        }

        private void BindQuality()
        {
            string[] names = { "qualityLow", "qualityMedium", "qualityHigh" };

            for (int i = 0; i < names.Length; i++)
            {
                int level = i;
                qualityChoices[i] = root.Q<Button>(names[i]);
                Bind(names[i], () =>
                {
                    GamePreferences.Quality = level;
                    ApplyQuality(level);
                    ShowQuality();
                });
            }

            ShowQuality();
        }

        private void ShowQuality()
        {
            for (int i = 0; i < qualityChoices.Length; i++)
                qualityChoices[i].EnableInClassList("choice--on", i == QualitySettings.GetQualityLevel());
        }

        private static void ApplyQuality(int level)
        {
            if (level == QualitySettings.GetQualityLevel())
                return;

#if UNITY_EDITOR
            // The Editor would keep the level of the game in the settings of the project: it gets its own back when Play mode ends.
            if (editorQuality < 0)
            {
                editorQuality = QualitySettings.GetQualityLevel();
                Application.quitting += PutQualityBack;
            }
#endif
            QualitySettings.SetQualityLevel(level, true);
        }

#if UNITY_EDITOR
        private static void PutQualityBack()
        {
            Application.quitting -= PutQualityBack;
            QualitySettings.SetQualityLevel(editorQuality, true);
            editorQuality = -1;
        }
#endif

        // Flow

        /// <summary>What the scene shows when it has just been loaded: a menu, a game or a tutorial.</summary>
        private void Open(ScreenId screen)
        {
            HoldGame(true);
            framing.MoveTo(ScreenId.Menu, 0f);

            // The score belongs to real games only.
            if (scoreKeeper != null)
                scoreKeeper.enabled = screen == ScreenId.Play;

            if (screen != ScreenId.Play)
                StageBoard();

            if (screen != ScreenId.Menu)
                framing.MoveTo(screen, ArrivalDuration);

            Show(screen);
            isWaitingForView = screen == ScreenId.Play;

            if (screen == ScreenId.Tutorial)
                tutorial.Begin();
        }

        /// <summary>The mist closes, the scene is loaded again and opens on another page.</summary>
        private void Leave(ScreenId next)
        {
            if (isLeaving)
                return;

            isLeaving = true;
            leavingTime = 0f;
            ScreenSession.Opening = next;
            GameInput.IsPlayBlocked = true;
            curtain.RemoveFromClassList("curtain--open");
        }

        private void Show(ScreenId screen)
        {
            Current = screen;

            foreach (KeyValuePair<ScreenId, VisualElement> page in pages)
            {
                page.Value.EnableInClassList("page--shown", page.Key == screen);
                page.Value.SetEnabled(page.Key == screen);
            }

            veil.EnableInClassList("veil--half", screen == ScreenId.Menu);
            veil.EnableInClassList("veil--lesson", screen == ScreenId.Tutorial);
            veil.EnableInClassList("veil--settings", screen == ScreenId.Settings);
            veil.EnableInClassList("veil--full", screen == ScreenId.Pause || screen == ScreenId.Settings || screen == ScreenId.Over);
            pauseButton.EnableInClassList("pause--shown", screen == ScreenId.Play);
            pauseButton.SetEnabled(screen == ScreenId.Play);

            bool isMenu = screen == ScreenId.Menu || screen == ScreenId.Settings && behindSettings == ScreenId.Menu;

            if (MonolithDirector.Active != null)
                MonolithDirector.Active.ShowsPlay = !isMenu;

            if (MonolithHud.Active != null)
                MonolithHud.Active.IsShown = screen == ScreenId.Play;

            GameInput.IsPlayBlocked = screen != ScreenId.Play && screen != ScreenId.Tutorial;
            lastFocus = null;
            root.focusController?.focusedElement?.Blur();

            if (screen == ScreenId.Menu && scoreKeeper != null)
                root.Q<Label>("menuBest").text = ScreenTexts.Number(scoreKeeper.Best);
        }

        private void Pause()
        {
            if (isLeaving || Current != ScreenId.Play || gameManager.GetGameState() == GameManager.GameState.GameOver)
                return;

            isWaitingForView = false;
            Time.timeScale = 0f;
            Show(ScreenId.Pause);
            framing.MoveTo(ScreenId.Pause, AsideDuration);
        }

        /// <summary>The game starts again only when the tower is back in the middle.</summary>
        private void Resume()
        {
            Show(ScreenId.Play);
            framing.MoveTo(ScreenId.Play, ResumeDuration);
            isWaitingForView = true;
        }

        private void OpenSettings()
        {
            behindSettings = Current;

            // From the pause it would throw the game away without a word.
            root.Q("settingsTutorial").EnableInClassList("is-hidden", behindSettings == ScreenId.Pause);
            Show(ScreenId.Settings);
            framing.MoveTo(ScreenId.Settings, AsideDuration);
        }

        private void CloseSettings()
        {
            GamePreferences.Save();
            Show(behindSettings);
            framing.MoveTo(behindSettings, AsideDuration);
            lastFocus = root.Q<Button>(behindSettings == ScreenId.Pause ? "pauseSettings" : "menuSettings");
        }

        private void EndTutorial()
        {
            GamePreferences.HasSeenTutorial = true;
            Leave(ScreenId.Play);
        }

        private void ShowOver()
        {
            WriteResult();
            Show(ScreenId.Over);
            framing.MoveTo(ScreenId.Over, OverDuration);
        }

        private void WriteResult()
        {
            if (scoreKeeper == null || scoreKeeper.Score == writtenScore)
                return;

            writtenScore = scoreKeeper.Score;
            int before = scoreKeeper.PreviousBest;
            bool isRecord = writtenScore > before;

            root.Q<Label>("overScore").text = ScreenTexts.Number(writtenScore);
            root.Q("overNew").EnableInClassList("is-hidden", !isRecord);

            // The first game ever has nothing to be compared with.
            root.Q<Label>("overBest").text = !isRecord ? ScreenTexts.Best(before) : before > 0 ? ScreenTexts.BestBefore(before) : string.Empty;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        private void HoldGame(bool isHeld)
        {
            gameManager.AreStepsHeld = isHeld;
            bulletManager.IsLaunchHeld = isHeld;
        }

        /// <summary>A tower of uneven columns, as in the middle of a game.</summary>
        private void StageBoard()
        {
            var heights = new int[gridSystem.Width];

            for (int column = 0; column < heights.Length; column++)
            {
                float wave = 1.7f * Mathf.Sin(column * 0.63f + 1f) + 1.1f * Mathf.Sin(column * 1.26f);
                heights[column] = Mathf.Max(1, Mathf.RoundToInt(StagedHeight + wave + UnityEngine.Random.Range(-0.75f, 0.75f)));
            }

            blobManager.FillColumns(heights, StagedLikeNeighbour);
        }

        // Every frame

        private void Update()
        {
            float deltaTime = MonolithMath.UnscaledDeltaTime;

            // The page is drawn closed for a few frames: the scene that has just been loaded is not seen while it settles.
            if (++frames == FramesBeforeCurtain && !isLeaving)
                curtain.AddToClassList("curtain--open");

            if (isLeaving)
            {
                leavingTime += deltaTime;

                if (leavingTime >= CurtainDuration)
                    LoadAgain();

                return;
            }

            if (Current == ScreenId.Menu || Current == ScreenId.Settings && behindSettings == ScreenId.Menu)
                view.RotateAround(Vector3.zero, Vector3.up, -OrbitSpeed * deltaTime);

            if (isWaitingForView && framing.IsStill)
            {
                isWaitingForView = false;
                Time.timeScale = 1f;
                HoldGame(false);
            }

            KeepFocus();

            if (GameInput.ConfirmPressed)
                Confirm();
            else
                ReadKeys();

            if (Current == ScreenId.Tutorial)
                tutorial.Advance(deltaTime);
            else if (Current == ScreenId.Over)
                WriteResult();
        }

        private void LoadAgain()
        {
            // Only once: the scene goes away at the end of the frame.
            enabled = false;
            Time.timeScale = 1f;
            gameManager.RestartGame();
        }

        private void ReadKeys()
        {
            switch (Current)
            {
                case ScreenId.Play:
                    if (gameManager.GetGameState() == GameManager.GameState.GameOver)
                    {
                        if (GameInput.RestartPressed)
                            Leave(ScreenId.Play);
                        else if (MonolithDirector.Active == null || MonolithDirector.Active.OverTime >= OverDelay)
                            ShowOver();
                    }
                    else if (GameInput.PausePressed)
                    {
                        Pause();
                    }

                    break;
                case ScreenId.Pause:
                    if (GameInput.PausePressed || GameInput.BackPressed)
                        Resume();
                    break;
                case ScreenId.Settings:
                    if (GameInput.BackPressed)
                        CloseSettings();
                    break;
                case ScreenId.Over:
                    if (GameInput.RestartPressed)
                        Leave(ScreenId.Play);
                    break;
                case ScreenId.Tutorial:
                    if (GameInput.NextPressed)
                        tutorial.Next();
                    else if (GameInput.BackPressed)
                        EndTutorial();
                    break;
            }
        }

        private void Confirm()
        {
            if (root.focusController?.focusedElement is not Button button)
                return;

            using NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        /// <summary>One command is always marked, also when a page has just opened or after a click on nothing: arrows and stick start from there.</summary>
        private void KeepFocus()
        {
            if (Current == ScreenId.Play || Current == ScreenId.Tutorial || root.focusController == null || root.focusController.focusedElement != null)
                return;

            Focusable target = lastFocus ?? pages[Current].Query<VisualElement>().Where(element => element is Button or SliderInt && element.focusable).First();
            target?.Focus();
        }
    }
}
