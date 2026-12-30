using System;
using Services;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// The ball to launch waits in front of the crown, over the active column. The one after it rests in the middle of the dial.
    /// Both use the material of the real ball, so colour and symbol always match.
    /// </summary>
    [DefaultExecutionOrder(54)]
    [DisallowMultipleComponent]
    public sealed class CrownSpheres : MonoBehaviour
    {
        private const float HandoverDuration = 0.38f;
        private const float TurnSmoothing = 0.03f;

        [Tooltip("Sfera che verrà lanciata.")]
        [SerializeField] private MeshRenderer currentBall;

        [Tooltip("Sfera successiva, al centro del quadrante.")]
        [SerializeField] private MeshRenderer nextBall;

        [Tooltip("Lancetta del quadrante: segue la colonna attiva.")]
        [SerializeField] private Transform pointer;

        private BulletManager bulletManager;
        private bool hasNewQueue = true;
        private bool hasTurned;
        private float handover;
        private float front;

        private void Awake() => Show(false, false);

        private void Start()
        {
            if (!ServiceLocator.IsRegistered<BulletManager>())
                return;

            bulletManager = ServiceLocator.Get<BulletManager>();
            bulletManager.OnBallQueueChanged += BulletManager_OnBallQueueChanged;
        }

        private void OnDestroy()
        {
            if (bulletManager is not null)
                bulletManager.OnBallQueueChanged -= BulletManager_OnBallQueueChanged;
        }

        private void BulletManager_OnBallQueueChanged(object sender, EventArgs e) => hasNewQueue = true;

        private void LateUpdate()
        {
            MonolithDirector director = MonolithDirector.Active;

            if (director == null || bulletManager == null || !director.IsPlaying)
                return;

            float deltaTime = MonolithMath.DeltaTime;
            float target = director.ActiveColumn * 360f / director.Board.Width;
            front = hasTurned ? MonolithMath.DampAngle(front, target, TurnSmoothing, deltaTime) : target;
            hasTurned = true;

            if (pointer != null)
                pointer.localRotation = Quaternion.Euler(0f, -front, 0f);

            if (hasNewQueue)
            {
                hasNewQueue = false;
                handover = 0f;
                currentBall.sharedMaterial = bulletManager.CurrentBallMaterial;
                nextBall.sharedMaterial = bulletManager.NextBallMaterial;
            }

            // Without a preview list nobody knows the colour in advance: the crown stays empty.
            bool isKnown = bulletManager.CurrentBallMaterial != null && director.ShowsPlay && !director.IsOver;
            Show(isKnown, isKnown);

            if (!isKnown)
                return;

            handover = Mathf.Min(1f, handover + deltaTime / HandoverDuration);
            float h = MonolithMath.InOut(handover);
            float sway = Mathf.Sin(Time.time * 1.7f) * 0.035f;
            const float rest = MonolithMath.CrownRest;

            // The next ball becomes the current one: it hops from the middle of the dial to the front.
            float height = rest - 0.42f * (1f - h) + Mathf.Sin(h * Mathf.PI) * 0.5f + sway;
            Place(currentBall.transform, front, MonolithMath.WallRadius * h, height, 0.84f + 0.14f * h);
            Place(nextBall.transform, director.ViewAzimuth, 0f, rest - 0.42f - 0.8f * (1f - h), 0.84f * h + 0.001f);
        }

        private void Show(bool isCurrentVisible, bool isNextVisible)
        {
            if (currentBall != null && currentBall.enabled != isCurrentVisible)
                currentBall.enabled = isCurrentVisible;

            if (nextBall != null && nextBall.enabled != isNextVisible)
                nextBall.enabled = isNextVisible;
        }

        private static void Place(Transform ball, float azimuth, float radius, float bottom, float size)
        {
            Vector3 outwards = MonolithMath.Outwards(azimuth);
            ball.SetPositionAndRotation(outwards * radius + Vector3.up * (bottom + 0.5f), Quaternion.LookRotation(outwards));
            ball.localScale = Vector3.one * size;
        }
    }
}
