using Services;
using System;
using UnityEngine;

public class BulletManager : MonoRegistrable
{

    public event EventHandler<BaseBullet> OnBulletSpawned;
    public event EventHandler OnBallQueueChanged;

    [SerializeField] BulletListSO bulletListSO;

    [Tooltip("Facoltativo. Se assegnato, il colore della sfera viene estratto prima del lancio e si conosce anche quella successiva. Vuoto: colore estratto al lancio.")]
    [SerializeField] private ColoredMaterialListSO previewColorList;

    private GridSystem gridSystem;
    private GameManager gameManager;

    /// <summary>Colour of the ball that the next launch will drop. Null when no preview list is assigned.</summary>
    public Material CurrentBallMaterial { get; private set; }

    /// <summary>Colour of the ball after the current one. Null when no preview list is assigned.</summary>
    public Material NextBallMaterial { get; private set; }

    /// <summary>True when Space would launch a ball right now.</summary>
    public bool CanShoot => !isBulletRunning && gameManager != null && gameManager.GetGameState() == GameManager.GameState.Running;

    private bool isBulletRunning = false;
    //private bool isGamePaused = false;

    private void Awake()
    {
        ServiceLocator.Register(this);
    }

    private void Start()
    {
        gridSystem = ServiceLocator.Get<GridSystem>();
        gameManager = ServiceLocator.Get<GameManager>();

        //gameManager.OnGameStateChanged += GameManager_OnGameStateChanged;

        if (previewColorList != null)
        {
            CurrentBallMaterial = DrawBallMaterial();
            NextBallMaterial = DrawBallMaterial();
            OnBallQueueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    //private void GameManager_OnGameStateChanged(object sender, EventArgs e)
    //{
    //    isGamePaused = (gameManager.GetGameState() == GameManager.GameState.Paused);
    //}

    private void LateUpdate()
    {
        bool isGameRunning = gameManager.GetGameState() == GameManager.GameState.Running;

        if (Input.GetKeyDown(KeyCode.Space) && !isBulletRunning && isGameRunning)
        {
            ShootBullet();
        }
    }

    private void ShootBullet()
    {
        Transform activeColumnTransform = gameManager.GetActiveColumnTransform();
        GridCell activeGridCell = gridSystem.GetGridCell(activeColumnTransform);

        GridCell[,] gridCellArray = gridSystem.GetCellArray();

        int randomIndex = UnityEngine.Random.Range(0, bulletListSO.bulletList.Count);
        BaseBullet bulletToSpawn = bulletListSO.bulletList[randomIndex];
        BaseBullet bullet = Instantiate(bulletToSpawn, activeGridCell.GetTransform());

        if (previewColorList != null && bullet is ColoredBullet coloredBullet)
        {
            coloredBullet.SetColorMaterial(CurrentBallMaterial);
            CurrentBallMaterial = NextBallMaterial;
            NextBallMaterial = DrawBallMaterial();
        }
        else
        {
            bullet.StartingEffect();
        }

        int column = activeGridCell.X;
        int row = gridSystem.Height - 1;
        GridCell gridCell = gridCellArray[column, row];

        bullet.OnCollisionStart += Bullet_OnCollisionStart; // ?
        bullet.OnCollisionEnd += Bullet_OnCollisionEnd;
        isBulletRunning = true;

        OnBulletSpawned?.Invoke(this, bullet);

        if (previewColorList != null)
            OnBallQueueChanged?.Invoke(this, EventArgs.Empty);
    }

    // The same uniform draw as ColoredBullet.SetRandomColorMaterial, only earlier.
    private Material DrawBallMaterial()
    {
        int randomIndex = UnityEngine.Random.Range(0, previewColorList.coloredMaterialList.Count);
        return previewColorList.coloredMaterialList[randomIndex];
    }

    private void Bullet_OnCollisionStart(object sender, EventArgs e) // ?
    {
        ((BaseBullet)sender).OnCollisionStart -= Bullet_OnCollisionStart;
    }

    private void Bullet_OnCollisionEnd(object sender, EventArgs e)
    {
        isBulletRunning = false;
        ((BaseBullet)sender).OnCollisionEnd -= Bullet_OnCollisionEnd;
    }
}
