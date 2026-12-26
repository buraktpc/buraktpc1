// Portrait-only UI root: a UI Toolkit panel scaled from a 1080x1920 reference,
// kept inside the device safe area and split into the three fixed zones:
// HUD and controls keep their 9:16 heights (10% and 35% of 1920); the world zone takes the rest.
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.UI
{
    [RequireComponent(typeof(UIDocument))]
    public class PortraitRoot : MonoBehaviour
    {
        public static readonly Vector2Int Reference = new Vector2Int(1080, 1920);
        public const float HudShare = 0.10f, WorldShare = 0.55f, ControlsShare = 0.35f;
        /// Zone heights in panel units (the 9:16 shares of the 1920 reference height).
        public const float HudHeight = HudShare * 1920, ControlsHeight = ControlsShare * 1920;

        /// Room left under the wheel so it stays in easy reach: a little on 9:16, more on taller phones.
        /// `safeHeight` is the usable height in panel units; squat screens get none.
        static float ControlsLift(float safeHeight) => Mathf.Clamp(110 + 0.45f * (safeHeight - 1920), 0, 340);

        /// Editor pictures only: the height of a 1080-wide screen to pretend (0 = the real screen).
        public static float TestHeight;

        /// Screen fractions covered above and below the world zone (HUD + safe area, controls + safe area).
        public static void Insets(out float top, out float bottom)
        {
            if (TestHeight > 0) { top = HudHeight / TestHeight; bottom = (ControlsHeight + ControlsLift(TestHeight)) / TestHeight; return; }
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            float k = Reference.x / w;                       // panel units per pixel
            float panelH = h * k;
            Rect s = Screen.safeArea;
            top = Mathf.Clamp01(((h - s.yMax) * k + HudHeight) / panelH);
            bottom = Mathf.Clamp01((s.yMin * k + ControlsHeight + ControlsLift(s.height * k)) / panelH);
            if (top + bottom > 0.9f) { top = HudShare; bottom = ControlsShare; }
        }

        [Tooltip("Optional. Created at runtime with a 1080x1920 reference when empty.")]
        public PanelSettings panelSettings;
        [Tooltip("Unity's default runtime theme. Assigned by the setup menu when the project has one.")]
        public ThemeStyleSheet theme;
        public Font font;

        public VisualElement Root { get; private set; }
        public VisualElement Safe { get; private set; }
        public VisualElement Hud { get; private set; }
        public VisualElement World { get; private set; }
        public VisualElement Controls { get; private set; }

        Rect lastSafe;
        Vector2Int lastScreen;
        float lastTest;

        public static PanelSettings CreatePanelSettings(ThemeStyleSheet theme)
        {
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = "KZ Portrait Panel";
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = Reference;
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0f;   // match width: taller phones get more vertical room, never a squeezed layout
            if (theme != null) ps.themeStyleSheet = theme;
            return ps;
        }

        void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = false;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;

            var doc = GetComponent<UIDocument>();
            if (doc.panelSettings == null) doc.panelSettings = panelSettings != null ? panelSettings : CreatePanelSettings(theme);
            Build(doc.rootVisualElement);
        }

        void Build(VisualElement root)
        {
            Root = root;
            root.Clear();
            root.style.flexGrow = 1;
            if (font != null) root.style.unityFontDefinition = FontDefinition.FromFont(font);

            Safe = new VisualElement { name = "safe" };
            Safe.style.flexGrow = 1;
            Safe.pickingMode = PickingMode.Ignore;
            root.Add(Safe);

            // HUD and controls keep their 9:16 height; a taller phone gives the extra room to the world
            Hud = Zone("hud", 0, HudHeight);
            World = Zone("world", 1, 0);
            Controls = Zone("controls", 0, ControlsHeight);
            ApplySafeArea();
        }

        VisualElement Zone(string name, float grow, float height)
        {
            var z = new VisualElement { name = name };
            z.style.flexGrow = grow;
            z.style.flexShrink = grow > 0 ? 1 : 0;
            z.style.flexBasis = height;
            z.pickingMode = PickingMode.Ignore;
            Safe.Add(z);
            return z;
        }

        void Update()
        {
            if (Screen.safeArea != lastSafe || Screen.width != lastScreen.x || Screen.height != lastScreen.y || TestHeight != lastTest) ApplySafeArea();
        }

        void ApplySafeArea()
        {
            if (Safe == null || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafe = Screen.safeArea;
            lastTest = TestHeight;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            // panel units per screen pixel (the panel scales to match the 1080 reference width)
            float k = Reference.x / (float)Screen.width;
            Rect s = Screen.safeArea;
            Safe.style.paddingLeft = s.xMin * k;
            Safe.style.paddingRight = (Screen.width - s.xMax) * k;
            Safe.style.paddingTop = (Screen.height - s.yMax) * k;   // screen y grows upwards
            Safe.style.paddingBottom = s.yMin * k;
            float lift = ControlsLift(TestHeight > 0 ? TestHeight : s.height * k);
            Controls.style.flexBasis = ControlsHeight + lift;
            Controls.style.paddingBottom = 20 + lift;
        }
    }
}
