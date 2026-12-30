using Services;
using System;
using System.Collections.Generic;
using UnityEngine;

public class BlobManager : MonoRegistrable
{
    public event EventHandler OnSpawnNewRow;

    [SerializeField] private BlobListSO blobListSO;

    [SerializeField] private int stepsRequiredToSpawnBlobs = 6;
    private int stepCounter = 0;

    private GridSystem gridSystem;
    private GameManager gameManager;

    /// <summary>Seconds between two new rows, compaction pauses excluded.</summary>
    public float RowInterval => gameManager == null ? 0f : (stepsRequiredToSpawnBlobs + 1) * gameManager.StepDuration;

    /// <summary>Seconds left before the next row: equal to RowInterval right after a row, still while the game is paused.</summary>
    public float TimeToNextRow => gameManager == null ? 0f : (stepsRequiredToSpawnBlobs - stepCounter) * gameManager.StepDuration + gameManager.StepTimeLeft;

    private void Awake()
    {
        ServiceLocator.Register(this);
    }

    private void Start()
    {
        gridSystem = ServiceLocator.Get<GridSystem>();
        gameManager = ServiceLocator.Get<GameManager>();

        SpawnFirstRow();
        gameManager.OnNextStep += GameManager_OnNextStep;
    }

    private void GameManager_OnNextStep(object sender, System.EventArgs e)
    {
        if (stepCounter < stepsRequiredToSpawnBlobs)
        {
            stepCounter++;
        }
        else
        {
            SpawnNewRow();
            
            stepCounter = 0;
        }
    }

    private void SpawnFirstRow()
    {
        SpawnBlobs();
    }

    private void SpawnNewRow()
    {
        if (IsTopRowOccupied())
        {
            gameManager.TriggerGameOver();
            return;
        }

        OnSpawnNewRow?.Invoke(this, EventArgs.Empty);

        MoveAllBlobsUp();

        SpawnBlobs();
    }

    /// <summary>
    /// Replaces the whole board: one number of blocks for each column. A block takes the colour of its neighbour with this probability,
    /// so there are groups to break. To be called between two balls, while no block is moving.
    /// </summary>
    public void FillColumns(IReadOnlyList<int> heights, float likeNeighbour)
    {
        GridCell[,] gridCellArray = gridSystem.GetCellArray();

        foreach (GridCell gridCell in gridCellArray)
        {
            if (gridCell.IsFree())
                continue;

            BaseBlob oldBlob = gridCell.gridObject as BaseBlob;
            gridCell.gridObject = null;
            oldBlob.SetGridCell(null);
            Destroy(oldBlob.gameObject);
        }

        for (int x = 0; x < gridSystem.Width; x++)
        {
            for (int y = 0; y < Mathf.Min(heights[x], gridSystem.Height); y++)
            {
                BaseBlob blob = SpawnBlob(gridCellArray[x, y]);

                if (x > 0 && blob is ColoredBlob coloredBlob && gridCellArray[x - 1, y].gridObject is ColoredBlob neighbour && UnityEngine.Random.value < likeNeighbour)
                    coloredBlob.SetColorMaterial(neighbour.GetColorMaterial());
            }
        }
    }

    private bool IsTopRowOccupied()
    {
        GridCell[,] gridCellArray = gridSystem.GetCellArray();

        for (int x = 0; x < gridSystem.Width; x++)
        {
            if (!gridCellArray[x, gridSystem.Height - 1].IsFree())
                return true;
        }

        return false;
    }

    private void SpawnBlobs()
    {
        GridCell[,] gridCellArray = gridSystem.GetCellArray();
        for (int x = 0; x < gridSystem.Width; x++)
        {
            SpawnBlob(gridCellArray[x, 0]);
        }
    }

    private BaseBlob SpawnBlob(GridCell gridCell)
    {
        BaseBlob blob = Instantiate(GenerateRandomBlob(blobListSO.blobList), gridCell.GetTransform());
        blob.StartingEffect();

        gridCell.gridObject = blob;
        blob.SetCurrentGridCell(gridCell);
        return blob;
    }

    private BaseBlob GenerateRandomBlob(List<BaseBlob> blobList)
    {
        int randomIndex = UnityEngine.Random.Range(0, blobList.Count);
        BaseBlob blobGenerated = blobList[randomIndex];
        return blobGenerated;
    }


    // TODO: REFACTOR THIS
    private void MoveAllBlobsUp()
    {
        GridCell[,] gridCellArray = gridSystem.GetCellArray();

        for (int x = 0; x < gridSystem.Width; x++)
        {
            for (int y = gridSystem.Height - 1; y > 0; y--)
            {
                // If GridCell is null: SKIP
                if (gridCellArray[x, y - 1].gridObject == null)
                    continue;

                BaseBlob downBlob = gridCellArray[x, y - 1].gridObject as BaseBlob;
                downBlob.transform.parent = gridCellArray[x, y].GetTransform();

                gridCellArray[x, y - 1].gridObject = null;
                gridCellArray[x, y].gridObject = downBlob;
                downBlob.SetGridCell(gridCellArray[x, y]);

                if (gridCellArray[x, y].gridObject != null)
                {
                    Vector3 endPosition = gridCellArray[x, y].GetPosition();

                    downBlob.gameObject.transform.position = gridCellArray[x, y].GetPosition();
                    downBlob.gameObject.transform.rotation = gridCellArray[x, y].GetRotation();
                }
            }
        }
    }

}
