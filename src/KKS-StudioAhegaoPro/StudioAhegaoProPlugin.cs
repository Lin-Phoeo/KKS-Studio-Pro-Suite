using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using KKAPI.Studio.SaveLoad;
using KKAPI.Utilities;
using Studio;
using UnityEngine;

namespace StudioAhegaoPro
{
    public class AhegaoPreset
    {
        public string Name;
        public string Desc;
        public bool IsBuiltIn;
        public int EyebrowPtn = 14;
        public int EyesPtn = 20;
        public int MouthPtn = 27;
        public float EyeOpenMax = 0.62f;
        public float EyeRollY = 0.088f;
        public float CrossEyeX = 0.018f;
        public float AsymEyeY = 0.0f;
        public float EyeJitter = 0.008f;
        public float MouthBaseOpen = 0.65f;
        public float PantAmp = 0.14f;
        public float PantSpeed = 5.5f;
        public float Blush = 0.85f;
        public int TearsLv = 2;
        public bool HideHighlight = true;
        public bool DisableBlink = true;
        public float OrgasmHoldSec = 4.0f;

        public string Serialize()
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Join("|", new[]
            {
                (Name ?? "未命名").Replace("|", "_"),
                (Desc ?? "").Replace("|", "_"),
                EyebrowPtn.ToString(inv), EyesPtn.ToString(inv), MouthPtn.ToString(inv),
                EyeOpenMax.ToString("F3", inv), EyeRollY.ToString("F4", inv), CrossEyeX.ToString("F4", inv),
                AsymEyeY.ToString("F4", inv), EyeJitter.ToString("F4", inv), MouthBaseOpen.ToString("F3", inv),
                PantAmp.ToString("F3", inv), PantSpeed.ToString("F2", inv), Blush.ToString("F3", inv),
                TearsLv.ToString(inv), HideHighlight ? "1" : "0", DisableBlink ? "1" : "0",
                OrgasmHoldSec.ToString("F2", inv)
            });
        }

