using System;
using Services;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// A proposal for the score: the game has none yet. It only watches, so switching this component off changes nothing in the rules.
    /// A broken group of n blocks is worth 5 * n * n, every new row survived is worth 25. The best score is kept in PlayerPrefs.
    /// </summary>
    [DefaultExecutionOrder(58)]
    [DisallowMultipleComponent]
    public sealed class ScoreKeeper : MonoBehaviour
    {
        public const string BestKey = "rotb.best";

        [Tooltip("Punti di un gruppo: questo numero per il quadrato dei cubi spezzati.")]
        [SerializeField] private int pointsPerGroup = 5;

        [Tooltip("Punti per ogni nuova riga a cui si sopravvive.")]
        [SerializeField] private int pointsPerRow = 25;

        private ImpactDirector impacts;
        private BlobManager blobManager;
        private GameManager gameManager;
        private int survivedRows;
        private int savedBest;
        private bool isOver;

        public static ScoreKeeper Active { get; private set; }

        public int Score { get; private set; }

        /// <summary>The best score ever, this game included.</summary>
        public int Best { get; private set; }

        /// <summary>The best score before this game.</summary>
        public int PreviousBest { get; private set; }

        /// <summary>Raised when a group breaks: points gained, blocks broken.</summary>
        public event Action<int, int> Gained;

        public static int PointsOf(int brokenBlocks, int pointsPerGroup) => pointsPerGroup * brokenBlocks * brokenBlocks;

        private void Awake() => Best = PreviousBest = savedBest = PlayerPrefs.GetInt(BestKey, 0);

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        private void Start()
        {
            impacts = ImpactDirector.Active;

            if (impacts != null)
                impacts.Resolved += Impacts_Resolved;

            if (ServiceLocator.IsRegistered<BlobManager>())
            {
                blobManager = ServiceLocator.Get<BlobManager>();
                blobManager.OnSpawnNewRow += BlobManager_OnSpawnNewRow;
            }

            if (ServiceLocator.IsRegistered<GameManager>())
            {
                gameManager = ServiceLocator.Get<GameManager>();
                gameManager.OnGameOver += GameManager_OnGameOver;
            }
        }

        private void OnDestroy()
        {
            if (impacts is not null)
                impacts.Resolved -= Impacts_Resolved;

            if (blobManager is not null)
                blobManager.OnSpawnNewRow -= BlobManager_OnSpawnNewRow;

            if (gameManager is not null)
                gameManager.OnGameOver -= GameManager_OnGameOver;

            // The game can also be closed in the middle of the best run.
            SaveBest();
        }

        private void Impacts_Resolved(ImpactRecord record)
        {
            if (!isActiveAndEnabled || record.Outcome != DropOutcome.Match)
                return;

            int points = PointsOf(record.BrokenCount, pointsPerGroup);
            Add(points);
            Gained?.Invoke(points, record.BrokenCount);
        }

        private void BlobManager_OnSpawnNewRow(object sender, EventArgs e) => survivedRows++;

        private void GameManager_OnGameOver(object sender, EventArgs e) => isOver = true;

        private void LateUpdate()
        {
            if (survivedRows > 0)
            {
                Add(survivedRows * pointsPerRow);
                survivedRows = 0;
            }

            // On every frame, because a ball that was still falling when a new row ended the game can break one more group.
            if (isOver)
                SaveBest();
        }

        private void Add(int points)
        {
            Score += points;
            Best = Mathf.Max(Best, Score);
        }

        private void SaveBest()
        {
            if (Best <= savedBest)
                return;

            savedBest = Best;
            PlayerPrefs.SetInt(BestKey, Best);
            PlayerPrefs.Save();
        }
    }
}
