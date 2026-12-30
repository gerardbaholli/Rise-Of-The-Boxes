using UnityEngine;

public class CameraController : MonoBehaviour
{
    [SerializeField] private float rotationSpeed = 120f;
    [SerializeField] private GameObject tower;

    private void Update()
    {
        // A turns one way (positive angle), D the other. A stick pushed halfway turns at half speed.
        float rotationAmount = -GameInput.Rotation * rotationSpeed * Time.deltaTime;

        if (rotationAmount != 0f)
            transform.RotateAround(tower.transform.position, Vector3.up, rotationAmount);
    }

}
