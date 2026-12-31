using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UIElements;
using Device = UnityEngine.Device;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Fits interface and camera to the screen, also when the phone is turned during a game. It writes three classes on the documents
    /// (shape, device, controls in use) and the style sheets do the rest; the text stays away from notch and rounded corners.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    [DisallowMultipleComponent]
    public sealed class ScreenLayout : MonoBehaviour
    {
        private const float RefitDuration = 0.35f;

        // A phone on its side is at least this wide for its height. Tablets are not.
        private const float LowAspect = 1.7f;

        private const int HandheldFrameRate = 60;

        /// <summary>Smallest size of the picture in the units of the style sheets. On a phone one unit is about one point.</summary>
        private static readonly Vector2 WideReference = new Vector2(1500f, 1080f);
        private static readonly Vector2 WideHandheldReference = new Vector2(1250f, 900f);
        private static readonly Vector2 TallReference = new Vector2(390f, 683f);
        private static readonly Vector2 LowReference = new Vector2(690f, 390f);

        private static readonly string[] ShapeClasses = { "layout--wide", "layout--tall", "layout--low" };
        private static readonly string[] DeviceClasses = { "device--desktop", "device--handheld", "device--console" };
        private static readonly string[] SchemeClasses = { "input--keys", "input--pad", "input--touch" };

        private enum Preview
        {
            [InspectorName("Automatico")] Automatic,
            [InspectorName("Telefono o tablet")] Handheld,
            [InspectorName("Console")] Console
        }

        [Tooltip("HUD e pagine: usano lo stesso pannello.")]
        [SerializeField] private UIDocument[] documents;

        [Tooltip("La camera virtuale che gira intorno alla torre: cambia grandezza e altezza con la forma dello schermo.")]
        [SerializeField] private CinemachineVirtualCamera virtualCamera;

        // A build never reads it.
#pragma warning disable CS0414
        [Tooltip("Solo nell'Editor: mostra l'interfaccia come su un altro dispositivo.")]
        [SerializeField] private Preview preview = Preview.Automatic;
#pragma warning restore CS0414

        private Vector2 pixels;
        private Rect safeArea;
        private InputScheme scheme;
        private Vector2Int authoredReference;

        public static ScreenLayout Active { get; private set; }

        public ScreenShape Shape { get; private set; }
        public DeviceKind Kind { get; private set; }

        /// <summary>Size of the whole screen in the units of the style sheets.</summary>
        public Vector2 PanelSize { get; private set; }

        /// <summary>Distance of the text from left, top, right and bottom of the screen, in the same units.</summary>
        internal Vector4 Margins { get; private set; }

        internal ScreenFraming Framing { get; private set; }

        private PanelSettings Panel => documents[0].panelSettings;

        private void Awake()
        {
            Active = this;
            Framing = new ScreenFraming(this, virtualCamera, Camera.main);
            authoredReference = Panel.referenceResolution;

            if (Device.Application.isMobilePlatform)
                Application.targetFrameRate = HandheldFrameRate;
        }

        private void Start()
        {
            Read();
            Framing.MoveTo(ScreenId.Play, 0f);
        }

        private void OnDestroy()
        {
            // The settings of the panel are a file of the project: in the Editor they must not keep the last screen.
            Panel.referenceResolution = authoredReference;

            if (Active == this)
                Active = null;
        }

        private void Update()
        {
            Read();
            Framing.Advance(MonolithMath.UnscaledDeltaTime);
        }

        private void Read()
        {
            RenderTexture target = Panel.targetTexture;
            var size = target != null ? new Vector2(target.width, target.height) : new Vector2(Device.Screen.width, Device.Screen.height);
            Rect safe = target != null ? new Rect(Vector2.zero, size) : Device.Screen.safeArea;
            DeviceKind kind = FindKind();

#if UNITY_EDITOR
            // The Game view has no notch and Unity Remote does not tell the one of the phone. The Device Simulator does.
            if (kind == DeviceKind.Handheld && Device.SystemInfo.deviceType != DeviceType.Handheld)
                safe = LeaveNotch(size);
#endif

            if (size.x <= 0f || size.y <= 0f || size == pixels && safe == safeArea && kind == Kind && GameInput.Scheme == scheme)
                return;

            Apply(size, safe, kind);
        }

#if UNITY_EDITOR
        /// <summary>The area that a recent iPhone keeps free, on screens as long as those that have a notch.</summary>
        private static Rect LeaveNotch(Vector2 size)
        {
            float shortSide = Mathf.Min(size.x, size.y);

            if (Mathf.Max(size.x, size.y) < shortSide * 2f)
                return new Rect(Vector2.zero, size);

            float point = shortSide / 390f;
            return size.y > size.x
                ? new Rect(0f, 34f * point, size.x, size.y - 93f * point)
                : new Rect(59f * point, 21f * point, size.x - 118f * point, size.y - 21f * point);
        }
#endif

        private DeviceKind FindKind()
        {
#if UNITY_EDITOR
            if (preview != Preview.Automatic)
                return preview == Preview.Console ? DeviceKind.Console : DeviceKind.Handheld;

            if (UnityEditor.EditorApplication.isRemoteConnected)
                return DeviceKind.Handheld;
#endif
            return Device.SystemInfo.deviceType switch
            {
                DeviceType.Handheld => DeviceKind.Handheld,
                DeviceType.Console => DeviceKind.Console,
                _ => DeviceKind.Desktop
            };
        }

        private void Apply(Vector2 size, Rect safe, DeviceKind kind)
        {
            bool isNewPicture = size != pixels || safe != safeArea || kind != Kind;
            pixels = size;
            safeArea = safe;
            scheme = GameInput.Scheme;
            Kind = kind;

            float aspect = size.x / size.y;
            Shape = aspect < 1f ? ScreenShape.Tall : kind == DeviceKind.Handheld && aspect >= LowAspect ? ScreenShape.Low : ScreenShape.Wide;

            Vector2 reference = Shape == ScreenShape.Tall ? TallReference
                : Shape == ScreenShape.Low ? LowReference
                : kind == DeviceKind.Handheld ? WideHandheldReference : WideReference;

            float scale = Mathf.Min(size.x / reference.x, size.y / reference.y);
            PanelSize = size / scale;
            Panel.referenceResolution = Vector2Int.RoundToInt(reference);
            Margins = FindMargins(new Vector4(safe.xMin, size.y - safe.yMax, size.x - safe.xMax, safe.yMin) / scale);

            foreach (UIDocument document in documents)
                Mark(document);

            if (isNewPicture)
                Framing.Refit(RefitDuration);
        }

        /// <summary>From the part of the screen that the device keeps for itself to the place of the text.</summary>
        private Vector4 FindMargins(Vector4 reserved)
        {
            // The wide sheets have their own margins.
            if (Shape == ScreenShape.Wide)
                return reserved;

            // The bar at the bottom of a phone is thinner than the area it reserves.
            return new Vector4(
                Mathf.Max(24f, reserved.x + 12f),
                Mathf.Max(20f, reserved.y + 2f),
                Mathf.Max(24f, reserved.z + 12f),
                Mathf.Max(24f, reserved.w - 4f));
        }

        private void Mark(UIDocument document)
        {
            VisualElement root = document != null ? document.rootVisualElement : null;

            if (root == null || root.childCount == 0)
                return;

            VisualElement whole = root[0];
            Choose(whole, ShapeClasses, (int)Shape);
            Choose(whole, DeviceClasses, (int)Kind);
            Choose(whole, SchemeClasses, (int)scheme);

            VisualElement frame = whole.Q("frame");
            frame.style.left = Margins.x;
            frame.style.top = Margins.y;
            frame.style.right = Margins.z;
            frame.style.bottom = Margins.w;
        }

        private static void Choose(VisualElement element, string[] classes, int chosen)
        {
            for (int i = 0; i < classes.Length; i++)
                element.EnableInClassList(classes[i], i == chosen);
        }
    }
}
