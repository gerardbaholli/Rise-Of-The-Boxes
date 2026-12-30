using UnityEngine;

public class ColoredBullet : BaseBullet
{
    [SerializeField] private ColoredMaterialListSO coloredMaterialListSO;
    [SerializeField] private ColoredBlob coloredBlobPrefab;

    private bool hasLanded = false;

    protected override void Start()
    {
        base.Start();
    }

    public override void StartingEffect()
    {
        SetRandomColorMaterial();
    }

    public Material GetColorMaterial()
    {
        return bulletVisual.GetComponent<MeshRenderer>().sharedMaterial;
    }

    public void SetColorMaterial(Material colorMaterial)
    {
        bulletVisual.GetComponent<MeshRenderer>().sharedMaterial = colorMaterial;
    }

    public void SetRandomColorMaterial()
    {
        int randomIndex = Random.Range(0, coloredMaterialListSO.coloredMaterialList.Count);
        Material bulletColorMaterial = coloredMaterialListSO.coloredMaterialList[randomIndex];
        SetColorMaterial(bulletColorMaterial);
    }

    private void OnCollisionEnter(Collision collision)
    {
        // The ball can touch two blocks in the same physics step, for example on a full column: only one landing counts.
        if (hasLanded)
            return;

        hasLanded = true;
        CollisionEffect(collision);
    }

    protected override void CollisionEffect(Collision collision)
    {
        base.CollisionEffect(collision);

        BaseBlob collidedBlob = GetTopBlob(collision.gameObject.GetComponent<BaseBlob>());

        if (collidedBlob is ColoredBlob)
        {
            ColoredBlob collidedColoredBlob = (ColoredBlob)collidedBlob;
            Material coloredBlobMaterial = collidedColoredBlob.GetColorMaterial();
            Material bulletColorMaterial = GetColorMaterial();

            if (coloredBlobMaterial == bulletColorMaterial)
            {
                // Remove from grid
                gridSystem.RemoveGridObjectFromGridCell(collidedColoredBlob);
                //Debug.Log("Bullet color material: " + bulletColorMaterial.name);
                //Debug.Log("Removing: " + collidedColoredBlob.ToString());

                collidedColoredBlob.DestroyEffect();
            }
            else
            {
                // Add new blob to grid
                GridCell lowerFreeGridCell = gridSystem.GetLowerFreeGridCell(transform.position);

                if (lowerFreeGridCell == null)
                {
                    // The column is full: there is no room for the new blob
                    gameManager.TriggerGameOver();
                }
                else
                {
                    ColoredBlob newColoredBlob = Instantiate(coloredBlobPrefab, lowerFreeGridCell.GetTransform());

                    gridSystem.AddGridObjectToGridCell(newColoredBlob, lowerFreeGridCell);
                    newColoredBlob.SetColorMaterial(bulletColorMaterial);
                }
            }


        }

        CollisionEnd();
        DestroyBullet();
    }

    // The ball lands on the top of a column, whatever block it touched first.
    private BaseBlob GetTopBlob(BaseBlob blob)
    {
        if (blob == null)
            return null;

        GridCell upGridCell = gridSystem.GetUpGridCell(blob.GetCurrentGridCell());

        while (upGridCell != null && !upGridCell.IsFree())
        {
            blob = upGridCell.gridObject as BaseBlob;
            upGridCell = gridSystem.GetUpGridCell(upGridCell);
        }

        return blob;
    }

}
