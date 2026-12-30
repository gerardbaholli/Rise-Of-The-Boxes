using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Draws the ball in flight on its visual child: it leaves the crown, keeps its symbol towards the player, slides to the next column
    /// instead of jumping and stretches with speed. The body that falls belongs to physics and is only read.
    /// </summary>
    [DefaultExecutionOrder(52)]
    [DisallowMultipleComponent]
    public sealed class SphereView : MonoBehaviour
    {
        private const float LeaveDuration = 0.17f;
        private const float SlideSmoothing = 0.03f;
        private const float BallScale = 0.98f;
        private const float TrailDelay = 0.1f;
        private const float TrailLength = 2.6f;

        private Rigidbody body;
        private Transform root;
        private MeshRenderer meshRenderer;

        private float azimuth;
        private float previousHeight;
        private float startHeight;
        private float age;

        private void Awake()
        {
            body = GetComponentInParent<Rigidbody>();
            meshRenderer = GetComponent<MeshRenderer>();
            root = body != null ? body.transform : transform.parent;
        }

        // Called while the ball is being created: the first frame is already right.
        private void OnEnable()
        {
            if (root == null)
                return;

            azimuth = ColumnAzimuth();
            startHeight = previousHeight = root.position.y;
            age = 0f;
            Pose(startHeight, 0f);
        }

        private void FixedUpdate()
        {
            // Read before the step: with the height after it, the picture can move smoothly between two physics steps.
            if (root != null)
                previousHeight = root.position.y;
        }

        private void LateUpdate()
        {
            if (root == null)
                return;

            float deltaTime = MonolithMath.DeltaTime;
            age += deltaTime;
            azimuth = MonolithMath.DampAngle(azimuth, ColumnAzimuth(), SlideSmoothing, deltaTime);

            float step = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            float height = Mathf.Lerp(previousHeight, root.position.y, step);
            float speed = body != null ? body.linearVelocity.y : 0f;

            Pose(height, Mathf.Clamp(-speed * 0.016f, 0f, 0.14f));
            DrawTrail(height);
        }

        private void Pose(float height, float stretch)
        {
            // It starts from where it was waiting, a little above the cell where the rules create it.
            float leave = 1f - Mathf.Clamp01(age / LeaveDuration);
            float bottom = height + (MonolithMath.CrownRest - startHeight) * leave * leave;

            Vector3 outwards = MonolithMath.Outwards(azimuth);
            Vector3 position = outwards * MonolithMath.WallRadius + Vector3.up * (bottom + 0.5f * (1f + stretch));
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(outwards));
            transform.localScale = MonolithMath.SquashScale(BallScale, stretch);
        }

        private void DrawTrail(float height)
        {
            MonolithDirector director = MonolithDirector.Active;
            MarkBatch batch = MarkBatch.Active;

            if (age <= TrailDelay || batch == null || director == null || director.AimStrength <= 0f)
                return;

            float from = height + 1f;
            float length = Mathf.Min(TrailLength, MonolithMath.CrownRest + 0.5f - from);

            if (length <= 0.1f)
                return;

            Color colour = MonolithMath.Scale(AimGuide.EnamelOf(meshRenderer.sharedMaterial), 1.3f);

            batch.Add(new Mark
            {
                Centre = MonolithMath.Outwards(azimuth) * MonolithMath.WallRadius + Vector3.up * (from + length * 0.5f),
                Azimuth = azimuth,
                IsUpright = true,
                Size = length * 0.5f,
                Shape = MarkShape.Line,
                Parameter = 0.05f / (length * 0.5f),
                Colour = new Color(colour.r + 0.12f, colour.g + 0.12f, colour.b + 0.12f, 1f),
                Opacity = 0.4f
            });
        }

        /// <summary>Azimuth of the column the ball is in: physics may push it slightly off its axis.</summary>
        private float ColumnAzimuth()
        {
            const float step = 18f;
            return Mathf.Round(MonolithMath.AzimuthOf(root.position) / step) * step;
        }
    }
}
