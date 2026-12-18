// Portrait-only UI root: a UI Toolkit panel scaled from a 1080x1920 reference,
// kept inside the device safe area and split into the three fixed zones:
// HUD (top 10%), world (middle 55%) and controls (bottom 35%).
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.UI
{
    [RequireComponent(typeof(UIDocument))]
    public class PortraitRoot : MonoBehaviour
    {
        public static readonly Vector2Int Reference = new Vector2Int(1080, 1920);
        public const float HudShare = 0.10f, WorldShare = 0.55f, ControlsShare = 0.35f;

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

            Hud = Zone("hud", HudShare);
            World = Zone("world", WorldShare);
            Controls = Zone("controls", ControlsShare);
            ApplySafeArea();
        }

        VisualElement Zone(string name, float share)
        {
            var z = new VisualElement { name = name };
            z.style.flexGrow = share;
            z.style.flexShrink = 1;
            z.style.flexBasis = 0;
            z.pickingMode = PickingMode.Ignore;
            Safe.Add(z);
            return z;
        }

        void Update()
        {
            if (Screen.safeArea != lastSafe || Screen.width != lastScreen.x || Screen.height != lastScreen.y) ApplySafeArea();
        }

        void ApplySafeArea()
        {
            if (Safe == null || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafe = Screen.safeArea;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            // panel units per screen pixel (the panel scales to match the 1080 reference width)
            float k = Reference.x / (float)Screen.width;
            Rect s = Screen.safeArea;
            Safe.style.paddingLeft = s.xMin * k;
            Safe.style.paddingRight = (Screen.width - s.xMax) * k;
            Safe.style.paddingTop = (Screen.height - s.yMax) * k;   // screen y grows upwards
            Safe.style.paddingBottom = s.yMin * k;
        }
    }
}
