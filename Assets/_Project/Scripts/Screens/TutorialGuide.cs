using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// The lessons of the tutorial, on the real game. A lesson ends by itself when the player has done what it asks, or with "Avanti".
    /// The first one has no balls, and new rows arrive only in the last one.
    /// </summary>
    internal sealed class TutorialGuide
    {
        private enum Goal
        {
            Turn,
            Land,
            Match,
            Shift,
            FastFall,
            None
        }

        private const int TurnsToLearn = 4;
        private const int HighestColumn = 10;
        private const float PauseAfterGoal = 0.9f;

        private static readonly Goal[] Goals = { Goal.Turn, Goal.Land, Goal.Match, Goal.Shift, Goal.FastFall, Goal.None };
        private static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");
        private static readonly int GlyphId = Shader.PropertyToID("_Glyph");

        private readonly GameManager gameManager;
        private readonly BulletManager bulletManager;
        private readonly BlobManager blobManager;
        private readonly ColoredMaterialListSO colours;
        private readonly Sprite[] glyphs;
        private readonly Action stageBoard;

        private readonly VisualElement steps;
        private readonly VisualElement lesson;
        private readonly VisualElement demo;
        private readonly GesturePicture gesture;
        private readonly Label title;
        private readonly Label text;
        private readonly Button next;
        private readonly Label nextKey;
        private readonly Label skipKey;

        private int index = -1;
        private int progress;
        private float timeAfterGoal = -1f;
        private InputScheme scheme;

        public TutorialGuide(VisualElement page, GameManager gameManager, BulletManager bulletManager, BlobManager blobManager,
            ColoredMaterialListSO colours, Sprite[] glyphs, GesturePicture gesture, Action stageBoard)
        {
            this.gameManager = gameManager;
            this.bulletManager = bulletManager;
            this.blobManager = blobManager;
            this.colours = colours;
            this.glyphs = glyphs;
            this.gesture = gesture;
            this.stageBoard = stageBoard;

            steps = page.Q("lessonSteps");
            lesson = page.Q("lesson");
            demo = page.Q("lessonDemo");
            title = page.Q<Label>("lessonTitle");
            text = page.Q<Label>("lessonText");
            next = page.Q<Button>("lessonNext");
            nextKey = page.Q<Label>("lessonNextKey");
            skipKey = page.Q<Label>("lessonSkipKey");

            for (int i = 0; i < Goals.Length; i++)
            {
                var step = new VisualElement { pickingMode = PickingMode.Ignore };
                step.AddToClassList("step");
                step.AddToClassList("step--" + (i + 1));
                steps.Add(step);
            }
        }

        /// <summary>Raised after the last lesson.</summary>
        public event Action Finished;

        public int Index => index;

        public void Begin()
        {
            gameManager.OnActiveColumnChanged += GameManager_OnActiveColumnChanged;
            bulletManager.OnBulletSpawned += BulletManager_OnBulletSpawned;

            if (ImpactDirector.Active != null)
                ImpactDirector.Active.Resolved += Impacts_Resolved;

            Open(0);
        }

        public void End()
        {
            if (index < 0)
                return;

            index = -1;
            gesture.Show(GesturePicture.Gesture.None);
            gameManager.OnActiveColumnChanged -= GameManager_OnActiveColumnChanged;
            bulletManager.OnBulletSpawned -= BulletManager_OnBulletSpawned;

            if (ImpactDirector.Active != null)
                ImpactDirector.Active.Resolved -= Impacts_Resolved;
        }

        public void Next()
        {
            if (index + 1 < Goals.Length)
                Open(index + 1);
            else
                Finished?.Invoke();
        }

        public void Advance(float deltaTime)
        {
            if (index < 0)
                return;

            if (scheme != GameInput.Scheme)
                Write();

            if (Goals[index] == Goal.FastFall && bulletManager.CurrentBullet != null && bulletManager.CurrentBullet.IsFastFalling)
                Count(Goal.FastFall, 1);

            KeepBoardLow();

            if (timeAfterGoal < 0f)
                return;

            timeAfterGoal += deltaTime;

            if (timeAfterGoal >= PauseAfterGoal)
                Next();
        }

        /// <summary>Nobody loses during the tutorial: a tower that grows too much is replaced by a low one.</summary>
        private void KeepBoardLow()
        {
            MonolithDirector director = MonolithDirector.Active;
            bool isCalm = gameManager.GetGameState() == GameManager.GameState.Running && !gameManager.IsProgressHeld && bulletManager.CurrentBullet == null;

            if (isCalm && director != null && director.Board.Top > HighestColumn)
                stageBoard();
        }

        private void Open(int lessonIndex)
        {
            index = lessonIndex;
            progress = 0;
            timeAfterGoal = -1f;
            bulletManager.IsLaunchHeld = Goals[index] == Goal.Turn;
            gameManager.AreStepsHeld = Goals[index] != Goal.None;

            for (int i = 0; i < steps.childCount; i++)
                steps[i].EnableInClassList("step--done", i <= index);

            Write();

            // Out and in again: the new text settles like a new page.
            lesson.RemoveFromClassList("settle");
            lesson.style.opacity = 0f;
            lesson.schedule.Execute(() =>
            {
                lesson.style.opacity = StyleKeyword.Null;
                lesson.AddToClassList("settle");
            }).StartingIn(30);
        }

        private void Write()
        {
            scheme = GameInput.Scheme;
            bool isGamepad = scheme == InputScheme.Gamepad;
            title.text = ScreenTexts.LessonTitle(index);
            text.text = ScreenTexts.Lesson(index, scheme, blobManager.RowInterval);
            next.text = index == Goals.Length - 1 ? ScreenTexts.StartPlaying : ScreenTexts.Next;
            nextKey.text = isGamepad ? "Start" : "Invio";
            skipKey.text = isGamepad ? "B" : "Esc";

            demo.Clear();
            Goal goal = Goals[index];
            bool isTouch = scheme == InputScheme.Touch;

            // A finger has no keys to show: its gestures are drawn over the tower.
            gesture.Show(!isTouch ? GesturePicture.Gesture.None
                : goal is Goal.Turn or Goal.Shift ? GesturePicture.Gesture.Sideways
                : goal is Goal.Land or Goal.FastFall ? GesturePicture.Gesture.Down : GesturePicture.Gesture.None);

            switch (goal)
            {
                case Goal.Turn when !isTouch:
                case Goal.Shift when !isTouch:
                    AddKeys(isGamepad ? new[] { "Levetta sinistra" } : new[] { "A", "D" });
                    break;
                case Goal.Land when !isTouch:
                case Goal.FastFall when !isTouch:
                    AddKeys(isGamepad ? new[] { "A" } : new[] { "Spazio", "Clic" });
                    break;
                case Goal.Match:
                    AddBalls();
                    break;
            }

            demo.EnableInClassList("is-hidden", demo.childCount == 0);
        }

        private void AddKeys(params string[] names)
        {
            foreach (string name in names)
            {
                var key = new Label(name);
                key.AddToClassList("key");
                demo.Add(key);
            }
        }

        /// <summary>The colours in play, read from the materials of the blocks.</summary>
        private void AddBalls()
        {
            foreach (Material material in colours.coloredMaterialList)
            {
                Color enamel = material.GetColor(BaseColourId);
                int glyph = Mathf.RoundToInt(material.GetFloat(GlyphId)) - 1;

                var ball = new VisualElement();
                ball.AddToClassList("ball");
                ball.style.unityBackgroundImageTintColor = enamel;

                var symbol = new VisualElement();
                symbol.AddToClassList("ball__symbol");
                symbol.style.backgroundImage = new StyleBackground(glyphs[glyph]);
                symbol.style.unityBackgroundImageTintColor = MonolithHud.InkFor(enamel);

                ball.Add(symbol);
                demo.Add(ball);
            }
        }

        private void Count(Goal goal, int needed)
        {
            if (Goals[index] != goal || timeAfterGoal >= 0f)
                return;

            if (++progress >= needed)
                timeAfterGoal = 0f;
        }

        private void GameManager_OnActiveColumnChanged(object sender, EventArgs e)
        {
            Count(Goal.Turn, TurnsToLearn);

            if (bulletManager.CurrentBullet != null && !bulletManager.CurrentBullet.IsFastFalling)
                Count(Goal.Shift, 1);
        }

        private void BulletManager_OnBulletSpawned(object sender, BaseBullet bullet) => bullet.OnCollisionEnd += Bullet_OnCollisionEnd;

        private void Bullet_OnCollisionEnd(object sender, EventArgs e)
        {
            if (index >= 0)
                Count(Goal.Land, 1);
        }

        private void Impacts_Resolved(ImpactRecord record)
        {
            if (record.Outcome == DropOutcome.Match)
                Count(Goal.Match, 1);
        }
    }
}