        public static AhegaoPreset Deserialize(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) return null;
            var s = line.Split('|');
            if (s.Length < 18) return null;
            var inv = CultureInfo.InvariantCulture;
            try
            {
                return new AhegaoPreset
                {
                    Name = s[0],
                    Desc = s[1],
                    IsBuiltIn = false,
                    EyebrowPtn = int.Parse(s[2], inv),
                    EyesPtn = int.Parse(s[3], inv),
                    MouthPtn = int.Parse(s[4], inv),
                    EyeOpenMax = float.Parse(s[5], inv),
                    EyeRollY = float.Parse(s[6], inv),
                    CrossEyeX = float.Parse(s[7], inv),
                    AsymEyeY = float.Parse(s[8], inv),
                    EyeJitter = float.Parse(s[9], inv),
                    MouthBaseOpen = float.Parse(s[10], inv),
                    PantAmp = float.Parse(s[11], inv),
                    PantSpeed = float.Parse(s[12], inv),
                    Blush = float.Parse(s[13], inv),
                    TearsLv = int.Parse(s[14], inv),
                    HideHighlight = s[15] == "1",
                    DisableBlink = s[16] == "1",
                    OrgasmHoldSec = float.Parse(s[17], inv)
                };
            }
            catch { return null; }
        }
    }

    public class StudioAhegaoSceneHook : SceneCustomFunctionController
    {
        protected override void OnSceneSave() { }
        protected override void OnSceneLoad(SceneOperationKind operation, ReadOnlyDictionary<int, ObjectCtrlInfo> loadedItems)
        {
            StudioAhegaoProPlugin.Instance?.OnSceneChanged();
        }
    }

    [BepInPlugin("org.claude.kks.studio.ahegaopro", "Studio 啊嘿颜表情工坊 (Studio Ahegao Pro)", "1.0.0")]
    [BepInProcess("CharaStudio")]
    [BepInDependency("marco.kkapi", BepInDependency.DependencyFlags.SoftDependency)]
    public class StudioAhegaoProPlugin : BaseUnityPlugin
    {
        public static StudioAhegaoProPlugin Instance { get; private set; }

        private const int WinId = 0x41484501;
        private const int PillId = 0x41484502;

        private Rect _winRect = new Rect(580f, 52f, 470f, 680f);
        private Rect _pillRect = new Rect(672f, 10f, 126f, 30f);
        private Vector2 _scroll = Vector2.zero;
        private bool _showPanel = false;
        private int _tab = 0; // 0=手动精调, 1=自动联动, 2=预设工坊

        private string _toast = "";
        private float _toastUntil = 0f;
        private string _newPresetName = "我的拍片表情";

        public static ConfigEntry<KeyboardShortcut> ToggleKey { get; private set; }
        public static ConfigEntry<bool> ShowTopPill { get; private set; }
        public static ConfigEntry<bool> EnablePlugin { get; private set; }

        // Per-female independent full state (supports 1P / 2P / 3P simultaneously!)
        private class FemaleState
        {
            public ChaControl Female;
            public bool Enabled = true;
            public int DriveMode = 0; // 0=自动随插入驱动, 1=手动精调定格
            public bool CompareOriginal = false; // A/B quick toggle!
            public float Excitement = 0f;        // 0..1 (in Manual mode acts as intensity multiplier, default 1.0 when enabled manually)
            public float OrgasmHoldTimer = 0f;
            public bool IsOverriding = false;
            public int LastStage = -1;
            public float LastPatternStamp = 0f;

            // Live parameters (each female can have her own preset/settings!)
            public int EyebrowPtn = 14;
            public int EyesPtn = 20;
            public int MouthPtn = 27;
            public float EyeOpenMax = 0.62f;
            public float EyeRollY = 0.088f;
            public float CrossEyeX = 0.018f;
            public float AsymEyeY = 0.0f;
            public float EyeJitter = 0.008f;
            public float MouthBaseOpen = 0.65f;
            public float PantAmp = 0.14f;
            public float PantSpeed = 5.5f;
            public float Blush = 0.85f;
            public int TearsLv = 2;
            public bool HideHighlight = true;
            public bool DisableBlink = true;
            public float OrgasmHoldSec = 4.0f;

            // Auto-drive tuning
            public float BuildRate = 0.24f;
            public float CoolRate = 0.14f;
            public float MildThresh = 0.30f;
            public float DeepThresh = 0.68f;

            // Snapshot of exact original face (prevents stuck-blank-face bug!)
            public bool SnapshotCaptured;
            public int OrigEyebrowPtn, OrigEyesPtn, OrigMouthPtn;
            public float OrigEyeOpenMax, OrigMouthOpenMax, OrigBlush;
            public byte OrigTearsLv;
            public bool OrigHideHi, OrigBlinkFlag;
            public Vector2 OrigExpr0, OrigExpr1;
            public bool HasExpr0, HasExpr1;
        }

        private readonly Dictionary<ChaControl, FemaleState> _states = new Dictionary<ChaControl, FemaleState>(8);
        private readonly List<ChaControl> _females = new List<ChaControl>(8);
        private readonly List<ChaControl> _dead = new List<ChaControl>(4);
        private int _selectedFemaleIdx = 0;
        private float _nextScan = 0f;

        // Soft reflection bridge to BetterPenetration (optional — works with or without BP!)
        private Type _bpCtrlType;
        private FieldInfo _fiDanTargetsValid, _fiDanEntry, _fiColAgent, _fiDanAgent;
        private readonly Dictionary<ChaControl, float> _prevDepthMap = new Dictionary<ChaControl, float>(8);
        private readonly Dictionary<ChaControl, (bool active, float depthCm, float velCmS)> _livePenMap = new Dictionary<ChaControl, (bool, float, float)>(8);

        // Built-in + Custom Presets
        private readonly List<AhegaoPreset> _builtInPresets = new List<AhegaoPreset>();
        private readonly List<AhegaoPreset> _customPresets = new List<AhegaoPreset>();
        private string _presetFilePath;

        // Named KKS common patterns for intuitive learning!
        private static readonly (int id, string name)[] QuickEyes = {
            (0, "默认"), (1, "笑眼"), (4, "愉悦"), (16, "半睁"), (19, "迷离"),
            (20, "失神"), (21, "爱心"), (22, "螺旋"), (25, "含泪"), (26, "紧闭")
        };
        private static readonly (int id, string name)[] QuickMouths = {
            (0, "默认"), (4, "微笑"), (8, "微张"), (10, "喘息"), (15, "大张"),
            (19, "咬唇"), (27, "吐舌"), (29, "失神舌"), (31, "舔唇")
        };
        private static readonly (int id, string name)[] QuickBrows = {
            (0, "默认"), (2, "困眉"), (5, "委屈"), (12, "娇羞"), (14, "失神眉"), (16, "紧皱")
        };

        // Cached dark-glass styles
        private bool _uiReady;
        private Font _crispFont;
        private Texture2D _texBg, _texCard, _texBtn, _texBtnAct, _texPill, _texField;
        private GUIStyle _stWin, _stCard, _stTitle, _stSec, _stLbl, _stSub, _stBtn, _stBtnAct, _stPill, _stBadge, _stField;

        private void Awake()
        {
            Instance = this;
            ToggleKey = Config.Bind("01. 面板与入口", "开关啊嘿颜工坊快捷键", new KeyboardShortcut(KeyCode.A, KeyCode.LeftControl, KeyCode.LeftAlt), "打开/收起 Studio 啊嘿颜表情工坊。");
            ShowTopPill = Config.Bind("01. 面板与入口", "显示顶部快捷按钮", true, "在 Studio 顶部空白处显示可拖动按钮。");
            EnablePlugin = Config.Bind("01. 面板与入口", "总开关", true, "关闭后会立刻无损恢复场景内全部女角色的原始表情。");

            _presetFilePath = Path.Combine(Paths.ConfigPath, "StudioAhegaoPro_Presets.txt");
            InitBuiltInPresets();
            LoadCustomPresets();
            InitBpSoftBridge();

            try { StudioSaveLoadApi.RegisterExtraBehaviour<StudioAhegaoSceneHook>("org.claude.kks.studio.ahegaopro.scene"); }
            catch { }

            Logger.LogInfo("StudioAhegaoPro v1.0.0 loaded (Standalone Studio Ahegao Workshop · Full Manual Controls + Learning Hints + Custom Presets + Auto BP Link, Hotkey: Ctrl+Alt+A)");
        }

        private void OnDestroy()
        {
            RestoreAll();
            if (Instance == this) Instance = null;
        }

        internal void OnSceneChanged()
        {
            RestoreAll();
            _females.Clear();
            _prevDepthMap.Clear();
            _livePenMap.Clear();
            _selectedFemaleIdx = 0;
        }

        private void InitBuiltInPresets()
        {
            _builtInPresets.Clear();
            _builtInPresets.Add(new AhegaoPreset
            {
                Name = "① 清纯微醺 · 轻度迷离",
                Desc = "保留高光、轻度翻眼、脸颊微红与小口喘息，适合慢节奏前戏与特写",
                IsBuiltIn = true, EyebrowPtn = 12, EyesPtn = 19, MouthPtn = 10,
                EyeOpenMax = 0.76f, EyeRollY = 0.055f, CrossEyeX = 0.008f, AsymEyeY = 0.003f,
                EyeJitter = 0.003f, MouthBaseOpen = 0.45f, PantAmp = 0.12f, PantSpeed = 4.2f,
                Blush = 0.58f, TearsLv = 1, HideHighlight = false, DisableBlink = false, OrgasmHoldSec = 3.5f
            });
            _builtInPresets.Add(new AhegaoPreset
            {
                Name = "② 经典翻白眼吐舌",
                Desc = "标准高能啊嘿颜：瞳孔明显上翻、轻斗鸡眼、失高光、吐舌喘息",
                IsBuiltIn = true, EyebrowPtn = 14, EyesPtn = 20, MouthPtn = 27,
                EyeOpenMax = 0.62f, EyeRollY = 0.092f, CrossEyeX = 0.020f, AsymEyeY = 0.004f,
                EyeJitter = 0.009f, MouthBaseOpen = 0.72f, PantAmp = 0.16f, PantSpeed = 6.5f,
                Blush = 0.88f, TearsLv = 2, HideHighlight = true, DisableBlink = true, OrgasmHoldSec = 4.5f
            });
            _builtInPresets.Add(new AhegaoPreset
            {
                Name = "③ 狭长眼专用 · 绝不闭死",
                Desc = "高睁眼上限(78%) + 适度上翻，专治御姐/狭长眼角色纯闭眼穿帮问题",
                IsBuiltIn = true, EyebrowPtn = 14, EyesPtn = 16, MouthPtn = 27,
                EyeOpenMax = 0.78f, EyeRollY = 0.078f, CrossEyeX = 0.015f, AsymEyeY = 0.0f,
                EyeJitter = 0.007f, MouthBaseOpen = 0.66f, PantAmp = 0.14f, PantSpeed = 5.5f,
                Blush = 0.82f, TearsLv = 2, HideHighlight = true, DisableBlink = true, OrgasmHoldSec = 4.0f
            });
            _builtInPresets.Add(new AhegaoPreset
            {
                Name = "④ 失神高潮 · 极限余韵",
                Desc = "极限上翻 + 强微颤 + 满泪流泪 + 满红晕 + 5.5秒高潮定格余韵",
                IsBuiltIn = true, EyebrowPtn = 14, EyesPtn = 20, MouthPtn = 29,
                EyeOpenMax = 0.58f, EyeRollY = 0.125f, CrossEyeX = 0.028f, AsymEyeY = 0.006f,
                EyeJitter = 0.015f, MouthBaseOpen = 0.88f, PantAmp = 0.18f, PantSpeed = 9.5f,
                Blush = 1.00f, TearsLv = 3, HideHighlight = true, DisableBlink = true, OrgasmHoldSec = 5.5f
            });
            _builtInPresets.Add(new AhegaoPreset
            {
                Name = "⑤ 爱心眼沉醉 · 痴迷",
                Desc = "爱心眼(21) + 保留眼神高光 + 微笑微喘，甜蜜沉醉氛围感",
                IsBuiltIn = true, EyebrowPtn = 12, EyesPtn = 21, MouthPtn = 10,
                EyeOpenMax = 0.82f, EyeRollY = 0.045f, CrossEyeX = 0.012f, AsymEyeY = 0.0f,
                EyeJitter = 0.004f, MouthBaseOpen = 0.55f, PantAmp = 0.12f, PantSpeed = 5.0f,
                Blush = 0.78f, TearsLv = 1, HideHighlight = false, DisableBlink = false, OrgasmHoldSec = 4.0f
            });
            _builtInPresets.Add(new AhegaoPreset
            {
                Name = "⑥ 泪目楚楚可怜",
                Desc = "Lv.3 流泪 + 委屈困眉 + 轻度含泪微张，适合慢拍情绪特写",
                IsBuiltIn = true, EyebrowPtn = 5, EyesPtn = 25, MouthPtn = 8,
                EyeOpenMax = 0.72f, EyeRollY = 0.040f, CrossEyeX = 0.006f, AsymEyeY = 0.0f,
                EyeJitter = 0.005f, MouthBaseOpen = 0.42f, PantAmp = 0.10f, PantSpeed = 3.8f,
                Blush = 0.70f, TearsLv = 3, HideHighlight = false, DisableBlink = false, OrgasmHoldSec = 4.0f
            });
        }

        private void LoadCustomPresets()
        {
            _customPresets.Clear();
            if (!File.Exists(_presetFilePath)) return;
            try
            {
                foreach (var line in File.ReadAllLines(_presetFilePath))
                {
                    var p = AhegaoPreset.Deserialize(line);
                    if (p != null) _customPresets.Add(p);
                }
            }
            catch { }
        }

        private void SaveCustomPresets()
        {
            try
            {
                var lines = new List<string> { "# StudioAhegaoPro Custom Presets (UTF-8)" };
                foreach (var p in _customPresets) lines.Add(p.Serialize());
                File.WriteAllLines(_presetFilePath, lines.ToArray());
            }
            catch { }
        }

        private void InitBpSoftBridge()
        {
            try
            {
                _bpCtrlType = AccessTools.TypeByName("KKS_BetterPenetration.BetterPenetrationController");
                if (_bpCtrlType != null)
                {
                    _fiDanTargetsValid = AccessTools.Field(_bpCtrlType, "m_danTargetsValid");
                    _fiDanEntry = AccessTools.Field(_bpCtrlType, "m_danEntryChild");
                    _fiColAgent = AccessTools.Field(_bpCtrlType, "m_collisionAgent");
                    _fiDanAgent = AccessTools.Field(_bpCtrlType, "m_danAgent");
                }
            }
            catch { }
        }

        private void RefreshFemales()
        {
            _females.Clear();
            foreach (var ch in FindObjectsOfType<ChaControl>())
                if (ch != null && ch.sex == 1 && ch.objHead != null) _females.Add(ch);
            if (_selectedFemaleIdx >= _females.Count) _selectedFemaleIdx = 0;

            _dead.Clear();
            foreach (var kv in _states)
                if (kv.Key == null) _dead.Add(kv.Key);
            for (int i = 0; i < _dead.Count; i++) _states.Remove(_dead[i]);
        }

        private FemaleState GetOrCreateState(ChaControl f)
        {
            if (f == null) return null;
            if (!_states.TryGetValue(f, out var st))
            {
                st = new FemaleState { Female = f };
                _states[f] = st;
            }
            return st;
        }

        private void SamplePenetrationData()
        {
            _livePenMap.Clear();
            if (_bpCtrlType == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            try
            {
                foreach (var ch in FindObjectsOfType<ChaControl>())
                {
                    if (ch == null) continue;
                    var bp = ch.GetComponent(_bpCtrlType) as MonoBehaviour;
                    if (bp == null || !bp.enabled) continue;
                    if (!(bool)(_fiDanTargetsValid?.GetValue(bp) ?? false)) continue;
                    var colAgent = _fiColAgent?.GetValue(bp);
                    var danAgent = _fiDanAgent?.GetValue(bp);
                    var danEntry = _fiDanEntry?.GetValue(bp) as Transform;
                    if (colAgent == null || danAgent == null || danEntry == null) continue;

                    var female = AccessTools.Field(colAgent.GetType(), "m_collisionCharacter")?.GetValue(colAgent) as ChaControl;
                    if (female == null || female == ch) continue;

                    var danPts = AccessTools.Field(danAgent.GetType(), "m_danPoints")?.GetValue(danAgent);
                    float baseLen = (float)(AccessTools.Field(danAgent.GetType(), "m_baseDanLength")?.GetValue(danAgent) ?? 0.12f);
                    Vector3 danStart = danEntry.position;
                    if (danPts != null)
                    {
                        var getStart = AccessTools.Method(danPts.GetType(), "GetDanStartPosition");
                        if (getStart != null) danStart = (Vector3)getStart.Invoke(danPts, null);
                    }
                    float depth = Mathf.Max(0f, baseLen - Vector3.Distance(danStart, danEntry.position));
                    _prevDepthMap.TryGetValue(female, out float prev);
                    float vel = Mathf.Clamp((depth - prev) / dt, -0.8f, 0.8f);
                    _prevDepthMap[female] = depth;
                    _livePenMap[female] = (true, depth * 100f, vel * 100f);
                }
            }
            catch { }
        }

        private void Update()
        {
            if (ToggleKey.Value.IsDown()) _showPanel = !_showPanel;
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 1.0f;
                RefreshFemales();
            }
        }

        private void LateUpdate()
        {
            if (!EnablePlugin.Value)
            {
                RestoreAll();
                return;
            }
            SamplePenetrationData();
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.1f);

            for (int i = 0; i < _females.Count; i++)
            {
                var f = _females[i];
                if (f == null || f.objHead == null) continue;
                if (!_states.TryGetValue(f, out var st))
                {
                    // Auto-create state if actively penetrated
                    if (_livePenMap.ContainsKey(f)) st = GetOrCreateState(f);
                    else continue;
                }

                if (!st.Enabled || st.CompareOriginal)
                {
                    if (st.IsOverriding) RestoreOne(st, keepExcitement: st.CompareOriginal);
                    continue;
                }

                _livePenMap.TryGetValue(f, out var pen);

                if (st.DriveMode == 0) // Auto from live penetration
                {
                    if (st.OrgasmHoldTimer > 0f)
                    {
                        st.OrgasmHoldTimer = Mathf.Max(0f, st.OrgasmHoldTimer - dt);
                        st.Excitement = Mathf.Lerp(st.Excitement, 0.98f, dt * 2f);
                        if (st.OrgasmHoldTimer <= 0.01f) st.Excitement = st.DeepThresh;
                    }
                    else if (pen.active && pen.depthCm > 1.0f)
                    {
                        float spd = Mathf.Clamp(Mathf.Abs(pen.velCmS) / 14f, 0.25f, 2.2f);
                        float dep = Mathf.Clamp(pen.depthCm / 8.0f, 0.35f, 1.5f);
                        float boost = st.Excitement > 0.88f ? 1.35f : 1.0f;
                        st.Excitement = Mathf.Clamp01(st.Excitement + st.BuildRate * spd * dep * boost * dt);
                        if (st.Excitement >= 0.995f) st.OrgasmHoldTimer = st.OrgasmHoldSec;
                    }
                    else
                    {
                        st.Excitement = Mathf.Max(0f, st.Excitement - st.CoolRate * dt);
                    }
                }
                else // Manual Director Fine-Tune Mode
                {
                    if (st.OrgasmHoldTimer > 0f)
                        st.OrgasmHoldTimer = Mathf.Max(0f, st.OrgasmHoldTimer - dt);
                }

                int stage = 0;
                if (st.OrgasmHoldTimer > 0f || st.Excitement >= 0.97f) stage = 3;
                else if (st.Excitement >= st.DeepThresh) stage = 2;
                else if (st.Excitement >= st.MildThresh) stage = 1;

                if (stage == 0)
                {
                    if (st.IsOverriding) RestoreOne(st, keepExcitement: false);
                }
                else
                {
                    if (!st.IsOverriding) CaptureSnapshot(st);
                    ApplyFrame(st, stage, pen.velCmS);
                }
            }
        }

        private void CaptureSnapshot(FemaleState st)
        {
            var ch = st.Female;
            if (ch == null || ch.fileStatus == null) return;
            try
            {
                st.OrigEyebrowPtn = ch.fileStatus.eyebrowPtn;
                st.OrigEyesPtn = ch.fileStatus.eyesPtn;
                st.OrigMouthPtn = ch.fileStatus.mouthPtn;
                st.OrigEyeOpenMax = ch.eyesCtrl != null ? ch.eyesCtrl.OpenMax : 1f;
                st.OrigMouthOpenMax = ch.mouthCtrl != null ? ch.mouthCtrl.OpenMax : 1f;
                st.OrigTearsLv = ch.tearsLv;
                st.OrigBlush = ch.fileStatus.hohoAkaRate;
                st.OrigHideHi = ch.fileStatus.hideEyesHighlight;
                st.OrigBlinkFlag = ch.fileStatus.eyesBlink;
                st.HasExpr0 = st.HasExpr1 = false;
                if (ch.rendEye != null && ch.rendEye.Length >= 2)
                {
                    if (ch.rendEye[0]?.material != null && ch.rendEye[0].material.HasProperty(ChaShader._expression))
                    { st.OrigExpr0 = ch.rendEye[0].material.GetTextureOffset(ChaShader._expression); st.HasExpr0 = true; }
                    if (ch.rendEye[1]?.material != null && ch.rendEye[1].material.HasProperty(ChaShader._expression))
                    { st.OrigExpr1 = ch.rendEye[1].material.GetTextureOffset(ChaShader._expression); st.HasExpr1 = true; }
                }
                st.SnapshotCaptured = true;
                st.IsOverriding = true;
                st.LastStage = -1;
            }
            catch { }
        }

        private void ApplyFrame(FemaleState st, int stage, float velCmS)
        {
            var ch = st.Female;
            if (ch == null) return;
            try
            {
                float norm = st.DriveMode == 1 ? Mathf.Clamp01(st.Excitement) : Mathf.InverseLerp(st.MildThresh, 1.0f, st.Excitement);

                if (st.LastStage != stage || Time.unscaledTime - st.LastPatternStamp > 0.25f)
                {
                    st.LastStage = stage;
                    st.LastPatternStamp = Time.unscaledTime;
                    ch.ChangeEyebrowPtn(st.EyebrowPtn, true);
                    ch.ChangeEyesPtn(st.EyesPtn, true);
                    ch.ChangeMouthPtn(st.MouthPtn, true);
                }

                // Eye Open & Blink
                float eyeOpen = Mathf.Lerp(st.OrigEyeOpenMax, st.EyeOpenMax, Mathf.Clamp01(norm * 1.15f));
                ch.ChangeEyesOpenMax(eyeOpen);
                if (st.DisableBlink && stage >= 2 && ch.fileStatus != null && ch.fileStatus.eyesBlink)
                    ch.ChangeEyesBlinkFlag(false);

                // Mouth Open + Breathing/Pant rhythm
                float pant = st.PantAmp * 0.5f * (1f + Mathf.Sin(Time.time * st.PantSpeed * (stage >= 3 ? 1.5f : 1f)))
                           + Mathf.Clamp01(Mathf.Abs(velCmS) / 35f) * 0.12f;
                ch.ChangeMouthOpenMax(Mathf.Clamp(Mathf.Lerp(0.30f, st.MouthBaseOpen, norm) + pant, 0.15f, 1.0f));

                // Blush + Tears + Highlight
                ch.ChangeHohoAkaRate(Mathf.Lerp(st.OrigBlush, st.Blush, norm));
                byte tears = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(st.OrigTearsLv, st.TearsLv, norm)), 0, 3);
                if (ch.tearsLv != tears) ch.tearsLv = tears;

                bool hideHi = st.HideHighlight && (st.DriveMode == 1 ? norm >= 0.45f : stage >= 2);
                if (ch.fileStatus != null && ch.fileStatus.hideEyesHighlight != hideHi)
                    ch.HideEyeHighlight(hideHi);

                // Real KKS Eyeball Upward Roll + Cross-Eye + Asymmetry + Micro-Tremor
                float rollMult = st.DriveMode == 1 ? norm : (stage == 1 ? 0.45f : (stage == 2 ? 0.92f : 1.15f));
                float rollY = st.EyeRollY * rollMult;
                float crossX = st.CrossEyeX * rollMult;
                float jit = st.EyeJitter * (stage >= 3 ? 1.6f : rollMult);

                if (ch.eyeLookMatCtrl != null)
                {
                    int idx = 0;
                    for (int c = 0; c < ch.eyeLookMatCtrl.Length; c++)
                    {
                        var ctrl = ch.eyeLookMatCtrl[c];
                        if (ctrl?._renderer?.material == null || ctrl.texStates == null) continue;
                        var mat = ctrl._renderer.material;
                        for (int t = 0; t < ctrl.texStates.Length; t++)
                        {
                            int texId = ctrl.texStates[t].texID;
                            Vector2 off = mat.GetTextureOffset(texId);
                            bool isRight = (idx % 6) < 3;
                            float jY = UnityEngine.Random.Range(-jit, jit);
                            float jX = UnityEngine.Random.Range(-jit * 0.5f, jit * 0.5f);
                            off.y -= (rollY + (isRight ? st.AsymEyeY : -st.AsymEyeY) + jY);
                            off.x += (isRight ? crossX : -crossX) + jX;
                            mat.SetTextureOffset(texId, off);
                            idx++;
                        }
                    }
                }

                if (ch.rendEye != null && ch.rendEye.Length >= 2)
                {
                    if (st.HasExpr0 && ch.rendEye[0]?.material != null)
                        ch.rendEye[0].material.SetTextureOffset(ChaShader._expression, st.OrigExpr0 + new Vector2(crossX * 2f, -(rollY + st.AsymEyeY) * 2f));
                    if (st.HasExpr1 && ch.rendEye[1]?.material != null)
                        ch.rendEye[1].material.SetTextureOffset(ChaShader._expression, st.OrigExpr1 + new Vector2(-crossX * 2f, -(rollY - st.AsymEyeY) * 2f));
                }
            }
            catch { }
        }

        private void RestoreOne(FemaleState st, bool keepExcitement)
        {
            if (st == null || !st.IsOverriding) return;
            var ch = st.Female;
            try
            {
                if (ch != null && st.SnapshotCaptured)
                {
                    ch.ChangeEyebrowPtn(st.OrigEyebrowPtn, true);
                    ch.ChangeEyesPtn(st.OrigEyesPtn, true);
                    ch.ChangeMouthPtn(st.OrigMouthPtn, true);
                    ch.ChangeEyesOpenMax(st.OrigEyeOpenMax);
                    ch.ChangeMouthOpenMax(st.OrigMouthOpenMax);
                    ch.tearsLv = st.OrigTearsLv;
                    ch.ChangeHohoAkaRate(st.OrigBlush);
                    ch.HideEyeHighlight(st.OrigHideHi);
                    ch.ChangeEyesBlinkFlag(st.OrigBlinkFlag);
                    if (ch.rendEye != null && ch.rendEye.Length >= 2)
                    {
                        if (st.HasExpr0 && ch.rendEye[0]?.material != null) ch.rendEye[0].material.SetTextureOffset(ChaShader._expression, st.OrigExpr0);
                        if (st.HasExpr1 && ch.rendEye[1]?.material != null) ch.rendEye[1].material.SetTextureOffset(ChaShader._expression, st.OrigExpr1);
                    }
                }
            }
            catch { }
            st.IsOverriding = false;
            st.SnapshotCaptured = false;
            st.LastStage = -1;
            if (!keepExcitement) { st.Excitement = 0f; st.OrgasmHoldTimer = 0f; }
        }

        private void RestoreAll()
        {
            foreach (var st in _states.Values) RestoreOne(st, keepExcitement: false);
        }

        private void ApplyPresetToState(FemaleState st, AhegaoPreset p, bool previewNow)
        {
            if (st == null || p == null) return;
            st.EyebrowPtn = p.EyebrowPtn;
            st.EyesPtn = p.EyesPtn;
            st.MouthPtn = p.MouthPtn;
            st.EyeOpenMax = p.EyeOpenMax;
            st.EyeRollY = p.EyeRollY;
            st.CrossEyeX = p.CrossEyeX;
            st.AsymEyeY = p.AsymEyeY;
            st.EyeJitter = p.EyeJitter;
            st.MouthBaseOpen = p.MouthBaseOpen;
            st.PantAmp = p.PantAmp;
            st.PantSpeed = p.PantSpeed;
            st.Blush = p.Blush;
            st.TearsLv = p.TearsLv;
            st.HideHighlight = p.HideHighlight;
            st.DisableBlink = p.DisableBlink;
            st.OrgasmHoldSec = p.OrgasmHoldSec;
            st.LastStage = -1;
            if (previewNow)
            {
                st.Enabled = true;
                st.CompareOriginal = false;
                if (st.DriveMode == 1 && st.Excitement < 0.85f) st.Excitement = 1.0f;
                else if (st.DriveMode == 0 && st.Excitement < 0.72f) { st.DriveMode = 1; st.Excitement = 1.0f; }
            }
            Toast($"已应用预设：{p.Name}");
        }

        private AhegaoPreset CapturePresetFromState(FemaleState st, string name)
        {
            return new AhegaoPreset
            {
                Name = string.IsNullOrWhiteSpace(name) ? "自定义表情" : name.Trim(),
                Desc = $"眼{st.EyesPtn}/嘴{st.MouthPtn}/上翻{st.EyeRollY:F3}/睁眼{Mathf.RoundToInt(st.EyeOpenMax * 100)}%",
                IsBuiltIn = false,
                EyebrowPtn = st.EyebrowPtn, EyesPtn = st.EyesPtn, MouthPtn = st.MouthPtn,
                EyeOpenMax = st.EyeOpenMax, EyeRollY = st.EyeRollY, CrossEyeX = st.CrossEyeX,
                AsymEyeY = st.AsymEyeY, EyeJitter = st.EyeJitter, MouthBaseOpen = st.MouthBaseOpen,
                PantAmp = st.PantAmp, PantSpeed = st.PantSpeed, Blush = st.Blush,
                TearsLv = st.TearsLv, HideHighlight = st.HideHighlight, DisableBlink = st.DisableBlink,
                OrgasmHoldSec = st.OrgasmHoldSec
            };
        }

        private void Toast(string msg) { _toast = msg; _toastUntil = Time.unscaledTime + 3.5f; }

        // ==================== MODERN DARK GLASS STANDALONE UI ====================
        private void EnsureUi()
        {
            if (_uiReady && _texBg != null) return;
            _uiReady = true;
            var accent = new Color(0.92f, 0.34f, 0.62f, 1f);
            _texBg = MakeBorder(new Color(0.085f, 0.088f, 0.125f, 0.96f), new Color(0.32f, 0.22f, 0.36f, 0.92f));
            _texCard = MakeBorder(new Color(0.125f, 0.130f, 0.185f, 0.95f), new Color(0.24f, 0.21f, 0.32f, 0.88f));
            _texBtn = MakeBorder(new Color(0.175f, 0.182f, 0.250f, 1f), new Color(0.28f, 0.26f, 0.38f, 0.9f));
            _texBtnAct = MakeBorder(accent, new Color(1f, 0.68f, 0.84f, 1f));
            _texPill = MakeBorder(new Color(0.11f, 0.10f, 0.16f, 0.94f), accent);
            _texField = MakeBorder(new Color(0.06f, 0.065f, 0.10f, 1f), new Color(0.35f, 0.28f, 0.45f, 0.95f));

            _stWin = new GUIStyle(GUI.skin.window) { normal = { background = _texBg, textColor = Color.white }, onNormal = { background = _texBg, textColor = Color.white }, border = new RectOffset(3, 3, 3, 3), padding = new RectOffset(13, 13, 10, 12) };
            _stCard = new GUIStyle(GUI.skin.box) { normal = { background = _texCard, textColor = Color.white }, border = new RectOffset(2, 2, 2, 2), padding = new RectOffset(10, 10, 8, 8), margin = new RectOffset(0, 0, 4, 5) };
            _stTitle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.98f, 0.95f, 0.98f) } };
            _stSec = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.56f, 0.78f) }, margin = new RectOffset(0, 0, 2, 4) };
            _stLbl = new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(0.94f, 0.95f, 0.98f) } };
            _stSub = new GUIStyle(GUI.skin.label) { fontSize = 10, wordWrap = true, normal = { textColor = new Color(0.68f, 0.70f, 0.80f) } };
            _stBtn = new GUIStyle(GUI.skin.button) { fontSize = 11, normal = { background = _texBtn, textColor = Color.white }, hover = { background = _texBtnAct, textColor = Color.white }, border = new RectOffset(2, 2, 2, 2), padding = new RectOffset(6, 6, 4, 4) };
            _stBtnAct = new GUIStyle(_stBtn) { fontStyle = FontStyle.Bold, normal = { background = _texBtnAct, textColor = Color.white } };
            _stPill = new GUIStyle(_stBtn) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { background = _texPill, textColor = Color.white } };
            _stBadge = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.28f, 0.88f, 0.60f) } };
            _stField = new GUIStyle(GUI.skin.textField) { fontSize = 12, normal = { background = _texField, textColor = Color.white }, focused = { background = _texField, textColor = Color.white }, padding = new RectOffset(6, 6, 4, 4) };

            if (_crispFont == null)
            {
                try { _crispFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI" }, 18); }
                catch { _crispFont = null; }
            }
            if (_crispFont != null)
            {
                foreach (var st in new[] { _stWin, _stCard, _stTitle, _stSec, _stLbl, _stSub, _stBtn, _stBtnAct, _stPill, _stBadge, _stField })
                    if (st != null) st.font = _crispFont;
                _stSub.fontSize = 11;
            }
        }

        private void OnGUI()
        {
            EnsureUi();
            if (ShowTopPill.Value && !_showPanel)
                _pillRect = GUI.Window(PillId, _pillRect, DrawPill, "", GUIStyle.none);
            if (_showPanel)
            {
                _winRect = GUI.Window(WinId, _winRect, DrawWindow, "", _stWin);
                IMGUIUtils.EatInputInRect(_winRect);
            }
        }

        private void DrawPill(int id)
        {
            if (GUI.Button(new Rect(0, 0, _pillRect.width, _pillRect.height), "♡ 啊嘿颜工坊", _stPill))
            {
                RefreshFemales();
                _showPanel = true;
            }
            GUI.DragWindow(new Rect(0, 0, _pillRect.width, 8));
        }

        private void DrawWindow(int id)
        {
            if (_females.Count == 0) RefreshFemales();
            ChaControl curF = (_females.Count > 0 && _selectedFemaleIdx < _females.Count) ? _females[_selectedFemaleIdx] : null;
            FemaleState st = curF != null ? GetOrCreateState(curF) : null;

            // Header
            GUILayout.BeginHorizontal();
            GUILayout.Label("♡ Studio 啊嘿颜表情工坊 · v1.0", _stTitle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("收起", _stBtn, GUILayout.Width(48f), GUILayout.Height(24f))) _showPanel = false;
            GUILayout.EndHorizontal();

            // Female Switcher Bar
            GUILayout.BeginVertical(_stCard);
            if (_females.Count == 0)
            {
                GUILayout.Label("场景中暂无女角色。添加女角色后即可实时调校表情、学习参数与保存预设。", _stSub);
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("目标女角色：", _stLbl, GUILayout.Width(76f));
                for (int i = 0; i < Mathf.Min(_females.Count, 4); i++)
                {
                    string fn = _females[i].fileParam?.fullname ?? $"女{i + 1}";
                    if (fn.Length > 7) fn = fn.Substring(0, 7);
                    if (GUILayout.Button($"{i + 1}P {fn}", _selectedFemaleIdx == i ? _stBtnAct : _stBtn, GUILayout.Height(23f)))
                        _selectedFemaleIdx = i;
                }
                GUILayout.EndHorizontal();

                if (st != null)
                {
                    string modeLbl = st.DriveMode == 0 ? "自动随插入驱动" : "手动精调定格";
                    string stLbl = st.CompareOriginal ? "正在对比原表情" : (st.IsOverriding ? $"表情生效中 ({Mathf.RoundToInt(st.Excitement * 100)}%)" : "原始表情待机");
                    GUILayout.Label($"当前模式：{modeLbl} · 状态：{stLbl} · 高潮余韵：{st.OrgasmHoldTimer:F1}s", _stSub);
                }
            }
            GUILayout.EndVertical();

            // 3 Main Tabs
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("① 手动精调 & 学习", _tab == 0 ? _stBtnAct : _stBtn, GUILayout.Height(27f))) _tab = 0;
            if (GUILayout.Button("② 自动随插联动", _tab == 1 ? _stBtnAct : _stBtn, GUILayout.Height(27f))) _tab = 1;
            if (GUILayout.Button("③ 预设工坊", _tab == 2 ? _stBtnAct : _stBtn, GUILayout.Height(27f))) _tab = 2;
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll);
            if (st != null)
            {
                if (_tab == 0) DrawTabManual(st);
                else if (_tab == 1) DrawTabAuto(st);
                else DrawTabPresets(st);
            }
            GUILayout.EndScrollView();

            if (Time.unscaledTime < _toastUntil && !string.IsNullOrEmpty(_toast))
                GUILayout.Label("✓ " + _toast, _stBadge);

            GUILayout.Label("Ctrl+Alt+A 独立开关 · 边调边看脸部变化 · 关闭/还原绝不卡默认脸", _stSub);
            GUI.DragWindow(new Rect(0, 0, _winRect.width, 30f));
        }

        private void DrawTabManual(FemaleState st)
        {
            // Mode + A/B Compare Card
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("驱动模式与实时原表情对比", _stSec);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("● 自动随插入驱动", st.DriveMode == 0 ? _stBtnAct : _stBtn, GUILayout.Height(25f)))
            { st.DriveMode = 0; Toast("已切为：自动随插入深度/速度驱动"); }
            if (GUILayout.Button("● 手动精调定格（立即看效果）", st.DriveMode == 1 ? _stBtnAct : _stBtn, GUILayout.Height(25f)))
            { st.DriveMode = 1; if (st.Excitement < 0.7f) st.Excitement = 1.0f; Toast("已切为：手动精调模式（拖动下方滑条实时看变化）"); }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(st.CompareOriginal ? "正在看原表情（点击切回效果）" : "A/B 切换对比原表情", st.CompareOriginal ? _stBtnAct : _stBtn, GUILayout.Height(25f)))
                st.CompareOriginal = !st.CompareOriginal;
            if (GUILayout.Button("触发高潮余韵", _stBtn, GUILayout.Width(96f), GUILayout.Height(25f)))
            { st.Excitement = 1.0f; st.OrgasmHoldTimer = st.OrgasmHoldSec; st.CompareOriginal = false; Toast($"触发高潮余韵 {st.OrgasmHoldSec:F1}s"); }
            if (GUILayout.Button("还原原表情", _stBtn, GUILayout.Width(82f), GUILayout.Height(25f)))
            { st.DriveMode = 0; st.CompareOriginal = false; RestoreOne(st, keepExcitement: false); Toast("已无损恢复原始表情"); }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            st.Excitement = DrawSlider("总强度 / 当前兴奋度", "手动模式下控制表情渐进幅度；0%=原表情，100%=完整强度。", st.Excitement, 0f, 1f, $"{Mathf.RoundToInt(st.Excitement * 100)}%", 1.0f);
            GUILayout.EndVertical();

            // Eye Shape + Eyeball Roll
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("眼部形态与翻白眼精调", _stSec);
            st.EyesPtn = DrawQuickPatternGrid("眼型 (EyesPtn)", st.EyesPtn, 0, 42, QuickEyes);
            st.EyeOpenMax = DrawSlider("睁眼上限 (防狭长眼纯闭眼)", "狭长眼/御姐角色建议 68%~82%，圆眼建议 55%~68%。", st.EyeOpenMax, 0.20f, 1.0f, $"{Mathf.RoundToInt(st.EyeOpenMax * 100)}%", 0.62f);
            st.EyeRollY = DrawSlider("翻白眼上翻幅度 (EyeRollY)", "0.05 轻度迷离 · 0.09 经典翻白眼 · 0.13 极限上翻。", st.EyeRollY, 0.0f, 0.20f, $"{st.EyeRollY:F3}", 0.088f);
            st.CrossEyeX = DrawSlider("斗鸡眼内聚 (CrossEyeX)", "正值双瞳向内聚拢（失神斗鸡眼），负值向外失焦。", st.CrossEyeX, -0.04f, 0.08f, $"{st.CrossEyeX:F3}", 0.018f);
            st.AsymEyeY = DrawSlider("左右眼不对称微差", "略微错开左右瞳孔高度，更有真实失神感。", st.AsymEyeY, -0.03f, 0.03f, $"{st.AsymEyeY:F3}", 0.0f);
            st.EyeJitter = DrawSlider("眼球微颤强度", "深度与高潮期瞳孔细微抖动。", st.EyeJitter, 0.0f, 0.025f, $"{st.EyeJitter:F3}", 0.008f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(st.HideHighlight ? "● 失神去眼神高光" : "○ 保留眼神高光", st.HideHighlight ? _stBtnAct : _stBtn, GUILayout.Height(24f)))
                st.HideHighlight = !st.HideHighlight;
            if (GUILayout.Button(st.DisableBlink ? "● 禁止眨眼防穿帮" : "○ 允许自动眨眼", st.DisableBlink ? _stBtnAct : _stBtn, GUILayout.Height(24f)))
                st.DisableBlink = !st.DisableBlink;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            // Mouth + Eyebrow + Atmosphere
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("嘴部喘息、眉型与红晕泪光", _stSec);
            st.MouthPtn = DrawQuickPatternGrid("嘴型 (MouthPtn)", st.MouthPtn, 0, 36, QuickMouths);
            st.MouthBaseOpen = DrawSlider("基础张嘴幅度", "控制张嘴大小，吐舌/喘息建议 60%~85%。", st.MouthBaseOpen, 0.20f, 1.0f, $"{Mathf.RoundToInt(st.MouthBaseOpen * 100)}%", 0.65f);
            st.PantAmp = DrawSlider("呼吸喘息律动幅度", "设为 0 即静态定格，调大则嘴巴随呼吸自动一张一合。", st.PantAmp, 0.0f, 0.35f, $"{Mathf.RoundToInt(st.PantAmp * 100)}%", 0.14f);
            st.PantSpeed = DrawSlider("呼吸喘息频率", "慢速前戏 3~4 · 激烈拍片 6~9。", st.PantSpeed, 1.0f, 14.0f, $"{st.PantSpeed:F1}", 5.5f);

            GUILayout.Space(4f);
            st.EyebrowPtn = DrawQuickPatternGrid("眉型 (EyebrowPtn)", st.EyebrowPtn, 0, 22, QuickBrows);
            st.Blush = DrawSlider("脸颊红晕浓度", "0% 无红晕 · 60% 微醺 · 90%~100% 潮红。", st.Blush, 0.0f, 1.0f, $"{Mathf.RoundToInt(st.Blush * 100)}%", 0.85f);
            st.TearsLv = Mathf.RoundToInt(DrawSlider("泪光等级 (0无 / 1湿润 / 2盈眶 / 3流泪)", null, st.TearsLv, 0f, 3f, $"Lv.{st.TearsLv}", 2f));
            GUILayout.EndVertical();
        }

        private void DrawTabAuto(FemaleState st)
        {
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("Studio 自动随插入驱动设置（无耦合联动 BetterPenetration）", _stSec);
            GUILayout.Label("当任意男角色/外挂触发 BetterPenetration 真实插入时，本插件会按实时进入深度与抽插速度自动累加该女角色的兴奋度（支持 2P/3P 多女角色各自独立计算）。", _stSub);
            GUILayout.Space(4f);

            st.BuildRate = DrawSlider("兴奋度累积速度", "越大越快进入啊嘿颜状态，默认 0.24。", st.BuildRate, 0.05f, 0.80f, $"{st.BuildRate:F2}/s", 0.24f);
            st.CoolRate = DrawSlider("停止抽插后的回落速度", "越小余韵越长，回落到阈值以下自动无损还原原表情。", st.CoolRate, 0.03f, 0.50f, $"{st.CoolRate:F2}/s", 0.14f);
            st.MildThresh = DrawSlider("进入【轻度迷离】阈值", "兴奋度超过此值开始出现红晕与轻度翻眼。", st.MildThresh, 0.10f, 0.60f, $"{Mathf.RoundToInt(st.MildThresh * 100)}%", 0.30f);
            st.DeepThresh = DrawSlider("进入【深度啊嘿颜】阈值", "兴奋度超过此值切入完整翻白眼与失高光。", st.DeepThresh, 0.45f, 0.90f, $"{Mathf.RoundToInt(st.DeepThresh * 100)}%", 0.68f);
            st.OrgasmHoldSec = DrawSlider("高潮余韵锁定保持时长", "满 100% 后强制保持高潮表情的秒数，避免瞬间切脸。", st.OrgasmHoldSec, 1.0f, 15.0f, $"{st.OrgasmHoldSec:F1} s", 4.0f);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("多人快捷同步", _stSec);
            if (GUILayout.Button("将当前女角色的表情参数复制到场景全部女角色", _stBtn, GUILayout.Height(26f)))
            {
                var p = CapturePresetFromState(st, "sync");
                int cnt = 0;
                foreach (var f in _females)
                {
                    if (f == null || f == st.Female) continue;
                    ApplyPresetToState(GetOrCreateState(f), p, false);
                    cnt++;
                }
                Toast($"已同步参数到其他 {cnt} 位女角色");
            }
            GUILayout.EndVertical();
        }

        private void DrawTabPresets(FemaleState st)
        {
            // Save Custom Preset
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("保存我调好的专属预设（永久写入本地文件）", _stSec);
            GUILayout.BeginHorizontal();
            _newPresetName = GUILayout.TextField(_newPresetName, 28, _stField, GUILayout.Height(25f));
            if (GUILayout.Button("保存预设", _stBtnAct, GUILayout.Width(76f), GUILayout.Height(25f)))
            {
                var np = CapturePresetFromState(st, _newPresetName);
                _customPresets.RemoveAll(x => x.Name == np.Name);
                _customPresets.Insert(0, np);
                SaveCustomPresets();
                Toast($"已保存自定义预设：{np.Name}");
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"保存路径：BepInEx/config/StudioAhegaoPro_Presets.txt（当前已存 {_customPresets.Count} 套）", _stSub);
            GUILayout.EndVertical();

            // Custom Presets List
            if (_customPresets.Count > 0)
            {
                GUILayout.BeginVertical(_stCard);
                GUILayout.Label("我的自定义预设", _stSec);
                for (int i = 0; i < _customPresets.Count; i++)
                {
                    var p = _customPresets[i];
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button($"★ {p.Name}  ({p.Desc})", _stBtn, GUILayout.Height(26f)))
                        ApplyPresetToState(st, p, true);
                    if (GUILayout.Button("删", _stBtn, GUILayout.Width(28f), GUILayout.Height(26f)))
                    {
                        _customPresets.RemoveAt(i);
                        SaveCustomPresets();
                        Toast($"已删除预设：{p.Name}");
                        break;
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }

            // Built-in Learning Presets
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("6 套内置学习模板（点一下立即预览，再去①页看参数学搭配）", _stSec);
            foreach (var p in _builtInPresets)
            {
                if (GUILayout.Button(p.Name, _stBtn, GUILayout.Height(26f)))
                    ApplyPresetToState(st, p, true);
                GUILayout.Label("  " + p.Desc, _stSub);
                GUILayout.Space(2f);
            }
            GUILayout.EndVertical();
        }

        private int DrawQuickPatternGrid(string title, int val, int min, int max, (int id, string name)[] quick)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{title}：当前 #{val}", _stLbl);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("◀", _stBtn, GUILayout.Width(28f), GUILayout.Height(20f))) val = Mathf.Clamp(val - 1, min, max);
            if (GUILayout.Button("▶", _stBtn, GUILayout.Width(28f), GUILayout.Height(20f))) val = Mathf.Clamp(val + 1, min, max);
            GUILayout.EndHorizontal();

            int cols = 5;
            for (int i = 0; i < quick.Length; i += cols)
            {
                GUILayout.BeginHorizontal();
                for (int c = 0; c < cols && i + c < quick.Length; c++)
                {
                    var item = quick[i + c];
                    if (GUILayout.Button($"{item.id}:{item.name}", val == item.id ? _stBtnAct : _stBtn, GUILayout.Height(22f)))
                        val = item.id;
                }
                GUILayout.EndHorizontal();
            }
            return val;
        }

        private float DrawSlider(string label, string hint, float val, float min, float max, string fmt, float defVal)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _stLbl);
            GUILayout.FlexibleSpace();
            GUILayout.Label(fmt, _stLbl, GUILayout.Width(54f));
            if (GUILayout.Button("↺", _stBtn, GUILayout.Width(22f), GUILayout.Height(18f))) val = defVal;
            GUILayout.EndHorizontal();
            float nv = GUILayout.HorizontalSlider(val, min, max);
            if (!string.IsNullOrEmpty(hint)) GUILayout.Label(hint, _stSub);
            return nv;
        }

        private static Texture2D MakeBorder(Color fill, Color border)
        {
            var t = new Texture2D(8, 8, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    t.SetPixel(x, y, (x == 0 || y == 0 || x == 7 || y == 7) ? border : fill);
            t.Apply(); return t;
        }
    }
}
