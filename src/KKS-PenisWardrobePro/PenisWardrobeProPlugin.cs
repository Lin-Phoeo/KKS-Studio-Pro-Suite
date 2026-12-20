using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using KKAPI.Studio.SaveLoad;
using KKAPI.Utilities;
using Studio;
using UnityEngine;

namespace PenisWardrobePro
{
    public class WardrobeSceneHook : SceneCustomFunctionController
    {
        protected override void OnSceneSave() { }
        protected override void OnSceneLoad(SceneOperationKind operation, ReadOnlyDictionary<int, ObjectCtrlInfo> loadedItems)
        {
            PenisWardrobeProPlugin.Instance?.OnSceneChanged(operation == SceneOperationKind.Load);
        }
    }

    public class WardrobePreset
    {
        public string Name;
        public string ItemName;
        public int Group, Category, No;
        public float Girth = 1f, Length = 1f, Balls = 1f;
        public float PosX, PosY, PosZ;
        public float RotX, RotY, RotZ;
        public int DbMode = 1; // 0=off, 1=soft, 2=custom, 3=leave
        public float DbElast = 0.10f, DbDamp = 0.95f, DbStiff = 0.60f, DbInert = 0.30f;
        public string MatPresetFile = "";

        public string Serialize()
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Join("|", new[]
            {
                (Name ?? "未命名").Replace("|", "_"),
                (ItemName ?? "").Replace("|", "_"),
                Group.ToString(inv), Category.ToString(inv), No.ToString(inv),
                Girth.ToString("F3", inv), Length.ToString("F3", inv), Balls.ToString("F3", inv),
                PosX.ToString("F4", inv), PosY.ToString("F4", inv), PosZ.ToString("F4", inv),
                RotX.ToString("F2", inv), RotY.ToString("F2", inv), RotZ.ToString("F2", inv),
                DbMode.ToString(inv),
                DbElast.ToString("F3", inv), DbDamp.ToString("F3", inv), DbStiff.ToString("F3", inv), DbInert.ToString("F3", inv),
                (MatPresetFile ?? "").Replace("|", "_")
            });
        }

