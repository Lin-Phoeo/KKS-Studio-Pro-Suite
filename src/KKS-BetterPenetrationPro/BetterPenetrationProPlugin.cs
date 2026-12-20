using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using ExtensibleSaveFormat;
using HarmonyLib;
using KKAPI.Studio.SaveLoad;
using KKAPI.Utilities;
using Studio;
using UnityEngine;
using UnityEngine.UI;

namespace BetterPenetrationPro
{
    public class BpProSceneController : SceneCustomFunctionController
    {
        protected override void OnSceneSave()
        {
            var data = new PluginData { version = 3 };
            data.data["EnableSuction"] = BetterPenetrationProPlugin.EnableSuctionEngine.Value;
            data.data["TightWrapMm"] = BetterPenetrationProPlugin.TightWrapRadiusMm.Value;
            data.data["PullOutSuction"] = BetterPenetrationProPlugin.PullOutSuctionStrength.Value;
            data.data["PushInTuck"] = BetterPenetrationProPlugin.PushInTuckDepth.Value;
            data.data["ElasticReturn"] = BetterPenetrationProPlugin.LipElasticReturn.Value;
            data.data["PetalGrip"] = BetterPenetrationProPlugin.PetalGripFollow.Value;
            data.data["RhythmicClench"] = BetterPenetrationProPlugin.RhythmicClench.Value;
            data.data["ClenchSpeed"] = BetterPenetrationProPlugin.ClenchSpeed.Value;
            data.data["BellyBulge"] = BetterPenetrationProPlugin.BellyBulgeStrength.Value;
            SetExtendedData(data);
        }

        protected override void OnSceneLoad(SceneOperationKind operation, ReadOnlyDictionary<int, ObjectCtrlInfo> loadedItems)
        {
            if (operation == SceneOperationKind.Clear)
            {
                BetterPenetrationProPlugin.Instance?.OnSceneChanged(false);
                return;
            }
            if (operation == SceneOperationKind.Load)
            {
                var data = GetExtendedData();
                if (data?.data != null)
                {
                    if (data.data.TryGetValue("EnableSuction", out var b0) && b0 is bool bv) BetterPenetrationProPlugin.EnableSuctionEngine.Value = bv;
                    if (data.data.TryGetValue("TightWrapMm", out var f0) && f0 is float fv0) BetterPenetrationProPlugin.TightWrapRadiusMm.Value = fv0;
                    if (data.data.TryGetValue("PullOutSuction", out var f1) && f1 is float fv1) BetterPenetrationProPlugin.PullOutSuctionStrength.Value = fv1;
                    if (data.data.TryGetValue("PushInTuck", out var f2) && f2 is float fv2) BetterPenetrationProPlugin.PushInTuckDepth.Value = fv2;
                    if (data.data.TryGetValue("ElasticReturn", out var f3) && f3 is float fv3) BetterPenetrationProPlugin.LipElasticReturn.Value = fv3;
                    if (data.data.TryGetValue("PetalGrip", out var f4) && f4 is float fv4) BetterPenetrationProPlugin.PetalGripFollow.Value = fv4;
                    if (data.data.TryGetValue("RhythmicClench", out var f5) && f5 is float fv5) BetterPenetrationProPlugin.RhythmicClench.Value = fv5;
                    if (data.data.TryGetValue("ClenchSpeed", out var f6) && f6 is float fv6) BetterPenetrationProPlugin.ClenchSpeed.Value = fv6;
                    if (data.data.TryGetValue("BellyBulge", out var f7) && f7 is float fv7) BetterPenetrationProPlugin.BellyBulgeStrength.Value = fv7;
                }
            }
            BetterPenetrationProPlugin.Instance?.OnSceneChanged(true);
        }
    }

    [DefaultExecutionOrder(32000)]
    internal class BpProLatePostRunner : MonoBehaviour
    {
        private void LateUpdate()
        {
            BetterPenetrationProPlugin.Instance?.RunPostLateUpdate();
        }
    }

