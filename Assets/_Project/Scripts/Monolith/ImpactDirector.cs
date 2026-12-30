using System;
using System.Collections.Generic;
using Services;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Finds out what a ball did by comparing the board before and after its touch, then plays it: rings, dust, chips and short-lived
    /// copies of the blocks that broke, because the real ones are already gone when the frame is drawn.
    /// The listeners only take note. All the work is done in LateUpdate, so an effect can never interrupt a rule.
    /// </summary>
    [DefaultExecutionOrder(45)]
    [DisallowMultipleComponent]
    public sealed class ImpactDirector : MonoBehaviour
    {
        private const int WarmCopies = 48;
        private const float CopyDuration = 0.13f;
        private const float ChipDelay = 0.07f;
        private const int CrowdedGroup = 14;

        private static readonly Color Ivory = MonolithMath.Linear(0xFF, 0xF4, 0xDC);
        private static readonly Color Coral = MonolithMath.Linear(0xF0, 0x60, 0x4A);
        private static readonly Color Dust = MonolithMath.Linear(0xEF, 0xE6, 0xD2);

        /// <summary>A copy of a block that is breaking. Its age is negative while it waits for the wave.</summary>
        private struct Copy
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public int Column;
            public int Row;
            public float Age;
        }

        private struct ChipBurst
        {
            public int Column;
            public float Height;
            public Color Colour;
            public int Count;
            public float Power;
            public float Wait;
        }

        [Tooltip("Mesh del cubo, per le copie dei cubi che si spezzano.")]
        [SerializeField] private Mesh blockMesh;

        [Tooltip("Sistema di particelle delle schegge di smalto.")]
        [SerializeField] private ParticleSystem chips;

        [Tooltip("Schegge per ogni cubo spezzato. Nei gruppi grandi sono di meno, per non coprire la griglia.")]
        [SerializeField] private int chipsPerBlock = 5;

        private readonly BoardReader before = new BoardReader();
        private readonly BoardReader after = new BoardReader();
        private readonly List<ImpactRecord> pending = new List<ImpactRecord>(4);
        private readonly Stack<ImpactRecord> spareRecords = new Stack<ImpactRecord>(4);
        private readonly List<Copy> copies = new List<Copy>(WarmCopies);
        private readonly Stack<Copy> spareCopies = new Stack<Copy>(WarmCopies);
        private readonly List<ChipBurst> bursts = new List<ChipBurst>(WarmCopies);

        private GridSystem gridSystem;
        private GameManager gameManager;
        private BlobManager blobManager;
        private BulletManager bulletManager;

        // Written by the listeners, used in LateUpdate.
        private Vector3 ballPosition;
        private Material ballColour;
        private object lastBall;
        private bool hasLaunch;
        private Vector3 launchPosition;
        private bool hasNewRow;

        private float[] fallWaits = Array.Empty<float>();
        private bool hasFallWaits;

        public static ImpactDirector Active { get; private set; }

        /// <summary>Raised in LateUpdate for every touch of a ball. The record is reused: read it, do not keep it.</summary>
        public event Action<ImpactRecord> Resolved;

        private void Awake()
        {
            for (int i = 0; i < WarmCopies; i++)
                spareCopies.Push(CreateCopy());

            for (int i = 0; i < 2; i++)
                spareRecords.Push(new ImpactRecord());
        }

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        private void Start()
        {
            if (!ServiceLocator.IsRegistered<GridSystem>() || !ServiceLocator.IsRegistered<GameManager>() ||
                !ServiceLocator.IsRegistered<BlobManager>() || !ServiceLocator.IsRegistered<BulletManager>())
                return;

            gridSystem = ServiceLocator.Get<GridSystem>();
            gameManager = ServiceLocator.Get<GameManager>();
            blobManager = ServiceLocator.Get<BlobManager>();
            bulletManager = ServiceLocator.Get<BulletManager>();
            fallWaits = new float[gridSystem.Width];

            bulletManager.OnBulletSpawned += BulletManager_OnBulletSpawned;
            blobManager.OnSpawnNewRow += BlobManager_OnSpawnNewRow;
        }

        private void OnDestroy()
        {
            if (bulletManager is null)
                return;

            bulletManager.OnBulletSpawned -= BulletManager_OnBulletSpawned;
            blobManager.OnSpawnNewRow -= BlobManager_OnSpawnNewRow;
        }

        /// <summary>Seconds that the blocks of a column wait before falling, so that they follow the wave. Valid in the frame of the break.</summary>
        public float FallWait(int column)
        {
            return hasFallWaits && column < fallWaits.Length ? fallWaits[column] : 0f;
        }

        /// <summary>Marks the cells whose blocks are waiting to break: their symbol stays lit until they go.</summary>
        public void AddBreakingBlocks(int[] rowsPerColumn)
        {
            for (int i = 0; i < copies.Count; i++)
                rowsPerColumn[copies[i].Column] |= 1 << copies[i].Row;
        }

        private void BlobManager_OnSpawnNewRow(object sender, EventArgs e) => hasNewRow = true;

        private void BulletManager_OnBulletSpawned(object sender, BaseBullet bullet)
        {
            hasLaunch = true;
            launchPosition = bullet.transform.position;
            bullet.OnCollisionStart += Bullet_OnCollisionStart;
            bullet.OnCollisionEnd += Bullet_OnCollisionEnd;
        }

        // These two run inside the collision of the ball: an exception here would leave the ball alive and the game stuck.
        private void Bullet_OnCollisionStart(object sender, EventArgs e)
        {
            try
            {
                BaseBullet bullet = (BaseBullet)sender;
                ballPosition = bullet.transform.position;
                ballColour = bullet is ColoredBullet coloredBullet ? coloredBullet.GetColorMaterial() : null;
                before.Refresh(gridSystem.GetCellArray());
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void Bullet_OnCollisionEnd(object sender, EventArgs e)
        {
            try
            {
                after.Refresh(gridSystem.GetCellArray());

                ImpactRecord record = spareRecords.Count > 0 ? spareRecords.Pop() : new ImpactRecord();
                bool isOver = gameManager.GetGameState() == GameManager.GameState.GameOver;
                record.Read(before, after, before.ColumnAt(ballPosition), ballColour, isOver);

                // One ball can touch two colliders in the same physics step: a second touch that changes nothing is not an event.
                bool isEcho = ReferenceEquals(sender, lastBall) && record.Outcome == DropOutcome.Floor;
                lastBall = sender;

                if (isEcho)
                    spareRecords.Push(record);
                else
                    pending.Add(record);

                // At once, and not in LateUpdate: no new row can rise in the meantime.
                if (record.Outcome == DropOutcome.Match)
                    gameManager.HoldProgress(BreakDuration(record));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        /// <summary>The whole animation: the wave through the group, the last block that breaks, the ones above that come down.</summary>
        private static float BreakDuration(ImpactRecord record)
        {
            float wave = 0f;

            foreach (float wait in record.LastWait)
                wave = Mathf.Max(wave, wait);

            return wave + CopyDuration + BlockView.FallDelay + BlockView.FallDuration;
        }

        private void LateUpdate()
        {
            float deltaTime = MonolithMath.DeltaTime;
            hasFallWaits = false;

            if (hasLaunch)
            {
                hasLaunch = false;
                PlayRing(MonolithMath.AzimuthOf(launchPosition), MonolithMath.CrownRest + 0.1f, Ivory, 0.5f, 1.1f, 0.3f, 0.6f);
            }

            if (hasNewRow)
            {
                hasNewRow = false;
                PlayRowRing();
            }

            for (int i = 0; i < pending.Count; i++)
            {
                Play(pending[i]);
                Resolved?.Invoke(pending[i]);
                spareRecords.Push(pending[i]);
            }

            pending.Clear();
            MoveCopies(deltaTime);
            EmitBursts(deltaTime);
        }

        private void Play(ImpactRecord record)
        {
            float azimuth = record.Column * 360f / before.Width;
            Color colour = AimGuide.EnamelOf(record.Colour);

            switch (record.Outcome)
            {
                case DropOutcome.Floor:
                    PlayRing(azimuth, record.Surface + 0.03f, colour, 0.3f, 1.1f, 0.5f, 0.9f);
                    AddBurst(record.Column, record.Surface, colour, 7, 0.7f, 0f);
                    break;

                case DropOutcome.Stack:
                    PlayRing(azimuth, record.Surface + 0.03f, colour, 0.5f, 0.95f, 0.3f, 0.55f);
                    PlayDust(azimuth, record.Surface, 6);
                    break;

                case DropOutcome.Match:
                    PlayBreak(record, colour);
                    PlayRing(azimuth, record.Surface + 0.03f, colour, 0.4f, 1.7f, 0.45f, 0.9f);
                    PlayWallRing(azimuth, record.Surface - 0.5f, colour, 1.2f + Mathf.Min(1.6f, record.BrokenCount * 0.12f));
                    break;

                case DropOutcome.Over:
                    PlayRing(azimuth, record.Surface + 0.05f, Coral, 0.4f, 1.8f, 0.6f, 0.9f);
                    break;
            }
        }

        private void PlayBreak(ImpactRecord record, Color colour)
        {
            int count = record.BrokenCount > CrowdedGroup ? Mathf.Min(3, chipsPerBlock) : chipsPerBlock;

            for (int i = 0; i < record.BrokenCount; i++)
            {
                BrokenBlock broken = record.Broken[i];
                ShowCopy(broken, record.Colour);
                AddBurst(broken.Column, broken.Row, colour, count, 1f, broken.Wait + ChipDelay);
            }

            if (!hasFallWaits)
                Array.Clear(fallWaits, 0, fallWaits.Length);

            hasFallWaits = true;

            for (int column = 0; column < fallWaits.Length; column++)
                fallWaits[column] = Mathf.Max(fallWaits[column], record.LastWait[column]);
        }

        // ---- copies of the broken blocks

        private Copy CreateCopy()
        {
            GameObject copy = new GameObject("Broken Block");
            copy.SetActive(false);
            copy.transform.SetParent(transform, false);
            copy.AddComponent<MeshFilter>().sharedMesh = blockMesh;
            return new Copy { Transform = copy.transform, Renderer = copy.AddComponent<MeshRenderer>() };
        }

        private void ShowCopy(in BrokenBlock broken, Material material)
        {
            Copy copy = spareCopies.Count > 0 ? spareCopies.Pop() : CreateCopy();
            copy.Column = broken.Column;
            copy.Row = broken.Row;
            copy.Age = -broken.Wait;
            copy.Renderer.sharedMaterial = material;
            copy.Transform.gameObject.SetActive(true);
            copies.Add(copy);
        }

        private void MoveCopies(float deltaTime)
        {
            for (int i = copies.Count - 1; i >= 0; i--)
            {
                Copy copy = copies[i];
                copy.Age += deltaTime;

                if (copy.Age > CopyDuration)
                {
                    copy.Transform.gameObject.SetActive(false);
                    spareCopies.Push(copy);
                    copies[i] = copies[copies.Count - 1];
                    copies.RemoveAt(copies.Count - 1);
                    continue;
                }

                // It leaves the wall by 0.12 cells, which also makes it flash in the shader, and shrinks at the very end.
                float t = Mathf.Max(0f, copy.Age) / CopyDuration;
                float squared = t * t;
                Vector3 outwards = MonolithMath.Outwards(copy.Column * 360f / before.Width);
                Vector3 position = outwards * (MonolithMath.WallRadius + 0.12f * t) + Vector3.up * (copy.Row + 0.5f);
                copy.Transform.SetPositionAndRotation(position, Quaternion.LookRotation(outwards));
                copy.Transform.localScale = Vector3.one * (1f + 0.05f * t - 0.55f * squared * squared * squared);
                copies[i] = copy;
            }
        }

        // ---- chips of enamel

        private void AddBurst(int column, float height, Color colour, int count, float power, float wait)
        {
            bursts.Add(new ChipBurst { Column = column, Height = height, Colour = colour, Count = count, Power = power, Wait = wait });
        }

        private void EmitBursts(float deltaTime)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                ChipBurst burst = bursts[i];
                burst.Wait -= deltaTime;

                if (burst.Wait > 0f)
                {
                    bursts[i] = burst;
                    continue;
                }

                bursts[i] = bursts[bursts.Count - 1];
                bursts.RemoveAt(bursts.Count - 1);

                if (chips == null)
                    continue;

                for (int k = 0; k < burst.Count; k++)
                    EmitChip(burst);
            }
        }

        private void EmitChip(in ChipBurst burst)
        {
            Vector3 outwards = MonolithMath.Outwards(burst.Column * 360f / before.Width);
            Vector3 across = new Vector3(-outwards.z, 0f, outwards.x);
            float side = EffectRandom.Value - 0.5f;

            ParticleSystem.EmitParams chip = new ParticleSystem.EmitParams
            {
                position = outwards * 4.5f + across * (side * 0.8f) + Vector3.up * (burst.Height + 0.5f + (EffectRandom.Value - 0.5f) * 0.7f),
                velocity = outwards * ((1.6f + EffectRandom.Value * 2.6f) * burst.Power) +
                           across * (side * 4.2f * burst.Power) +
                           Vector3.up * (1.2f + EffectRandom.Value * 3f * burst.Power),
                startSize = 0.12f + EffectRandom.Value * 0.16f,
                startLifetime = 0.55f + EffectRandom.Value * 0.35f,
                rotation3D = new Vector3(EffectRandom.Value * 360f, EffectRandom.Value * 360f, 0f),
                angularVelocity3D = EffectRandom.OnUnitSphere * (7f * Mathf.Rad2Deg),
                // The renderer turns particle colours from sRGB to linear.
                startColor = Color.Lerp(burst.Colour, Ivory, EffectRandom.Value * 0.25f).gamma
            };

            chips.Emit(chip, 1);
        }

        // ---- rings and dust

        private static void PlayRing(float azimuth, float height, Color colour, float from, float to, float duration, float opacity)
        {
            Play(new TimedMark
            {
                Mark = new Mark
                {
                    Centre = MonolithMath.Outwards(azimuth) * MonolithMath.WallRadius + Vector3.up * height,
                    Azimuth = azimuth,
                    Shape = MarkShape.EnergyRing,
                    Colour = MonolithMath.Scale(colour, 1.4f),
                    Opacity = opacity
                },
                Duration = duration,
                StartSize = from,
                EndSize = to
            });
        }

        private static void PlayWallRing(float azimuth, float height, Color colour, float to)
        {
            Play(new TimedMark
            {
                Mark = new Mark
                {
                    Centre = MonolithMath.Outwards(azimuth) * 4.56f + Vector3.up * height,
                    Azimuth = azimuth,
                    IsUpright = true,
                    Shape = MarkShape.EnergyRing,
                    Colour = MonolithMath.Scale(colour, 1.4f),
                    Opacity = 0.8f
                },
                Duration = 0.5f,
                StartSize = 0.5f,
                EndSize = to
            });
        }

        /// <summary>A new row sends a wide, faint ring over the water.</summary>
        private static void PlayRowRing()
        {
            Play(new TimedMark
            {
                Mark = new Mark
                {
                    Centre = new Vector3(0f, -2.36f, 0f),
                    Shape = MarkShape.Ring,
                    Parameter = 0.006f,
                    Colour = Ivory,
                    Opacity = 0.35f
                },
                Duration = 1.1f,
                StartSize = 8.6f,
                EndSize = 11.5f
            });
        }

        private static void PlayDust(float azimuth, float height, int count)
        {
            Vector3 outwards = MonolithMath.Outwards(azimuth);
            Vector3 across = new Vector3(-outwards.z, 0f, outwards.x);

            for (int i = 0; i < count; i++)
            {
                float side = (i / Mathf.Max(1f, count - 1f) - 0.5f) * 1.1f;

                Play(new TimedMark
                {
                    Mark = new Mark
                    {
                        Centre = outwards * 4.62f + across * side + Vector3.up * (height + 0.08f),
                        Azimuth = azimuth,
                        IsUpright = true,
                        Shape = MarkShape.Dust,
                        Colour = Dust,
                        Opacity = 0.34f
                    },
                    Duration = 0.42f + EffectRandom.Value * 0.2f,
                    StartSize = 0.08f,
                    EndSize = 0.24f + EffectRandom.Value * 0.14f,
                    Rise = 0.16f
                });
            }
        }

        private static void Play(in TimedMark mark)
        {
            if (MarkBatch.Active != null)
                MarkBatch.Active.Play(mark);
        }
    }
}
