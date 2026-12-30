using Services;
using UnityEngine;
using DG.Tweening;
using System;
using Unity.VisualScripting;

public class BaseBullet : MonoBehaviour
{
    public event EventHandler OnCollisionStart;
    public event EventHandler OnCollisionEnd;

    [SerializeField] protected Transform bulletVisual;

    protected GridSystem gridSystem;
    protected GameManager gameManager;

    protected virtual void Start()
    {
        gridSystem = ServiceLocator.Get<GridSystem>();
        gameManager = ServiceLocator.Get<GameManager>();
        
        gameManager.OnActiveColumnChanged += GameManager_OnActiveColumnChanged;
    }

    public virtual void StartingEffect()
    {
        Debug.LogError("StartingEffect not implemented!");
    }

    protected void GameManager_OnActiveColumnChanged(object sender, EventArgs e)
    {
        GridCell activeGridCell = gridSystem.GetGridCell(gameManager.GetActiveColumnTransform());
        GridCell gridCell = gridSystem.GetNearestGridCell(transform.position);

        if (activeGridCell == null || gridCell == null)
            return;

        // The bullet follows the active column one column at a time, and stops in front of the first occupied cell.
        int columnsToTheRight = (activeGridCell.X - gridCell.X + gridSystem.Width) % gridSystem.Width;
        bool isGoingRight = columnsToTheRight <= gridSystem.Width / 2;
        GridCell reachedGridCell = gridCell;

        while (reachedGridCell.X != activeGridCell.X)
        {
            GridCell nextGridCell = isGoingRight ? gridSystem.GetRightGridCell(reachedGridCell) : gridSystem.GetLeftGridCell(reachedGridCell);

            if (!nextGridCell.IsFree())
                break;

            reachedGridCell = nextGridCell;
        }

        if (reachedGridCell == gridCell)
            return;

        Vector3 columnPosition = reachedGridCell.GetPosition();
        transform.position = new Vector3(columnPosition.x, transform.position.y, columnPosition.z);
    }

    protected virtual void CollisionEffect(Collision collision)
    {
        CollisionStart();
    }

    protected void CollisionStart() => OnCollisionStart?.Invoke(this, EventArgs.Empty);

    protected void CollisionEnd() => OnCollisionEnd?.Invoke(this, EventArgs.Empty);

    protected void DestroyBullet()
    {
        gameManager.OnActiveColumnChanged -= GameManager_OnActiveColumnChanged;
        Destroy(gameObject);
    }

}
