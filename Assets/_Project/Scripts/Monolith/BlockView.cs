using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Moves the visual child of a block: the stack rises with a new row, falls after a break, and gives a little when something lands.
    /// The root belongs to the rules and is never touched. The game snaps or bounces it, and this child makes up for the difference.
    /// </summary>
    [DefaultExecutionOrder(52)]
    [DisallowMultipleComponent]
    public sealed class BlockView : MonoBehaviour
    {
        private const float FallDuration = 0.25f;
        private const float FallDelay = 0.06f;
        private const float SquashOnStack = -0.3f;
        private const float SpeedOnLanding = -2.2f;
        private const float Stiffness = 520f;
        private const float Damping = 26f;

        private GridObject block;
        private Transform root;
        private GridCell cell;

        private float drop;
        private float fallClock;
        private float squash;
        private float squashSpeed;
        private bool isAtRest;

        private void Awake()
        {
            block = GetComponentInParent<GridObject>();
            root = block != null ? block.transform : null;
        }

        // Called while the block is being created, before the rules give it a cell: the frame in which it is born is already right.
        private void OnEnable()
        {
            if (root == null || cell != null || MonolithDirector.Active == null)
                return;

            bool isNewRow = root.position.y < 0.5f;
            Place(isNewRow ? -1f : 0f, isNewRow ? 0f : SquashOnStack);
        }

        private void LateUpdate()
        {
            MonolithDirector director = MonolithDirector.Active;

            if (block == null || director == null)
                return;

            GridCell current = block.GetCurrentGridCell();

            // A block without a cell is about to be destroyed.
            if (current == null)
                return;

            if (current != cell)
            {
                Follow(current);
                cell = current;
                isAtRest = false;
            }

            float lift = director.Lift;

            if (isAtRest && lift <= 0f)
                return;

            Pose(lift, MonolithMath.DeltaTime);
        }

        private void Follow(GridCell current)
        {
            if (cell == null)
            {
                // Born above the first row: it is a ball that has just become a block.
                if (current.Y > 0)
                    squash = SquashOnStack;

                return;
            }

            int fallenRows = cell.Y - current.Y;

            if (fallenRows <= 0)
                return;

            // The block waits for the wave that broke the ones below it, then falls. A fall already under way goes on from where it is.
            ImpactDirector impacts = ImpactDirector.Active;
            drop = Offset() + fallenRows;
            fallClock = -FallDelay - (impacts != null ? impacts.FallWait(current.X) : 0f);
        }

        /// <summary>How far above its cell the block still is, in cells.</summary>
        private float Offset()
        {
            float t = Mathf.Clamp01(fallClock / FallDuration);
            return drop * (1f - t * t);
        }

        private void Pose(float lift, float deltaTime)
        {
            float offset = 0f;

            if (drop > 0f)
            {
                fallClock += deltaTime;
                offset = Offset();

                if (fallClock >= FallDuration)
                {
                    drop = 0f;
                    squashSpeed = SpeedOnLanding;
                }
            }

            // Below about 30 frames per second a single step is too long for the spring: it would jump from side to side.
            int steps = deltaTime > 0.03f ? 2 : 1;
            float step = deltaTime / steps;

            for (int i = 0; i < steps; i++)
            {
                squashSpeed += (-squash * Stiffness - squashSpeed * Damping) * step;
                squash += squashSpeed * step;
            }

            Place(cell.Y + offset - lift - root.position.y, Mathf.Clamp(squash, -0.35f, 0.2f));

            isAtRest = drop <= 0f && lift <= 0f && Mathf.Abs(squash) < 0.001f && Mathf.Abs(squashSpeed) < 0.01f &&
                       Mathf.Approximately(root.position.y, cell.Y);

            if (isAtRest)
            {
                squash = 0f;
                squashSpeed = 0f;
                Place(0f, 0f);
            }
        }

        /// <summary>Bottom of the block above its root. The squash is anchored there.</summary>
        private void Place(float bottom, float amount)
        {
            transform.localPosition = new Vector3(0f, bottom + 0.5f * (1f + amount), 0f);
            transform.localScale = MonolithMath.SquashScale(1f, amount);
        }
    }
}
