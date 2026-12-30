using System;
using Services;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Reads the game once per frame, keeps the smoothed state of the picture and is the only one that writes the shader globals.
    /// It never decides anything: without it the rules work in the same way.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class MonolithDirector : MonoBehaviour
    {
        private const int Columns = 20;
        private const int AttentionHeight = 10;
        private const int CriticalHeight = 12;

        private const float RiseDuration = 0.42f;
        private const float DangerSmoothing = 0.7f;
        private const float DangerWhenOver = 0.6f;
        private const float PulseDuration = 0.16f;

        // The ring on the crown beats every 2.6 seconds at attention and once per second at critical. In radians per second.
        private const float RingSpeedAtAttention = 2.4f;
        private const float RingSpeedAtCritical = 6.4f;

        // Darkening of the borders added by the danger: 0.09 at attention, 0.16 more at critical.
        private const float VignetteAtAttention = 0.09f;
        private const float VignetteAtCritical = 0.16f;
        private const float ReferenceAspect = 16f / 9f;

        private static readonly int CamDirId = Shader.PropertyToID("_MonoCamDir");
        private static readonly int CamRightId = Shader.PropertyToID("_MonoCamRight");
        private static readonly int AmbientId = Shader.PropertyToID("_MonoAmb");
        private static readonly int BackgroundId = Shader.PropertyToID("_MonoBg");
        private static readonly int BackgroundStopId = Shader.PropertyToID("_MonoBgStop");
        private static readonly int DiscId = Shader.PropertyToID("_MonoDisc");
        private static readonly int DiscColourId = Shader.PropertyToID("_MonoDiscColor");
        private static readonly int FogId = Shader.PropertyToID("_MonoFog");
        private static readonly int FogYId = Shader.PropertyToID("_MonoFogY");
        private static readonly int FogColourId = Shader.PropertyToID("_MonoFogColor");
        private static readonly int GlowId = Shader.PropertyToID("_MonoGlow");
        private static readonly int WarningId = Shader.PropertyToID("_MonoWarn");
        private static readonly int HeightsId = Shader.PropertyToID("_MonoHeights");
        private static readonly int LitId = Shader.PropertyToID("_MonoLit");
        private static readonly int AimId = Shader.PropertyToID("_MonoAim");
        private static readonly int ActiveId = Shader.PropertyToID("_MonoActive");
        private static readonly int StateId = Shader.PropertyToID("_MonoState");
        private static readonly int TimeId = Shader.PropertyToID("_MonoTime");
        private static readonly int ToneId = Shader.PropertyToID("_MonoTone");

        [Tooltip("Colori e luci dell'ambiente.")]
        [SerializeField] private MonolithPalette palette;

        [Tooltip("La camera virtuale che gira intorno alla torre. Luce e sfondo la seguono.")]
        [SerializeField] private Transform view;

        [Tooltip("Luce direzionale: gira insieme alla camera, così la torre è sempre illuminata allo stesso modo.")]
        [SerializeField] private Light sun;

        [Tooltip("Volume che scurisce i bordi quando la torre è quasi piena. Il suo peso segue il pericolo.")]
        [SerializeField] private Volume dangerVolume;

        [Tooltip("Mostra dove cadrà la sfera e che cosa succederà.")]
        [SerializeField] private bool showAim = true;

        private readonly Vector4[] ambient = new Vector4[6];
        private readonly Vector4[] background = new Vector4[4];
        private readonly Vector4[] glow = new Vector4[MonolithPalette.GlowChannels];
        private readonly Vector4[] warnings = new Vector4[3];
        private readonly float[] heights = new float[Columns];
        private readonly float[] lit = new float[Columns];
        private readonly int[] litRows = new int[Columns];

        private GridSystem gridSystem;
        private GameManager gameManager;
        private BlobManager blobManager;
        private BulletManager bulletManager;

        // Written by the listeners, used in LateUpdate.
        private bool hasNewRow;
        private bool hasGameOver;
        private bool hasBallAtGameOver;
        private Vector3 ballAtGameOver;

        private float rise;
        private float overTime = -1f;
        private float ringPhase;
        private Camera screenCamera;

        public static MonolithDirector Active { get; private set; }

        public BoardReader Board { get; } = new BoardReader();
        public MonolithPalette Palette => palette;

        /// <summary>True when the managers of the game are there and the board has been read.</summary>
        public bool IsPlaying { get; private set; }
        public bool IsOver { get; private set; }

        /// <summary>False behind the menu: no aim and no balls on the crown, only the tower.</summary>
        public bool ShowsPlay { get; set; } = true;

        /// <summary>Seconds since the game over, or -1.</summary>
        public float OverTime => overTime;
        public int OverColumn { get; private set; }

        /// <summary>How far below its place the whole stack is drawn while a new row rises: 1 = one cell, 0 = in place.</summary>
        public float Lift { get; private set; }

        /// <summary>0 stable, 1 attention, 2 critical.</summary>
        public int DangerLevel { get; private set; }

        /// <summary>The same scale as DangerLevel, smoothed.</summary>
        public float Danger { get; private set; }

        public float VisualTime { get; private set; }
        public float RowFill { get; private set; }
        public float TimeToNextRow { get; private set; }

        /// <summary>Direction from the tower to the camera, in degrees on the ground plane.</summary>
        public float ViewAzimuth { get; private set; }
        public Vector3 ViewRight { get; private set; } = Vector3.right;

        public int ActiveColumn { get; private set; }

        /// <summary>The ball in flight, or null.</summary>
        public ColoredBullet Ball { get; private set; }

        /// <summary>Colour of the ball that the player is aiming or following. Null when it is not known yet.</summary>
        public Material AimColour { get; private set; }
        public int AimColumn { get; private set; }
        public DropOutcome AimOutcome { get; private set; }
        public float AimStrength { get; private set; }

        /// <summary>1 when the active column changes, then quickly 0.</summary>
        public float AimPulse { get; private set; }

        private void OnEnable()
        {
            Active = this;
            Publish();
        }

        private void OnDisable()
        {
            if (Active == this)
                Active = null;

            // Zero tells the shaders to use their own defaults.
            Shader.SetGlobalVector(ToneId, Vector4.zero);
        }

        private void Start()
        {
            if (!Application.isPlaying)
                return;

            screenCamera = Camera.main;

            if (!ServiceLocator.IsRegistered<GridSystem>() || !ServiceLocator.IsRegistered<GameManager>() ||
                !ServiceLocator.IsRegistered<BlobManager>() || !ServiceLocator.IsRegistered<BulletManager>())
            {
                Debug.LogWarning("MonolithDirector: the managers of the game are missing, only the scenery is drawn.", this);
                return;
            }

            gridSystem = ServiceLocator.Get<GridSystem>();
            gameManager = ServiceLocator.Get<GameManager>();
            blobManager = ServiceLocator.Get<BlobManager>();
            bulletManager = ServiceLocator.Get<BulletManager>();

            blobManager.OnSpawnNewRow += BlobManager_OnSpawnNewRow;
            bulletManager.OnBulletSpawned += BulletManager_OnBulletSpawned;
            gameManager.OnGameOver += GameManager_OnGameOver;
        }

        private void OnDestroy()
        {
            if (gameManager is null)
                return;

            blobManager.OnSpawnNewRow -= BlobManager_OnSpawnNewRow;
            bulletManager.OnBulletSpawned -= BulletManager_OnBulletSpawned;
            gameManager.OnGameOver -= GameManager_OnGameOver;
        }

        private void LateUpdate()
        {
            if (gridSystem != null && gridSystem.GetCellArray() != null)
                Advance(MonolithMath.DeltaTime);

            Publish();
        }

        private void BlobManager_OnSpawnNewRow(object sender, EventArgs e) => hasNewRow = true;

        private void BulletManager_OnBulletSpawned(object sender, BaseBullet bullet)
        {
            Ball = bullet as ColoredBullet;
            bullet.OnCollisionEnd += Bullet_OnCollisionEnd;
        }

        private void Bullet_OnCollisionEnd(object sender, EventArgs e)
        {
            // The object lives until the end of the frame, but the flight is over.
            if (ReferenceEquals(sender, Ball))
                Ball = null;
        }

        private void GameManager_OnGameOver(object sender, EventArgs e)
        {
            hasGameOver = true;
            hasBallAtGameOver = Ball != null;

            if (hasBallAtGameOver)
                ballAtGameOver = Ball.transform.position;
        }

        private void Advance(float deltaTime)
        {
            Board.Refresh(gridSystem.GetCellArray());
            IsPlaying = Board.IsReady;
            IsOver = gameManager.GetGameState() == GameManager.GameState.GameOver;

            AdvanceRise(deltaTime);
            AdvanceDanger(deltaTime);
            AdvanceGameOver(deltaTime);
            AdvanceAim(deltaTime);
            CollectLitBlocks();
        }

        private void AdvanceRise(float deltaTime)
        {
            if (hasNewRow)
            {
                hasNewRow = false;
                rise = 0f;
            }

            rise = Mathf.Min(1f, rise + deltaTime / RiseDuration);
            Lift = 1f - MonolithMath.OutCubic(rise);

            TimeToNextRow = blobManager.TimeToNextRow;
            float interval = blobManager.RowInterval;
            RowFill = IsOver || interval <= 0f ? 0f : Mathf.Clamp01(1f - TimeToNextRow / interval);
        }

        private void AdvanceDanger(float deltaTime)
        {
            DangerLevel = Board.Top >= CriticalHeight ? 2 : Board.Top >= AttentionHeight ? 1 : 0;
            Danger = MonolithMath.Damp(Danger, IsOver ? DangerWhenOver : DangerLevel, DangerSmoothing, deltaTime);
            float airTime = MonolithMath.UnscaledDeltaTime;
            VisualTime += airTime * (1f + Danger * 0.5f);

            // The phase is added up. Time multiplied by a speed that is changing would make the ring flicker, more and more as the game goes on.
            float ringSpeed = Mathf.Lerp(RingSpeedAtAttention, RingSpeedAtCritical, MonolithMath.InOut(Danger - 1f));
            ringPhase = Mathf.Repeat(ringPhase + airTime * ringSpeed, 2f * Mathf.PI);
        }

        private void AdvanceGameOver(float deltaTime)
        {
            if (hasGameOver)
            {
                hasGameOver = false;
                overTime = 0f;
                OverColumn = FindFullColumn();
            }
            else if (IsOver)
            {
                overTime = Mathf.Max(0f, overTime) + deltaTime;
            }
        }

        /// <summary>The column that ended the game: the one under the ball if it is full, otherwise the first full one.</summary>
        private int FindFullColumn()
        {
            if (hasBallAtGameOver)
            {
                int column = Board.ColumnAt(ballAtGameOver);

                if (Board.HeightOf(column) >= Board.Height)
                    return column;
            }

            for (int column = 0; column < Board.Width; column++)
            {
                if (Board.HeightOf(column) == Board.Top)
                    return column;
            }

            return 0;
        }

        private void AdvanceAim(float deltaTime)
        {
            Transform activeCell = gameManager.GetActiveColumnTransform();
            int column = activeCell != null ? Board.ColumnAt(activeCell.position) : ActiveColumn;

            if (column != ActiveColumn)
            {
                ActiveColumn = column;
                AimPulse = 1f;
            }

            AimPulse = Mathf.Max(0f, AimPulse - deltaTime / PulseDuration);

            bool isFlying = Ball != null;
            AimColumn = isFlying ? Board.ColumnAt(Ball.transform.position) : ActiveColumn;
            AimColour = isFlying ? Ball.GetColorMaterial() : bulletManager.CurrentBallMaterial;
            AimOutcome = Board.Predict(AimColumn, AimColour);
            AimStrength = !showAim || !ShowsPlay || IsOver ? 0f : isFlying ? 0.75f : 1f;
        }

        /// <summary>The blocks that would break light their symbol, and so do the ones that are breaking.</summary>
        private void CollectLitBlocks()
        {
            Array.Clear(litRows, 0, litRows.Length);

            if (AimStrength > 0f && AimOutcome == DropOutcome.Match && rise > 0.9f)
            {
                int count = Board.CollectGroup(AimColumn, Board.HeightOf(AimColumn) - 1);

                for (int i = 0; i < count; i++)
                    litRows[Board.GroupColumn(i)] |= 1 << Board.GroupRow(i);
            }

            if (ImpactDirector.Active != null)
                ImpactDirector.Active.AddBreakingBlocks(litRows);
        }

        private void Publish()
        {
            if (palette == null)
                return;

            PublishPalette();
            PublishView();
            PublishState();
        }

        private void PublishPalette()
        {
            ambient[0] = palette.ambientRight.ToLinear();
            ambient[1] = palette.ambientLeft.ToLinear();
            ambient[2] = palette.ambientUp.ToLinear();
            ambient[3] = palette.ambientDown.ToLinear();
            ambient[4] = palette.ambientFront.ToLinear();
            ambient[5] = palette.ambientBack.ToLinear();
            Shader.SetGlobalVectorArray(AmbientId, ambient);

            for (int i = 0; i < background.Length; i++)
                background[i] = palette.background[i].linear;

            Shader.SetGlobalVectorArray(BackgroundId, background);
            Shader.SetGlobalVector(BackgroundStopId, palette.backgroundStops);
            Shader.SetGlobalVector(DiscId, palette.disc);
            Shader.SetGlobalVector(DiscColourId, palette.discColour.linear);

            Shader.SetGlobalVector(FogId, palette.mistByDistance);
            Shader.SetGlobalVector(FogYId, palette.mistByHeight);
            Shader.SetGlobalVector(FogColourId, palette.mistColour.linear);

            for (int i = 0; i < glow.Length; i++)
                glow[i] = palette.glow[i].ToLinear();

            Shader.SetGlobalVectorArray(GlowId, glow);

            for (int i = 0; i < warnings.Length; i++)
                warnings[i] = palette.warnings[i].ToLinear();

            Shader.SetGlobalVectorArray(WarningId, warnings);
            Shader.SetGlobalVector(ToneId, new Vector4(palette.neutral, palette.blockGain, palette.enamelLift, 0f));
        }

        private void PublishView()
        {
            if (view != null)
            {
                Vector3 towardsCamera = -view.forward;
                ViewAzimuth = MonolithMath.AzimuthOf(towardsCamera);
                ViewRight = view.right;
                Shader.SetGlobalVector(CamDirId, towardsCamera);
                Shader.SetGlobalVector(CamRightId, ViewRight);
            }

            if (sun == null)
                return;

            float elevation = palette.sunElevation * Mathf.Deg2Rad;
            Vector3 towardsSun = MonolithMath.Outwards(ViewAzimuth - palette.sunAzimuth) * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
            Quaternion rotation = Quaternion.LookRotation(-towardsSun);

            // Written only when it changes: in the Editor the scene stays clean.
            if (Quaternion.Angle(sun.transform.rotation, rotation) > 0.01f)
                sun.transform.rotation = rotation;

            if (sun.color != palette.sun.colour)
                sun.color = palette.sun.colour;

            if (!Mathf.Approximately(sun.intensity, palette.sun.strength))
                sun.intensity = palette.sun.strength;
        }

        private void PublishState()
        {
            for (int column = 0; column < Columns; column++)
            {
                heights[column] = column < Board.Width ? Board.HeightOf(column) : 0f;
                lit[column] = litRows[column];
            }

            float attention = Mathf.Min(1f, Danger);
            float critical = Mathf.Max(0f, Danger - 1f);

            // Only the scenery gets darker: the blocks keep their colour.
            float dim = 1f - 0.07f * attention - 0.13f * critical - (IsOver ? 0.1f : 0f);
            float wind = 1f + 1.1f * Danger;
            float aimHeight = Board.IsReady ? Board.HeightOf(AimColumn) - Lift : 0f;

            Shader.SetGlobalFloatArray(HeightsId, heights);
            Shader.SetGlobalFloatArray(LitId, lit);
            Shader.SetGlobalVector(AimId, new Vector4(aimHeight, IsPlaying ? AimStrength : 0f, ringPhase, 0f));
            Shader.SetGlobalFloat(ActiveId, AimColumn);
            Shader.SetGlobalVector(StateId, new Vector4(RowFill, Danger, dim, wind));
            Shader.SetGlobalVector(TimeId, new Vector4(VisualTime, overTime, OverColumn, Lift));

            if (dangerVolume != null && Application.isPlaying)
            {
                float aspect = screenCamera != null ? screenCamera.aspect : ReferenceAspect;
                dangerVolume.weight = VignetteWeight(palette.vignette, VignetteAtAttention * attention + VignetteAtCritical * critical, aspect);
            }
        }

        /// <summary>
        /// The darkening of URP's vignette grows with the square of its intensity, and the volume blends the intensity:
        /// this is the weight that gives the wanted darkening between the two profiles. The vignette is "rounded", so it also grows with the
        /// width of the screen: beyond 16:9 the intensity goes down by as much, or the sides would become black.
        /// </summary>
        public static float VignetteWeight(float resting, float added, float aspect)
        {
            float narrowing = Mathf.Min(1f, ReferenceAspect / Mathf.Max(aspect, 0.1f));
            float from = VignetteIntensity(resting);
            float to = VignetteIntensity(resting + VignetteAtAttention + VignetteAtCritical);
            return Mathf.InverseLerp(from, to, VignetteIntensity(resting + added) * narrowing);
        }

        /// <summary>Intensity of URP's vignette, up to a constant, that darkens the corners by this much.</summary>
        public static float VignetteIntensity(float darkening)
        {
            return Mathf.Sqrt(-Mathf.Log(1f - Mathf.Clamp(darkening, 0f, 0.95f)));
        }
    }
}