        public static WardrobePreset Deserialize(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) return null;
            var s = line.Split('|');
            if (s.Length < 20) return null;
            var inv = CultureInfo.InvariantCulture;
            try
            {
                return new WardrobePreset
                {
                    Name = s[0], ItemName = s[1],
                    Group = int.Parse(s[2], inv), Category = int.Parse(s[3], inv), No = int.Parse(s[4], inv),
                    Girth = float.Parse(s[5], inv), Length = float.Parse(s[6], inv), Balls = float.Parse(s[7], inv),
                    PosX = float.Parse(s[8], inv), PosY = float.Parse(s[9], inv), PosZ = float.Parse(s[10], inv),
                    RotX = float.Parse(s[11], inv), RotY = float.Parse(s[12], inv), RotZ = float.Parse(s[13], inv),
                    DbMode = int.Parse(s[14], inv),
                    DbElast = float.Parse(s[15], inv), DbDamp = float.Parse(s[16], inv),
                    DbStiff = float.Parse(s[17], inv), DbInert = float.Parse(s[18], inv),
                    MatPresetFile = s[19]
                };
            }
            catch { return null; }
        }
    }

    public class CatalogItemEntry
    {
        public int Group, Category, No;
        public string Name;
        public string ZhLabel;    // Human-friendly Chinese + original name
        public int Kind;          // 1=写实阳具, 2=假阳具/绑带, 3=触手/魔物/特殊
        public string Key => $"{Group}/{Category}/{No}";
    }

    [BepInPlugin("org.claude.kks.peniswardrobe.pro", "外挂阳具衣橱 · Penis Wardrobe Pro", "1.5.0")]
    [BepInProcess("CharaStudio")]
    [BepInDependency("marco.kkapi", BepInDependency.DependencyFlags.SoftDependency)]
    public class PenisWardrobeProPlugin : BaseUnityPlugin
    {
        public static PenisWardrobeProPlugin Instance { get; private set; }

        private const int WinId = 0x50575001;
        private const int PillId = 0x50575002;

        private Rect _winRect = new Rect(110f, 52f, 532f, 700f);
        private Rect _pillRect = new Rect(10f, 10f, 118f, 30f);
        private bool _pillPosInit = false;
        private Vector2 _scroll = Vector2.zero;

        private bool _showPanel = false;
        private int _tab = 0; // 0=衣橱换装, 1=尺寸/位置/物理/材质, 2=预设工坊

        // Config
        public static ConfigEntry<KeyboardShortcut> ToggleKey { get; private set; }
        public static ConfigEntry<bool> ShowCornerBtn { get; private set; }
        public static ConfigEntry<bool> ReplaceMode { get; private set; }
        public static ConfigEntry<bool> InheritTransformOnReplace { get; private set; }
        public static ConfigEntry<bool> AutoMatchSkinColor { get; private set; }
        public static ConfigEntry<bool> AutoTameOnSceneLoad { get; private set; }
        public static ConfigEntry<bool> ProtectScrotum { get; private set; }
        public static ConfigEntry<int> DefaultDbMode { get; private set; } // 0=冻结, 1=软弹, 2=自定义, 3=原样
        public static ConfigEntry<float> CustomElast { get; private set; }
        public static ConfigEntry<float> CustomDamp { get; private set; }
        public static ConfigEntry<float> CustomStiff { get; private set; }
        public static ConfigEntry<float> CustomInert { get; private set; }
        public static ConfigEntry<bool> ClearDbCurves { get; private set; }
        public static ConfigEntry<string> FavKeysConfig { get; private set; }

        // State
        private readonly List<OCIChar> _charas = new List<OCIChar>(12);
        private int _selCharaIdx = 0;
        private readonly List<OCIItem> _equippedOnChara = new List<OCIItem>(8);
        private OCIItem _activeItem = null;
        private bool _showAllAttached = false;

        // Catalog
        private readonly List<CatalogItemEntry> _wardrobeCatalog = new List<CatalogItemEntry>(128);
        private readonly List<CatalogItemEntry> _fullSearchHits = new List<CatalogItemEntry>(64);
        private readonly HashSet<string> _favKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _catalogBuilt = false;
        private string _wardrobeFilter = "";
        private string _fullSearchQuery = "";
        private int _catFilter = 0; // 0=全部, 1=★收藏, 2=写实阳具, 3=假阳具/绑带, 4=触手/魔物
        private int _pageIdx = 0;
        private const int PageSize = 12;
        private bool _showFullSearch = false;
        private bool _showOptions, _showDynamics, _showMaterials;
        private int _searchPage, _attachedPage;

        // Material presets & Personal presets
        private bool _matForceRemap = false;
        private bool _matApplyColor = false;
        private string _newPresetName = "我的专属搭配";
        private readonly List<WardrobePreset> _presets = new List<WardrobePreset>();
        private string _presetFilePath;

        private float _nextRefresh = 0f;
        private string _toast = "";
        private float _toastUntil = 0f;

        // Cached bone/KKPE reflection
        private static readonly string[] WardrobeKeywords = { "penis", "peen", "dick", "dong", "dildo", "johnson", "strapon", "strap-on", "cock", "schlong", "futa", "chinko", "tinpo", "ちん", "肉棒", "阳具", "假阳具" };
        private static readonly string[] ScrotumKeywords = { "ball", "testicle", "scrotum", "cremaster", "tama", "kintama" };
        private static readonly string[] ShaftKeywords = { "shaft", "dan", "penis", "dick", "cock", "chinko", "body" };
        private static readonly MethodInfo MiDbUpdateParams = AccessTools.Method(typeof(DynamicBone), "UpdateParameters");
        private static Type _poseCtrlType;
        private static FieldInfo _fiBonesEditor;
        private static MethodInfo _miSetBoneScale;

        // Dark-glass UI styles
        private bool _uiReady;
        private Font _crispFont;
        private Texture2D _texBg, _texCard, _texBtn, _texBtnAct, _texBtnDanger, _texPill, _texField;
        private GUIStyle _stWin, _stCard, _stTitle, _stSec, _stLbl, _stSub, _stBtn, _stBtnAct, _stBtnDanger, _stPill, _stBadge, _stField, _stRow;
        private readonly Dictionary<ChaControl, Texture2D> _skinSwatchCache = new Dictionary<ChaControl, Texture2D>(8);

        private void Awake()
        {
            Instance = this;
            ToggleKey = Config.Bind("01. 面板与入口", "开关阳具衣橱快捷键", new KeyboardShortcut(KeyCode.P, KeyCode.LeftShift, KeyCode.LeftControl), "默认 Ctrl+Shift+P，与 BP Pro (Ctrl+Alt+P) / 啊嘿颜 (Ctrl+Alt+A) 互不冲突。");
            ShowCornerBtn = Config.Bind("01. 面板与入口", "显示右下角常驻快捷按钮", true, "可拖动位置的独立入口按钮。");

            ReplaceMode = Config.Bind("02. 换装模式", "默认替换模式（点新款自动替换旧根）", true, "开启=换装时自动删除旧根换成新款；关闭=允许叠装多根（双龙/三根）。");
            InheritTransformOnReplace = Config.Bind("02. 换装模式", "替换新款时继承旧根的位置/旋转/尺寸", true, "换不同款式时自动保留调好的贴合角度与大小。");
            AutoMatchSkinColor = Config.Bind("02. 换装模式", "装备时自动匹配当前角色肤色", true, "自动读取角色主肤色赋给道具颜色槽，避免刚装上变成纯白模型。");

            DefaultDbMode = Config.Bind("03. 防泥鳅物理", "默认物理模式", 1, "0=完全冻结, 1=软弹防泥鳅(推荐), 2=自定义4参, 3=保持原样");
            ProtectScrotum = Config.Bind("03. 防泥鳅物理", "保护阴囊/睾丸自然软弹", true, "只稳定茎干，不冻结蛋蛋骨骼。");
            AutoTameOnSceneLoad = Config.Bind("03. 防泥鳅物理", "读档后自动治理场景中全部阳具物理", true, "载入场景 2 秒后自动防泥鳅。");
            ClearDbCurves = Config.Bind("03. 防泥鳅物理", "清除 DynamicBone 长度分布曲线", true, "防止长骨末梢甩成泥鳅。");
            CustomElast = Config.Bind("03. 防泥鳅物理", "自定义弹性 (Elasticity)", 0.10f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 0.9f)));
            CustomDamp = Config.Bind("03. 防泥鳅物理", "自定义阻尼 (Damping)", 0.95f, new ConfigDescription("", new AcceptableValueRange<float>(0.05f, 1.0f)));
            CustomStiff = Config.Bind("03. 防泥鳅物理", "自定义刚度 (Stiffness)", 0.60f, new ConfigDescription("", new AcceptableValueRange<float>(0.05f, 1.0f)));
            CustomInert = Config.Bind("03. 防泥鳅物理", "自定义惯性 (Inert)", 0.30f, new ConfigDescription("", new AcceptableValueRange<float>(0.0f, 1.0f)));

            FavKeysConfig = Config.Bind("04. 收藏", "星标置顶款式", "", "自动保存收藏的 group/cat/no");
            LoadFavKeys();

            _presetFilePath = Path.Combine(Paths.ConfigPath, "PenisWardrobePro_Presets.txt");
            LoadPresets();
            InitKkpeReflection();

            try { StudioSaveLoadApi.RegisterExtraBehaviour<WardrobeSceneHook>("org.claude.kks.peniswardrobe.scene"); }
            catch { }

            Logger.LogInfo("PenisWardrobePro v1.4.0 loaded (Standalone Penis Wardrobe · Skin Swatches + BP Pro 1-Click Handshake + Replace/Multi + Full Manual Tuning, Hotkey: Ctrl+Shift+P)");
        }

        private void OnDestroy()
        {
            foreach (var tex in _skinSwatchCache.Values)
                if (tex != null) Destroy(tex);
            _skinSwatchCache.Clear();
            if (Instance == this) Instance = null;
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

        /// <summary>
        /// Zero-coupling soft handshake entry called by BetterPenetrationPro's header button.
        /// </summary>
        public void OpenPanelForChara(ChaControl target)
        {
            BuildWardrobeCatalogIfNeeded();
            RefreshSceneState();
            if (target != null)
            {
                for (int i = 0; i < _charas.Count; i++)
                {
                    if (_charas[i]?.charInfo == target) { _selCharaIdx = i; _activeItem = null; RefreshSceneState(); break; }
                }
            }
            _tab = 0;
            _scroll = Vector2.zero;
            _showPanel = true;
        }

        private void SendItemToBpPro(OCIItem item)
        {
            try
            {
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("org.claude.kks.bp.pro", out var info) && info?.Instance != null)
                {
                    var mi = AccessTools.Method(info.Instance.GetType(), "OpenAndBindProp");
                    if (mi != null)
                    {
                        mi.Invoke(info.Instance, new object[] { item });
                    _showPanel = false;
                        return;
                    }
                }
            }
            catch (Exception ex) { Logger.LogWarning(ex.GetBaseException().Message); }
            Toast("BP 未连接。仍可在「手动微调」调整位置和角度。");
        }

        internal void OnSceneChanged(bool loaded)
        {
            _activeItem = null;
            _charas.Clear();
            _equippedOnChara.Clear();
            if (loaded && AutoTameOnSceneLoad.Value)
                StartCoroutine(DelayedSceneTame());
        }

        private IEnumerator DelayedSceneTame()
        {
            yield return new WaitForSeconds(2.0f);
            if (Studio.Studio.Instance == null) yield break;
            int cnt = 0;
            foreach (var kv in Studio.Studio.Instance.dicObjectCtrl)
            {
                if (kv.Value is OCIItem it && IsLikelyPenisItem(it))
                {
                    ApplyDbPolicy(it, DefaultDbMode.Value);
                    cnt++;
                }
            }
            if (cnt > 0) Logger.LogInfo($"[PenisWardrobePro] Auto-tamed {cnt} penis prop(s) on scene load.");
        }

        private void InitKkpeReflection()
        {
            try
            {
                _poseCtrlType = AccessTools.TypeByName("HSPE.PoseController");
                if (_poseCtrlType != null)
                {
                    _fiBonesEditor = AccessTools.Field(_poseCtrlType, "_bonesEditor");
                    if (_fiBonesEditor != null)
                        _miSetBoneScale = AccessTools.Method(_fiBonesEditor.FieldType, "SetBoneScale", new[] { typeof(Transform), typeof(Vector3) });
                }
            }
            catch { }
        }

        private void LoadFavKeys()
        {
            _favKeys.Clear();
            if (string.IsNullOrWhiteSpace(FavKeysConfig.Value)) return;
            foreach (var k in FavKeysConfig.Value.Split(','))
                if (!string.IsNullOrWhiteSpace(k)) _favKeys.Add(k.Trim());
        }

        private void SaveFavKeys() => FavKeysConfig.Value = string.Join(",", _favKeys.ToArray());

        private void LoadPresets()
        {
            _presets.Clear();
            if (!File.Exists(_presetFilePath)) return;
            try
            {
                foreach (var l in File.ReadAllLines(_presetFilePath))
                {
                    var p = WardrobePreset.Deserialize(l);
                    if (p != null) _presets.Add(p);
                }
            }
            catch { }
        }

        private void SavePresets()
        {
            try
            {
                var lines = new List<string> { "# PenisWardrobePro Custom Presets (UTF-8)" };
                foreach (var p in _presets) lines.Add(p.Serialize());
                File.WriteAllLines(_presetFilePath, lines.ToArray());
            }
            catch { }
        }

        private void BuildWardrobeCatalogIfNeeded()
        {
            if (_catalogBuilt) return;
            var dic = Studio.Info.Instance?.dicItemLoadInfo;
            if (dic == null || dic.Count == 0) return;

            _wardrobeCatalog.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in dic)
            {
                foreach (var c in g.Value)
                {
                    foreach (var n in c.Value)
                    {
                        string name = n.Value?.name;
                        if (string.IsNullOrEmpty(name)) continue;
                        if (!MatchesAnyKeyword(name, WardrobeKeywords)) continue;
                        string key = $"{g.Key}/{c.Key}/{n.Key}";
                        if (seen.Add(key))
                        {
                            var entry = new CatalogItemEntry
                            {
                                Group = g.Key, Category = c.Key, No = n.Key, Name = name,
                                Kind = ClassifyItemKind(name),
                                ZhLabel = BuildFriendlyZhLabel(name)
                            };
                            _wardrobeCatalog.Add(entry);
                        }
                    }
                }
            }
            // Sort nicely: Magic Johnson / penis7 / penis5 first, then alphabetical
            _wardrobeCatalog.Sort((a, b) =>
            {
                int pa = PriorityScore(a.Name), pb = PriorityScore(b.Name);
                if (pa != pb) return pb.CompareTo(pa);
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            _catalogBuilt = true;
            Logger.LogInfo($"[PenisWardrobePro] Catalog indexed: {_wardrobeCatalog.Count} penis/dildo item(s) ready.");
        }

        private static int ClassifyItemKind(string name)
        {
            string l = (name ?? "").ToLowerInvariant();
            if (l.Contains("tentacle") || l.Contains("horse") || l.Contains("equine") || l.Contains("canine") || l.Contains("dog") || l.Contains("knot") || l.Contains("dragon") || l.Contains("demon") || l.Contains("monster") || l.Contains("alien") || l.Contains("orc"))
                return 3; // 触手/魔物/特殊
            if (l.Contains("dildo") || l.Contains("strap") || l.Contains("vib") || l.Contains("plug") || l.Contains("glass") || l.Contains("crystal") || l.Contains("machine") || l.Contains("toy") || l.Contains("silicone") || l.Contains("double"))
                return 2; // 假阳具/绑带/玩具
            return 1; // 写实阳具
        }

        private static string BuildFriendlyZhLabel(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            // If already contains Chinese, return cleanly
            for (int i = 0; i < raw.Length; i++)
                if (raw[i] >= 0x4E00 && raw[i] <= 0x9FFF) return raw;

            string l = raw.ToLowerInvariant();
            var tags = new List<string>(4);

            // Specific well-known families first
            if (l.Contains("magic johnson")) tags.Add("写实多节软骨");
            else if (l.Contains("tentacle")) tags.Add("触手款");
            else if (l.Contains("horse") || l.Contains("equine")) tags.Add("马形巨根");
            else if (l.Contains("canine") || l.Contains("dog") || l.Contains("wolf")) tags.Add("犬形带结");
            else if (l.Contains("dragon") || l.Contains("demon") || l.Contains("monster")) tags.Add("魔物异形");
            else if (l.Contains("strapon") || l.Contains("strap-on") || l.Contains("strap")) tags.Add("绑带假阳具");
            else if (l.Contains("dildo")) tags.Add("假阳具");
            else if (l.Contains("vibrat")) tags.Add("震动棒");
            else if (l.Contains("penis") || l.Contains("dick") || l.Contains("cock") || l.Contains("dong") || l.Contains("peen") || l.Contains("schlong") || l.Contains("chinko"))
                tags.Add("写实阳具");

            // Secondary traits
            if (l.Contains("double") || l.Contains("dual")) tags.Add("双头");
            if (l.Contains("anal")) tags.Add("后庭");
            if (l.Contains("glass") || l.Contains("crystal") || l.Contains("transp")) tags.Add("透明水晶");
            if (l.Contains("vein")) tags.Add("青筋");
            if (l.Contains("uncut")) tags.Add("包皮");
            else if (Regex.IsMatch(l, @"\bcut\b")) tags.Add("露头");
            if (l.Contains("huge") || l.Contains("giant") || l.Contains("mega") || l.Contains("xl") || l.Contains("big")) tags.Add("特大");
            else if (l.Contains("small") || l.Contains("mini") || l.Contains("micro")) tags.Add("小巧");
            if (l.Contains("soft") || l.Contains("flaccid")) tags.Add("疲软");
            else if (l.Contains("erect") || l.Contains("hard")) tags.Add("勃起");
            if (l.Contains("cum") || l.Contains("wet")) tags.Add("湿润");
            if (l.Contains("futa")) tags.Add("扶她");
            if (l.Contains("fk")) tags.Add("可弯FK");

            if (tags.Count == 0) return raw;
            return $"{string.Join("·", tags.ToArray())}  |  {raw}";
        }

        private static int PriorityScore(string name)
        {
            if (name.IndexOf("Magic Johnson", StringComparison.OrdinalIgnoreCase) >= 0) return 30;
            if (name.IndexOf("penis7", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("penis5", StringComparison.OrdinalIgnoreCase) >= 0) return 25;
            if (name.IndexOf("penis", StringComparison.OrdinalIgnoreCase) >= 0) return 20;
            if (name.IndexOf("dick", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("strap", StringComparison.OrdinalIgnoreCase) >= 0) return 15;
            if (name.IndexOf("dildo", StringComparison.OrdinalIgnoreCase) >= 0) return 10;
            return 5;
        }

        private static bool MatchesAnyKeyword(string text, string[] kws)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < kws.Length; i++)
                if (text.IndexOf(kws[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool IsLikelyPenisItem(OCIItem it)
        {
            if (it == null) return false;
            string tn = it.treeNodeObject?.textName ?? "";
            string gn = it.objectItem?.name ?? "";
            return MatchesAnyKeyword(tn, WardrobeKeywords) || MatchesAnyKeyword(gn, WardrobeKeywords);
        }

        private void RefreshSceneState()
        {
            var selected = _selCharaIdx < _charas.Count ? _charas[_selCharaIdx] : null;
            _charas.Clear();
            _equippedOnChara.Clear();
            if (Studio.Studio.Instance == null) return;
            foreach (var kv in Studio.Studio.Instance.dicObjectCtrl)
                if (kv.Value is OCIChar ch && ch.charInfo != null) _charas.Add(ch);
            _selCharaIdx = Mathf.Max(0, _charas.IndexOf(selected));
            var cur = (_charas.Count > 0 && _selCharaIdx < _charas.Count) ? _charas[_selCharaIdx] : null;
            if (cur?.treeNodeObject != null)
            {
                CollectAttachedItems(cur.treeNodeObject, _equippedOnChara, _showAllAttached);
            }

            if (_activeItem != null && !_equippedOnChara.Contains(_activeItem))
                _activeItem = null;
            if (_activeItem == null && _equippedOnChara.Count > 0)
                _activeItem = _equippedOnChara[0];
        }

        private void CollectAttachedItems(TreeNodeObject node, List<OCIItem> dst, bool includeAll)
        {
            if (node == null || node.child == null) return;
            var dicInfo = Studio.Studio.Instance.dicInfo;
            for (int i = 0; i < node.child.Count; i++)
            {
                var c = node.child[i];
                if (c == null) continue;
                if (dicInfo.TryGetValue(c, out var oci) && oci is OCIChar) continue;
                if (oci is OCIItem it && it.objectItem != null)
                {
                    if (includeAll || IsLikelyPenisItem(it))
                        dst.Add(it);
                }
                CollectAttachedItems(c, dst, includeAll);
            }
        }

        // ==================== LANGUAGE-INDEPENDENT MALE & FEMALE ATTACH POINT ====================
        private TreeNodeObject ResolveGroinAttachNode(OCIChar ch)
        {
            if (ch == null) return null;
            // 1. Exact key lookup via Studio.OCIChar.dicAccessoryPoint -> Info.dicAccessoryPointInfo[id].key
            //    100% immune to Chinese/English/Japanese UI translation! Works for BOTH male (a_n_dan) and female (a_n_kokan)!
            if (ch.dicAccessoryPoint != null && Studio.Info.Instance?.dicAccessoryPointInfo != null)
            {
                // ALWAYS prefer a_n_dan ("部位 : 阴茎根部") FIRST for BOTH male & female characters!
                // Only fall back to a_n_kokan if a custom card truly lacks a_n_dan.
                string[] wantKeys = { "a_n_dan", "a_n_kokan", "a_n_waist_f", "a_n_waist" };
                for (int k = 0; k < wantKeys.Length; k++)
                {
                    foreach (var kv in ch.dicAccessoryPoint)
                    {
                        if (kv.Key == null) continue;
                        if (Studio.Info.Instance.dicAccessoryPointInfo.TryGetValue(kv.Value, out var info) && info != null
                            && string.Equals(info.key, wantKeys[k], StringComparison.OrdinalIgnoreCase))
                            return kv.Key;
                    }
                }
            }
            // 2. Fallback: walk TreeNodeObject children by multi-language keywords
            string[] kws = { "男根", "股间", "股間", "胯", "下体", "私处", "Crotch", "Groin", "Waist", "腰" };
            var hit = FindNodeByKeywords(ch.treeNodeObject, kws);
            if (hit != null) return (hit.child != null && hit.child.Count > 0) ? hit.child[0] : hit;
            return ch.treeNodeObject;
        }

        private static TreeNodeObject FindNodeByKeywords(TreeNodeObject root, string[] kws)
        {
            if (root == null) return null;
            foreach (var kw in kws)
            {
                var r = FindNodeKw(root, kw);
                if (r != null) return r;
            }
            return null;
        }

        private static TreeNodeObject FindNodeKw(TreeNodeObject n, string kw)
        {
            if (n == null) return null;
            if (!string.IsNullOrEmpty(n.textName) && n.textName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return n;
            if (n.child != null)
                for (int i = 0; i < n.child.Count; i++) { var r = FindNodeKw(n.child[i], kw); if (r != null) return r; }
            return null;
        }

        // ==================== CORE EQUIP / REPLACE / REAL UNINSTALL ====================
        private string ApplyCharaSkinTone(OCIItem item, OCIChar ch)
        {
            if (item == null || ch?.charInfo?.fileBody == null) return "缺少角色或道具信息";
            try
            {
                Color skin = ch.charInfo.fileBody.skinMainColor;
                Color tip = Color.Lerp(skin, new Color(0.86f, 0.48f, 0.50f, 1f), 0.35f);
                if (item.itemInfo?.color != null && item.itemInfo.color.Length > 0)
                {
                    item.SetColor(skin, 0);
                    if (item.itemInfo.color.Length > 1) item.SetColor(tip, 1);
                    if (item.itemInfo.color.Length > 2) item.SetColor(skin, 2);
                    item.UpdateColor();
                    return "已匹配角色肤色";
                }
            }
            catch { }
            return "该道具不支持颜色槽同步";
        }

        private OCIItem EquipOrReplace(OCIChar ch, int group, int cat, int no, string displayName, WardrobePreset presetOverride = null)
        {
            if (ch == null || Studio.Studio.Instance == null) { Toast("请先在场景中添加角色"); return null; }

            // Always refresh equipped list right before replacing so zero stale/old penis items are ever left behind!
            RefreshSceneState();

            var attachNode = ResolveGroinAttachNode(ch);
            if (attachNode == null) { Toast("未找到该角色的股间挂点"); return null; }

            // Capture transform & scales from current active item if replacing!
            bool hasPrev = false;
            Vector3 prevPos = Vector3.zero, prevRot = Vector3.zero;
            float prevG = 1f, prevL = 1f, prevB = 1f;

            OCIItem toReplace = ReplaceMode.Value && _activeItem != null && _equippedOnChara.Contains(_activeItem) && IsLikelyPenisItem(_activeItem)
                ? _activeItem : null;
            if (toReplace != null)
            {
                if (InheritTransformOnReplace.Value && toReplace != null && toReplace.guideObject != null)
                {
                    hasPrev = true;
                    prevPos = toReplace.guideObject.changeAmount.pos;
                    prevRot = toReplace.guideObject.changeAmount.rot;
                    GetScales(toReplace, out prevG, out prevL, out prevB);
                }
                // Replace mode: truly delete all currently equipped penis props on this character!
            }

            OCIItem spawned = null;
            try { spawned = AddObjectItem.Add(group, cat, no); }
            catch (Exception ex) { Toast("生成道具出错：" + ex.Message); return null; }
            if (spawned == null) { Toast($"物品库生成失败 ({group}/{cat}/{no})"); return null; }

            try
            {
                Studio.Studio.Instance.treeNodeCtrl.SetParent(spawned.treeNodeObject, attachNode);
                if (spawned.parentInfo != ch) throw new InvalidOperationException("挂点未连接到所选角色");
                if (presetOverride != null)
                {
                    spawned.guideObject.changeAmount.pos = new Vector3(presetOverride.PosX, presetOverride.PosY, presetOverride.PosZ);
                    spawned.guideObject.changeAmount.rot = new Vector3(presetOverride.RotX, presetOverride.RotY, presetOverride.RotZ);
                    SetScales(spawned, presetOverride.Girth, presetOverride.Length, presetOverride.Balls);
                    ApplyDbPolicy(spawned, presetOverride.DbMode);
                    if (!string.IsNullOrEmpty(presetOverride.MatPresetFile))
                        ApplyMaterialPresetFile(spawned, presetOverride.MatPresetFile);
                }
                else
                {
                    spawned.guideObject.changeAmount.pos = hasPrev ? prevPos : Vector3.zero;
                    spawned.guideObject.changeAmount.rot = hasPrev ? prevRot : Vector3.zero;
                    if (hasPrev) SetScales(spawned, prevG, prevL, prevB);
                    if (AutoMatchSkinColor.Value) ApplyCharaSkinTone(spawned, ch);
                    ApplyDbPolicy(spawned, DefaultDbMode.Value);
                }
                Studio.Studio.Instance.treeNodeCtrl.SelectSingle(spawned.treeNodeObject);
            }
            catch (Exception ex)
            {
                DeleteItemReally(spawned);
                Toast("穿戴失败，已保留原道具。" + ex.GetBaseException().Message);
                return null;
            }
            if (toReplace != null && !DeleteItemReally(toReplace))
            {
                DeleteItemReally(spawned);
                Toast("原道具移除失败，请在工作区检查挂件");
                return null;
            }

            _activeItem = spawned;
            RefreshSceneState();
            string modeTxt = toReplace != null ? "已替换" : "已穿戴";
            Toast($"{modeTxt}：{displayName} → {ch.charInfo.fileParam?.fullname ?? ch.treeNodeObject.textName} ({attachNode.textName})");
            return spawned;
        }

        private bool DeleteItemReally(OCIItem item)
        {
            if (item?.treeNodeObject == null || Studio.Studio.Instance == null) return false;
            try
            {
                var node = item.treeNodeObject;
                Studio.Studio.Instance.treeNodeCtrl.DeleteNode(node);
                if (node != null && Studio.Studio.Instance.dicInfo.ContainsKey(node)) return false;
                if (_activeItem == item) _activeItem = null;
                return true;
            }
            catch (Exception ex) { Logger.LogWarning("DeleteNode: " + ex.Message); return false; }
        }

        // ==================== 3-AXIS INDEPENDENT SIZING (WITH KKPE PERSISTENCE) ====================
        private static bool IsScrotumName(string n) => MatchesAnyKeyword(n, ScrotumKeywords);
        private static bool IsShaftName(string n) => MatchesAnyKeyword(n, ShaftKeywords) && !IsScrotumName(n);

        private void GetScales(OCIItem item, out float girth, out float length, out float balls)
        {
            girth = 1f; length = 1f; balls = 1f;
            if (item?.objectItem == null) return;
            Transform shaftT = null, ballT = null;
            foreach (var t in item.objectItem.GetComponentsInChildren<Transform>(true))
            {
                if (t == item.objectItem.transform) continue;
                if (shaftT == null && IsShaftName(t.name)) shaftT = t;
                if (ballT == null && IsScrotumName(t.name)) ballT = t;
            }
            if (shaftT != null) { girth = shaftT.localScale.x; length = shaftT.localScale.z; }
            else if (item.guideObject != null) { girth = item.guideObject.changeAmount.scale.x; length = item.guideObject.changeAmount.scale.z; }
            if (ballT != null) balls = ballT.localScale.x;
        }

        private void SetScales(OCIItem item, float girth, float length, float balls)
        {
            if (item?.objectItem == null) return;
            girth = Mathf.Clamp(girth, 0.2f, 4.0f);
            length = Mathf.Clamp(length, 0.2f, 4.0f);
            balls = Mathf.Clamp(balls, 0.2f, 4.0f);

            var shaftRoots = new List<Transform>();
            var ballRoots = new List<Transform>();
            foreach (var t in item.objectItem.GetComponentsInChildren<Transform>(true))
            {
                if (t == item.objectItem.transform) continue;
                if (IsScrotumName(t.name) && (t.parent == null || !IsScrotumName(t.parent.name))) ballRoots.Add(t);
                else if (IsShaftName(t.name) && (t.parent == null || !IsShaftName(t.parent.name))) shaftRoots.Add(t);
            }

            object bonesEd = null;
            if (_poseCtrlType != null && _fiBonesEditor != null && _miSetBoneScale != null)
            {
                var pc = item.objectItem.GetComponent(_poseCtrlType);
                if (pc != null) bonesEd = _fiBonesEditor.GetValue(pc);
            }

            if (shaftRoots.Count > 0)
            {
                var sc = new Vector3(girth, girth, length);
                foreach (var t in shaftRoots)
                {
                    t.localScale = sc;
                    try { if (bonesEd != null) _miSetBoneScale.Invoke(bonesEd, new object[] { t, sc }); } catch { }
                }
            }
            else if (item.guideObject != null)
            {
                item.guideObject.changeAmount.scale = new Vector3(girth, girth, length);
            }

            var bsc = new Vector3(balls, balls, balls);
            foreach (var t in ballRoots)
            {
                t.localScale = bsc;
                try { if (bonesEd != null) _miSetBoneScale.Invoke(bonesEd, new object[] { t, bsc }); } catch { }
            }
        }

        // ==================== ANTI-LOACH DYNAMICBONE TAMING ====================
        private static bool ControlledByBp(DynamicBone db)
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("org.claude.kks.bp.pro", out var plugin) || plugin.Instance == null) return false;
            try
            {
                var owns = plugin.Instance.GetType().GetMethod("OwnsDynamicBone");
                return owns?.Invoke(plugin.Instance, new object[] { db }) is bool locked && locked;
            }
            catch (Exception ex) { Debug.LogWarning("[Wardrobe] " + ex.GetBaseException().Message); return false; }
        }

        private string ApplyDbPolicy(OCIItem item, int mode)
        {
            if (item?.objectItem == null) return "未选中阳具道具";
            var dbs = item.objectItem.GetComponentsInChildren<DynamicBone>(true);
            if (dbs == null || dbs.Length == 0) return "该道具不含 DynamicBone（刚体模型，无需防泥鳅）";
            if (mode == 3) return "已保留当前物理设置";
            int touched = 0, protectedBalls = 0, locked = 0;
            foreach (var db in dbs)
            {
                if (db == null) continue;
                if (ControlledByBp(db)) { locked++; continue; }
                string rName = db.m_Root != null ? db.m_Root.name : db.gameObject.name;
                if (ProtectScrotum.Value && IsScrotumName(rName)) { protectedBalls++; continue; }

                if (mode == 0) { db.enabled = false; touched++; }
                else if (mode == 1)
                {
                    db.enabled = true;
                    db.m_Elasticity = 0.10f; db.m_Damping = 0.95f; db.m_Stiffness = 0.60f; db.m_Inert = 0.30f;
                    if (ClearDbCurves.Value) ClearCurves(db);
                    try { MiDbUpdateParams?.Invoke(db, null); } catch { }
                    touched++;
                }
                else if (mode == 2)
                {
                    db.enabled = true;
                    db.m_Elasticity = CustomElast.Value; db.m_Damping = CustomDamp.Value;
                    db.m_Stiffness = CustomStiff.Value; db.m_Inert = CustomInert.Value;
                    if (ClearDbCurves.Value) ClearCurves(db);
                    try { MiDbUpdateParams?.Invoke(db, null); } catch { }
                    touched++;
                }
            }
            string[] names = { "完全冻结", "软弹防泥鳅", "自定义4参", "恢复原样" };
            return $"{names[Mathf.Clamp(mode, 0, 3)]} · 应用 {touched} 条，保护 {protectedBalls} 条，BP 接管 {locked} 条";
        }

        private string KeepHeadDbOnly(OCIItem item)
        {
            if (item?.objectItem == null) return "未选中阳具道具";
            var dbs = item.objectItem.GetComponentsInChildren<DynamicBone>(true);
            bool kept = false; int frozen = 0, prot = 0;
            foreach (var db in dbs)
            {
                if (db == null) continue;
                if (ControlledByBp(db)) { prot++; continue; }
                string rName = db.m_Root != null ? db.m_Root.name : db.gameObject.name;
                if (ProtectScrotum.Value && IsScrotumName(rName)) { prot++; continue; }
                if (!kept) { db.enabled = true; kept = true; }
                else { db.enabled = false; frozen++; }
            }
            return $"保留 {(kept ? 1 : 0)} 条，冻结 {frozen} 条，跳过 {prot} 条";
        }

        private static void ClearCurves(DynamicBone db)
        {
            db.m_DampingDistrib = null; db.m_ElasticityDistrib = null;
            db.m_StiffnessDistrib = null; db.m_InertDistrib = null; db.m_RadiusDistrib = null;
        }

        // ==================== KOIPENISKIT-COMPATIBLE MATERIAL PRESETS (*.json) ====================
        private List<string> ListMaterialPresetFiles()
        {
            var res = new List<string>();
            string dir = Path.Combine(Paths.PluginPath, "KoiPenisKit");
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir, "*.json")) res.Add(f);
            return res;
        }

        private string ApplyMaterialPresetFile(OCIItem item, string path)
        {
            if (item?.objectItem == null) return "请先选中一根已装备的阳具";
            if (!File.Exists(path)) return "未找到材质预设文件";
            try
            {
                string json = File.ReadAllText(path);
                var rends = item.objectItem.GetComponentsInChildren<Renderer>(true);
                var matByName = new Dictionary<string, List<Material>>(StringComparer.OrdinalIgnoreCase);
                var allMats = new List<Material>();
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    foreach (var m in r.materials)
                    {
                        if (m == null) continue;
                        allMats.Add(m);
                        string clean = m.name.Replace(" (Instance)", "").Trim();
                        if (!matByName.TryGetValue(clean, out var lst)) { lst = new List<Material>(); matByName[clean] = lst; }
                        lst.Add(m);
                    }
                }

                int applied = 0;
                var rxRec = new Regex("\\{\\s*\"list\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"fields\"\\s*:\\s*\\{([^\\}]+)\\}", RegexOptions.Singleline);
                var rxField = new Regex("\"([^\"]+)\"\\s*:\\s*(?:\"([^\"]*)\"|null)");
                foreach (Match m in rxRec.Matches(json))
                {
                    string listType = m.Groups[1].Value;
                    var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (Match fm in rxField.Matches(m.Groups[2].Value))
                        fields[fm.Groups[1].Value] = fm.Groups[2].Value;

                    if (!fields.TryGetValue("MaterialName", out string matName)) continue;
                    List<Material> targets = null;
                    if (!matByName.TryGetValue(matName, out targets))
                    {
                        if (_matForceRemap && allMats.Count > 0) targets = allMats;
                        else continue; // safe matchOnly: never turns unrelated model white!
                    }

                    if (listType == "MaterialFloatPropertyList" && fields.TryGetValue("Property", out string fp) && fields.TryGetValue("Value", out string fv)
                        && float.TryParse(fv, NumberStyles.Float, CultureInfo.InvariantCulture, out float fval))
                    {
                        string prop = fp.StartsWith("_") ? fp : "_" + fp;
                        foreach (var mat in targets) if (mat.HasProperty(prop)) { mat.SetFloat(prop, fval); applied++; }
                    }
                    else if (listType == "MaterialColorPropertyList" && _matApplyColor && fields.TryGetValue("Property", out string cp) && fields.TryGetValue("Value", out string cv))
                    {
                        var cm = Regex.Match(cv, @"RGBA\(\s*([\d.\-]+)\s*,\s*([\d.\-]+)\s*,\s*([\d.\-]+)\s*,\s*([\d.\-]+)\s*\)");
                        if (cm.Success)
                        {
                            var col = new Color(
                                float.Parse(cm.Groups[1].Value, CultureInfo.InvariantCulture),
                                float.Parse(cm.Groups[2].Value, CultureInfo.InvariantCulture),
                                float.Parse(cm.Groups[3].Value, CultureInfo.InvariantCulture),
                                float.Parse(cm.Groups[4].Value, CultureInfo.InvariantCulture));
                            string prop = cp.StartsWith("_") ? cp : "_" + cp;
                            foreach (var mat in targets) if (mat.HasProperty(prop)) { mat.SetColor(prop, col); applied++; }
                        }
                    }
                }
                if (applied == 0) return $"材质名与当前模型不匹配（安全跳过防白模；若要硬套请勾选「强制跨模型映射」）";
                return $"已套用写实材质预设「{Path.GetFileNameWithoutExtension(path)}」（更新 {applied} 项参数）";
            }
            catch (Exception ex) { return "读取预设失败：" + ex.Message; }
        }

        // ==================== LOOP & MODERN DARK UI ====================
        private void Update()
        {
            if (ToggleKey.Value.IsDown())
            {
                BuildWardrobeCatalogIfNeeded();
                RefreshSceneState();
                _showPanel = !_showPanel;
            }
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.6f;
                if (!_catalogBuilt) BuildWardrobeCatalogIfNeeded();
                if (_showPanel) RefreshSceneState();
            }
        }

        private void Toast(string msg) { _toast = msg; _toastUntil = Time.unscaledTime + 4.0f; }

        private void EnsureUi()
        {
            if (!_pillPosInit && Screen.width > 400)
            {
                _pillRect = new Rect(Screen.width - 134f, Screen.height - 44f, 122f, 30f);
                _pillPosInit = true;
            }
            if (_uiReady && _texBg != null) return;
            _uiReady = true;
            var accent = new Color(0.66f, 0.32f, 0.09f, 1f);
            _texBg = MakeBorder(new Color(0.085f, 0.092f, 0.125f, 0.96f), new Color(0.36f, 0.28f, 0.22f, 0.92f));
            _texCard = MakeBorder(new Color(0.125f, 0.132f, 0.175f, 0.95f), new Color(0.26f, 0.23f, 0.24f, 0.88f));
            _texBtn = MakeBorder(new Color(0.175f, 0.185f, 0.245f, 1f), new Color(0.30f, 0.28f, 0.34f, 0.9f));
            _texBtnAct = MakeBorder(accent, new Color(1f, 0.82f, 0.60f, 1f));
            _texBtnDanger = MakeBorder(new Color(0.62f, 0.18f, 0.22f, 1f), new Color(0.95f, 0.42f, 0.46f, 1f));
            _texPill = MakeBorder(new Color(0.12f, 0.11f, 0.14f, 0.94f), accent);
            _texField = MakeBorder(new Color(0.06f, 0.065f, 0.095f, 1f), new Color(0.42f, 0.32f, 0.24f, 0.95f));

            _stWin = new GUIStyle(GUI.skin.window) { normal = { background = _texBg, textColor = Color.white }, onNormal = { background = _texBg, textColor = Color.white }, border = new RectOffset(3, 3, 3, 3), padding = new RectOffset(13, 13, 10, 12) };
            _stCard = new GUIStyle(GUI.skin.box) { normal = { background = _texCard, textColor = Color.white }, border = new RectOffset(2, 2, 2, 2), padding = new RectOffset(10, 10, 8, 8), margin = new RectOffset(0, 0, 4, 5) };
            _stTitle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.98f, 0.96f, 0.94f) } };
            _stSec = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.72f, 0.42f) }, margin = new RectOffset(0, 0, 2, 4) };
            _stLbl = new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(0.94f, 0.95f, 0.98f) } };
            _stSub = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.68f, 0.71f, 0.80f) } };
            _stBtn = new GUIStyle(GUI.skin.button) { fontSize = 12, normal = { background = _texBtn, textColor = Color.white }, hover = { background = _texBtnAct, textColor = Color.white }, border = new RectOffset(2, 2, 2, 2), padding = new RectOffset(6, 6, 4, 4) };
            _stBtnAct = new GUIStyle(_stBtn) { fontStyle = FontStyle.Bold, normal = { background = _texBtnAct, textColor = Color.white } };
            _stBtnDanger = new GUIStyle(_stBtn) { fontStyle = FontStyle.Bold, normal = { background = _texBtnDanger, textColor = Color.white } };
            _stRow = new GUIStyle(_stBtn) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 6, 4, 4) };
            _stPill = new GUIStyle(_stBtn) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { background = _texPill, textColor = Color.white } };
            _stBadge = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(0.96f, 0.86f, 0.70f) } };
            _stField = new GUIStyle(GUI.skin.textField) { fontSize = 12, normal = { background = _texField, textColor = Color.white }, focused = { background = _texField, textColor = Color.white }, padding = new RectOffset(6, 6, 4, 4) };

            if (_crispFont == null)
            {
                try { _crispFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI" }, 18); }
                catch { _crispFont = null; }
            }
            if (_crispFont != null)
            {
                foreach (var st in new[] { _stWin, _stCard, _stTitle, _stSec, _stLbl, _stSub, _stBtn, _stBtnAct, _stBtnDanger, _stRow, _stPill, _stBadge, _stField })
                    if (st != null) st.font = _crispFont;
                _stSub.fontSize = 12;
            }
        }

        private void OnGUI()
        {
            EnsureUi();
            if (ShowCornerBtn.Value && !_showPanel)
            {
                _pillRect = GUI.Window(PillId, _pillRect, DrawPill, "", GUIStyle.none);
                IMGUIUtils.EatInputInRect(_pillRect);
            }
            if (_showPanel)
            {
                _winRect.height = Mathf.Min(700f, Screen.height - 12f);
                _winRect.y = Mathf.Clamp(_winRect.y, 0f, Screen.height - _winRect.height);
                _winRect.x = Mathf.Clamp(_winRect.x, 0f, Mathf.Max(0f, Screen.width - _winRect.width));
                _winRect = GUI.Window(WinId, _winRect, DrawWindow, "", _stWin);
                IMGUIUtils.EatInputInRect(_winRect);
            }
        }

        private void DrawPill(int id)
        {
            if (GUI.Button(new Rect(0, 0, _pillRect.width, _pillRect.height), "★ 阳具衣橱", _stPill))
            {
                BuildWardrobeCatalogIfNeeded();
                RefreshSceneState();
                _showPanel = true;
            }
            GUI.DragWindow(new Rect(0, 0, _pillRect.width, 8));
        }

        private void DrawWindow(int id)
        {
            if (!_catalogBuilt) BuildWardrobeCatalogIfNeeded();
            if (_charas.Count == 0) RefreshSceneState();
            OCIChar curChara = (_charas.Count > 0 && _selCharaIdx < _charas.Count) ? _charas[_selCharaIdx] : null;
            GUILayout.BeginHorizontal();
            GUILayout.Label("道具衣橱 v1.5", _stTitle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("收起", _stBtn, GUILayout.Width(56f), GUILayout.Height(26f))) _showPanel = false;
            GUILayout.EndHorizontal();
            if (curChara == null)
            {
                GUILayout.Label("请先在 Studio 添加角色。", _stLbl);
                GUI.DragWindow(new Rect(0, 0, _winRect.width, 30f));
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("佩戴者", _stSec, GUILayout.Width(64f));
            if (GUILayout.Button("上一位", _stBtn, GUILayout.Width(64f))) SelectChara(-1);
            string name = (curChara.charInfo.fileParam?.fullname ?? curChara.treeNodeObject.textName).Trim();
            GUILayout.Label(new GUIContent($" {name}  {_selCharaIdx + 1}/{_charas.Count}", GetSkinSwatch(curChara.charInfo)), _stLbl);
            if (GUILayout.Button("下一位", _stBtn, GUILayout.Width(64f))) SelectChara(1);
            GUILayout.EndHorizontal();
            curChara = _charas[_selCharaIdx];
            GUILayout.BeginHorizontal();
            string[] tabs = { "穿戴", "手动微调", "预设" };
            for (int i = 0; i < tabs.Length; i++)
                if (GUILayout.Button(tabs[i], _tab == i ? _stBtnAct : _stBtn, GUILayout.Height(28f)))
                {
                    _tab = i;
                    _scroll = Vector2.zero;
                }
            GUILayout.EndHorizontal();
            _scroll = GUILayout.BeginScrollView(_scroll);
            if (_tab == 0) DrawTabWardrobe(curChara);
            else if (_tab == 1) DrawTabTuning(curChara);
            else DrawTabPresets(curChara);
            GUILayout.EndScrollView();

            if (Time.unscaledTime < _toastUntil && !string.IsNullOrEmpty(_toast))
                GUILayout.Label(_toast, _stBadge);
            GUI.DragWindow(new Rect(0, 0, _winRect.width, 30f));
        }

        private void SelectChara(int step)
        {
            _selCharaIdx = (_selCharaIdx + step + _charas.Count) % _charas.Count;
            _activeItem = null;
            _attachedPage = 0;
            _scroll = Vector2.zero;
            RefreshSceneState();
        }

        private void DrawTabWardrobe(OCIChar curChara)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("替换所选款", ReplaceMode.Value ? _stBtnAct : _stBtn, GUILayout.Height(26f))) ReplaceMode.Value = true;
            if (GUILayout.Button("叠加穿戴", !ReplaceMode.Value ? _stBtnAct : _stBtn, GUILayout.Height(26f))) ReplaceMode.Value = false;
            if (GUILayout.Button(_showOptions ? "收起选项" : "穿戴选项", _stBtn, GUILayout.Height(26f))) _showOptions = !_showOptions;
            GUILayout.EndHorizontal();
            if (_showOptions)
            {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(InheritTransformOnReplace.Value ? "● 换新款继承位置与尺寸" : "○ 换新款重置位置尺寸", InheritTransformOnReplace.Value ? _stBtnAct : _stBtn, GUILayout.Height(22f)))
                InheritTransformOnReplace.Value = !InheritTransformOnReplace.Value;
            if (GUILayout.Button(AutoMatchSkinColor.Value ? "● 自动匹配角色肤色" : "○ 保持道具原色", AutoMatchSkinColor.Value ? _stBtnAct : _stBtn, GUILayout.Height(22f)))
                AutoMatchSkinColor.Value = !AutoMatchSkinColor.Value;
            GUILayout.EndHorizontal();
            }

            // Card 2: Currently Equipped Items on Target Character (WITH REAL UNINSTALL!)
            GUILayout.BeginVertical(_stCard);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"已穿戴　{_equippedOnChara.Count} 件", _stSec);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(_showAllAttached ? "仅看阳具" : "看全部挂件", _stBtn, GUILayout.Width(74f), GUILayout.Height(20f)))
            { _showAllAttached = !_showAllAttached; RefreshSceneState(); }
            GUILayout.EndHorizontal();

            if (_equippedOnChara.Count == 0)
            {
                GUILayout.Label("从下方选款穿戴，再点「去对齐」。", _stSub);
            }
            else
            {
                DrawPages(ref _attachedPage, _equippedOnChara.Count);
                int endIndex = Mathf.Min(_equippedOnChara.Count, (_attachedPage + 1) * PageSize);
                for (int i = _attachedPage * PageSize; i < endIndex; i++)
                {
                    var it = _equippedOnChara[i];
                    if (it == null || it.treeNodeObject == null) continue;
                    bool isAct = _activeItem == it;
                    string nm = it.treeNodeObject.textName ?? $"道具 #{i + 1}";
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button((isAct ? "▶ " : "   ") + nm, isAct ? _stBtnAct : _stRow, GUILayout.Height(25f)))
                    {
                        _activeItem = it;
                        Studio.Studio.Instance?.treeNodeCtrl?.SelectSingle(it.treeNodeObject);
                        Toast("已选中 " + nm);
                    }
                    if (GUILayout.Button("去对齐", _stBtnAct, GUILayout.Width(66f), GUILayout.Height(25f)))
                    {
                        _activeItem = it;
                        SendItemToBpPro(it);
                    }
                    bool vis = it.treeNodeObject.visible;
                    if (GUILayout.Button(vis ? "隐藏" : "显示", vis ? _stBtn : _stBtnAct, GUILayout.Width(50f), GUILayout.Height(25f)))
                        it.treeNodeObject.SetVisible(!vis);
                    if (GUILayout.Button("移除", _stBtnDanger, GUILayout.Width(48f), GUILayout.Height(25f)))
                    {
                        bool removed = DeleteItemReally(it);
                        RefreshSceneState();
                        Toast(removed ? "已移除 " + nm : "移除失败，请检查工作区");
                        GUILayout.EndHorizontal();
                        break;
                    }
                    GUILayout.EndHorizontal();
                }
                DrawPages(ref _attachedPage, _equippedOnChara.Count);
            }
            GUILayout.EndVertical();

            // Card 3: Full Penis Wardrobe Catalog (Categories + Bilingual Names + Crisp Pagination!)
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label(_catalogBuilt ? $"选择款式　{_wardrobeCatalog.Count} 款" : "正在加载物品库…", _stSec);

            // 5 Category Tabs (concise labels so all 5 fit cleanly without clipping!)
            GUILayout.BeginHorizontal();
            string[] catTabs = { "全部", "★收藏", "写实", "假阳具", "触手/特殊" };
            for (int c = 0; c < catTabs.Length; c++)
            {
                if (GUILayout.Button(catTabs[c], _catFilter == c ? _stBtnAct : _stBtn, GUILayout.Height(24f)))
                { _catFilter = c; _pageIdx = 0; }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜中/英文：", _stLbl, GUILayout.Width(68f));
            string nextFilter = GUILayout.TextField(_wardrobeFilter, 32, _stField, GUILayout.Height(23f));
            if (nextFilter != _wardrobeFilter) { _wardrobeFilter = nextFilter; _pageIdx = 0; }
            if (!string.IsNullOrEmpty(_wardrobeFilter) && GUILayout.Button("清", _stBtn, GUILayout.Width(28f), GUILayout.Height(23f)))
            { _wardrobeFilter = ""; _pageIdx = 0; }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            var filtered = _wardrobeCatalog.Where(e =>
            {
                if (_catFilter == 1 && !_favKeys.Contains(e.Key)) return false;
                if (_catFilter == 2 && e.Kind != 1) return false;
                if (_catFilter == 3 && e.Kind != 2) return false;
                if (_catFilter == 4 && e.Kind != 3) return false;
                if (!string.IsNullOrWhiteSpace(_wardrobeFilter))
                {
                    string q = _wardrobeFilter.Trim();
                    if (e.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                        (e.ZhLabel == null || e.ZhLabel.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0))
                        return false;
                }
                return true;
            }).OrderByDescending(e => _favKeys.Contains(e.Key)).ToList();

            int totalPages = Mathf.Max(1, (filtered.Count + PageSize - 1) / PageSize);
            if (_pageIdx >= totalPages) _pageIdx = totalPages - 1;
            if (_pageIdx < 0) _pageIdx = 0;

            if (filtered.Count == 0)
            {
                GUILayout.Label("当前分类/筛选下暂无款式。可切回「全部」或清空搜索框。", _stSub);
            }
            else
            {
                // Top Pagination Bar (immediately visible without scrolling!)
                DrawPaginationBar(totalPages, filtered.Count);
                GUILayout.Space(3f);

                int start = _pageIdx * PageSize;
                int end = Mathf.Min(filtered.Count, start + PageSize);
                for (int i = start; i < end; i++)
                {
                    var e = filtered[i];
                    bool isFav = _favKeys.Contains(e.Key);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button(isFav ? "★" : "☆", isFav ? _stBtnAct : _stBtn, GUILayout.Width(26f), GUILayout.Height(25f)))
                    {
                        if (isFav) _favKeys.Remove(e.Key); else _favKeys.Add(e.Key);
                        SaveFavKeys();
                    }
                    if (GUILayout.Button(e.ZhLabel, _stRow, GUILayout.Height(25f)))
                        EquipOrReplace(curChara, e.Group, e.Category, e.No, e.Name);
                    GUILayout.EndHorizontal();
                }

                GUILayout.Space(4f);
                DrawPaginationBar(totalPages, filtered.Count);
            }
            GUILayout.EndVertical();

            // Optional Full 44k Catalog Search (for oddly named custom mods)
            if (GUILayout.Button(_showFullSearch ? "收起全库搜索" : "搜索 Studio 全部物品", _stBtn, GUILayout.Height(24f)))
                _showFullSearch = !_showFullSearch;

            if (_showFullSearch)
            {
                GUILayout.BeginVertical(_stCard);
                GUILayout.BeginHorizontal();
                _fullSearchQuery = GUILayout.TextField(_fullSearchQuery, 32, _stField, GUILayout.Height(24f));
                if (GUILayout.Button("搜索全库", _stBtnAct, GUILayout.Width(72f), GUILayout.Height(24f)))
                {
                    _fullSearchHits.Clear();
                    _searchPage = 0;
                    string q = (_fullSearchQuery ?? "").Trim();
                    if (!string.IsNullOrEmpty(q) && Studio.Info.Instance?.dicItemLoadInfo != null)
                    {
                        foreach (var g in Studio.Info.Instance.dicItemLoadInfo)
                            foreach (var c in g.Value)
                                foreach (var n in c.Value)
                                {
                                    if (n.Value?.name != null && n.Value.name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        _fullSearchHits.Add(new CatalogItemEntry
                                        {
                                            Group = g.Key, Category = c.Key, No = n.Key, Name = n.Value.name,
                                            ZhLabel = BuildFriendlyZhLabel(n.Value.name)
                                        });
                                    }
                                }
                    }
                }
                GUILayout.EndHorizontal();
                DrawPages(ref _searchPage, _fullSearchHits.Count);
                foreach (var h in _fullSearchHits.Skip(_searchPage * PageSize).Take(PageSize))
                {
                    if (GUILayout.Button($"＋ {h.ZhLabel}  [{h.Key}]", _stRow, GUILayout.Height(23f)))
                        EquipOrReplace(curChara, h.Group, h.Category, h.No, h.Name);
                }
                DrawPages(ref _searchPage, _fullSearchHits.Count);
                GUILayout.EndVertical();
            }
        }
        private void DrawPages(ref int page, int count)
        {
            int pages = Mathf.Max(1, (count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            if (pages == 1) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("上一页", _stBtn)) page = Mathf.Max(0, page - 1);
            GUILayout.Label($"{page + 1} / {pages}", _stLbl);
            if (GUILayout.Button("下一页", _stBtn)) page = Mathf.Min(pages - 1, page + 1);
            GUILayout.EndHorizontal();
        }

        private void DrawPaginationBar(int totalPages, int totalItems)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("首页", _stBtn, GUILayout.Width(42f), GUILayout.Height(23f))) _pageIdx = 0;
            if (GUILayout.Button("◀ 上一页", _stBtn, GUILayout.Width(70f), GUILayout.Height(23f))) _pageIdx = Mathf.Max(0, _pageIdx - 1);
            GUILayout.FlexibleSpace();
            GUILayout.Label($"第 {_pageIdx + 1} / {totalPages} 页（共 {totalItems} 款）", _stLbl);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("下一页 ▶", _stBtn, GUILayout.Width(70f), GUILayout.Height(23f))) _pageIdx = Mathf.Min(totalPages - 1, _pageIdx + 1);
            if (GUILayout.Button("尾页", _stBtn, GUILayout.Width(42f), GUILayout.Height(23f))) _pageIdx = totalPages - 1;
            GUILayout.EndHorizontal();
        }

        // ==================== TAB 2: FULL MANUAL TUNING (SIZE + POSE + DB + MATERIAL) ====================
        private void DrawTabTuning(OCIChar curChara)
        {
            if (_activeItem == null || _activeItem.objectItem == null)
            {
                GUILayout.BeginVertical(_stCard);
                GUILayout.Label("当前未选中任何已装备的阳具。请先在「穿戴」给角色装备并点选一根。", _stSub);
                GUILayout.EndVertical();
                return;
            }

            string actName = _activeItem.treeNodeObject?.textName ?? _activeItem.objectItem.name;
            GUILayout.BeginVertical(_stCard);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"正在精调：{actName}", _stSec);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("去对齐", _stBtnAct, GUILayout.Width(72f), GUILayout.Height(22f)))
                SendItemToBpPro(_activeItem);
            if (curChara != null && GUILayout.Button("匹配肤色", _stBtn, GUILayout.Width(64f), GUILayout.Height(22f)))
                Toast(ApplyCharaSkinTone(_activeItem, curChara));
            GUILayout.EndHorizontal();
            // 1. 3-Axis Independent Sizing
            GetScales(_activeItem, out float girth, out float length, out float balls);
            float nG = DrawStepSlider("茎干粗细 ×", girth, 0.2f, 4.0f, 0.05f, 1.0f, "x");
            float nL = DrawStepSlider("茎干长度 ×", length, 0.2f, 4.0f, 0.05f, 1.0f, "x");
            float nB = DrawStepSlider("睾丸大小 ×", balls, 0.2f, 4.0f, 0.05f, 1.0f, "x");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("长度对齐粗细", _stBtn, GUILayout.Height(22f))) nL = nG;
            if (GUILayout.Button("三轴复位 1.00", _stBtn, GUILayout.Height(22f))) { nG = 1f; nL = 1f; nB = 1f; }
            GUILayout.EndHorizontal();
            if (Mathf.Abs(nG - girth) > 0.004f || Mathf.Abs(nL - length) > 0.004f || Mathf.Abs(nB - balls) > 0.004f)
                SetScales(_activeItem, nG, nL, nB);
            GUILayout.EndVertical();

            // 2. Position & Rotation Fine Tuning
            if (_activeItem.guideObject != null)
            {
                GUILayout.BeginVertical(_stCard);
                GUILayout.Label("贴合位置 & 朝向角度微调（实时同步 Studio 坐标轴）", _stSec);
                var pos = _activeItem.guideObject.changeAmount.pos;
                var rot = _activeItem.guideObject.changeAmount.rot;
                float px = DrawStepSlider("左右偏移 X", pos.x, -0.25f, 0.25f, 0.005f, 0f, "m");
                float py = DrawStepSlider("上下偏移 Y", pos.y, -0.25f, 0.25f, 0.005f, 0f, "m");
                float pz = DrawStepSlider("前后偏移 Z", pos.z, -0.25f, 0.25f, 0.005f, 0f, "m");
                float rx = DrawStepSlider("俯仰角 RotX", NormalizeAngle(rot.x), -180f, 180f, 5f, 0f, "°");
                float ry = DrawStepSlider("偏航角 RotY", NormalizeAngle(rot.y), -180f, 180f, 5f, 0f, "°");
                float rz = DrawStepSlider("翻滚角 RotZ", NormalizeAngle(rot.z), -180f, 180f, 5f, 0f, "°");
                if (Mathf.Abs(px - pos.x) > 0.0005f || Mathf.Abs(py - pos.y) > 0.0005f || Mathf.Abs(pz - pos.z) > 0.0005f)
                    _activeItem.guideObject.changeAmount.pos = new Vector3(px, py, pz);
                if (Mathf.Abs(rx - NormalizeAngle(rot.x)) > 0.1f || Mathf.Abs(ry - NormalizeAngle(rot.y)) > 0.1f || Mathf.Abs(rz - NormalizeAngle(rot.z)) > 0.1f)
                    _activeItem.guideObject.changeAmount.rot = new Vector3(rx, ry, rz);
                GUILayout.EndVertical();
            }

            if (GUILayout.Button(_showDynamics ? "收起物理" : "动态骨 · 弹性与阻尼", _stBtn, GUILayout.Height(28f))) _showDynamics = !_showDynamics;
            if (_showDynamics)
            {
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("动态骨设置", _stSec);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("软弹防泥鳅", DefaultDbMode.Value == 1 ? _stBtnAct : _stBtn, GUILayout.Height(24f))) { DefaultDbMode.Value = 1; Toast(ApplyDbPolicy(_activeItem, 1)); }
            if (GUILayout.Button("完全冻结", DefaultDbMode.Value == 0 ? _stBtnAct : _stBtn, GUILayout.Height(24f))) { DefaultDbMode.Value = 0; Toast(ApplyDbPolicy(_activeItem, 0)); }
            if (GUILayout.Button("自定义4参", DefaultDbMode.Value == 2 ? _stBtnAct : _stBtn, GUILayout.Height(24f))) { DefaultDbMode.Value = 2; Toast(ApplyDbPolicy(_activeItem, 2)); }
            if (GUILayout.Button("保持原样", DefaultDbMode.Value == 3 ? _stBtnAct : _stBtn, GUILayout.Height(24f))) { DefaultDbMode.Value = 3; Toast(ApplyDbPolicy(_activeItem, 3)); }
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(ProtectScrotum.Value ? "● 保护阴囊/睾丸" : "○ 不保护睾丸", ProtectScrotum.Value ? _stBtnAct : _stBtn, GUILayout.Height(22f)))
                ProtectScrotum.Value = !ProtectScrotum.Value;
            if (GUILayout.Button(ClearDbCurves.Value ? "● 清除分布曲线" : "○ 保留分布曲线", ClearDbCurves.Value ? _stBtnAct : _stBtn, GUILayout.Height(22f)))
                ClearDbCurves.Value = !ClearDbCurves.Value;
            if (GUILayout.Button("只留链首 DB", _stBtn, GUILayout.Height(22f)))
                Toast(KeepHeadDbOnly(_activeItem));
            GUILayout.EndHorizontal();

            if (DefaultDbMode.Value == 2)
            {
                GUILayout.Space(3f);
                CustomElast.Value = DrawStepSlider("弹性 (越大越软)", CustomElast.Value, 0.01f, 0.9f, 0.02f, 0.10f, "");
                CustomDamp.Value = DrawStepSlider("阻尼 (越大越稳)", CustomDamp.Value, 0.05f, 1.0f, 0.02f, 0.95f, "");
                CustomStiff.Value = DrawStepSlider("刚度 (越大越挺)", CustomStiff.Value, 0.05f, 1.0f, 0.05f, 0.60f, "");
                CustomInert.Value = DrawStepSlider("惯性 (越大越滞)", CustomInert.Value, 0.0f, 1.0f, 0.05f, 0.30f, "");
                if (GUILayout.Button("立即应用上述自定义 4 项参数", _stBtnAct, GUILayout.Height(24f)))
                    Toast(ApplyDbPolicy(_activeItem, 2));
            }
            GUILayout.EndVertical();
            }
            if (GUILayout.Button(_showMaterials ? "收起材质" : "材质预设", _stBtn, GUILayout.Height(28f))) _showMaterials = !_showMaterials;
            if (!_showMaterials) return;
            GUILayout.BeginVertical(_stCard);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_matForceRemap ? "● 强制跨模型映射" : "○ 安全匹配材质名(不白模)", _matForceRemap ? _stBtnAct : _stBtn, GUILayout.Height(22f)))
                _matForceRemap = !_matForceRemap;
            if (GUILayout.Button(_matApplyColor ? "● 连带覆写颜色" : "○ 保留游戏原肤色槽", _matApplyColor ? _stBtnAct : _stBtn, GUILayout.Height(22f)))
                _matApplyColor = !_matApplyColor;
            GUILayout.EndHorizontal();

            var files = ListMaterialPresetFiles();
            if (files.Count == 0)
                GUILayout.Label("未找到 KoiPenisKit/*.json 预设文件。", _stSub);
            else
            {
                GUILayout.Space(3f);
                GUILayout.BeginHorizontal();
                foreach (var f in files)
                {
                    if (GUILayout.Button("✦ " + Path.GetFileNameWithoutExtension(f), _stBtn, GUILayout.Height(25f)))
                        Toast(ApplyMaterialPresetFile(_activeItem, f));
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        // ==================== TAB 3: PERSONAL OUTFIT PRESETS ====================
        private void DrawTabPresets(OCIChar curChara)
        {
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("保存当前外挂的完整搭配预设（款式 + 三轴尺寸 + 位置角度 + 物理）", _stSec);
            GUILayout.BeginHorizontal();
            _newPresetName = GUILayout.TextField(_newPresetName, 28, _stField, GUILayout.Height(25f));
            if (GUILayout.Button("保存预设", _stBtnAct, GUILayout.Width(76f), GUILayout.Height(25f)))
            {
                if (_activeItem == null) { Toast("请先给角色装备并选中一根阳具再保存"); }
                else
                {
                    var ii = _activeItem.itemInfo;
                    GetScales(_activeItem, out float g, out float l, out float b);
                    var pos = _activeItem.guideObject != null ? _activeItem.guideObject.changeAmount.pos : Vector3.zero;
                    var rot = _activeItem.guideObject != null ? _activeItem.guideObject.changeAmount.rot : Vector3.zero;
                    var p = new WardrobePreset
                    {
                        Name = string.IsNullOrWhiteSpace(_newPresetName) ? "自定义搭配" : _newPresetName.Trim(),
                        ItemName = _activeItem.treeNodeObject?.textName ?? "Item",
                        Group = ii.group, Category = ii.category, No = ii.no,
                        Girth = g, Length = l, Balls = b,
                        PosX = pos.x, PosY = pos.y, PosZ = pos.z,
                        RotX = NormalizeAngle(rot.x), RotY = NormalizeAngle(rot.y), RotZ = NormalizeAngle(rot.z),
                        DbMode = DefaultDbMode.Value,
                        DbElast = CustomElast.Value, DbDamp = CustomDamp.Value, DbStiff = CustomStiff.Value, DbInert = CustomInert.Value
                    };
                    _presets.RemoveAll(x => x.Name == p.Name);
                    _presets.Insert(0, p);
                    SavePresets();
                    Toast($"已保存整套预设：{p.Name}（{p.ItemName}）");
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"保存路径：BepInEx/config/PenisWardrobePro_Presets.txt（当前已存 {_presets.Count} 套）", _stSub);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("已保存的个人预设（点一下直接套用到当前选中角色）", _stSec);
            if (_presets.Count == 0)
            {
                GUILayout.Label("还没有保存预设。调好满意的款式、大小和角度后，在上方输入名字点「保存预设」即可随时复用！", _stSub);
            }
            else
            {
                for (int i = 0; i < _presets.Count; i++)
                {
                    var p = _presets[i];
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button($"★ {p.Name}  [{p.ItemName} · {p.Girth:F2}/{p.Length:F2}/{p.Balls:F2}]", _stRow, GUILayout.Height(26f)))
                        EquipOrReplace(curChara, p.Group, p.Category, p.No, p.ItemName, p);
                    if (GUILayout.Button("删", _stBtnDanger, GUILayout.Width(30f), GUILayout.Height(26f)))
                    {
                        _presets.RemoveAt(i);
                        SavePresets();
                        Toast("已删除预设：" + p.Name);
                        GUILayout.EndHorizontal();
                        break;
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndVertical();
        }

        private float DrawStepSlider(string label, float val, float min, float max, float step, float defVal, string unit)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _stLbl, GUILayout.Width(104f));
            if (GUILayout.Button("－", _stBtn, GUILayout.Width(24f), GUILayout.Height(20f))) val = Mathf.Max(min, val - step);
            val = GUILayout.HorizontalSlider(val, min, max);
            if (GUILayout.Button("＋", _stBtn, GUILayout.Width(24f), GUILayout.Height(20f))) val = Mathf.Min(max, val + step);
            string fmt = unit == "°" ? $"{val:F0}°" : (unit == "m" ? $"{val * 100f:F1}cm" : $"{val:F2}{unit}");
            GUILayout.Label(fmt, _stLbl, GUILayout.Width(50f));
            if (GUILayout.Button("↺", _stBtn, GUILayout.Width(22f), GUILayout.Height(20f))) val = defVal;
            GUILayout.EndHorizontal();
            return val;
        }

        private static float NormalizeAngle(float a)
        {
            a %= 360f;
            if (a > 180f) a -= 360f;
            if (a < -180f) a += 360f;
            return a;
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