    /// <summary>
    /// KKS BetterPenetration Pro v6.9.4
    /// Clean 3-Tier Studio Architecture: [① 基础交互 (裸装干净)] · [② 扩展玩法 (避孕套/飞机杯/外挂C1曲线)] · [③ 预设工坊 (自定义+A/B对比)]
    /// </summary>
    [BepInPlugin("org.claude.kks.bp.pro", "真实交互物理引擎 · BetterPenetration Pro", "6.9.5")]
    [BepInDependency("animal42069.KKSbetterpenetration", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("marco.kkapi", BepInDependency.DependencyFlags.SoftDependency)]
    public class BetterPenetrationProPlugin : BaseUnityPlugin
    {
        public static BetterPenetrationProPlugin Instance { get; private set; }

        private const int MainWindowId = 0x42505001;
        private const int PillWindowId = 0x42505002;

        private Rect _winRect = new Rect(100f, 46f, 476f, 668f);
        private Rect _pillRect = new Rect(386f, 10f, 136f, 30f);
        private Vector2 _scroll = Vector2.zero;

        private bool _showPanel = false;
        private int _mainTab = 0;         // 0=基础交互, 1=扩展玩法, 2=预设工坊
        private int _extSubTab = 0;       // 0=避孕套, 1=飞机杯, 2=外挂道具
        private bool _expandAdvanced = false;
        private bool _expandRootTune = false;
        private bool _expandNativeBp = false;
        private bool _showAllSceneItems = false;
        private string _newPresetName = "我的专属手感";

        private int _selectedMaleIdx = 0;
        private static ChaControl _preferredFemale = null; // null = auto nearest
        private string _toastMsg = "";
        private float _toastUntil = 0f;

        private Harmony _harmony;
        internal readonly ExternalPropAndToyEngine ToyEngine = new ExternalPropAndToyEngine();
        internal readonly PresetManager Presets = new PresetManager();

        // Config
        public static ConfigEntry<bool> DetachFromLeftPanel { get; private set; }
        public static ConfigEntry<bool> ShowCornerPill { get; private set; }
        public static ConfigEntry<KeyboardShortcut> ToggleKey { get; private set; }

        public static ConfigEntry<bool> EnableSuctionEngine { get; private set; }
        public static ConfigEntry<float> TightWrapRadiusMm { get; private set; }
        public static ConfigEntry<float> PullOutSuctionStrength { get; private set; }
        public static ConfigEntry<float> PushInTuckDepth { get; private set; }
        public static ConfigEntry<float> LipElasticReturn { get; private set; }
        public static ConfigEntry<float> PetalGripFollow { get; private set; }
        public static ConfigEntry<float> RhythmicClench { get; private set; }
        public static ConfigEntry<float> ClenchSpeed { get; private set; }
        public static ConfigEntry<float> BellyBulgeStrength { get; private set; }
        public static ConfigEntry<bool> HideGenitalOutline { get; private set; }

        private readonly Dictionary<Material, float> _savedGenitalLineWidths = new Dictionary<Material, float>(16);

        // Reflection cache
        private static Type _bpCtrlType;
        private static Type _studioBpType;
        private static FieldInfo _fiNodeConstraintPlugin;
        private static FieldInfo _fiDanAgent;
        private static FieldInfo _fiColAgent;
        private static FieldInfo _fiDanEntryChild;
        private static FieldInfo _fiDanEndChild;
        private static FieldInfo _fiDanTargetsValid;
        private static FieldInfo _fiIsKokan;
        private static FieldInfo _fiIsAna;
        private static FieldInfo _fiIsOral;
        private static FieldInfo _fiColOpts;
        private static FieldInfo _fiControllerOpts;
        private static PropertyInfo _piDanAutoTarget;
        private static PropertyInfo _piRadiusScale;
        private static PropertyInfo _piLengthScale;
        private static PropertyInfo _piLengthSquish;
        private static PropertyInfo _piGirthSquish;
        private static PropertyInfo _piSquishThreshold;
        private static PropertyInfo _piMaxPush;
        private static PropertyInfo _piMaxPull;
        private static PropertyInfo _piPullRate;
        private static PropertyInfo _piReturnRate;
        private static FieldInfo _fiFkListBones;
        private static FieldInfo _fiFkTargetGo;
        private static MethodInfo _miFkTargetUpdate;

        private readonly Dictionary<ChaControl, Texture2D> _skinSwatchCache = new Dictionary<ChaControl, Texture2D>(8);

        private class SuctionState
        {
            public ChaControl Female;
            public Transform VagRoot, AnaRoot, OralRoot, BellyBone;
            public Vector3 VagRestLocalPos, AnaRestLocalPos, OralRestLocalPos, BellyRestLocalPos;
            public bool RestCaptured;
            public List<DynamicBone> VagDbs = new List<DynamicBone>(14);
            public List<float> VagOrigStiff = new List<float>(14);
            public List<float> VagOrigDamp = new List<float>(14);
            public float PrevDepth, SmoothVel, CurrentAxialOffset, LiveDepthCm, LiveVelCmS;
            public string LivePhase = "待机";
            public bool ActiveThisFrame;
        }

        private readonly Dictionary<ChaControl, SuctionState> _suctionStates = new Dictionary<ChaControl, SuctionState>(8);
        private readonly List<ChaControl> _maleList = new List<ChaControl>(8);
        private readonly List<ChaControl> _femaleList = new List<ChaControl>(8);
        private readonly List<ChaControl> _deadFemales = new List<ChaControl>(4);
        private float _nextCharaScan = 0f;
        private bool _leftPanelCleaned = false;

        private void Awake()
        {
            Instance = this;

            DetachFromLeftPanel = Config.Bind("01. 面板与入口", "从 Studio 左侧状态栏独立", false, "勾选后隐藏左侧原版 Better Penetration 控件；默认保留与本面板同步可用。");
            ShowCornerPill = Config.Bind("01. 面板与入口", "显示左上角快捷胶囊按钮", true, "在屏幕边缘显示可拖动胶囊按钮，一键展开/收起面板。");
            ToggleKey = Config.Bind("01. 面板与入口", "快捷键", new KeyboardShortcut(KeyCode.P, KeyCode.LeftControl, KeyCode.LeftAlt), "开关 BetterPenetration Pro 面板。");

            EnableSuctionEngine = Config.Bind("02. 缩裹吸吮引擎", "启用真实缩裹吸吮物理", true, "");
            TightWrapRadiusMm = Config.Bind("02. 缩裹吸吮引擎", "入口贴合紧度半径 (mm)", 10.5f, new ConfigDescription("", new AcceptableValueRange<float>(5.0f, 18.0f)));
            PullOutSuctionStrength = Config.Bind("02. 缩裹吸吮引擎", "拔出吸住拉扯强度", 1.15f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 2.0f)));
            PushInTuckDepth = Config.Bind("02. 缩裹吸吮引擎", "顶入内卷缩裹幅度", 0.95f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 2.0f)));
            LipElasticReturn = Config.Bind("02. 缩裹吸吮引擎", "肉壁回弹柔韧速度", 7.5f, new ConfigDescription("", new AcceptableValueRange<float>(1.5f, 18.0f)));
            PetalGripFollow = Config.Bind("02. 缩裹吸吮引擎", "花瓣随动包裹力", 0.90f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1.5f)));
            RhythmicClench = Config.Bind("02. 缩裹吸吮引擎", "呼吸脉冲收紧感", 0.35f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1.0f)));
            ClenchSpeed = Config.Bind("02. 缩裹吸吮引擎", "脉冲收紧频率", 1.35f, new ConfigDescription("", new AcceptableValueRange<float>(0.3f, 4.0f)));
            BellyBulgeStrength = Config.Bind("02. 缩裹吸吮引擎", "深插小腹顶起幅度", 0.75f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1.5f)));
            HideGenitalOutline = Config.Bind("02. 缩裹吸吮引擎", "特写去除私处与阳具生硬黑描边", true, "隐藏私处与阳具网格的生硬卡通黑描边(_LineWidthS=0)，关闭后自动恢复原值。");

            try { StudioSaveLoadApi.RegisterExtraBehaviour<BpProSceneController>("org.claude.kks.bp.pro.scene"); }
            catch (Exception ex) { Logger.LogWarning("SceneSaveLoad registration skipped: " + ex.Message); }

            InitReflectionAndPatch();
            gameObject.AddComponent<BpProLatePostRunner>();
            Camera.onPreCull += OnCameraPreCull;
            Logger.LogInfo("BetterPenetration Pro v6.9.4 loaded (DefaultExecutionOrder(32000) + onPreCull Skin Lock + Auto Base Pivot + Screen-Space 3D Gizmo, Hotkey: Ctrl+Alt+P)");
        }

        internal void RunPostLateUpdate()
        {
            if (Studio.Studio.Instance == null) return;
            ToyEngine.StepBoundProp(
                EnableSuctionEngine.Value,
                PullOutSuctionStrength.Value,
                PushInTuckDepth.Value,
                LipElasticReturn.Value,
                TightWrapRadiusMm.Value);
        }

        private void OnCameraPreCull(Camera cam)
        {
            if (cam == null) return;
            if (cam == Camera.main || cam.name == "Main Camera")
                ToyEngine.EnforceBeforeRender(msg => Logger.LogWarning(msg));
        }

        private void InitReflectionAndPatch()
        {
            _harmony = new Harmony("org.claude.kks.bp.pro.v66");

            // Always patch Studio.ItemFKCtrl.LateUpdate so Studio FK never overwrites our spline-driven shaft bones
            // while preserving full FK control on non-shaft bones (shaftRoot / scrotum / testicles)!
            try
            {
                var fkLate = AccessTools.Method(typeof(ItemFKCtrl), "LateUpdate");
                _fiFkListBones = AccessTools.Field(typeof(ItemFKCtrl), "listBones");
                var tiType = typeof(ItemFKCtrl).GetNestedType("TargetInfo", BindingFlags.NonPublic | BindingFlags.Public);
                if (tiType != null)
                {
                    _fiFkTargetGo = AccessTools.Field(tiType, "gameObject");
                    _miFkTargetUpdate = AccessTools.Method(tiType, "Update");
                }
                if (fkLate != null && _fiFkListBones != null && _fiFkTargetGo != null && _miFkTargetUpdate != null)
                    _harmony.Patch(fkLate, prefix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(ItemFKCtrlLateUpdatePrefix))));
            }
            catch (Exception ex) { Logger.LogWarning("ItemFKCtrl patch skipped: " + ex.Message); }

            _bpCtrlType = AccessTools.TypeByName("Core_BetterPenetration.BetterPenetrationController");
            _studioBpType = AccessTools.TypeByName("Core_BetterPenetration.Studio_BetterPenetration");
            if (_bpCtrlType == null) return;

            _fiNodeConstraintPlugin = _studioBpType != null ? AccessTools.Field(_studioBpType, "nodeConstraintPlugin") : null;
            _fiDanAgent = AccessTools.Field(_bpCtrlType, "danAgent");
            _fiColAgent = AccessTools.Field(_bpCtrlType, "collisionAgent");
            _fiDanEntryChild = AccessTools.Field(_bpCtrlType, "danEntryChild");
            _fiDanEndChild = AccessTools.Field(_bpCtrlType, "danEndChild");
            _fiDanTargetsValid = AccessTools.Field(_bpCtrlType, "danTargetsValid");
            _fiIsKokan = AccessTools.Field(_bpCtrlType, "isKokan");
            _fiIsAna = AccessTools.Field(_bpCtrlType, "isAna");
            _fiIsOral = AccessTools.Field(_bpCtrlType, "isOral");
            _fiColOpts = AccessTools.Field(_bpCtrlType, "collisionOptions");
            _fiControllerOpts = AccessTools.Field(_bpCtrlType, "controllerOptions");

            _piDanAutoTarget = AccessTools.Property(_bpCtrlType, "DanAutoTarget");
            _piRadiusScale = AccessTools.Property(_bpCtrlType, "DanColliderRadiusScale");
            _piLengthScale = AccessTools.Property(_bpCtrlType, "DanColliderLengthScale");
            _piLengthSquish = AccessTools.Property(_bpCtrlType, "DanLengthSquish");
            _piGirthSquish = AccessTools.Property(_bpCtrlType, "DanGirthSquish");
            _piSquishThreshold = AccessTools.Property(_bpCtrlType, "DanSquishThreshold");
            _piMaxPush = AccessTools.Property(_bpCtrlType, "MaxPush");
            _piMaxPull = AccessTools.Property(_bpCtrlType, "MaxPull");
            _piPullRate = AccessTools.Property(_bpCtrlType, "PullRate");
            _piReturnRate = AccessTools.Property(_bpCtrlType, "ReturnRate");

            var regBasic = _studioBpType != null ? AccessTools.Method(_studioBpType, "RegisterStudioControllerBasic") : null;
            if (regBasic != null)
                _harmony.Patch(regBasic, prefix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(SuppressLeftPanelPrefix))));

            var danAgentType = AccessTools.TypeByName("Core_BetterPenetration.DanAgent");
            var adjustPull = danAgentType != null ? AccessTools.Method(danAgentType, "AdjustPullBones") : null;
            if (adjustPull != null)
                _harmony.Patch(adjustPull, prefix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(AdjustPullBonesPrefix))));

            var addKokanCols = danAgentType != null ? AccessTools.Method(danAgentType, "AddDanCollidersToTargetKokan") : null;
            if (addKokanCols != null)
                _harmony.Patch(addKokanCols, postfix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(AddDanCollidersPostfix))));

            var colOptsType = AccessTools.TypeByName("Core_BetterPenetration.CollisionOptions");
            if (colOptsType != null)
            {
                foreach (var ctor in colOptsType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    _harmony.Patch(ctor, postfix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(CollisionOptionsCtorPostfix))));
            }

            var setMaxPull = AccessTools.PropertySetter(_bpCtrlType, "MaxPull");
            if (setMaxPull != null)
                _harmony.Patch(setMaxPull, postfix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(SetMaxPullPostfix))));

            var saveConstraint = AccessTools.Method(_bpCtrlType, "SaveConstraintParams");
            if (saveConstraint != null)
                _harmony.Patch(saveConstraint, postfix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(SaveConstraintParamsPostfix))));

            var checkAuto = AccessTools.Method(_bpCtrlType, "CheckAutoTarget");
            if (checkAuto != null)
                _harmony.Patch(checkAuto, prefix: new HarmonyMethod(AccessTools.Method(typeof(BetterPenetrationProPlugin), nameof(FastCheckAutoTargetPrefix))));
        }

        private void Start()
        {
            RefreshCharaLists();
            RepairAllLiveControllers();
            if (HideGenitalOutline.Value) ApplyGenitalOutlineMode(true);
            if (DetachFromLeftPanel.Value) TryHideExistingLeftPanelCategory();
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= OnCameraPreCull;
            ApplyGenitalOutlineMode(false);
            ToyEngine.DisposeAll();
            RestoreAllSuctionBones();
            DisposeSkinSwatches();
            _harmony?.UnpatchSelf();
            ModernUiStyle.Dispose();
            if (Instance == this) Instance = null;
        }

        private void DisposeSkinSwatches()
        {
            foreach (var tex in _skinSwatchCache.Values)
                if (tex != null) Destroy(tex);
            _skinSwatchCache.Clear();
        }

        private Texture2D GetSkinSwatch(ChaControl ch)
        {
            if (ch == null) return null;
            if (_skinSwatchCache.TryGetValue(ch, out var cached) && cached != null) return cached;
            Color c = ch.fileBody != null ? ch.fileBody.skinMainColor : new Color(0.95f, 0.85f, 0.80f, 1f);
            c.a = 1f;
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            _skinSwatchCache[ch] = t;
            return t;
        }

        private bool DrawCharaSwatchButton(ChaControl ch, string label, bool active, float height = 22f)
        {
            var swatch = GetSkinSwatch(ch);
            var content = swatch != null ? new GUIContent(" " + label, swatch) : new GUIContent(label);
            return GUILayout.Button(content, active ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(height));
        }

        public bool OwnsDynamicBone(DynamicBone db) => ToyEngine.OwnsDynamicBone(db);

        /// <summary>
        /// Zero-coupling soft handshake entry called by PenisWardrobePro when the user clicks "送入 BP Pro 弯曲插入".
        /// </summary>
        public void OpenAndBindProp(OCIItem item)
        {
            _showPanel = true;
            _mainTab = 0;
            RefreshCharaLists();
            if (item != null)
            {
                ToyEngine.PreferredTargetFemale = _preferredFemale;
                ShowToast(ToyEngine.BindSpecificItem(item, TightWrapRadiusMm.Value));
            }
        }

        private void OpenWardrobeProPanel(ChaControl target)
        {
            try
            {
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("org.claude.kks.peniswardrobe.pro", out var info) && info?.Instance != null)
                {
                    var mi = AccessTools.Method(info.Instance.GetType(), "OpenPanelForChara");
                    if (mi != null) { mi.Invoke(info.Instance, new object[] { target }); return; }
                }
            }
            catch { }
            ShowToast("请按 Ctrl+Shift+P 或点右下角「★ 阳具衣橱」打开换装面板");
        }

        internal void OnSceneChanged(bool loadedNewScene)
        {
            ApplyGenitalOutlineMode(false);
            _savedGenitalLineWidths.Clear();
            ToyEngine.DisposeAll();
            RestoreAllSuctionBones();
            _maleList.Clear();
            _femaleList.Clear();
            _preferredFemale = null;
            _selectedMaleIdx = 0;
            if (loadedNewScene) StartCoroutine(DelayedPostSceneLoadRepair());
        }

        private void ApplyGenitalOutlineMode(bool hide)
        {
            if (!hide)
            {
                foreach (var kv in _savedGenitalLineWidths)
                    if (kv.Key != null && kv.Key.HasProperty("_LineWidthS"))
                        kv.Key.SetFloat("_LineWidthS", kv.Value);
                _savedGenitalLineWidths.Clear();
                return;
            }
            try
            {
                foreach (var ch in FindObjectsOfType<ChaControl>())
                {
                    if (ch == null) continue;
                    foreach (var smr in ch.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (smr == null) continue;
                        string n = smr.name;
                        if (n != "o_mnpa" && n != "o_mnpb" && n != "o_dankon" && n != "o_dan_f") continue;
                        var mats = smr.materials;
                        if (mats == null) continue;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            var mat = mats[i];
                            if (mat == null || !mat.HasProperty("_LineWidthS")) continue;
                            if (!_savedGenitalLineWidths.ContainsKey(mat))
                                _savedGenitalLineWidths[mat] = mat.GetFloat("_LineWidthS");
                            mat.SetFloat("_LineWidthS", 0f);
                        }
                    }
                }
            }
            catch { }
        }

        private IEnumerator DelayedPostSceneLoadRepair()
        {
            yield return new WaitForSeconds(0.5f);
            RefreshCharaLists();
            RepairAllLiveControllers();
            if (HideGenitalOutline.Value) ApplyGenitalOutlineMode(true);
            yield return new WaitForSeconds(1.5f);
            RefreshCharaLists();
            RepairAllLiveControllers();
            if (HideGenitalOutline.Value) ApplyGenitalOutlineMode(true);
            Logger.LogInfo($"[BP Pro v6.3] Scene calibrated ({_maleList.Count} male/futa, {_femaleList.Count} female, hideOutline={HideGenitalOutline.Value}).");
        }

        private void Update()
        {
            if (ToggleKey.Value.IsDown()) _showPanel = !_showPanel;

            if (Time.unscaledTime >= _nextCharaScan)
            {
                _nextCharaScan = Time.unscaledTime + 1.0f;
                RefreshCharaLists();
                PruneDeadFemales();
                if (DetachFromLeftPanel.Value && !_leftPanelCleaned) TryHideExistingLeftPanelCategory();
            }
        }

        private void PruneDeadFemales()
        {
            _deadFemales.Clear();
            foreach (var kv in _suctionStates)
                if (kv.Key == null || (kv.Value.VagRoot == null && kv.Value.AnaRoot == null && kv.Value.OralRoot == null))
                    _deadFemales.Add(kv.Key);
            for (int i = 0; i < _deadFemales.Count; i++) _suctionStates.Remove(_deadFemales[i]);
            if (_preferredFemale == null) _preferredFemale = null;
        }

        private void LateUpdate()
        {
            if (_bpCtrlType != null)
            {
                foreach (var st in _suctionStates.Values) st.ActiveThisFrame = false;

                if (EnableSuctionEngine.Value)
                {
                    for (int i = 0; i < _maleList.Count; i++)
                    {
                        var male = _maleList[i];
                        if (male == null) continue;
                        var bp = male.GetComponent(_bpCtrlType) as MonoBehaviour;
                        if (bp == null || !bp.enabled) continue;
                        StepSuctionForController(male, bp);
                    }
                }

                float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
                foreach (var st in _suctionStates.Values)
                {
                    if (!st.ActiveThisFrame && st.RestCaptured)
                    {
                        st.CurrentAxialOffset = Mathf.Lerp(st.CurrentAxialOffset, 0f, dt * LipElasticReturn.Value);
                        if (st.VagRoot != null) st.VagRoot.localPosition = Vector3.Lerp(st.VagRoot.localPosition, st.VagRestLocalPos, dt * LipElasticReturn.Value);
                        if (st.AnaRoot != null) st.AnaRoot.localPosition = Vector3.Lerp(st.AnaRoot.localPosition, st.AnaRestLocalPos, dt * LipElasticReturn.Value);
                        if (st.OralRoot != null) st.OralRoot.localPosition = Vector3.Lerp(st.OralRoot.localPosition, st.OralRestLocalPos, dt * LipElasticReturn.Value);
                        if (st.BellyBone != null) st.BellyBone.localPosition = Vector3.Lerp(st.BellyBone.localPosition, st.BellyRestLocalPos, dt * 6f);
                        st.LivePhase = "待机";
                    }
                }
            }

            // StepBoundProp runs dead-last via BpProLatePostRunner [DefaultExecutionOrder(32000)] so all DynamicBones/FK/KKPE have already finished!
            ToyEngine.StepOnahole();
        }

        private void StepSuctionForController(ChaControl male, MonoBehaviour bp)
        {
            if (!(bool)(_fiDanTargetsValid?.GetValue(bp) ?? false)) return;
            var danEntry = _fiDanEntryChild?.GetValue(bp) as Transform;
            var danEnd = _fiDanEndChild?.GetValue(bp) as Transform;
            var colAgent = _fiColAgent?.GetValue(bp);
            var danAgent = _fiDanAgent?.GetValue(bp);
            if (danEntry == null || danEnd == null || colAgent == null || danAgent == null) return;

            var female = AccessTools.Field(colAgent.GetType(), "m_collisionCharacter")?.GetValue(colAgent) as ChaControl;
            if (female == null || female == male) return;

            bool isKokan = (bool)(_fiIsKokan?.GetValue(bp) ?? false);
            bool isAna = (bool)(_fiIsAna?.GetValue(bp) ?? false);
            bool isOral = (bool)(_fiIsOral?.GetValue(bp) ?? false);
            if (!isKokan && !isAna && !isOral) return;

            float clenchWave = RhythmicClench.Value > 0.01f
                ? Mathf.Sin(Time.time * ClenchSpeed.Value * Mathf.PI * 2f) * 0.0014f * RhythmicClench.Value
                : 0f;
            ClampDanColliders(danAgent, Mathf.Clamp(TightWrapRadiusMm.Value * 0.001f - clenchWave, 0.0045f, 0.020f));

            var st = GetOrCreateSuctionState(female);
            if (!st.RestCaptured) return;
            st.ActiveThisFrame = true;

            var danPts = AccessTools.Field(danAgent.GetType(), "m_danPoints")?.GetValue(danAgent);
            float baseLen = (float)(AccessTools.Field(danAgent.GetType(), "m_baseDanLength")?.GetValue(danAgent) ?? 0.12f);
            Vector3 danStart = danEntry.position;
            if (danPts != null)
            {
                var getStart = AccessTools.Method(danPts.GetType(), "GetDanStartPosition");
                if (getStart != null) danStart = (Vector3)getStart.Invoke(danPts, null);
            }

            float depth = Mathf.Max(0f, baseLen - Vector3.Distance(danStart, danEntry.position));
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            float rawVel = (depth - st.PrevDepth) / dt;
            st.PrevDepth = depth;
            st.SmoothVel = Mathf.Lerp(st.SmoothVel, Mathf.Clamp(rawVel, -0.8f, 0.8f), dt * 14f);
            st.LiveDepthCm = depth * 100f;
            st.LiveVelCmS = st.SmoothVel * 100f;

            if (depth > 0.006f)
            {
                if (st.SmoothVel > 0.008f) { st.CurrentAxialOffset += st.SmoothVel * dt * 0.24f * PushInTuckDepth.Value; st.LivePhase = "顶入内卷"; }
                else if (st.SmoothVel < -0.008f) { st.CurrentAxialOffset += st.SmoothVel * dt * 0.34f * PullOutSuctionStrength.Value; st.LivePhase = "拔出吸吮"; }
                else st.LivePhase = "紧密包裹";
            }
            else st.LivePhase = "未进入";

            float retRate = (st.SmoothVel < -0.01f) ? LipElasticReturn.Value * 0.45f : LipElasticReturn.Value;
            st.CurrentAxialOffset = Mathf.Lerp(st.CurrentAxialOffset, 0f, dt * retRate);
            st.CurrentAxialOffset = Mathf.Clamp(st.CurrentAxialOffset, -(isOral ? 0.008f : 0.016f) * PullOutSuctionStrength.Value, (isOral ? 0.005f : 0.011f) * PushInTuckDepth.Value);

            Vector3 shaftDir = (danEnd.position - danEntry.position).normalized;
            if (shaftDir.sqrMagnitude < 0.01f) shaftDir = Vector3.up;

            Transform activeRoot = isKokan ? st.VagRoot : (isAna ? st.AnaRoot : st.OralRoot);
            Vector3 restPos = isKokan ? st.VagRestLocalPos : (isAna ? st.AnaRestLocalPos : st.OralRestLocalPos);
            if (activeRoot != null && activeRoot.parent != null)
                activeRoot.localPosition = restPos + activeRoot.parent.InverseTransformVector(shaftDir * st.CurrentAxialOffset);

            if (isKokan && st.VagDbs.Count > 0 && PetalGripFollow.Value > 0.01f)
            {
                Vector3 petalForce = shaftDir * (st.CurrentAxialOffset * 0.16f * PetalGripFollow.Value);
                float clenchStiff = 0.08f * RhythmicClench.Value * (0.5f + 0.5f * Mathf.Sin(Time.time * ClenchSpeed.Value * Mathf.PI * 2f));
                for (int k = 0; k < st.VagDbs.Count; k++)
                {
                    var db = st.VagDbs[k];
                    if (db == null) continue;
                    db.m_Force = petalForce;
                    db.m_Stiffness = Mathf.Clamp(st.VagOrigStiff[k] + clenchStiff, 0.15f, 0.85f);
                }
            }

            if (isKokan && st.BellyBone != null && st.BellyBone.parent != null && BellyBulgeStrength.Value > 0.01f)
            {
                float deepRatio = Mathf.Clamp01((depth / Mathf.Max(0.05f, baseLen) - 0.50f) / 0.45f);
                Vector3 bellyOut = st.BellyBone.parent.InverseTransformVector(female.transform.forward * (deepRatio * 0.012f * BellyBulgeStrength.Value));
                st.BellyBone.localPosition = Vector3.Lerp(st.BellyBone.localPosition, st.BellyRestLocalPos + bellyOut, dt * 10f);
            }
        }

        private SuctionState GetOrCreateSuctionState(ChaControl female)
        {
            if (_suctionStates.TryGetValue(female, out var existing) && existing.RestCaptured &&
                (existing.VagRoot != null || existing.AnaRoot != null || existing.OralRoot != null))
                return existing;

            var st = new SuctionState { Female = female };
            var allTr = female.GetComponentsInChildren<Transform>(true);
            st.VagRoot = allTr.FirstOrDefault(t => t.name == "cf_J_Vagina_root");
            st.AnaRoot = allTr.FirstOrDefault(t => t.name == "cf_J_Ana_Root" || t.name == "cf_j_ana");
            st.OralRoot = allTr.FirstOrDefault(t => t.name == "cf_J_MouthMove");
            st.BellyBone = allTr.FirstOrDefault(t => t.name == "cf_J_Belly" || t.name == "cf_s_waist01");

            if (st.VagRoot != null) st.VagRestLocalPos = st.VagRoot.localPosition;
            if (st.AnaRoot != null) st.AnaRestLocalPos = st.AnaRoot.localPosition;
            if (st.OralRoot != null) st.OralRestLocalPos = st.OralRoot.localPosition;
            if (st.BellyBone != null) st.BellyRestLocalPos = st.BellyBone.localPosition;
            st.RestCaptured = st.VagRoot != null || st.AnaRoot != null || st.OralRoot != null;

            foreach (var db in female.GetComponentsInChildren<DynamicBone>(true))
            {
                if (db != null && db.m_Root != null && db.m_Root.name.IndexOf("Vagina", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    st.VagDbs.Add(db);
                    st.VagOrigStiff.Add(db.m_Stiffness);
                    st.VagOrigDamp.Add(db.m_Damping);
                }
            }
            _suctionStates[female] = st;
            return st;
        }

        private void RestoreAllSuctionBones()
        {
            foreach (var st in _suctionStates.Values)
            {
                if (!st.RestCaptured) continue;
                if (st.VagRoot != null) st.VagRoot.localPosition = st.VagRestLocalPos;
                if (st.AnaRoot != null) st.AnaRoot.localPosition = st.AnaRestLocalPos;
                if (st.OralRoot != null) st.OralRoot.localPosition = st.OralRestLocalPos;
                if (st.BellyBone != null) st.BellyBone.localPosition = st.BellyRestLocalPos;
                for (int i = 0; i < st.VagDbs.Count; i++)
                {
                    if (st.VagDbs[i] != null)
                    {
                        st.VagDbs[i].m_Force = Vector3.zero;
                        st.VagDbs[i].m_Stiffness = st.VagOrigStiff[i];
                        st.VagDbs[i].m_Damping = st.VagOrigDamp[i];
                    }
                }
            }
            _suctionStates.Clear();
        }

        private void RefreshCharaLists()
        {
            _maleList.Clear();
            _femaleList.Clear();
            foreach (var ch in FindObjectsOfType<ChaControl>())
            {
                if (ch == null) continue;
                if (ch.sex == 0 || ch.fileStatus?.visibleSonAlways == true) _maleList.Add(ch);
                if (ch.sex == 1) _femaleList.Add(ch);
            }
            if (_selectedMaleIdx >= _maleList.Count) _selectedMaleIdx = 0;
        }

        private void TryHideExistingLeftPanelCategory() => SetNativeLeftPanelVisible(false);

        private void SetNativeLeftPanelVisible(bool visible)
        {
            try
            {
                foreach (var txt in Resources.FindObjectsOfTypeAll<Text>())
                {
                    if (txt == null || string.IsNullOrEmpty(txt.text)) continue;
                    if (txt.text.Equals("Better Penetration", StringComparison.OrdinalIgnoreCase) || txt.text.Contains("精细插入物理"))
                    {
                        Transform cat = txt.transform.parent;
                        if (cat != null && ((cat.parent != null && cat.parent.name.IndexOf("Content", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                            cat.name.IndexOf("Better", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            cat.gameObject.SetActive(visible);
                            _leftPanelCleaned = !visible;
                        }
                    }
                }
            }
            catch { }
        }

        private void ShowToast(string msg) { _toastMsg = msg; _toastUntil = Time.unscaledTime + 3.5f; }

        private BpProPreset CaptureCurrentAsPreset(string name, MonoBehaviour bp)
        {
            return new BpProPreset
            {
                Name = name,
                Desc = "自定义保存",
                EnableSuction = EnableSuctionEngine.Value,
                TightWrapMm = TightWrapRadiusMm.Value,
                PullOutSuction = PullOutSuctionStrength.Value,
                PushInTuck = PushInTuckDepth.Value,
                ElasticReturn = LipElasticReturn.Value,
                PetalGrip = PetalGripFollow.Value,
                RhythmicClench = RhythmicClench.Value,
                ClenchSpeed = ClenchSpeed.Value,
                BellyBulge = BellyBulgeStrength.Value,
                LenSquish = bp != null ? (float)(_piLengthSquish?.GetValue(bp, null) ?? 0.28f) : 0.28f,
                GirthSquish = bp != null ? (float)(_piGirthSquish?.GetValue(bp, null) ?? 0.22f) : 0.22f,
                SquishThresh = bp != null ? (float)(_piSquishThreshold?.GetValue(bp, null) ?? 0.25f) : 0.25f,
                AutoTargetMode = bp != null ? (int)(_piDanAutoTarget?.GetValue(bp, null) ?? -1) : -1,
                CondomMode = ToyEngine.CondomEnabled ? 1 : 0,
                CondomStyle = ToyEngine.CondomStyleIdx
            };
        }

        internal void ApplyPresetObject(BpProPreset p, ChaControl male, MonoBehaviour bp)
        {
            if (p == null) return;
            EnableSuctionEngine.Value = p.EnableSuction;
            TightWrapRadiusMm.Value = p.TightWrapMm;
            PullOutSuctionStrength.Value = p.PullOutSuction;
            PushInTuckDepth.Value = p.PushInTuck;
            LipElasticReturn.Value = p.ElasticReturn;
            PetalGripFollow.Value = p.PetalGrip;
            RhythmicClench.Value = p.RhythmicClench;
            ClenchSpeed.Value = p.ClenchSpeed;
            BellyBulgeStrength.Value = p.BellyBulge;

            if (bp != null)
            {
                _piLengthSquish?.SetValue(bp, p.LenSquish, null);
                _piGirthSquish?.SetValue(bp, p.GirthSquish, null);
                _piSquishThreshold?.SetValue(bp, p.SquishThresh, null);
                if (p.AutoTargetMode >= 0)
                {
                    _piDanAutoTarget?.SetValue(bp, p.AutoTargetMode, null);
                    var nc = _fiNodeConstraintPlugin?.GetValue(null);
                    if (nc != null && p.AutoTargetMode > 0) AccessTools.Method(_bpCtrlType, "CheckAutoTarget")?.Invoke(bp, new object[] { nc });
                }
            }
            if (p.CondomMode == 0 && ToyEngine.CondomEnabled) ToyEngine.RemoveCondom();
            else if (p.CondomMode == 1 && male != null)
            {
                ToyEngine.CondomStyleIdx = p.CondomStyle;
                ToyEngine.SetCondomEnabled(male, true);
            }

            RepairAllLiveControllers();
            ShowToast($"已应用预设：{p.Name}");
        }

        private void CleanupRigidPropAndShowRealPenis(ChaControl male)
        {
            int hiddenProps = 0, shownMeshes = 0;
            if (male != null)
            {
                foreach (var smr in male.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.name == "o_dankon" || smr.name == "o_dan_f")
                    { smr.gameObject.SetActive(true); smr.enabled = true; shownMeshes++; }
                }
            }
            if (Studio.Studio.Instance != null)
            {
                foreach (var kv in Studio.Studio.Instance.dicObjectCtrl)
                {
                    if (kv.Value is OCIItem item && item.treeNodeObject != null)
                    {
                        string tn = item.treeNodeObject.textName ?? "";
                        if (tn.IndexOf("Magic", StringComparison.OrdinalIgnoreCase) >= 0 || tn.IndexOf("Johnson", StringComparison.OrdinalIgnoreCase) >= 0)
                        { item.treeNodeObject.SetVisible(false); hiddenProps++; }
                    }
                }
            }
            ShowToast($"已恢复 {shownMeshes} 处真实 BP 阳具，隐藏 {hiddenProps} 个干扰刚体道具");
        }

        // ==================== CLEAN 3-TAB MODERN DARK UI ====================
        private void OnGUI()
        {
            ModernUiStyle.EnsureInit();
            ToyEngine.DrawAimGizmoOverlay();
            if (ShowCornerPill.Value && !_showPanel)
                _pillRect = GUI.Window(PillWindowId, _pillRect, DrawCornerPill, "", GUIStyle.none);
            if (_showPanel)
            {
                _winRect = GUI.Window(MainWindowId, _winRect, DrawMainPanel, "", ModernUiStyle.WindowStyle);
                // Official KKAPI input-blocker: prevents scrolling/clicking panel from moving Studio 3D camera!
                IMGUIUtils.EatInputInRect(_winRect);
            }
        }

        private void DrawCornerPill(int id)
        {
            if (GUI.Button(new Rect(0, 0, _pillRect.width, _pillRect.height), "● BP Pro 交互", ModernUiStyle.PillButton))
                _showPanel = true;
            GUI.DragWindow(new Rect(0, 0, _pillRect.width, 8));
        }

        private void DrawMainPanel(int id)
        {
            if (_maleList.Count == 0 && _femaleList.Count == 0) RefreshCharaLists();
            ChaControl curMale = (_maleList.Count > 0 && _selectedMaleIdx < _maleList.Count) ? _maleList[_selectedMaleIdx] : null;
            MonoBehaviour bp = (curMale != null && _bpCtrlType != null) ? curMale.GetComponent(_bpCtrlType) as MonoBehaviour : null;

            // Header
            GUILayout.BeginHorizontal();
            GUILayout.Label("◆ BetterPenetration Pro", ModernUiStyle.HeaderTitle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("v6.9.5", ModernUiStyle.LabelSub, GUILayout.Width(38f));
            if (GUILayout.Button("★ 阳具衣橱", ModernUiStyle.BtnDefault, GUILayout.Width(76f), GUILayout.Height(24f)))
                OpenWardrobeProPanel(ToyEngine.BoundPropOwner ?? curMale ?? (_femaleList.Count > 0 ? _femaleList[0] : null));
            if (GUILayout.Button("收起", ModernUiStyle.BtnDefault, GUILayout.Width(48f), GUILayout.Height(24f))) _showPanel = false;
            GUILayout.EndHorizontal();

            // Compact Status + Character Switcher Bar (Supports Male BP AND Female External Penis Props!)
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            string statusLine = "等待角色或外挂阳具（支持男角与女角外挂）";
            Color badgeCol = ModernUiStyle.ColAmber;
            SuctionState activeSt = null;
            int curTargetMode = 0;
            bool bpEnabled = false;

            if (curMale != null && bp != null)
            {
                bpEnabled = bp.enabled;
                curTargetMode = (int)(_piDanAutoTarget?.GetValue(bp, null) ?? 0);
                string[] modeNames = { "关闭", "阴道", "后庭", "口腔" };
                string mName = (curTargetMode >= 0 && curTargetMode < 4) ? modeNames[curTargetMode] : "未知";
                var colAgent = _fiColAgent?.GetValue(bp);
                ChaControl targetFem = colAgent != null ? AccessTools.Field(colAgent.GetType(), "m_collisionCharacter")?.GetValue(colAgent) as ChaControl : null;
                string extTag = (ToyEngine.CondomEnabled ? " · [戴套]" : "") + (ToyEngine.OnaholeActive ? " · [飞机杯]" : "") + (ToyEngine.BoundPropItem != null ? " · [外挂]" : "");

                if (bpEnabled && targetFem != null)
                {
                    _suctionStates.TryGetValue(targetFem, out activeSt);
                    string femName = (targetFem.fileParam?.fullname ?? targetFem.name).Trim();
                    string depthTxt = activeSt != null ? $"{activeSt.LiveDepthCm:F1}cm · {activeSt.LivePhase}" : "已对接";
                    statusLine = $"● [{femName}] ({mName})  |  {depthTxt}{extTag}";
                    badgeCol = ModernUiStyle.ColGreen;
                }
                else statusLine = $"○ [{(curMale.fileParam?.fullname ?? curMale.name).Trim()}] 待对接 ({mName}){extTag}";
            }
            else if (ToyEngine.BoundPropItem != null)
            {
                string[] modeNames = { "关闭", "阴道", "后庭", "口腔" };
                string mName = (ToyEngine.BoundPropTargetMode >= 0 && ToyEngine.BoundPropTargetMode < 4) ? modeNames[ToyEngine.BoundPropTargetMode] : "未知";
                string ownerName = ToyEngine.BoundPropOwner != null ? (ToyEngine.BoundPropOwner.fileParam?.fullname ?? ToyEngine.BoundPropOwner.name).Trim() : "场景道具";
                if (ToyEngine.IsSelfTargetBlocked)
                {
                    statusLine = $"⚠ 道具挂在 [{ownerName}] 身上：请把受方切给搭档，或打开下方「允许对准自身（自交 U 弯）」";
                    badgeCol = ModernUiStyle.ColAmber;
                }
                else
                {
                    statusLine = $"● 外挂 [{ownerName}·{ToyEngine.BoundPropName}] → [{ToyEngine.BoundPropTargetName}] ({mName} · {ToyEngine.BoundPropModeTag})";
                    badgeCol = ToyEngine.BoundPropTargetMode > 0 ? ModernUiStyle.ColGreen : ModernUiStyle.ColAmber;
                }
            }
            else if (_femaleList.Count > 0)
            {
                statusLine = "○ 女角色 / 外挂模式就绪 · 在下方点选外挂阳具即可直接驱动";
                badgeCol = ModernUiStyle.ColAccent;
            }

            ModernUiStyle.StatusBadge.normal.textColor = badgeCol;
            GUILayout.Label(statusLine, ModernUiStyle.StatusBadge);

            if (activeSt != null)
                ModernUiStyle.DrawProgressBar(Mathf.Clamp01(activeSt.LiveDepthCm / 12f), ModernUiStyle.ColAccent,
                    $"深入 {activeSt.LiveDepthCm:F1}cm   速度 {activeSt.LiveVelCmS:+0.0;-0.0;0.0}cm/s   拉扯 {activeSt.CurrentAxialOffset * 1000f:+0.0;-0.0;0.0}mm");
            else if (ToyEngine.BoundPropItem != null)
                ModernUiStyle.DrawProgressBar(Mathf.Clamp01(ToyEngine.BoundPropDepthCm / 14f), ModernUiStyle.ColGreen,
                    $"外挂 [{ToyEngine.BoundPropName}] 深入 {ToyEngine.BoundPropDepthCm:F1}cm · 距入口 {ToyEngine.BoundPropDistCm:F1}cm · {ToyEngine.BoundPropPhase}");

            if (_maleList.Count > 1 || _femaleList.Count >= 1)
            {
                if (_maleList.Count > 1)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("攻方:", ModernUiStyle.LabelSub, GUILayout.Width(36f));
                    for (int i = 0; i < _maleList.Count; i++)
                    {
                        string mn = (_maleList[i].fileParam?.fullname ?? _maleList[i].name).Trim();
                        if (DrawCharaSwatchButton(_maleList[i], mn, i == _selectedMaleIdx, 22f))
                            _selectedMaleIdx = i;
                    }
                    GUILayout.EndHorizontal();
                }
                if (_femaleList.Count >= 1)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("受方:", ModernUiStyle.LabelSub, GUILayout.Width(36f));
                    if (GUILayout.Button("自动最近", _preferredFemale == null ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(22f)))
                    { _preferredFemale = null; ToyEngine.SetBoundPropTargetFemale(null); ForceReTarget(bp); }
                    for (int i = 0; i < _femaleList.Count; i++)
                    {
                        var fem = _femaleList[i];
                        string fn = (fem.fileParam?.fullname ?? fem.name).Trim();
                        string tag = (ToyEngine.BoundPropOwner == fem) ? fn + "(佩戴者)" : fn;
                        if (DrawCharaSwatchButton(fem, tag, _preferredFemale == fem, 22f))
                        { _preferredFemale = fem; ToyEngine.SetBoundPropTargetFemale(fem); ForceReTarget(bp); ShowToast($"已锁定受方目标：{fn}"); }
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndVertical();

            GUILayout.Space(4f);

            // 3 ULTRA-CLEAN MAIN TABS!
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("① 基础交互", _mainTab == 0 ? ModernUiStyle.TabActive : ModernUiStyle.TabDefault)) _mainTab = 0;
            if (GUILayout.Button("② 扩展玩法", _mainTab == 1 ? ModernUiStyle.TabActive : ModernUiStyle.TabDefault)) _mainTab = 1;
            if (GUILayout.Button("③ 预设工坊", _mainTab == 2 ? ModernUiStyle.TabActive : ModernUiStyle.TabDefault)) _mainTab = 2;
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            _scroll = GUILayout.BeginScrollView(_scroll);

            if (_mainTab == 0) DrawTabBasic(curMale, bp, bpEnabled, curTargetMode);
            else if (_mainTab == 1) DrawTabExtensions(curMale);
            else DrawTabPresets(curMale, bp);

            GUILayout.EndScrollView();

            if (Time.unscaledTime < _toastUntil && !string.IsNullOrEmpty(_toastMsg))
            {
                GUILayout.Space(3f);
                ModernUiStyle.StatusBadge.normal.textColor = ModernUiStyle.ColGreen;
                GUILayout.Label("✓ " + _toastMsg, ModernUiStyle.StatusBadge);
            }

            GUILayout.Label("Ctrl+Alt+P 开关面板 · 基础默认干净裸装 · 参数随场景保存", ModernUiStyle.LabelSub);
            GUI.DragWindow(new Rect(0, 0, _winRect.width, 32f));
        }

        private void ForceReTarget(MonoBehaviour bp)
        {
            if (bp == null) return;
            var nc = _fiNodeConstraintPlugin?.GetValue(null);
            if (nc != null) AccessTools.Method(_bpCtrlType, "CheckAutoTarget")?.Invoke(bp, new object[] { nc });
            RepairAllLiveControllers();
        }

        // ==================== TAB 1: 基础交互 (CLEAN NAKED DEFAULT) ====================
        private void DrawTabBasic(ChaControl male, MonoBehaviour bp, bool bpEnabled, int curTargetMode)
        {
            // Card 1: Alignment & Target Mode
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("物理对齐与目标部位", ModernUiStyle.SectionTitle);
            if (bp == null)
            {
                // First-class support for Female characters wearing external penis props (Futa / Strap-on)!
                GUILayout.Label("女角色外挂阳具 / 扶她直驱模式（无需男角色）", ModernUiStyle.LabelMain);
                var propList = ToyEngine.ListScenePropCandidates(false);
                if (ToyEngine.BoundPropItem != null)
                {
                    string artTag = ToyEngine.HasArticulatedShaft ? $" · [{ToyEngine.BoundPropBoneCount}节软骨 C1 曲线]" : " · [刚体模式]";
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"已绑定：{ToyEngine.BoundPropName}{artTag} → 受方：{ToyEngine.BoundPropTargetName}", ModernUiStyle.LabelSub);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("解绑", ModernUiStyle.BtnDefault, GUILayout.Width(48f), GUILayout.Height(20f)))
                    { ToyEngine.UnbindProp(); ShowToast("已解绑外挂阳具并恢复原姿"); }
                    GUILayout.EndHorizontal();

                    GUILayout.Space(4f);
                    DrawExternalPropCurveControls();
                }
                else if (propList.Count > 0)
                {
                    GUILayout.Label("检测到场景里已有外挂阳具，点一下直接绑定启用插入与缩裹物理：", ModernUiStyle.LabelSub);
                    int lim = Mathf.Min(propList.Count, 6);
                    for (int i = 0; i < lim; i++)
                    {
                        var it = propList[i];
                        var ow = ExternalPropAndToyEngine.GetPropOwnerChara(it);
                        string owTxt = ow != null ? $"[{ow.fileParam?.fullname?.Trim() ?? ow.name}] " : "";
                        string nm = it.treeNodeObject?.textName ?? $"道具#{i + 1}";
                        if (GUILayout.Button($"▶ 绑定外挂：{owTxt}{nm}", ModernUiStyle.BtnActive, GUILayout.Height(26f)))
                        {
                            ToyEngine.PreferredTargetFemale = _preferredFemale;
                            ShowToast(ToyEngine.BindSpecificItem(it, TightWrapRadiusMm.Value));
                        }
                    }
                }
                else
                {
                    GUILayout.Label("请添加男角色，或按 Ctrl+Shift+P 打开「★ 阳具衣橱」给女角色装备一根外挂阳具后再绑定。", ModernUiStyle.LabelSub);
                }
            }
            else
            {
                bool nextEn = ModernUiStyle.DrawToggleSwitch("启用智能对齐与真实插入", "自动释放阳具 FK 并贴合进入女角色目标部位。", bpEnabled);
                if (nextEn != bpEnabled)
                {
                    if (!nextEn) { AccessTools.Method(_bpCtrlType, "ClearDanAgent")?.Invoke(bp, null); bp.enabled = false; ShowToast("已关闭物理对齐"); }
                    else
                    {
                        bp.enabled = true;
                        AccessTools.Method(_bpCtrlType, "InitializeDanAgent")?.Invoke(bp, null);
                        var nc = _fiNodeConstraintPlugin?.GetValue(null);
                        if (nc != null) AccessTools.Method(_bpCtrlType, "AddDanConstraints")?.Invoke(bp, new object[] { nc, null, null });
                        AccessTools.Method(_bpCtrlType, "ReleaseDanBonesFromFK")?.Invoke(bp, null);
                        RepairAllLiveControllers();
                        ShowToast("已启用物理对齐");
                    }
                }

                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                string[] labels = { "关闭", "阴道", "后庭", "口腔" };
                for (int m = 0; m < 4; m++)
                {
                    if (GUILayout.Button(labels[m], curTargetMode == m ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(28f)))
                    {
                        _piDanAutoTarget?.SetValue(bp, m, null);
                        if (m > 0) ForceReTarget(bp);
                        ShowToast($"目标部位已切为：{labels[m]}");
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // Card 2: Core 4 Suction & Wrap Sliders (Super Clean!)
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("核心缩裹与吸吮手感", ModernUiStyle.SectionTitle);
            EnableSuctionEngine.Value = ModernUiStyle.DrawToggleSwitch("启用真实缩裹吸吮物理", "实时驱动入口翻卷、拔出吸住拉扯与回弹。", EnableSuctionEngine.Value);
            GUILayout.Space(4f);

            float newWrap = ModernUiStyle.DrawModernSlider("入口贴合紧度（防破面核心）", "越小包裹越紧致，推荐 8.5~12mm。", TightWrapRadiusMm.Value, 5.0f, 18.0f, $"{TightWrapRadiusMm.Value:F1} mm", 10.5f);
            if (Mathf.Abs(newWrap - TightWrapRadiusMm.Value) > 0.01f) { TightWrapRadiusMm.Value = newWrap; RepairAllLiveControllers(); }

            PullOutSuctionStrength.Value = ModernUiStyle.DrawModernSlider("拔出吸住拉扯感", "拔出时湿润摩擦把肉壁向外吸住拉扯的幅度。", PullOutSuctionStrength.Value, 0f, 2.0f, $"{Mathf.RoundToInt(PullOutSuctionStrength.Value * 100)}%", 1.15f);
            PushInTuckDepth.Value = ModernUiStyle.DrawModernSlider("顶入内卷缩裹感", "顶入时入口边缘向里翻卷包裹的深度。", PushInTuckDepth.Value, 0f, 2.0f, $"{Mathf.RoundToInt(PushInTuckDepth.Value * 100)}%", 0.95f);
            LipElasticReturn.Value = ModernUiStyle.DrawModernSlider("肉壁回弹柔韧度", "越低越缠绵，越高回弹越干脆紧致。", LipElasticReturn.Value, 1.5f, 18.0f, $"{LipElasticReturn.Value:F1}", 7.5f);
            GUILayout.EndVertical();

            // Collapsible Drawer: Advanced & Squish (Keeps Tab 1 ultra-clean!)
            if (GUILayout.Button(_expandAdvanced ? "▾ 收起进阶手感与挤压微调" : "▸ 展开进阶手感与挤压微调（花瓣 / 脉冲 / 小腹 / 挤压）", ModernUiStyle.BtnDefault, GUILayout.Height(26f)))
                _expandAdvanced = !_expandAdvanced;

            if (_expandAdvanced)
            {
                GUILayout.BeginVertical(ModernUiStyle.CardStyle);
                GUILayout.Label("花瓣、呼吸收紧与小腹起伏", ModernUiStyle.SectionTitle);
                bool nextHideOutline = ModernUiStyle.DrawToggleSwitch("特写去除私处与阳具黑描边", "隐藏 o_mnpa / o_dankon 生硬黑线，特写观感更写实柔和。", HideGenitalOutline.Value);
                if (nextHideOutline != HideGenitalOutline.Value)
                {
                    HideGenitalOutline.Value = nextHideOutline;
                    ApplyGenitalOutlineMode(nextHideOutline);
                    ShowToast(nextHideOutline ? "已隐藏私处与阳具生硬黑描边" : "已恢复原始卡通黑描边");
                }
                GUILayout.Space(4f);
                PetalGripFollow.Value = ModernUiStyle.DrawModernSlider("12 条花瓣随动包裹力", null, PetalGripFollow.Value, 0f, 1.5f, $"{Mathf.RoundToInt(PetalGripFollow.Value * 100)}%", 0.90f);
                RhythmicClench.Value = ModernUiStyle.DrawModernSlider("呼吸感脉冲收紧", null, RhythmicClench.Value, 0f, 1.0f, $"{Mathf.RoundToInt(RhythmicClench.Value * 100)}%", 0.35f);
                ClenchSpeed.Value = ModernUiStyle.DrawModernSlider("脉冲收紧节奏", null, ClenchSpeed.Value, 0.3f, 4.0f, $"{ClenchSpeed.Value:F2} Hz", 1.35f);
                BellyBulgeStrength.Value = ModernUiStyle.DrawModernSlider("深插小腹顶起幅度", null, BellyBulgeStrength.Value, 0f, 1.5f, $"{Mathf.RoundToInt(BellyBulgeStrength.Value * 100)}%", 0.75f);

                if (bp != null)
                {
                    GUILayout.Space(6f);
                    if (GUILayout.Button(_expandNativeBp ? "▾ 收起原版 Studio 左侧 BP 全部底层参数（9 项零阉割）" : "▸ 展开原版 Studio 左侧 BP 全部底层参数（碰撞缩放 / 挤压 / 推拉速率）", ModernUiStyle.BtnDefault, GUILayout.Height(24f)))
                        _expandNativeBp = !_expandNativeBp;
                    if (_expandNativeBp)
                    {
                        GUILayout.Space(4f);
                        GUILayout.Label("原版左侧 BP 完整手动微调（与 Studio 原生栏 100% 同步）", ModernUiStyle.SectionTitle);

                        float radSc = (float)(_piRadiusScale?.GetValue(bp, null) ?? 1.0f);
                        float nRadSc = ModernUiStyle.DrawModernSlider("碰撞体半径倍率 (Collider Radius)", "原版左侧栏参数，推荐 0.8~1.1x。", radSc, 0.5f, 1.5f, $"{radSc:F2}x", 1.0f);
                        if (Mathf.Abs(nRadSc - radSc) > 0.005f) _piRadiusScale?.SetValue(bp, nRadSc, null);

                        float ls = (float)(_piLengthScale?.GetValue(bp, null) ?? 1.0f);
                        float nLs = ModernUiStyle.DrawModernSlider("碰撞体长度倍率 (Collider Length)", null, ls, 0.5f, 1.5f, $"{ls:F2}x", 1.0f);
                        if (Mathf.Abs(nLs - ls) > 0.005f) _piLengthScale?.SetValue(bp, nLs, null);

                        float lenSq = (float)(_piLengthSquish?.GetValue(bp, null) ?? 0.28f);
                        float nLenSq = ModernUiStyle.DrawModernSlider("顶到底弹性压缩 (Length Squish)", null, lenSq, 0f, 1.0f, $"{Mathf.RoundToInt(lenSq * 100)}%", 0.28f);
                        if (Mathf.Abs(nLenSq - lenSq) > 0.005f) _piLengthSquish?.SetValue(bp, nLenSq, null);

                        float gSq = (float)(_piGirthSquish?.GetValue(bp, null) ?? 0.22f);
                        float nGSq = ModernUiStyle.DrawModernSlider("受压膨胀增粗 (Girth Squish)", null, gSq, 0f, 2.0f, $"{Mathf.RoundToInt(gSq * 100)}%", 0.22f);
                        if (Mathf.Abs(nGSq - gSq) > 0.005f) _piGirthSquish?.SetValue(bp, nGSq, null);

                        float thr = (float)(_piSquishThreshold?.GetValue(bp, null) ?? 0.25f);
                        float nThr = ModernUiStyle.DrawModernSlider("起压深度阈值 (Squish Threshold)", null, thr, 0f, 1.0f, $"{Mathf.RoundToInt(thr * 100)}%", 0.25f);
                        if (Mathf.Abs(nThr - thr) > 0.005f) _piSquishThreshold?.SetValue(bp, nThr, null);

                        float maxPush = (float)(_piMaxPush?.GetValue(bp, null) ?? 0.012f);
                        float nMaxPush = ModernUiStyle.DrawModernSlider("肉壁最大顶入位移 (Max Push)", "原版左侧栏参数（0~0.30），过大易穿模。", maxPush, 0f, 0.30f, $"{maxPush:F3}", 0.012f);
                        if (Mathf.Abs(nMaxPush - maxPush) > 0.0005f) _piMaxPush?.SetValue(bp, nMaxPush, null);

                        float maxPull = (float)(_piMaxPull?.GetValue(bp, null) ?? 0.012f);
                        float nMaxPull = ModernUiStyle.DrawModernSlider("肉壁最大拔出拉扯 (Max Pull)", "原版左侧栏参数（0~0.30）。", maxPull, 0f, 0.30f, $"{maxPull:F3}", 0.012f);
                        if (Mathf.Abs(nMaxPull - maxPull) > 0.0005f) _piMaxPull?.SetValue(bp, nMaxPull, null);

                        float pullRate = (float)(_piPullRate?.GetValue(bp, null) ?? 18.0f);
                        float nPullRate = ModernUiStyle.DrawModernSlider("拉扯响应速率 (Pull Rate)", null, pullRate, 0f, 50f, $"{pullRate:F1}", 18.0f);
                        if (Mathf.Abs(nPullRate - pullRate) > 0.1f) _piPullRate?.SetValue(bp, nPullRate, null);

                        float retRate = (float)(_piReturnRate?.GetValue(bp, null) ?? 0.30f);
                        float nRetRate = ModernUiStyle.DrawModernSlider("原版回弹速率 (Return Rate)", null, retRate, 0f, 1.0f, $"{retRate:F2}", 0.30f);
                        if (Mathf.Abs(nRetRate - retRate) > 0.005f) _piReturnRate?.SetValue(bp, nRetRate, null);
                    }
                }
                GUILayout.EndVertical();
            }
        }

        // ==================== TAB 2: 扩展玩法 (CLEAN 3-WAY SUBTABS) ====================
        private void DrawTabExtensions(ChaControl male)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("避孕套仿真", _extSubTab == 0 ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(26f))) _extSubTab = 0;
            if (GUILayout.Button("飞机杯仿真", _extSubTab == 1 ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(26f))) _extSubTab = 1;
            if (GUILayout.Button("外挂道具弯曲联动", _extSubTab == 2 ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(26f))) _extSubTab = 2;
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            if (_extSubTab == 0) DrawExtCondom(male);
            else if (_extSubTab == 1) DrawExtOnahole(male);
            else DrawExtProps(male);
        }

        private void DrawExtCondom(ChaControl male)
        {
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("动态贴合乳胶避孕套（KKS 原生透明高光材质 · 零纯黑）", ModernUiStyle.SectionTitle);

            bool nextEn = ModernUiStyle.DrawToggleSwitch("为当前男角色穿戴动态避孕套", "共享真实阳具骨骼，100% 跟随弯曲、挤压与抽插。", ToyEngine.CondomEnabled);
            if (nextEn != ToyEngine.CondomEnabled)
                ShowToast(ToyEngine.SetCondomEnabled(male, nextEn));

            GUILayout.Space(4f);
            GUILayout.Label("款式一键切换（点击即穿戴并实时换色）", ModernUiStyle.LabelSub);
            string[] styles = { "001 超薄透明", "经典乳白", "樱花粉嫩", "冰蓝润透", "黑丝情趣半透", "金润油亮" };
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 3; col++)
                {
                    int idx = row * 3 + col;
                    bool isSel = ToyEngine.CondomEnabled && ToyEngine.CondomStyleIdx == idx;
                    if (GUILayout.Button(styles[idx], isSel ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(25f)))
                    {
                        ToyEngine.CondomStyleIdx = idx;
                        if (!ToyEngine.CondomEnabled) ShowToast(ToyEngine.SetCondomEnabled(male, true));
                        else { ToyEngine.ApplyCondomVisuals(); ShowToast("已切换套体款式：" + styles[idx]); }
                    }
                }
                GUILayout.EndHorizontal();
            }

            if (ToyEngine.CondomEnabled)
            {
                GUILayout.Space(4f);
                float nOp = ModernUiStyle.DrawModernSlider("套体不透明度", null, ToyEngine.CondomOpacity, 0.08f, 0.78f, $"{Mathf.RoundToInt(ToyEngine.CondomOpacity * 100)}%", 0.32f);
                if (Mathf.Abs(nOp - ToyEngine.CondomOpacity) > 0.005f) { ToyEngine.CondomOpacity = nOp; ToyEngine.ApplyCondomVisuals(); }

                float nGl = ModernUiStyle.DrawModernSlider("湿润反光光泽", null, ToyEngine.CondomGloss, 0.2f, 1.0f, $"{Mathf.RoundToInt(ToyEngine.CondomGloss * 100)}%", 0.92f);
                if (Mathf.Abs(nGl - ToyEngine.CondomGloss) > 0.005f) { ToyEngine.CondomGloss = nGl; ToyEngine.ApplyCondomVisuals(); }

                float nTh = ModernUiStyle.DrawModernSlider("贴合厚度（防穿插）", null, ToyEngine.CondomThicknessMm, 0.20f, 1.50f, $"{ToyEngine.CondomThicknessMm:F2} mm", 0.55f);
                if (Mathf.Abs(nTh - ToyEngine.CondomThicknessMm) > 0.04f) { ToyEngine.CondomThicknessMm = nTh; ToyEngine.RebuildCondomThickness(); }
            }
            GUILayout.EndVertical();

            // Catalog 3D Condom Props + Male BP Penis Hot-Switcher
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("生成官方 3D 避孕套道具 & 切换角色原生 BP 阳具款式", ModernUiStyle.SectionTitle);
            GUILayout.BeginHorizontal();
            for (int c = 0; c < 4; c++)
            {
                if (GUILayout.Button($"生成 Condom {c + 1}", ModernUiStyle.BtnDefault, GUILayout.Height(24f)))
                {
                    var it = ToyEngine.SpawnStudioItem(7, 101, 100017857 + c, $"避孕套道具 {c + 1}");
                    ShowToast(it != null ? $"已在场景生成官方 3D 道具 Condom {c + 1}" : "生成失败，请确认 DeathWeasel Condom mod 已装");
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("热切换男角色 UncensorSelector 阳具模型（无需退回捏人）：", ModernUiStyle.LabelSub);
            GUILayout.BeginHorizontal();
            string[] penises = { "BP SAC Dong", "BP SoS", "BP Cartoon", "BP Bubblegum" };
            string[] pLabels = { "写实 SAC", "精模 SoS", "卡通款", "粉嫩款" };
            for (int i = 0; i < penises.Length; i++)
                if (GUILayout.Button(pLabels[i], ModernUiStyle.BtnDefault, GUILayout.Height(24f)))
                    ShowToast(ToyEngine.SwitchMaleBpPenis(male, penises[i]));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawExtOnahole(ChaControl male)
        {
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("飞机杯交互仿真（支持真 3D Tenga / 透明硅胶杯 / 场景任意道具）", ModernUiStyle.SectionTitle);
            GUILayout.Label($"当前挂载：{ToyEngine.OnaholeSourceName}", ModernUiStyle.LabelSub);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("一键生成真 3D Tenga", ModernUiStyle.BtnActive, GUILayout.Height(26f)))
                ShowToast(ToyEngine.StartOnaholeWithCatalogTenga(male, false));
            if (GUILayout.Button("生成 Tenga (Prop)", ModernUiStyle.BtnDefault, GUILayout.Height(26f)))
                ShowToast(ToyEngine.StartOnaholeWithCatalogTenga(male, true));
            if (ToyEngine.OnaholeActive && GUILayout.Button("卸载", ModernUiStyle.BtnDefault, GUILayout.Width(50f), GUILayout.Height(26f)))
            { ToyEngine.StopOnahole(); ShowToast("已卸载飞机杯"); }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.Label("或直接切换内置透明软硅胶杯：", ModernUiStyle.LabelSub);
            GUILayout.BeginHorizontal();
            string[] sleeves = { "透明水晶杯", "粉嫩名器杯", "酷黑磨砂杯" };
            for (int s = 0; s < 3; s++)
                if (GUILayout.Button(sleeves[s], (ToyEngine.OnaholeActive && ToyEngine.OnaholeSourceName.Contains(sleeves[s])) ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(24f)))
                    ShowToast(ToyEngine.StartOnaholeBuiltIn(male, s));
            GUILayout.EndHorizontal();

            if (ToyEngine.OnaholeActive)
            {
                GUILayout.Space(6f);
                GUILayout.Label("抽动节奏模式：", ModernUiStyle.LabelSub);
                string[] rhythms = { "匀速", "慢进快出", "快进慢出", "渐强高潮", "手动" };
                GUILayout.BeginHorizontal();
                for (int r = 0; r < rhythms.Length; r++)
                    if (GUILayout.Button(rhythms[r], ToyEngine.OnaholeRhythmMode == r ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(24f)))
                        ToyEngine.OnaholeRhythmMode = r;
                GUILayout.EndHorizontal();

                if (ToyEngine.OnaholeRhythmMode == 4)
                    ToyEngine.OnaholeManualPos = ModernUiStyle.DrawModernSlider("手动套筒位置", null, ToyEngine.OnaholeManualPos, 0.05f, 0.95f, $"{Mathf.RoundToInt(ToyEngine.OnaholeManualPos * 100)}%", 0.5f);
                else
                {
                    ToyEngine.OnaholeSpeedHz = ModernUiStyle.DrawModernSlider("抽动速度", null, ToyEngine.OnaholeSpeedHz, 0.3f, 4.5f, $"{ToyEngine.OnaholeSpeedHz:F1} 次/秒", 1.6f);
                    ToyEngine.OnaholeStrokeRange = ModernUiStyle.DrawModernSlider("抽动行程范围", null, ToyEngine.OnaholeStrokeRange, 0.2f, 1.0f, $"{Mathf.RoundToInt(ToyEngine.OnaholeStrokeRange * 100)}%", 0.72f);
                }
                ToyEngine.OnaholeSqueeze = ModernUiStyle.DrawModernSlider("紧致挤压与吸吮变形", null, ToyEngine.OnaholeSqueeze, 0f, 1.0f, $"{Mathf.RoundToInt(ToyEngine.OnaholeSqueeze * 100)}%", 0.48f);
            }
            GUILayout.EndVertical();

            // Scene item picker for custom onahole props
            DrawSceneItemPickerCard("或从场景已有道具里点选作为杯体：", item => ShowToast(ToyEngine.StartOnaholeOnItem(male, item)), null);
        }

        private void DrawExternalPropCurveControls()
        {
            ToyEngine.AutoAimBoundProp = ModernUiStyle.DrawToggleSwitch(
                "启用 C1 贝塞尔弯曲瞄准与同轴插入",
                "多节软骨自动同轴对齐入口并沿体内通道平滑深入（自动防 Studio FK 覆盖）。",
                ToyEngine.AutoAimBoundProp);

            bool nextSelf = ModernUiStyle.DrawToggleSwitch(
                "允许对准自身（自交 U 弯特技）",
                "默认关闭只锁搭档；开启后可把受方选为佩戴者本人，自动生成顺滑 U 形水滴弯入自身。",
                ToyEngine.AllowSelfTarget);
            if (nextSelf != ToyEngine.AllowSelfTarget)
            {
                ToyEngine.SetAllowSelfTarget(nextSelf);
                ShowToast(nextSelf ? "已开启自交 U 弯特技（受方可选自己）" : "已切回常规搭档模式（自动排除自身）");
            }

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            string[] labels = { "关闭", "阴道", "后庭", "口腔" };
            for (int m = 0; m < 4; m++)
            {
                if (GUILayout.Button(labels[m], ToyEngine.BoundPropTargetMode == m ? ModernUiStyle.BtnActive : ModernUiStyle.BtnDefault, GUILayout.Height(26f)))
                {
                    ToyEngine.BoundPropTargetMode = m;
                    ShowToast($"外挂目标部位已切为：{labels[m]}");
                }
            }
            GUILayout.EndHorizontal();

            if (ToyEngine.HasArticulatedShaft && ToyEngine.AutoAimBoundProp && ToyEngine.BoundPropTargetMode > 0)
            {
                GUILayout.Space(4f);
                ToyEngine.EnableInternalSquish = ModernUiStyle.DrawToggleSwitch(
                    "防穿背/防穿腰躯干包络保护（推荐常开）",
                    "自动沿受方真实脊柱曲线导向，超长阳具在体内弹性压缩，杜绝捅穿后背、侧腰或后脑勺。",
                    ToyEngine.EnableInternalSquish);
                if (ToyEngine.EnableInternalSquish)
                {
                    ToyEngine.PropMaxDepthRatio = ModernUiStyle.DrawModernSlider(
                        "最大体内安全深度上限", "基于骨盆→腰腹中心（waist02→腰中点）自动换算，默认 78%（约12.5cm）杜绝穿出细腰。",
                        ToyEngine.PropMaxDepthRatio, 0.40f, 1.00f, $"{Mathf.RoundToInt(ToyEngine.PropMaxDepthRatio * 100)}%", 0.78f);
                }
                ToyEngine.PropBendSmoothness = ModernUiStyle.DrawModernSlider(
                    "弯曲弧度柔和度", "0% 偏直插，65% 自然生理弧度，100% 大弧度绕弯。",
                    ToyEngine.PropBendSmoothness, 0.0f, 1.0f, $"{Mathf.RoundToInt(ToyEngine.PropBendSmoothness * 100)}%", 0.65f);

                ToyEngine.ShowAimGizmo = ModernUiStyle.DrawToggleSwitch(
                    "显示 3D 瞄准引导线与目标球（调姿辅助）",
                    "绿球=外挂根部 · 青线=弯曲轨迹 · 粉球=锁定的受方真实入口（不进场景保存，拍照时关闭即可）。",
                    ToyEngine.ShowAimGizmo);

                GUILayout.Space(3f);
                if (GUILayout.Button(_expandRootTune ? "▾ 收起外挂手动精调（入口三轴 X/Y/Z + 根部位置/角度）" : "▸ 展开外挂手动精调（入口三轴微调 + 根部位置/旋转）", ModernUiStyle.BtnDefault, GUILayout.Height(24f)))
                    _expandRootTune = !_expandRootTune;

                if (_expandRootTune)
                {
                    ToyEngine.PropEntryOffsetYCm = ModernUiStyle.DrawModernSlider("入口上下微调 (Y)", null, ToyEngine.PropEntryOffsetYCm, -6.0f, 6.0f, $"{ToyEngine.PropEntryOffsetYCm:+0.0;-0.0;0.0} cm", 0.0f);
                    ToyEngine.PropEntryOffsetZCm = ModernUiStyle.DrawModernSlider("入口前后微调 (Z)", null, ToyEngine.PropEntryOffsetZCm, -6.0f, 6.0f, $"{ToyEngine.PropEntryOffsetZCm:+0.0;-0.0;0.0} cm", 0.0f);
                    ToyEngine.PropEntryOffsetXCm = ModernUiStyle.DrawModernSlider("入口左右微调 (X)", null, ToyEngine.PropEntryOffsetXCm, -6.0f, 6.0f, $"{ToyEngine.PropEntryOffsetXCm:+0.0;-0.0;0.0} cm", 0.0f);

                    var ca = ToyEngine.BoundPropItem?.guideObject?.changeAmount;
                    if (ca != null)
                    {
                        GUILayout.Space(4f);
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("外挂道具根部快捷微调（直通 Studio 坐标）", ModernUiStyle.LabelSub);
                        if (GUILayout.Button("↺ 朝前摆正 (RotX=90°)", ModernUiStyle.BtnDefault, GUILayout.Width(134f), GUILayout.Height(21f)))
                        { ca.rot = new Vector3(90f, 0f, 0f); ShowToast("已将根部旋转摆正为朝前（补偿 a_n_dan -90° 挂点）"); }
                        GUILayout.EndHorizontal();
                        Vector3 p = ca.pos;
                        float px = ModernUiStyle.DrawModernSlider("根部左右 (Pos X)", null, p.x, -0.35f, 0.35f, $"{p.x * 100f:+0.0;-0.0;0.0} cm", 0f);
                        float py = ModernUiStyle.DrawModernSlider("根部上下 (Pos Y)", null, p.y, -0.35f, 0.35f, $"{p.y * 100f:+0.0;-0.0;0.0} cm", 0f);
                        float pz = ModernUiStyle.DrawModernSlider("根部前后 (Pos Z)", null, p.z, -0.35f, 0.35f, $"{p.z * 100f:+0.0;-0.0;0.0} cm", 0f);
                        if (Mathf.Abs(px - p.x) > 0.0005f || Mathf.Abs(py - p.y) > 0.0005f || Mathf.Abs(pz - p.z) > 0.0005f)
                            ca.pos = new Vector3(px, py, pz);

                        Vector3 r = ca.rot;
                        float rx = ModernUiStyle.DrawModernSlider("根部俯仰 (Rot X)", null, r.x, -180f, 360f, $"{r.x:F0}°", 0f);
                        float ry = ModernUiStyle.DrawModernSlider("根部左右转 (Rot Y)", null, r.y, -180f, 360f, $"{r.y:F0}°", 0f);
                        float rz = ModernUiStyle.DrawModernSlider("根部翻滚 (Rot Z)", null, r.z, -180f, 360f, $"{r.z:F0}°", 0f);
                        if (Mathf.Abs(rx - r.x) > 0.2f || Mathf.Abs(ry - r.y) > 0.2f || Mathf.Abs(rz - r.z) > 0.2f)
                            ca.rot = new Vector3(rx, ry, rz);
                    }
                }

                if (ToyEngine.AllowSelfTarget)
                {
                    ToyEngine.PropSelfLoopRadiusCm = ModernUiStyle.DrawModernSlider(
                        "自交 U 弯弧度半径", "越小深入越深，越大向前绕出耻骨的弧度越宽松。",
                        ToyEngine.PropSelfLoopRadiusCm, 4.0f, 16.0f, $"{ToyEngine.PropSelfLoopRadiusCm:F1} cm", 7.5f);
                }
                GUILayout.Label(
                    $"曲线诊断：{ToyEngine.BoundPropBoneCount} 节软骨 · 有效总长 {ToyEngine.BoundPropTotalLenCm:F1}cm · 距入口 {ToyEngine.BoundPropDistCm:F1}cm · 体内倍率 {Mathf.RoundToInt(ToyEngine.BoundPropSquishPct)}% · {ToyEngine.BoundPropModeTag}",
                    ModernUiStyle.LabelSub);
            }
        }

        private void DrawExtProps(ChaControl male)
        {
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("外挂阳具多节软骨 C1 弯曲插入联动", ModernUiStyle.SectionTitle);
            GUILayout.Label("提示：阳具穿戴替换、分类翻页、三轴尺寸/材质预设与防泥鳅微调，请使用独立插件「★ 阳具衣橱 Pro」（快捷键 Ctrl+Shift+P 或右下角按钮）。本页负责把场景里的外挂道具接入真弯曲插入与肉壁缩裹。", ModernUiStyle.LabelSub);

            string artTag = ToyEngine.HasArticulatedShaft ? $" · [{ToyEngine.BoundPropBoneCount} 节软骨 C1 曲线]" : "";
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"当前联动道具：{ToyEngine.BoundPropName}{artTag}", ModernUiStyle.LabelMain);
            GUILayout.FlexibleSpace();
            if (ToyEngine.BoundPropItem != null && GUILayout.Button("解绑", ModernUiStyle.BtnActive, GUILayout.Width(48f), GUILayout.Height(22f)))
            { ToyEngine.UnbindProp(); ShowToast("已解绑外挂道具并恢复原姿"); }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("绑定 Studio 当前选中的外挂道具", ModernUiStyle.BtnActive, GUILayout.Height(26f)))
            {
                OCIItem sel = null;
                var nodes = Studio.Studio.Instance?.treeNodeCtrl?.selectNodes;
                if (nodes != null)
                {
                    foreach (var n in nodes)
                        if (Studio.Studio.Instance.dicInfo.TryGetValue(n, out var info) && info is OCIItem it) { sel = it; break; }
                }
                if (sel != null) ToyEngine.PreferredTargetFemale = _preferredFemale;
                ShowToast(sel != null ? ToyEngine.BindSpecificItem(sel, TightWrapRadiusMm.Value) : "请先在右侧工作区选中一个外挂阳具道具");
            }
            if (GUILayout.Button("隐藏干扰道具 · 恢复原生 BP", ModernUiStyle.BtnDefault, GUILayout.Height(26f)))
                CleanupRigidPropAndShowRealPenis(male);
            GUILayout.EndHorizontal();

            if (ToyEngine.BoundPropItem != null)
            {
                GUILayout.Space(4f);
                DrawExternalPropCurveControls();
            }
            GUILayout.EndVertical();

            DrawSceneItemPickerCard("或点击场景已有道具绑定弯曲插入：", item => { ToyEngine.PreferredTargetFemale = _preferredFemale; ShowToast(ToyEngine.BindSpecificItem(item, TightWrapRadiusMm.Value)); }, ToyEngine.BoundPropItem);
        }

        private void DrawSceneItemPickerCard(string title, Action<OCIItem> onPick, OCIItem activeItem)
        {
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(title, ModernUiStyle.SectionTitle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(_showAllSceneItems ? "仅看道具" : "显示全部", ModernUiStyle.BtnDefault, GUILayout.Width(68f), GUILayout.Height(20f)))
                _showAllSceneItems = !_showAllSceneItems;
            GUILayout.EndHorizontal();

            var items = ToyEngine.ListScenePropCandidates(_showAllSceneItems);
            if (items.Count == 0)
            {
                GUILayout.Label("当前场景暂无可选道具（可点击上方直接生成，或切「显示全部」）。", ModernUiStyle.LabelSub);
            }
            else
            {
                int limit = Mathf.Min(items.Count, 12);
                for (int i = 0; i < limit; i++)
                {
                    var it = items[i];
                    string name = it.treeNodeObject?.textName ?? $"道具 #{i + 1}";
                    bool isSel = (it == activeItem);
                    if (GUILayout.Button((isSel ? "● " : "○ ") + name, isSel ? ModernUiStyle.BtnActive : ModernUiStyle.PresetBtn, GUILayout.Height(24f)))
                        onPick(it);
                }
                if (items.Count > limit)
                    GUILayout.Label($"… 共 {items.Count} 个道具，已显示前 {limit} 个", ModernUiStyle.LabelSub);
            }
            GUILayout.EndVertical();
        }

        // ==================== TAB 3: 预设工坊 (BUILT-IN + CUSTOM + A/B) ====================
        private void DrawTabPresets(ChaControl male, MonoBehaviour bp)
        {
            // A/B Creator Compare Bar
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("创作者 A / B 快速对比器（调手感神技）", ModernUiStyle.SectionTitle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Presets.SlotA == null ? "存为 A 组" : "更新 A 组", ModernUiStyle.BtnDefault, GUILayout.Height(26f)))
            { Presets.SlotA = CaptureCurrentAsPreset("A 组快照", bp); Presets.ActiveIsB = false; ShowToast("已记录当前参数到 A 组"); }
            if (GUILayout.Button(Presets.SlotB == null ? "存为 B 组" : "更新 B 组", ModernUiStyle.BtnDefault, GUILayout.Height(26f)))
            { Presets.SlotB = CaptureCurrentAsPreset("B 组快照", bp); Presets.ActiveIsB = true; ShowToast("已记录当前参数到 B 组"); }
            if (Presets.SlotA != null && Presets.SlotB != null)
            {
                string toggleLbl = Presets.ActiveIsB ? "切到 A 组" : "切到 B 组";
                if (GUILayout.Button("⇄ " + toggleLbl, ModernUiStyle.BtnActive, GUILayout.Height(26f)))
                {
                    Presets.ActiveIsB = !Presets.ActiveIsB;
                    ApplyPresetObject(Presets.ActiveIsB ? Presets.SlotB : Presets.SlotA, male, bp);
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            // 8 Built-in Scenario Master Presets (2-Column Grid)
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("8 大内置情景大师预设", ModernUiStyle.SectionTitle);
            for (int i = 0; i < Presets.BuiltInPresets.Count; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int j = 0; j < 2 && i + j < Presets.BuiltInPresets.Count; j++)
                {
                    var pr = Presets.BuiltInPresets[i + j];
                    if (GUILayout.Button($"<b>{pr.Name}</b>\n<size=10><color=#A4B0C8>{pr.Desc}</color></size>", ModernUiStyle.PresetBtn, GUILayout.Height(42f)))
                        ApplyPresetObject(pr, male, bp);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // Custom User Preset Save & Library
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("我的自定义预设库（永久保存本地）", ModernUiStyle.SectionTitle);
            GUILayout.BeginHorizontal();
            _newPresetName = GUILayout.TextField(_newPresetName, 24, ModernUiStyle.TextFieldStyle, GUILayout.Height(26f));
            if (GUILayout.Button("保存当前预设", ModernUiStyle.BtnActive, GUILayout.Width(96f), GUILayout.Height(26f)))
            {
                var saved = CaptureCurrentAsPreset(string.IsNullOrWhiteSpace(_newPresetName) ? "自定义预设" : _newPresetName, bp);
                Presets.SaveUserPreset(saved);
                ShowToast($"已保存自定义预设：{saved.Name}");
            }
            GUILayout.EndHorizontal();

            if (Presets.UserPresets.Count == 0)
            {
                GUILayout.Label("还没有自定义预设：调出满意的手感后输入名称点「保存当前预设」即可永久复用。", ModernUiStyle.LabelSub);
            }
            else
            {
                GUILayout.Space(4f);
                for (int i = 0; i < Presets.UserPresets.Count; i++)
                {
                    var up = Presets.UserPresets[i];
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button($"★ {up.Name}  ({up.TightWrapMm:F1}mm · 吸吮 {Mathf.RoundToInt(up.PullOutSuction * 100)}%)", ModernUiStyle.PresetBtn, GUILayout.Height(25f)))
                        ApplyPresetObject(up, male, bp);
                    if (GUILayout.Button("删", ModernUiStyle.BtnDefault, GUILayout.Width(32f), GUILayout.Height(25f)))
                    { Presets.DeleteUserPreset(i); ShowToast($"已删除预设：{up.Name}"); break; }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndVertical();

            // Settings & Reset
            GUILayout.BeginVertical(ModernUiStyle.CardStyle);
            GUILayout.Label("面板设置", ModernUiStyle.SectionTitle);
            bool hideLeft = ModernUiStyle.DrawToggleSwitch("隐藏 Studio 原生左侧 BP 状态栏", "关闭后立即恢复显示左侧原版 Better Penetration 栏（与本面板底层 100% 互通）。", DetachFromLeftPanel.Value);
            if (hideLeft != DetachFromLeftPanel.Value)
            {
                DetachFromLeftPanel.Value = hideLeft;
                SetNativeLeftPanelVisible(!hideLeft);
                ShowToast(hideLeft ? "已隐藏左侧原生 BP 状态栏" : "已恢复显示左侧原生 BP 状态栏");
            }
            ShowCornerPill.Value = ModernUiStyle.DrawToggleSwitch("收起时显示左上角快捷胶囊", null, ShowCornerPill.Value);
            GUILayout.Space(4f);
            if (GUILayout.Button("一键恢复出厂默认（基础裸装 + 自然推荐）", ModernUiStyle.BtnDefault, GUILayout.Height(26f)))
            {
                ToyEngine.DisposeAll();
                ApplyPresetObject(Presets.BuiltInPresets[0], male, bp);
            }
            GUILayout.EndVertical();
        }

        // ==================== LIVE REPAIR & HARMONY PATCHES ====================
        internal void RepairAllLiveControllers()
        {
            if (_bpCtrlType == null) return;
            float maxWorldR = TightWrapRadiusMm.Value * 0.001f;
            foreach (var bp in FindObjectsOfType(_bpCtrlType))
            {
                var colOpts = _fiColOpts?.GetValue(bp);
                if (colOpts != null) FixCollisionOptionsInstance(colOpts);
                var colAgent = _fiColAgent?.GetValue(bp);
                if (colAgent != null)
                {
                    var agentOpts = AccessTools.Field(colAgent.GetType(), "m_collisionOptions")?.GetValue(colAgent);
                    if (agentOpts != null) FixCollisionOptionsInstance(agentOpts);
                }
                var danAgent = _fiDanAgent?.GetValue(bp);
                if (danAgent != null) ClampDanColliders(danAgent, maxWorldR);
            }
            foreach (var db in FindObjectsOfType<DynamicBone>())
            {
                if (db == null || db.m_Root == null || db.m_Colliders == null) continue;
                if (db.m_Root.name.IndexOf("Vagina", StringComparison.OrdinalIgnoreCase) < 0) continue;
                for (int i = 0; i < db.m_Colliders.Count; i++)
                {
                    var c = db.m_Colliders[i];
                    if (c != null && c.transform.name.IndexOf("dan", StringComparison.OrdinalIgnoreCase) >= 0)
                        SetColliderWorldRadius(c, maxWorldR);
                }
            }
        }

        private static void ClampDanColliders(object danAgent, float maxWorldR)
        {
            var list = AccessTools.Field(danAgent.GetType(), "m_danColliders")?.GetValue(danAgent) as List<DynamicBoneCollider>;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++) SetColliderWorldRadius(list[i], maxWorldR);
        }

        private static void SetColliderWorldRadius(DynamicBoneCollider col, float targetWorldR)
        {
            if (col == null) return;
            col.m_Radius = targetWorldR / Mathf.Max(0.1f, Mathf.Abs(col.transform.lossyScale.x));
        }

        private static void FixCollisionOptionsInstance(object opts)
        {
            if (opts == null) return;
            var t = opts.GetType();
            AccessTools.Field(t, "enableKokanPush")?.SetValue(opts, true);
            AccessTools.Field(t, "enableAnaPush")?.SetValue(opts, true);
            AccessTools.Field(t, "enableBellyBulge")?.SetValue(opts, true);
            // Only sanitize corrupt/out-of-range values so intentional user manual slider adjustments are 100% respected!
            ClampField(t, opts, "maxKokanPush", 0f, 0.35f, 0.012f);
            ClampField(t, opts, "maxKokanPull", 0f, 0.35f, 0.012f);
            ClampField(t, opts, "kokanPullRate", 0f, 55f, 14f);
            ClampField(t, opts, "kokanReturnRate", 0f, 15f, 3f);
            ClampField(t, opts, "maxAnaPush", 0f, 0.35f, 0.012f);
            ClampField(t, opts, "maxAnaPull", 0f, 0.35f, 0.012f);
        }

        private static void ClampField(Type t, object obj, string name, float min, float max, float fallback)
        {
            var f = AccessTools.Field(t, name);
            if (f == null || f.FieldType != typeof(float)) return;
            float v = (float)f.GetValue(obj);
            if (float.IsNaN(v) || float.IsInfinity(v) || v < min || v > max) f.SetValue(obj, fallback);
        }

        private static bool ItemFKCtrlLateUpdatePrefix(ItemFKCtrl __instance)
        {
            var eng = Instance?.ToyEngine;
            if (eng == null || __instance != eng.BoundPropFkCtrl || !eng.IsActivelyControllingShaft)
                return true;
            if (_fiFkListBones == null || _fiFkTargetGo == null || _miFkTargetUpdate == null)
                return true; // fail-open: never swallow FK if reflection is unavailable!
            var list = _fiFkListBones.GetValue(__instance) as IList;
            if (list == null) return true;
            for (int i = 0; i < list.Count; i++)
            {
                var ti = list[i];
                if (ti == null) continue;
                var go = _fiFkTargetGo.GetValue(ti) as GameObject;
                if (go == null) continue; // skip destroyed Unity GameObjects safely
                if (eng.IsLockedShaftBone(go.transform)) continue;
                try { _miFkTargetUpdate.Invoke(ti, null); } catch { }
            }
            return false;
        }

        private static bool SuppressLeftPanelPrefix() => !DetachFromLeftPanel.Value;
        private static bool AdjustPullBonesPrefix(object targetAgent) => targetAgent != null;
        private static void AddDanCollidersPostfix(object __instance) { if (__instance != null && TightWrapRadiusMm != null) ClampDanColliders(__instance, TightWrapRadiusMm.Value * 0.001f); }
        private static void CollisionOptionsCtorPostfix(object __instance) => FixCollisionOptionsInstance(__instance);

        private static void SetMaxPullPostfix(object __instance, float value)
        {
            var opts = __instance != null ? _fiColOpts?.GetValue(__instance) : null;
            if (opts == null) return;
            float safe = Mathf.Clamp(value, 0f, 0.025f);
            AccessTools.Field(opts.GetType(), "maxKokanPull")?.SetValue(opts, safe);
            AccessTools.Field(opts.GetType(), "maxAnaPull")?.SetValue(opts, safe);
        }

        private static void SaveConstraintParamsPostfix(object __instance, bool isEntry)
        {
            if (!isEntry || __instance == null) return;
            var parentName = AccessTools.Field(_bpCtrlType, "danEntryParentName")?.GetValue(__instance) as string;
            if (!string.IsNullOrEmpty(parentName) && parentName.IndexOf("ana", StringComparison.OrdinalIgnoreCase) >= 0)
                _fiIsAna?.SetValue(__instance, true);
        }

        private static bool FastCheckAutoTargetPrefix(object __instance, BaseUnityPlugin plugin)
        {
            if (__instance == null || plugin == null) return false;
            try
            {
                if (!(bool)(_fiDanTargetsValid?.GetValue(__instance) ?? false)) return false;
                var ctrlOpts = _fiControllerOpts?.GetValue(__instance);
                var danAgent = _fiDanAgent?.GetValue(__instance);
                if (ctrlOpts == null || danAgent == null) return false;

                int mode = Convert.ToInt32(AccessTools.Field(ctrlOpts.GetType(), "danAutoTarget")?.GetValue(ctrlOpts) ?? 0);
                if (mode == 0) return false;

                string targetName = mode == 3 ? "cf_J_MouthLow" : (mode == 2 ? "cf_j_ana" : "cf_J_Vagina_root");
                var danChar = AccessTools.Field(danAgent.GetType(), "m_danCharacter")?.GetValue(danAgent) as ChaControl;
                var danPts = AccessTools.Field(danAgent.GetType(), "m_danPoints")?.GetValue(danAgent);
                if (danChar == null || danPts == null) return false;

                var getEnd = AccessTools.Method(danPts.GetType(), "GetDanEndPosition");
                if (getEnd == null) return false;
                Vector3 danEndPos = (Vector3)getEnd.Invoke(danPts, null);
                float baseLen = (float)(AccessTools.Field(danAgent.GetType(), "m_baseDanLength")?.GetValue(danAgent) ?? 0.14f);
                float bestDist = Mathf.Max(0.55f, baseLen * 4.0f);

                Transform bestTr = null;
                ChaControl bestFemale = null;

                // Honor explicit user-selected target female if set!
                if (_preferredFemale != null && _preferredFemale != danChar)
                {
                    var tr = _preferredFemale.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == targetName);
                    if (tr != null) { bestTr = tr; bestFemale = _preferredFemale; }
                }

                if (bestTr == null)
                {
                    var charas = FindObjectsOfType<ChaControl>();
                    for (int i = 0; i < charas.Length; i++)
                    {
                        var ch = charas[i];
                        if (ch == null || ch == danChar) continue;
                        var tr = ch.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == targetName);
                        if (tr == null) continue;
                        float d = Vector3.Distance(danEndPos, tr.position);
                        if (d < bestDist) { bestDist = d; bestTr = tr; bestFemale = ch; }
                    }
                }

                if (bestTr == null || bestFemale == null) return false;

                var colAgent = _fiColAgent?.GetValue(__instance);
                var curTargetChar = colAgent != null ? AccessTools.Field(colAgent.GetType(), "m_collisionCharacter")?.GetValue(colAgent) as ChaControl : null;
                bool curK = (bool)(_fiIsKokan?.GetValue(__instance) ?? false);
                bool curA = (bool)(_fiIsAna?.GetValue(__instance) ?? false);
                bool curO = (bool)(_fiIsOral?.GetValue(__instance) ?? false);
                bool modeMatches = (mode == 1 && curK) || (mode == 2 && curA) || (mode == 3 && curO);
                if (curTargetChar == bestFemale && modeMatches) return false;

                AccessTools.Method(_bpCtrlType, "RemoveDanConstraints")?.Invoke(__instance, new object[] { plugin });
                AccessTools.Method(_bpCtrlType, "RemoveCollisionAgent")?.Invoke(__instance, new object[] { curK, curA });

                bool newK = bestTr.name.IndexOf("Vagina", StringComparison.OrdinalIgnoreCase) >= 0;
                bool newA = bestTr.name.IndexOf("ana", StringComparison.OrdinalIgnoreCase) >= 0;
                bool newO = bestTr.name.IndexOf("Mouth", StringComparison.OrdinalIgnoreCase) >= 0;

                AccessTools.Field(_bpCtrlType, "danEntryParentName")?.SetValue(__instance, bestTr.name);
                _fiIsKokan?.SetValue(__instance, newK);
                _fiIsAna?.SetValue(__instance, newA);
                _fiIsOral?.SetValue(__instance, newO);

                AccessTools.Method(_bpCtrlType, "SetCollisionAgent")?.Invoke(__instance, new object[] { bestFemale, newK, newA, newO });

                var danEntryChild = _fiDanEntryChild?.GetValue(__instance) as Transform;
                var danEndChild = _fiDanEndChild?.GetValue(__instance) as Transform;
                var newEntryCon = new object[]
                {
                    true, bestTr, danEntryChild, true,
                    newO ? new Vector3(0f, -0.01f, 0f) : Vector3.zero,
                    false, Quaternion.identity, false, Vector3.zero,
                    danChar.fileParam.fullname + " Penis First Target"
                };

                Transform endParent = bestFemale.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == (newO ? "cf_J_FaceBase" : "cf_j_waist01"));
                if (endParent == null) return false;

                AccessTools.Field(_bpCtrlType, "danEndParentName")?.SetValue(__instance, endParent.name);
                var newEndCon = new object[]
                {
                    true, endParent, danEndChild, true, Vector3.zero,
                    false, Quaternion.identity, false, Vector3.zero,
                    danChar.fileParam.fullname + " Penis Second Target"
                };

                AccessTools.Field(_bpCtrlType, "danEntryConstraint")?.SetValue(__instance, newEntryCon);
                AccessTools.Field(_bpCtrlType, "danEndConstraint")?.SetValue(__instance, newEndCon);
                AccessTools.Method(_bpCtrlType, "AddDanConstraints")?.Invoke(__instance, new object[] { plugin, bestTr, endParent });
                AccessTools.Method(plugin.GetType(), "ApplyConstraints")?.Invoke(plugin, null);
                return false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[BP Pro] FastCheckAutoTarget fallback: " + ex.Message);
                return true;
            }
        }
    }
}
