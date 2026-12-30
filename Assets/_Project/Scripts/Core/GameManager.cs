
using Services;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoRegistrable
{
    public event EventHandler OnNextStep;
    public event EventHandler OnActiveColumnChanged;
    public event EventHandler OnGameOver;
    //public event EventHandler OnGameStateChanged;

    private GridSystem gridSystem;
    private BulletManager bulletManager;

    [SerializeField] private Unity.Cinemachine.CinemachineVirtualCamera virtualCamera;

    private Transform activeColumnTransform;

    [SerializeField] private float stepTimerMax = 1.0f;
    private float stepTimer;

    [SerializeField] private float updateActiveColumnTimerMax = 0.1f;
    private float updateActiveColumnTimer;

    private float holdTimeLeft;


    public enum GameState
    {
        Running,
        Paused,
        GameOver
    }

    private GameState gameState;


    private void Awake()
    {
        ServiceLocator.Register(this);
    }

    private void Start()
    {
        gridSystem = ServiceLocator.Get<GridSystem>();
        bulletManager = ServiceLocator.Get<BulletManager>();

        bulletManager.OnBulletSpawned += BulletManager_OnBulletSpawned;
        UpdateActiveColumn();
    }

    private void Update()
    {
        holdTimeLeft = Mathf.Max(0f, holdTimeLeft - Time.deltaTime);

        switch (gameState)
        {
            case GameState.Running:
                UpdateActiveColumn();
                UpdateStep();
                break;
            case GameState.Paused:
                // The camera can turn while the blocks settle: the active column follows it.
                UpdateActiveColumn();
                break;
            case GameState.GameOver:
                if (GameInput.RestartPressed && !IsRestartHandled)
                    RestartGame();
                break;
        }
    }

    public GameState GetGameState() => gameState;

    /// <summary>Seconds between two steps.</summary>
    public float StepDuration => stepTimerMax;

    /// <summary>Seconds left before the next step. It stands still while the game is paused.</summary>
    public float StepTimeLeft => Mathf.Max(0f, stepTimerMax - stepTimer);

    /// <summary>True while an animation is holding the game: no ball is launched and no step passes.</summary>
    public bool IsProgressHeld => holdTimeLeft > 0f;

    /// <summary>Stops balls and new rows for this many seconds. With more than one request, the longest counts.</summary>
    public void HoldProgress(float seconds) => holdTimeLeft = Mathf.Max(holdTimeLeft, seconds);

    /// <summary>While true no step passes, so no new row rises. Balls are not affected.</summary>
    public bool AreStepsHeld { get; set; }

    /// <summary>True when something else decides what happens after the game over: R alone does not reload the scene.</summary>
    public bool IsRestartHandled { get; set; }

    public void TriggerGameOver()
    {
        if (gameState == GameState.GameOver)
            return;

        gameState = GameState.GameOver;
        Debug.Log("Game over! Press R to restart.");
        OnGameOver?.Invoke(this, EventArgs.Empty);
    }

    public void RestartGame()
    {
#if UNITY_EDITOR
        // A scene opened by hand that is not in the build list has no index: reload it from its path.
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(activeScene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void UpdateStep()
    {
        if (gameState == GameState.Running && !IsProgressHeld && !AreStepsHeld)
            stepTimer += Time.deltaTime;

        if (stepTimer > stepTimerMax)
        {
            stepTimer = 0f;

            OnNextStep?.Invoke(this, EventArgs.Empty);
        }
    }

    private void UpdateActiveColumn()
    {

        updateActiveColumnTimer += Time.deltaTime;
        if (updateActiveColumnTimer > updateActiveColumnTimerMax || activeColumnTransform is null)
        {
            updateActiveColumnTimer = 0f;


            GridCell[,] gridCellArray = gridSystem.GetCellArray();
            float[] dotProductArray = new float[gridSystem.Width];

            for (int i = 0; i < gridSystem.Width; i++)
            {
                Transform columnTransform = gridCellArray[i, gridSystem.Height - 1].GetTransform();
                Transform virtualCameraTransform = virtualCamera.transform;
                dotProductArray[i] = Vector3.Dot(virtualCameraTransform.forward, columnTransform.forward);
            }

            float maxDotProduct = 1f;
            Transform gridCellTransform = null;

            for (int i = 0; i < gridSystem.Width; i++)
            {
                if (dotProductArray[i] < maxDotProduct)
                {
                    maxDotProduct = dotProductArray[i];
                    gridCellTransform = gridCellArray[i, gridSystem.Height - 1].GetTransform();
                }
            }

            if (activeColumnTransform != gridCellTransform)
            {
                activeColumnTransform = gridCellTransform;
                OnActiveColumnChanged?.Invoke(this, new EventArgs());
            }

        }
    }

    public Transform GetActiveColumnTransform()
    {
        return activeColumnTransform;
    }

    private void BulletManager_OnBulletSpawned(object sender, BaseBullet bullet)
    {
        bullet.OnCollisionStart += Bullet_OnCollisionStart;
        bullet.OnCollisionEnd += Bullet_OnCollisionEnd;
    }

    private void Bullet_OnCollisionStart(object sender, EventArgs e)
    {
        // A bullet still in flight must not override the game over.
        if (gameState == GameState.Running)
            gameState = GameState.Paused;
        //OnGameStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async void Bullet_OnCollisionEnd(object sender, EventArgs e)
    {
        await gridSystem.CompactGrid();
        if (gameState == GameState.Paused)
            gameState = GameState.Running;
        //OnGameStateChanged?.Invoke(this, EventArgs.Empty);
    }

}
