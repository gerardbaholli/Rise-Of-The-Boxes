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

    [Tooltip("Secondi tra la fine di un impatto, animazione compresa, e il momento in cui si può lanciare la sfera successiva.")]
    [SerializeField] private float launchDelay = 0.25f;

    [Tooltip("Velocità della sfera quando si preme di nuovo mentre cade, in celle al secondo. Più veloce di 25 potrebbe attraversare cubi e pavimento.")]
    [SerializeField, Range(5f, 25f)] private float fastFallSpeed = 20f;

    [Tooltip("Quando accelera, la sfera resta nella sua colonna: girando si mira già con la prossima. Spento: la sfera segue ancora la colonna attiva.")]
    [SerializeField] private bool lockColumnOnFastFall = true;

    // A press that comes a moment too early still counts. Shorter than launchDelay: a press meant for the ball that has just landed does not launch the next one.
    private const float EarlyPressTime = 0.15f;

    private GridSystem gridSystem;
    private GameManager gameManager;

    /// <summary>Colour of the ball that the next launch will drop. Null when no preview list is assigned.</summary>
    public Material CurrentBallMaterial { get; private set; }

    /// <summary>Colour of the ball after the current one. Null when no preview list is assigned.</summary>
    public Material NextBallMaterial { get; private set; }

    /// <summary>While true no new ball is launched. The one in flight goes on.</summary>
    public bool IsLaunchHeld { get; set; }

    /// <summary>The ball in flight, or null.</summary>
    public BaseBullet CurrentBullet => isBulletRunning ? currentBullet : null;

    /// <summary>True when nothing prevents the player from launching, apart from the short delay after an impact.</summary>
    public bool CanShoot => !IsLaunchHeld && !isBulletRunning && gameManager != null && !gameManager.IsProgressHeld && gameManager.GetGameState() == GameManager.GameState.Running;

    private bool isBulletRunning = false;
    private float launchTimer;
    private float pressTime = float.NegativeInfinity;
    private BaseBullet currentBullet;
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

    private void Update()
    {
        if (!GameInput.ShootPressed)
            return;

        // The first press launches, the second one makes the ball fall fast until it lands.
        if (!isBulletRunning)
            pressTime = Time.time;
        else if (currentBullet != null)
            currentBullet.StartFastFall(fastFallSpeed, lockColumnOnFastFall);
    }

    private void LateUpdate()
    {
        if (!CanShoot)
            return;

        launchTimer -= Time.deltaTime;

        if (launchTimer > 0f || Time.time - pressTime > EarlyPressTime)
            return;

        pressTime = float.NegativeInfinity;
        launchTimer = launchDelay;
        ShootBullet();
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
        currentBullet = bullet;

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
        currentBullet = null;
        ((BaseBullet)sender).OnCollisionEnd -= Bullet_OnCollisionEnd;
    }
}
