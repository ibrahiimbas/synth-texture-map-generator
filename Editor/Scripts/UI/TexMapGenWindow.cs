using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>
    /// Preview, Source, Generate, Presets and one file per panel (TopBar, LeftPanel, RightPanel, PreviewArea, ActionBar).
    /// </summary>
    public partial class TexMapGenWindow : EditorWindow
    {
        enum PreviewView { Lit, Source, Normal, Smoothness, Occlusion, Metallic, Base }

        enum PreviewShape { Plane, Sphere, Cube, Cylinder, Capsule, Torus }

        enum EnvMode { Dark, Studio, Sky, Scene }

        enum Section { Base = 0, Normal = 1, Smoothness = 2, Occlusion = 3, Metallic = 4, Export = 5, Project = 6 }

        const float LeftWidth = 330f;

        const int MaxBatch = 2000;
        const int DragNone = 0, DragLight = 1, DragRotate = 2, DragSplit = 3;
        const string LitShaderName = "Hidden/Synth/TexMapGen/Lit";
        const string DisplayShaderName = "Hidden/Synth/TexMapGen/Display";

        static readonly int[] SizeChoices = { 4096, 2048, 1024, 512, 256, 128, 64 };

        static readonly int[] PreviewSizes = { 512, 1024, 2048 };
        static readonly string[] PreviewQualityLabels = { "Fast (512)", "Normal (1024)", "High (2048)" };
        static readonly string[] EnvLabels = { "Dark", "Studio", "Sky", "Scene ambient" };
        static readonly string[] CompressionLabels = { "High quality", "None", "Unity default" };
        static readonly string[] MaskLabels = { "None", "Occlusion", "Smoothness" };

        const float DefaultRotY = 25f;

        const float DefaultRotX = -15f;

        static readonly Color Clay = new Color(0.85f, 0.47f, 0.34f);

        static readonly Color ClayHover = new Color(0.78f, 0.40f, 0.27f);
        static readonly Color PreviewBg = new Color(0.10f, 0.10f, 0.10f, 1f);

        static Color LineColor { get { return EditorGUIUtility.isProSkin ? new Color(1, 1, 1, 0.10f) : new Color(0, 0, 0, 0.18f); } }

        static Color AccentTint { get { return new Color(0.24f, 0.48f, 0.90f, EditorGUIUtility.isProSkin ? 0.20f : 0.14f); } }

        [SerializeField] Texture2D _source;

        [SerializeField] MapSettings _s = new MapSettings();       // what presets store
        [SerializeField] OutputSettings _o = new OutputSettings(); // per-texture / project choices

        [SerializeField] PreviewView _view = PreviewView.Lit;

        [SerializeField] PreviewShape _shape = PreviewShape.Plane;
        [SerializeField] int _previewTiling = 1;
        [SerializeField] int _previewQuality = 1;
        [SerializeField] float _lightX = 0.35f;
        [SerializeField] float _lightY = 0.35f;
        [SerializeField] float _lightHeight = 0.45f;
        [SerializeField] float _lightIntensity = 1.6f;
        [SerializeField] EnvMode _envMode = EnvMode.Studio;
        [SerializeField] float _envIntensity = 1f;
        [SerializeField] bool _autoRotate;
        [SerializeField] float _rotSpeed = 20f; // degrees per second
        [SerializeField] float _rotY = DefaultRotY;
        [SerializeField] float _rotX = DefaultRotX;
        [SerializeField] bool _showPreviewSettings;
        [SerializeField] bool _compare;     // before / after view
        [SerializeField] float _split = 0.5f;

        [SerializeField] int _openMask = 1 << (int)Section.Normal; // sections expand and collapse independently

        [SerializeField] int _advancedMask;
        [SerializeField] bool _showSaveRow;

        [SerializeField] string _presetLabel = "Default";

        [SerializeField] string _presetSnapshot;
        [SerializeField] string _newPresetName = "";

        bool _presetModified;

        List<MapPresetStore.Entry> _customPresets = new List<MapPresetStore.Entry>();
        readonly List<string> _batchPaths = new List<string>();        // ordered, used for iteration
        readonly HashSet<string> _batchPathSet = new HashSet<string>(); // O(1) lookup for BatchCount

        Material _litMat, _dispMat;
        readonly MapPipeline _pipeline = new MapPipeline();

        RenderTexture _pvHeight, _pvNormal, _pvSmooth, _pvAO, _pvMetal, _pvLit;
        bool _dirty = true;     // maps need to be regenerated
        bool _litDirty;         // only the lighting needs to be redone
        bool _mapsReady;
        Vector2 _scroll;
        bool _unusedToggle;
        readonly RenderTexture[] _pin = new RenderTexture[7]; // saved "before" image per preview view
        bool _pinValid;
        bool _pinRequested;
        Texture2D _pinSource;
        bool _sourceIsSprite;
        bool _checkSourceStamp;
        bool _autoPixelApplied;
        bool _userChangedPixelSettings;
        string _pixelNote;
        int _statMaterials, _statSecondary; // what the last Generate did, for the result dialog
        float _lastSeconds;

        bool _visible = true;

        int _dragMode;
        double _lastRotTime;
        bool _litShaderWarned;

        // Original (file) pixels of the source, so Max Size / NPOT import settings don't change the result.
        Texture2D _srcTex;

        bool _srcOwned;
        Texture2D _srcOwner;
        DateTime _srcStamp;

        GUIStyle _bodyStyle, _centerLabel, _miniGray, _miniGrayRight, _brandLabel, _badgeLabel;

        int PreviewMaxSize { get { return PreviewSizes[Mathf.Clamp(_previewQuality, 0, PreviewSizes.Length - 1)]; } }

        bool Is3DShape { get { return _shape != PreviewShape.Plane; } }

        [MenuItem("Tools/Synth/Texture Map Generator")]
        static void Open()
        {
            var w = GetWindow<TexMapGenWindow>("Synth Texture Maps");
            w.minSize = new Vector2(900, 600);
        }

        [MenuItem("Assets/Synth/Generate Texture Maps", false, 2000)]
        static void OpenFromAssets()
        {
            var w = GetWindow<TexMapGenWindow>("Synth Texture Maps");
            w.minSize = new Vector2(900, 600);

            // Explicit user action: "open the tool on this texture". GetWindow returns an
            // already-open window without calling OnEnable, so update the source here.
            // Clicking a texture in the Project window (without this menu) still does NOT
            // change the source - only this menu, the ObjectField and drag and drop do.
            if (Selection.activeObject is Texture2D t)
            {
                w._source = t;
                w._dirty = true;
                w._mapsReady = false;
            }

            // Also refresh the batch list: if several textures were selected, Generate (N)
            // will process all of them, with the active one shown in the preview.
            w.RefreshBatch();
            w.Repaint();
        }

        [MenuItem("Assets/Synth/Generate Texture Maps", true)]
        static bool OpenFromAssetsValidate()
        {
            return Selection.GetFiltered<Texture2D>(SelectionMode.Assets).Length > 0;
        }

        void OnEnable()
        {
            wantsMouseMove = true;
            EditorApplication.update += Tick;
            Selection.selectionChanged += OnSelection;

            if (_s == null) _s = new MapSettings();
            if (_o == null) _o = new OutputSettings();

            if (string.IsNullOrEmpty(_presetSnapshot)) _presetSnapshot = JsonUtility.ToJson(_s);
            _presetModified = JsonUtility.ToJson(_s) != _presetSnapshot;

            _lastRotTime = EditorApplication.timeSinceStartup;

            // Take the current Project selection as the initial source on first open.
            // After that the source only changes when the user picks one explicitly,
            // so browsing the Project window does not overwrite the tool's source.
            if (_source == null && Selection.activeObject is Texture2D t)
            {
                _source = t;
                _dirty = true;
                _mapsReady = false;
            }

            RefreshBatch();
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            Selection.selectionChanged -= OnSelection;

            _pipeline.Dispose();
            if (_litMat != null) DestroyImmediate(_litMat);
            if (_dispMat != null) DestroyImmediate(_dispMat);

            ReleaseSourceCache();
            Release(ref _pvHeight);
            Release(ref _pvNormal);
            Release(ref _pvSmooth);
            Release(ref _pvAO);
            Release(ref _pvMetal);
            Release(ref _pvLit);
            for (int i = 0; i < _pin.Length; i++)
                Release(ref _pin[i]);
        }

        void OnBecameVisible() { _visible = true; _lastRotTime = EditorApplication.timeSinceStartup; }

        void OnBecameInvisible() { _visible = false; }

        void OnProjectChange()
        {
            _checkSourceStamp = true;
        }

        void OnSelection()
        {
            // Only Project selections with textures or folders should update the batch.
            // Selecting a GameObject in the Hierarchy must not clear a batch that came from a drop.
            bool relevant = false;
            foreach (var o in Selection.objects)
            {
                if (o is Texture2D || o is DefaultAsset) { relevant = true; break; }
            }

            if (relevant)
                RefreshBatch();

            Repaint();
        }

        void EnsureStyles()
        {
            if (_bodyStyle != null) return;

            _bodyStyle = new GUIStyle { padding = new RectOffset(16, 10, 6, 10) };

            _centerLabel = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _centerLabel.normal.textColor = new Color(0.75f, 0.75f, 0.75f);

            _miniGray = new GUIStyle(EditorStyles.miniLabel);
            _miniGray.normal.textColor = EditorGUIUtility.isProSkin ? new Color(0.70f, 0.70f, 0.70f) : new Color(0.25f, 0.25f, 0.25f);

            _miniGrayRight = new GUIStyle(_miniGray) { alignment = TextAnchor.MiddleRight };

            _brandLabel = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
            _brandLabel.normal.textColor = Color.white;

            _badgeLabel = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
            _badgeLabel.normal.textColor = Color.white;
        }

        void OnGUI()
        {
            EnsureStyles();

            if (Event.current.type == EventType.MouseMove)
                Repaint();

            DrawTopBar();

            EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            DrawLeftPanel();
            Rect sep = GUILayoutUtility.GetRect(1, 1, GUILayout.Width(1), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(sep, LineColor);
            DrawRightPanel();
            EditorGUILayout.EndHorizontal();

            DrawLine();
            DrawActionBar();
        }

        static void DrawLine()
        {
            Rect r = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(r, LineColor);
        }

        void SetPreviewFilter(Texture tex, bool magnified)
        {
            bool ours = tex is RenderTexture || (tex == _srcTex && _srcOwned);
            if (!ours) return;

            tex.filterMode = magnified ? FilterMode.Point : FilterMode.Bilinear;
        }

        static Rect Fit(Rect r, float aspect)
        {
            float w = r.width;
            float h = w / aspect;
            if (h > r.height)
            {
                h = r.height;
                w = h * aspect;
            }
            return new Rect(r.x + (r.width - w) * 0.5f, r.y + (r.height - h) * 0.5f, w, h);
        }
    }
}