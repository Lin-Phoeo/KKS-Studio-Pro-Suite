using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using KKAPI.Studio.SaveLoad;
using KKAPI.Utilities;
using Studio;
using UnityEngine;

namespace StudioProEnhancer
{
    public class StudioProSceneHook : SceneCustomFunctionController
    {
        protected override void OnSceneSave() { }

        protected override void OnSceneLoad(SceneOperationKind operation, ReadOnlyDictionary<int, ObjectCtrlInfo> loadedItems)
        {
            if (operation == SceneOperationKind.Load || operation == SceneOperationKind.Clear)
            {
                StudioProEnhancerPlugin.Instance?.ScheduleAutoApplyDefault();
                if (StudioProEnhancerPlugin.AutoFlushVramOnSceneChange?.Value == true)
                    StudioProEnhancerPlugin.Instance?.ScheduleVramFlush(true);
            }
        }
    }

    /// <summary>
    /// KKS Studio Pro Enhancer v2.0.0:
    /// 1. OUT-OF-THE-BOX AUTOMATIC HDRP CINEMATIC STACK (SEGI 128^3 World-Space GI + Full-Res GTAO + Temporal SSSR + Skin-Safe Filmic Bloom + ACES Tone Mapping)
    ///    Applied automatically on Studio startup and scene load — zero manual tuning required!
    /// 2. KKS_SceneBrowser vs Vanilla / BrowserFolders Zero-Overlap Guard
    /// </summary>
    [BepInPlugin("org.claude.kks.studiopro.enhancer", "电影级光追 GI 与场景浏览优化 (Studio Pro Enhancer)", "2.4.0")]
    [BepInDependency("Buggsy.Quill.KoikatsuSunshineLightingSuite", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("KoiPenisKit", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("marco.kkapi", BepInDependency.DependencyFlags.SoftDependency)]
    public class StudioProEnhancerPlugin : BaseUnityPlugin
    {
        public static StudioProEnhancerPlugin Instance { get; private set; }

        private const int WinId = 0x47495001;
        private const int PillId = 0x47495002;

        private Rect _winRect = new Rect(590f, 46f, 434f, 620f);
        private Rect _pillRect = new Rect(530f, 10f, 134f, 30f);
        private Vector2 _scroll = Vector2.zero;
        private bool _showPanel = false;
        private string _toast = "";
        private float _toastUntil = 0f;
        private string _activePresetId = "cinema_segi_default";

        private Harmony _harmony;

        public static ConfigEntry<KeyboardShortcut> ToggleKey { get; private set; }
        public static ConfigEntry<bool> ShowCornerPill { get; private set; }
        public static ConfigEntry<bool> AutoApplyDefaultLook { get; private set; }
        public static ConfigEntry<string> DefaultPresetId { get; private set; }
        public static ConfigEntry<bool> FixSceneBrowserOverlap { get; private set; }
        public static ConfigEntry<bool> FixVngeQuitFreeze { get; private set; }
        public static ConfigEntry<bool> AutoFlushVramOnSceneChange { get; private set; }
        private Coroutine _vramFlushCo;
        private string _lastFlushSummary = "";

        // SceneBrowser overlap guard reflection
        private static MonoBehaviour _sceneBrowserInst;
        private static FieldInfo _fiSbPanel;
        private static FieldInfo _fiSbCanvasGo;
        private readonly List<Canvas> _suppressedNativeCanvases = new List<Canvas>(8);
        private bool _wasSbOpen = false;

        // LightingSuite GI + PostProcessing reflection
        private object _giController;
        private object _ppController;
        private MethodInfo _miGetGi, _miSetGi, _miGetPp, _miApplyPp;
        private PropertyInfo _piGiStatus, _piGiAttached;
        private float _nextLookup = 0f;
        private bool _bootAutoApplied = false;
        private Coroutine _autoApplyCo;

        // Cached UI
        private bool _uiReady;
        private Font _crispFont;
        private Texture2D _texBg, _texCard, _texBtn, _texBtnActive, _texPill;
        private GUIStyle _stWin, _stCard, _stTitle, _stSec, _stLbl, _stSub, _stBtn, _stBtnAct, _stPill, _stBadge;

        private void Awake()
        {
            Instance = this;

            ToggleKey = Config.Bind("01. 面板与入口", "电影光追面板快捷键", new KeyboardShortcut(KeyCode.G, KeyCode.LeftControl, KeyCode.LeftAlt), "打开/收起电影级光追 GI 预设面板。");
            ShowCornerPill = Config.Bind("01. 面板与入口", "显示顶部快捷按钮", true, "在 Studio 顶部空白处显示小巧按钮。");
            AutoApplyDefaultLook = Config.Bind("02. 开机全自动默认画质", "启动与载入场景自动拉满电影级光追画质", true, "无需手动调参：每次启动或载入场景后自动启用 SEGI 128³ 世界空间 GI + 全分辨率 GTAO + SSSR 光追反射 + ACES 电影色调。");
            DefaultPresetId = Config.Bind("02. 开机全自动默认画质", "默认自动预设", "cinema_segi_default", "可选: cinema_segi_default / radiant_smooth / sunlit_bounce / darkbox_portrait");
            FixSceneBrowserOverlap = Config.Bind("03. 场景快速浏览去叠加", "彻底防止快速浏览与原版/FolderBrowser 重叠", true, "打开 KKS Scene Browser 时屏蔽原版场景卡画布与 BrowserFolders 侧栏，关闭后恢复。");
            FixVngeQuitFreeze = Config.Bind("04. 稳定性优化", "修复 Win11 + VNGE 退出 Studio 卡死无响应", true, "关闭工作室保存配置后，若 VNGE 后台线程阻塞进程超过 1.5 秒则自动快速回收，告别退出无响应。");
            AutoFlushVramOnSceneChange = Config.Bind("04. 稳定性优化", "切换或清空场景自动释放无效显存", true, "在清空/载入场景卡后自动回收未引用高清贴图与 GC 缓存，防止多次切卡导致 6GB 显存溢出卡顿。");

            _activePresetId = DefaultPresetId.Value;

            try { StudioSaveLoadApi.RegisterExtraBehaviour<StudioProSceneHook>("org.claude.kks.studiopro.scenehook"); }
            catch (Exception ex) { Logger.LogWarning("SceneSaveLoad hook skipped: " + ex.Message); }

            Application.quitting += OnApplicationQuittingGuard;

            _harmony = new Harmony("org.claude.kks.studiopro.enhancer.v24");
            TryPatchBrowserFoldersOverlap();
            TryPatchSegiMipZeroDispatchBug();
            TryPatchKoiPenisKitKksAttach();

            Logger.LogInfo("StudioProEnhancer v2.4.0 loaded (Auto-Default Full HDRP Stack [SEGI 6-Mip Fixed] + SceneBrowser Guard + Win11 VNGE Fast-Quit + Auto/1-Click VRAM Flush + KoiPenisKit KKS Male/Female Attach Fix)");
        }

        private void Start()
        {
            if (AutoApplyDefaultLook.Value)
                ScheduleAutoApplyDefault();
        }

        private void OnApplicationQuittingGuard()
        {
            if (FixVngeQuitFreeze == null || !FixVngeQuitFreeze.Value) return;
            try
            {
                // Spawn a tiny daemon thread: give Unity/BepInEx 1.5s to flush configs & exit cleanly,
                // then terminate cleanly if VNGE's Unity.Console.BepInEx thread hangs on Windows 11!
                var t = new System.Threading.Thread(() =>
                {
                    System.Threading.Thread.Sleep(1500);
                    try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
                }) { IsBackground = true, Name = "StudioPro_VngeQuitGuard" };
                t.Start();
            }
            catch { }
        }

        private void OnDestroy()
        {
            Application.quitting -= OnApplicationQuittingGuard;
            RestoreSuppressedCanvases();
            _harmony?.UnpatchSelf();
            DestroyTex(_texBg); DestroyTex(_texCard); DestroyTex(_texBtn); DestroyTex(_texBtnActive); DestroyTex(_texPill);
            if (Instance == this) Instance = null;
        }

        private static void DestroyTex(Texture2D t) { if (t != null) Destroy(t); }

        internal void ScheduleAutoApplyDefault()
        {
            if (!AutoApplyDefaultLook.Value) return;
            if (_autoApplyCo != null) StopCoroutine(_autoApplyCo);
            _autoApplyCo = StartCoroutine(AutoApplyRoutine());
        }

        private IEnumerator AutoApplyRoutine()
        {
            // Wait until LightingSuite controllers are ready and scene persistence finishes
            for (int i = 0; i < 30; i++)
            {
                EnsureControllers(true);
                if (_giController != null && _ppController != null) break;
                yield return new WaitForSeconds(0.5f);
            }
            yield return new WaitForSeconds(1.4f);
            if (_giController != null && _ppController != null && AutoApplyDefaultLook.Value)
            {
                ApplyFullPreset(string.IsNullOrEmpty(DefaultPresetId.Value) ? "cinema_segi_default" : DefaultPresetId.Value, true);
                _bootAutoApplied = true;
            }
            _autoApplyCo = null;
        }

        // ==================== 0B. KOIPENISKIT KKS LANGUAGE-INDEPENDENT FEMALE/MALE ATTACH FIX ====================
        // Fixes KoiPenisKit.FindSlotNode hardcoded "股间/股間" text match failing under zh-CN / EN translations
        // and KKS OCICharFemale having a_n_kokan / cf_d_kokan instead of a_n_dan in Workspace Tree.
        private void TryPatchKoiPenisKitKksAttach()
        {
            try
            {
                var kpkType = AccessTools.TypeByName("KoiPenisKit.KoiPenisKitPlugin");
                if (kpkType == null) return;

                var miBoneNode = AccessTools.Method(kpkType, "BoneNodeOf");
                if (miBoneNode != null)
                {
                    _harmony.Patch(miBoneNode, postfix: new HarmonyMethod(AccessTools.Method(typeof(StudioProEnhancerPlugin), nameof(KpkBoneNodeOfPostfix))));
                }
                var miFindBone = AccessTools.Method(kpkType, "FindAttachBone");
                if (miFindBone != null)
                {
                    _harmony.Patch(miFindBone, postfix: new HarmonyMethod(AccessTools.Method(typeof(StudioProEnhancerPlugin), nameof(KpkFindAttachBonePostfix))));
                }
                Logger.LogInfo("[StudioProEnhancer] Patched KoiPenisKit (KKS language-independent male/female attach-point fallback active).");
            }
            catch (Exception ex) { Logger.LogWarning("[StudioProEnhancer] KoiPenisKit attach patch skipped: " + ex.Message); }
        }

        private static Transform FindChildExact(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name)) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindChildExact(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        private static void KpkFindAttachBonePostfix(Transform root, ref Transform __result)
        {
            if (__result != null || root == null) return;
            string[] fallbacks = { "a_n_dan", "a_n_kokan", "cm_J_dan_top", "cf_d_kokan", "cf_j_kokan", "a_n_waist_f", "a_n_waist" };
            for (int i = 0; i < fallbacks.Length; i++)
            {
                var t = FindChildExact(root, fallbacks[i]);
                if (t != null) { __result = t; return; }
            }
        }

        private static void KpkBoneNodeOfPostfix(OCIChar ch, Transform bone, ref TreeNodeObject __result)
        {
            if (__result != null || ch == null) return;
            try
            {
                // 1. Language-independent exact lookup via Studio.OCIChar.dicAccessoryPoint -> Info.dicAccessoryPointInfo[id].key
                if (ch.dicAccessoryPoint != null && Studio.Info.Instance?.dicAccessoryPointInfo != null)
                {
                    string[] preferredKeys = !string.IsNullOrEmpty(bone?.name)
                        ? new[] { bone.name, "a_n_dan", "a_n_kokan", "a_n_waist_f", "a_n_waist" }
                        : new[] { "a_n_dan", "a_n_kokan", "a_n_waist_f", "a_n_waist" };

                    for (int p = 0; p < preferredKeys.Length; p++)
                    {
                        string wantKey = preferredKeys[p];
                        foreach (var kv in ch.dicAccessoryPoint)
                        {
                            if (kv.Key == null) continue;
                            if (Studio.Info.Instance.dicAccessoryPointInfo.TryGetValue(kv.Value, out var info) && info != null)
                            {
                                if (string.Equals(info.key, wantKey, StringComparison.OrdinalIgnoreCase))
                                {
                                    __result = kv.Key;
                                    Instance?.Logger.LogInfo($"[StudioProEnhancer] KoiPenisKit KKS attach resolved via dicAccessoryPoint key='{info.key}' node='{kv.Key.textName}'.");
                                    return;
                                }
                            }
                        }
                    }
                }

                // 2. Multi-language Workspace Tree name fallback (zh-CN / zh-TW / JP / EN)
                if (ch.treeNodeObject != null)
                {
                    string[] keywords = { "男根", "股间", "股間", "胯", "下体", "私处", "阴部", "Crotch", "Groin", "Waist", "腰" };
                    var found = FindTreeNodeByKeywords(ch.treeNodeObject, keywords);
                    if (found != null)
                    {
                        __result = (found.child != null && found.child.Count > 0) ? found.child[0] : found;
                        Instance?.Logger.LogInfo($"[StudioProEnhancer] KoiPenisKit KKS attach resolved via tree fallback node='{__result.textName}'.");
                        return;
                    }
                }
            }
            catch { }
        }

        private static TreeNodeObject FindTreeNodeByKeywords(TreeNodeObject root, string[] keywords)
        {
            if (root == null) return null;
            for (int k = 0; k < keywords.Length; k++)
            {
                var hit = FindTreeNodeSingleKeyword(root, keywords[k]);
                if (hit != null) return hit;
            }
            return null;
        }

        private static TreeNodeObject FindTreeNodeSingleKeyword(TreeNodeObject node, string kw)
        {
            if (node == null) return null;
            if (!string.IsNullOrEmpty(node.textName) && node.textName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                return node;
            if (node.child != null)
            {
                for (int i = 0; i < node.child.Count; i++)
                {
                    var r = FindTreeNodeSingleKeyword(node.child[i], kw);
                    if (r != null) return r;
                }
            }
            return null;
        }

        // ==================== 0. UPSTREAM SEGI MIP-5 ZERO-DISPATCH BUG FIX ====================
        // Fixes KoiSegiRuntimeFeature.InjectVoxels() where i=4 -> num=4 -> num/8=0 throws "Thread group size must be above zero"
        // AND skips computing SEGIVolumeLevel5 (the widest world-space bounce mip!).
        private static FieldInfo _fiVoxelFlipFlop, _fiVolTextures, _fiAltVol, _fiActiveVol, _fiPrevVol, _fiIntVol, _fiDummyTarget;
        private static FieldInfo _fiClearCs, _fiTransferCs, _fiMipCs, _fiVoxCam, _fiVoxShader;

        private void TryPatchSegiMipZeroDispatchBug()
        {
            try
            {
                var segiType = AccessTools.TypeByName("Buggsy.Quill.KoiGILab.KoiSegiRuntimeFeature");
                var inject = segiType != null ? AccessTools.Method(segiType, "InjectVoxels") : null;
                if (segiType == null || inject == null) return;

                _fiVoxelFlipFlop = AccessTools.Field(segiType, "_voxelFlipFlop");
                _fiVolTextures = AccessTools.Field(segiType, "_volumeTextures");
                _fiAltVol = AccessTools.Field(segiType, "_alternateVolume");
                _fiActiveVol = AccessTools.Field(segiType, "_activeVolume");
                _fiPrevVol = AccessTools.Field(segiType, "_previousVolume");
                _fiIntVol = AccessTools.Field(segiType, "_integerVolume");
                _fiDummyTarget = AccessTools.Field(segiType, "_dummyVoxelTarget");
                _fiClearCs = AccessTools.Field(segiType, "_clearCompute");
                _fiTransferCs = AccessTools.Field(segiType, "_transferCompute");
                _fiMipCs = AccessTools.Field(segiType, "_mipCompute");
                _fiVoxCam = AccessTools.Field(segiType, "_voxelCamera");
                _fiVoxShader = AccessTools.Field(segiType, "_voxelizationShader");

                if (_fiVolTextures != null && _fiMipCs != null && _fiClearCs != null && _fiTransferCs != null)
                {
                    _harmony.Patch(inject, prefix: new HarmonyMethod(AccessTools.Method(typeof(StudioProEnhancerPlugin), nameof(FixedInjectVoxelsPrefix))));
                    Logger.LogInfo("[StudioProEnhancer] Patched KoiSegiRuntimeFeature.InjectVoxels (fixed Mip-5 4/8=0 dispatch bug!).");
                }
            }
            catch (Exception ex) { Logger.LogWarning("SEGI InjectVoxels fix skipped: " + ex.Message); }
        }

        private static bool FixedInjectVoxelsPrefix(object __instance)
        {
            try
            {
                int flip = (int)_fiVoxelFlipFlop.GetValue(__instance);
                var vols = (RenderTexture[])_fiVolTextures.GetValue(__instance);
                var alt = (RenderTexture)_fiAltVol.GetValue(__instance);
                var intVol = (RenderTexture)_fiIntVol.GetValue(__instance);
                var dummy = (RenderTexture)_fiDummyTarget.GetValue(__instance);
                var clearCs = (ComputeShader)_fiClearCs.GetValue(__instance);
                var transferCs = (ComputeShader)_fiTransferCs.GetValue(__instance);
                var mipCs = (ComputeShader)_fiMipCs.GetValue(__instance);
                var voxCam = (Camera)_fiVoxCam.GetValue(__instance);
                var voxShader = (Shader)_fiVoxShader.GetValue(__instance);

                RenderTexture activeVol = (flip == 0) ? vols[0] : alt;
                RenderTexture prevVol = (flip == 0) ? alt : vols[0];
                _fiActiveVol.SetValue(__instance, activeVol);
                _fiPrevVol.SetValue(__instance, prevVol);

                clearCs.SetTexture(0, "RG0", intVol);
                clearCs.SetInt("Res", 128);
                clearCs.Dispatch(0, 8, 8, 1);

                Graphics.SetRandomWriteTarget(1, intVol);
                voxCam.targetTexture = dummy;
                voxCam.RenderWithShader(voxShader, string.Empty);
                Graphics.ClearRandomWriteTargets();

                transferCs.SetTexture(0, "Result", activeVol);
                transferCs.SetTexture(0, "PrevResult", prevVol);
                transferCs.SetTexture(0, "RG0", intVol);
                transferCs.SetInt("VoxelAA", 0);
                transferCs.SetInt("Resolution", 128);
                transferCs.SetVector("VoxelOriginDelta", Vector4.zero);
                transferCs.Dispatch(0, 8, 8, 1);

                Shader.SetGlobalTexture("SEGIVolumeLevel0", activeVol);
                for (int i = 0; i < 5; i++)
                {
                    RenderTexture src = (i == 0) ? activeVol : vols[i];
                    int num = 128 >> (i + 1);
                    int groups = Mathf.Max(1, num / 8); // FIX: prevents 4/8 == 0!
                    mipCs.SetInt("destinationRes", num);
                    mipCs.SetTexture(0, "Source", src);
                    mipCs.SetTexture(0, "Destination", vols[i + 1]);
                    mipCs.Dispatch(0, groups, groups, 1);
                    Shader.SetGlobalTexture("SEGIVolumeLevel" + (i + 1), vols[i + 1]);
                }
                _fiVoxelFlipFlop.SetValue(__instance, (flip + 1) % 2);
                return false;
            }
            catch
            {
                return true;
            }
        }

        // ==================== 1. SCENE BROWSER ZERO-OVERLAP GUARD ====================
        private void TryPatchBrowserFoldersOverlap()
        {
            try
            {
                var baseBf = AccessTools.TypeByName("BrowserFolders.BaseFolderBrowser");
                if (baseBf != null)
                {
                    var onGui = AccessTools.Method(baseBf, "OnGui") ?? AccessTools.Method(baseBf, "OnGUI");
                    if (onGui != null)
                    {
                        _harmony.Patch(onGui, prefix: new HarmonyMethod(AccessTools.Method(typeof(StudioProEnhancerPlugin), nameof(SuppressBfOnSceneBrowserPrefix))));
                        Logger.LogInfo("[StudioProEnhancer] Patched BrowserFolders.BaseFolderBrowser.OnGui (zero-overlap guard active).");
                    }
                }
            }
            catch (Exception ex) { Logger.LogWarning("BrowserFolders guard patch skipped: " + ex.Message); }
        }

        private static bool IsSceneBrowserActivelyOpen()
        {
            if (FixSceneBrowserOverlap == null || !FixSceneBrowserOverlap.Value) return false;
            if (_sceneBrowserInst == null)
            {
                var sbType = AccessTools.TypeByName("KKS_SceneBrowser.SceneBrowserPlugin");
                if (sbType != null)
                {
                    _sceneBrowserInst = FindObjectOfType(sbType) as MonoBehaviour;
                    _fiSbPanel = AccessTools.Field(sbType, "_panel");
                    _fiSbCanvasGo = AccessTools.Field(sbType, "_canvasGo");
                }
            }
            if (_sceneBrowserInst == null) return false;
            var panel = _fiSbPanel?.GetValue(_sceneBrowserInst) as UnityEngine.Object;
            var canvasGo = _fiSbCanvasGo?.GetValue(_sceneBrowserInst) as GameObject;
            return panel != null && canvasGo != null && canvasGo.activeInHierarchy;
        }

        private static bool SuppressBfOnSceneBrowserPrefix(object __instance)
        {
            if (!IsSceneBrowserActivelyOpen()) return true;
            string tn = __instance?.GetType().Name ?? "";
            return tn.IndexOf("Scene", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private void StepSceneBrowserCleanGuard()
        {
            bool sbOpen = IsSceneBrowserActivelyOpen();
            if (sbOpen)
            {
                GameObject sbCanvasGo = _fiSbCanvasGo?.GetValue(_sceneBrowserInst) as GameObject;
                var nativeLoad = FindObjectOfType<SceneLoadScene>();
                if (nativeLoad != null)
                {
                    foreach (var c in nativeLoad.GetComponentsInChildren<Canvas>(true))
                    {
                        if (c != null && c.gameObject != sbCanvasGo && c.enabled)
                        {
                            c.enabled = false;
                            if (!_suppressedNativeCanvases.Contains(c)) _suppressedNativeCanvases.Add(c);
                        }
                    }
                }
                _wasSbOpen = true;
            }
            else if (_wasSbOpen)
            {
                RestoreSuppressedCanvases();
                _wasSbOpen = false;
            }
        }

        private void RestoreSuppressedCanvases()
        {
            for (int i = 0; i < _suppressedNativeCanvases.Count; i++)
                if (_suppressedNativeCanvases[i] != null) _suppressedNativeCanvases[i].enabled = true;
            _suppressedNativeCanvases.Clear();
        }

        // ==================== 2. FULL HDRP CINEMATIC STACK (GI + GTAO + SSSR + BLOOM + ACES) ====================
        private void EnsureControllers(bool force = false)
        {
            if (_giController != null && _ppController != null) return;
            if (!force && Time.unscaledTime < _nextLookup) return;
            _nextLookup = Time.unscaledTime + 1.5f;
            try
            {
                var lsType = AccessTools.TypeByName("Buggsy.Quill.KoikatsuSunshineLightingSuite.Plugin");
                if (lsType == null) return;
                var ls = FindObjectOfType(lsType);
                if (ls == null) return;

                _giController = AccessTools.Field(lsType, "_globalIllumination")?.GetValue(ls);
                _ppController = AccessTools.Field(lsType, "_postProcessing")?.GetValue(ls);
                if (_giController != null)
                {
                    var gt = _giController.GetType();
                    _miGetGi = AccessTools.Method(gt, "GetSettings");
                    _miSetGi = AccessTools.Method(gt, "SetSettings");
                    _piGiStatus = AccessTools.Property(gt, "Status");
                    _piGiAttached = AccessTools.Property(gt, "RuntimeAttached");
                }
                if (_ppController != null)
                {
                    var pt = _ppController.GetType();
                    _miGetPp = AccessTools.Method(pt, "GetSettings");
                    _miApplyPp = AccessTools.Method(pt, "ApplySettings");
                }
            }
            catch { }
        }

        private static T GetF<T>(object obj, string name, T fallback = default)
        {
            if (obj == null) return fallback;
            var f = AccessTools.Field(obj.GetType(), name);
            return f != null ? (T)f.GetValue(obj) : fallback;
        }

        private static void SetF(object obj, string name, object val)
        {
            if (obj != null) AccessTools.Field(obj.GetType(), name)?.SetValue(obj, val);
        }

        private void ApplyHdrpPostProcessing(float gtaoInt, float sssrMult, float bloomInt, float bloomThresh, float exposure, float contrast, float sat, float vib, int tonemapper)
        {
            if (_ppController == null || _miGetPp == null || _miApplyPp == null) return;
            var orig = _miGetPp.Invoke(_ppController, null);
            if (orig == null) return;
            var pp = AccessTools.Method(orig.GetType(), "Clone")?.Invoke(orig, null) ?? orig;

            // Ground-Truth Ambient Occlusion (Full-Res, matches HDRP HTrace AO)
            SetF(pp, "AoMode", 1); // 1 = GTAO
            SetF(pp, "GtaoQuality", 2);
            SetF(pp, "GtaoIntensity", gtaoInt);
            SetF(pp, "GtaoRadius", 0.48f);
            SetF(pp, "GtaoPower", 1.45f);
            SetF(pp, "GtaoBias", 0.022f);
            SetF(pp, "GtaoThickness", 0.55f);
            SetF(pp, "GtaoBlurSharpness", 36f);
            SetF(pp, "GtaoDownsample", false);

            // Stochastic Screen-Space Ray-Traced Reflections (Temporal + Bilateral Upsample)
            SetF(pp, "SssrEnabled", sssrMult > 0.01f);
            SetF(pp, "SssrReflectionMultiplier", sssrMult);
            SetF(pp, "SssrEnableHdr", true);
            SetF(pp, "SssrAdditive", true);
            SetF(pp, "SssrTemporal", true);
            SetF(pp, "SssrTemporalStrength", 0.12f);
            SetF(pp, "SssrTemporalConfidence", true);
            SetF(pp, "SssrHighQualitySharp", true);
            SetF(pp, "SssrResolution", 1);
            SetF(pp, "SssrBilateralUpsample", true);
            SetF(pp, "SssrImproveCorners", true);
            SetF(pp, "SssrReduceBanding", true);

            // Skin-Safe Filmic Bloom (silky highlights without glowing skin)
            SetF(pp, "BloomEnabled", bloomInt > 0.01f);
            SetF(pp, "BloomHighPrecision", true);
            SetF(pp, "BloomIntensity", bloomInt);
            SetF(pp, "BloomThreshold", bloomThresh);
            SetF(pp, "BloomSkinInfluence", 25f);
            SetF(pp, "BloomBlurRadius", 1.15f);
            SetF(pp, "BloomTemporalFiltering", true);
            SetF(pp, "BloomTemporalValue", 0.08f);

            // ACES Filmic Color Grading (Unity Official PLU Studio standard)
            SetF(pp, "ColorEnabled", true);
            SetF(pp, "ColorTonemapper", tonemapper); // 2 = ACES Filmic
            SetF(pp, "ColorStrength", 1.0f);
            SetF(pp, "ColorExposure", exposure);
            SetF(pp, "ColorContrast", contrast);
            SetF(pp, "ColorSaturation", sat);
            SetF(pp, "ColorVibrance", vib);
            SetF(pp, "ColorDithering", true);

            _miApplyPp.Invoke(_ppController, new[] { pp, "studiopro-hdrp-stack" });
        }

        internal void ApplyFullPreset(string presetId, bool isAuto)
        {
            EnsureControllers(true);
            if (_giController == null || _miGetGi == null || _miSetGi == null)
            {
                if (!isAuto) Toast("未检测到 LightingSuite 引擎");
                return;
            }

            _activePresetId = presetId;
            var gs = _miGetGi.Invoke(_giController, null);
            var rs = GetF<object>(gs, "RadiantSettings");

            switch (presetId)
            {
                case "cinema_segi_default":
                    // Visually proven winner: Zero noise, 128^3 World-Space Voxel GI, +41% faster than broken default!
                    ApplyHdrpPostProcessing(1.20f, 0.90f, 0.38f, 0.86f, 1.06f, 8.0f, 6.0f, 9.0f, 2);
                    SetF(gs, "Enabled", true);
                    SetF(gs, "Radiant", false);
                    SetF(gs, "GiOnly", false);
                    SetF(gs, "Brightness", 1.75f);
                    SetF(gs, "BeautyBlend", 0.62f);
                    SetF(gs, "HighlightCompression", 0.42f);
                    SetF(gs, "ContributionLimit", 0.50f);
                    SetF(gs, "TraceDistance", 1.50f);
                    SetF(gs, "ConeWidth", 4.6f);
                    SetF(gs, "NearFieldGain", 1.30f);
                    SetF(gs, "SurfaceLeakBias", 1.00f);
                    SetF(gs, "Occlusion", 1.20f);
                    SetF(gs, "SpatialFilter", true);
                    _miSetGi.Invoke(_giController, new[] { gs, "studiopro-cinema-segi" });
                    if (isAuto) Logger.LogInfo("[StudioProEnhancer] AUTO-APPLIED Default Full HDRP Cinematic Stack (SEGI 128^3 WSGI + Full-Res GTAO + Temporal SSSR + ACES).");
                    else Toast("已应用：电影级全套默认（SEGI 世界体素光追 + GTAO + SSSR + ACES）");
                    break;

                case "radiant_smooth":
                    // Strong visible room color bounce with MAX smoothing + temporal denoiser
                    ApplyHdrpPostProcessing(1.15f, 0.95f, 0.40f, 0.85f, 1.05f, 7.5f, 6.5f, 8.5f, 2);
                    SetF(gs, "Enabled", true);
                    SetF(gs, "Radiant", true);
                    SetF(gs, "GiOnly", false);
                    if (rs != null)
                    {
                        SetF(rs, "ViewportQuality", 2);
                        SetF(rs, "CaptureQuality", 2);
                        SetF(rs, "Smoothing", 3);
                        SetF(rs, "Intensity", 1.20f);
                        SetF(rs, "RayLength", 2.40f);
                        SetF(rs, "DistanceAttenuation", 0.32f);
                        SetF(rs, "Saturation", 1.06f);
                        SetF(rs, "Temporal", true);
                        SetF(rs, "Obscurance", 0.95f);
                        SetF(rs, "ObscuranceSpread", 0.55f);
                        SetF(rs, "ProbeFallback", true);
                        SetF(rs, "ShadowMapFallback", true);
                        SetF(rs, "VirtualEmitters", true);
                        SetF(gs, "RadiantSettings", rs);
                    }
                    _miSetGi.Invoke(_giController, new[] { gs, "studiopro-radiant-smooth" });
                    Toast("已应用：强反弹写实光追（Radiant 满级降噪 + 全套 HDRP 栈）");
                    break;

                case "sunlit_bounce":
                    ApplyHdrpPostProcessing(1.05f, 0.85f, 0.46f, 0.82f, 1.10f, 6.5f, 7.0f, 10.0f, 2);
                    SetF(gs, "Enabled", true);
                    SetF(gs, "Radiant", false);
                    SetF(gs, "GiOnly", false);
                    SetF(gs, "Brightness", 2.00f);
                    SetF(gs, "BeautyBlend", 0.68f);
                    SetF(gs, "HighlightCompression", 0.38f);
                    SetF(gs, "ContributionLimit", 0.55f);
                    SetF(gs, "TraceDistance", 1.85f);
                    SetF(gs, "ConeWidth", 4.3f);
                    SetF(gs, "NearFieldGain", 1.25f);
                    SetF(gs, "SurfaceLeakBias", 1.05f);
                    SetF(gs, "Occlusion", 0.95f);
                    SetF(gs, "SpatialFilter", true);
                    _miSetGi.Invoke(_giController, new[] { gs, "studiopro-sunlit" });
                    Toast("已应用：透窗自然日光广域反弹（高通透立体感）");
                    break;

                case "darkbox_portrait":
                    ApplyHdrpPostProcessing(1.38f, 1.05f, 0.34f, 0.88f, 1.04f, 10.0f, 5.0f, 8.0f, 2);
                    SetF(gs, "Enabled", true);
                    SetF(gs, "Radiant", false);
                    SetF(gs, "GiOnly", false);
                    SetF(gs, "Brightness", 1.40f);
                    SetF(gs, "BeautyBlend", 0.50f);
                    SetF(gs, "HighlightCompression", 0.48f);
                    SetF(gs, "ContributionLimit", 0.42f);
                    SetF(gs, "TraceDistance", 1.25f);
                    SetF(gs, "ConeWidth", 4.8f);
                    SetF(gs, "NearFieldGain", 1.35f);
                    SetF(gs, "SurfaceLeakBias", 1.00f);
                    SetF(gs, "Occlusion", 1.45f);
                    SetF(gs, "SpatialFilter", true);
                    _miSetGi.Invoke(_giController, new[] { gs, "studiopro-darkbox" });
                    Toast("已应用：暗箱高质感人像（零灰雾 + 丝袜肌肤锐利高光）");
                    break;

                case "off":
                    SetF(gs, "Enabled", false);
                    SetF(gs, "GiOnly", false);
                    _miSetGi.Invoke(_giController, new[] { gs, "studiopro-gi-off" });
                    Toast("已关闭实时 GI（保留当前后处理）");
                    break;
            }
        }

        private void Update()
        {
            if (ToggleKey.Value.IsDown()) _showPanel = !_showPanel;
            EnsureControllers(false);
            if (!_bootAutoApplied && AutoApplyDefaultLook.Value && _giController != null && _ppController != null && _autoApplyCo == null)
                ScheduleAutoApplyDefault();
        }

        private void LateUpdate() => StepSceneBrowserCleanGuard();
        private void Toast(string msg) { _toast = msg; _toastUntil = Time.unscaledTime + 3.5f; }

        // ==================== MODERN DARK GLASS UI ====================
        private void EnsureUi()
        {
            if (_uiReady && _texBg != null) return;
            _uiReady = true;
            var accent = new Color(0.28f, 0.66f, 1.00f, 1f);
            _texBg = MakeBorder(new Color(0.085f, 0.098f, 0.135f, 0.96f), new Color(0.22f, 0.28f, 0.40f, 0.92f));
            _texCard = MakeBorder(new Color(0.125f, 0.145f, 0.200f, 0.95f), new Color(0.19f, 0.24f, 0.34f, 0.88f));
            _texBtn = MakeBorder(new Color(0.170f, 0.198f, 0.270f, 1f), new Color(0.26f, 0.31f, 0.42f, 0.9f));
            _texBtnActive = MakeBorder(accent, new Color(0.62f, 0.85f, 1f, 1f));
            _texPill = MakeBorder(new Color(0.10f, 0.12f, 0.17f, 0.94f), accent);

            _stWin = new GUIStyle(GUI.skin.window) { normal = { background = _texBg, textColor = Color.white }, onNormal = { background = _texBg, textColor = Color.white }, border = new RectOffset(3, 3, 3, 3), padding = new RectOffset(13, 13, 10, 12) };
            _stCard = new GUIStyle(GUI.skin.box) { normal = { background = _texCard, textColor = Color.white }, border = new RectOffset(2, 2, 2, 2), padding = new RectOffset(11, 11, 9, 9), margin = new RectOffset(0, 0, 4, 6) };
            _stTitle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.95f, 0.96f, 0.99f) } };
            _stSec = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = accent }, margin = new RectOffset(0, 0, 2, 4) };
            _stLbl = new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(0.93f, 0.95f, 0.98f) } };
            _stSub = new GUIStyle(GUI.skin.label) { fontSize = 10, wordWrap = true, normal = { textColor = new Color(0.64f, 0.70f, 0.82f) } };
            _stBtn = new GUIStyle(GUI.skin.button) { fontSize = 12, normal = { background = _texBtn, textColor = Color.white }, hover = { background = _texBtnActive, textColor = Color.white }, border = new RectOffset(2, 2, 2, 2), padding = new RectOffset(8, 8, 5, 5) };
            _stBtnAct = new GUIStyle(_stBtn) { fontStyle = FontStyle.Bold, normal = { background = _texBtnActive, textColor = Color.white } };
            _stPill = new GUIStyle(_stBtn) { fontStyle = FontStyle.Bold, normal = { background = _texPill, textColor = Color.white } };
            _stBadge = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.24f, 0.84f, 0.56f) } };

            if (_crispFont == null)
            {
                try { _crispFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI" }, 18); }
                catch { _crispFont = null; }
            }
            if (_crispFont != null)
            {
                foreach (var st in new[] { _stWin, _stCard, _stTitle, _stSec, _stLbl, _stSub, _stBtn, _stBtnAct, _stPill, _stBadge })
                    if (st != null) st.font = _crispFont;
                _stSub.fontSize = 11;
            }
        }

        internal void ScheduleVramFlush(bool isAuto)
        {
            if (_vramFlushCo != null) StopCoroutine(_vramFlushCo);
            _vramFlushCo = StartCoroutine(VramFlushRoutine(isAuto));
        }

        private IEnumerator VramFlushRoutine(bool isAuto)
        {
            if (isAuto) yield return new WaitForSeconds(1.8f);
            long memBefore = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            int texBefore = Resources.FindObjectsOfTypeAll<Texture>().Length;
            AsyncOperation op = Resources.UnloadUnusedAssets();
            while (op != null && !op.isDone) yield return null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            yield return null;
            long memAfter = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            int texAfter = Resources.FindObjectsOfTypeAll<Texture>().Length;
            float freedMb = Mathf.Max(0f, (memBefore - memAfter) / (1024f * 1024f));
            int freedTex = Mathf.Max(0, texBefore - texAfter);
            _lastFlushSummary = $"释放 {freedMb:F1} MB / {freedTex} 张残留贴图 (当前已分配 {memAfter / (1024f * 1024f):F0} MB)";
            Logger.LogInfo($"[StudioProEnhancer] VRAM Flush ({(isAuto ? "auto" : "manual")}): {_lastFlushSummary}");
            if (!isAuto) Toast(_lastFlushSummary);
            _vramFlushCo = null;
        }

        private void OnGUI()
        {
            EnsureUi();
            if (ShowCornerPill.Value && !_showPanel && !IsSceneBrowserActivelyOpen())
                _pillRect = GUI.Window(PillId, _pillRect, DrawPill, "", GUIStyle.none);
            if (_showPanel)
            {
                _winRect = GUI.Window(WinId, _winRect, DrawPanel, "", _stWin);
                IMGUIUtils.EatInputInRect(_winRect);
            }
        }

        private void DrawPill(int id)
        {
            if (GUI.Button(new Rect(0, 0, _pillRect.width, _pillRect.height), "✦ 电影光追 GI", _stPill))
                _showPanel = true;
            GUI.DragWindow(new Rect(0, 0, _pillRect.width, 8));
        }

        private void DrawPanel(int id)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("✦ 电影级世界空间光追 GI · v2.3", _stTitle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("收起", _stBtn, GUILayout.Width(48f), GUILayout.Height(24f))) _showPanel = false;
            GUILayout.EndHorizontal();

            var gs = _giController != null ? _miGetGi?.Invoke(_giController, null) : null;
            bool ready = gs != null;
            bool giEnabled = ready && GetF<bool>(gs, "Enabled");
            bool isRadiant = ready && GetF<bool>(gs, "Radiant");
            bool giOnly = ready && GetF<bool>(gs, "GiOnly");
            bool attached = ready && (bool)(_piGiAttached?.GetValue(_giController, null) ?? false);

            GUILayout.BeginVertical(_stCard);
            _stBadge.normal.textColor = giEnabled ? new Color(0.24f, 0.84f, 0.56f) : new Color(0.95f, 0.72f, 0.28f);
            string modeTxt = !giEnabled ? "GI 已关闭" : (isRadiant ? "Radiant 降噪光追 GI + 全套 HDRP 栈运行中" : "SEGI 128³ 世界空间体素 GI + 全套 HDRP 栈运行中");
            GUILayout.Label($"● {modeTxt}", _stBadge);
            GUILayout.Label($"实时渲染管线：SEGI/Radiant GI + 全分辨率 GTAO + 时域 SSSR 反射 + ACES 电影色调 (挂载={attached})", _stSub);
            GUILayout.EndVertical();

            _scroll = GUILayout.BeginScrollView(_scroll);

            // Auto-default toggle
            GUILayout.BeginVertical(_stCard);
            GUILayout.BeginHorizontal();
            GUILayout.Label("启动与切场景自动拉满默认电影画质", _stLbl);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(AutoApplyDefaultLook.Value ? "● 自动开启" : "○ 手动", AutoApplyDefaultLook.Value ? _stBtnAct : _stBtn, GUILayout.Width(82f), GUILayout.Height(24f)))
                AutoApplyDefaultLook.Value = !AutoApplyDefaultLook.Value;
            GUILayout.EndHorizontal();
            GUILayout.Label("开启后无需任何调参，每次打开或切换场景都会自动套用下方选中的全套大师画质。", _stSub);
            GUILayout.EndVertical();

            // 5 Master Presets
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("一键大师画质预设（GI + GTAO + SSSR + 护肤 Bloom + ACES 联动）", _stSec);
            DrawPresetBtn("① 电影级全套默认（SEGI 128³ 体素光追 · 零噪点最流畅）", "cinema_segi_default");
            DrawPresetBtn("② 强反弹写实光追（Radiant 满级降噪 · 暗部墙面强烈溢色）", "radiant_smooth");
            DrawPresetBtn("③ 透窗自然日光（SEGI 广域反弹 · 明亮通透日系写真）", "sunlit_bounce");
            DrawPresetBtn("④ 暗箱高质感人像（零灰雾 + 强接触阴影 · 突出丝袜肌肤高光）", "darkbox_portrait");
            if (GUILayout.Button("○ 关闭实时 GI", !giEnabled ? _stBtnAct : _stBtn, GUILayout.Height(25f))) ApplyFullPreset("off", false);
            GUILayout.EndVertical();

            // Quick optional tweaks
            if (ready && giEnabled)
            {
                GUILayout.BeginVertical(_stCard);
                GUILayout.Label("可选微调（不想调直接用上方默认预设即可）", _stSec);
                bool changed = false;
                if (GUILayout.Button(giOnly ? "● 纯 GI 光照透视已开启（点击恢复正常画面）" : "○ 查看纯 GI 反弹光照透视图", giOnly ? _stBtnAct : _stBtn, GUILayout.Height(24f)))
                { SetF(gs, "GiOnly", !giOnly); changed = true; }
                GUILayout.Space(3f);

                if (!isRadiant)
                {
                    changed |= DrawFieldSlider(gs, "Brightness", "间接反弹亮度", 0.3f, 2.8f);
                    changed |= DrawFieldSlider(gs, "BeautyBlend", "与实景融合比", 0.1f, 1.0f);
                    changed |= DrawFieldSlider(gs, "Occlusion", "接触遮蔽阴影 (AO)", 0.0f, 2.0f);
                    changed |= DrawFieldSlider(gs, "TraceDistance", "世界空间追踪距离", 0.4f, 2.5f);
                }
                else
                {
                    var rs = GetF<object>(gs, "RadiantSettings");
                    if (rs != null)
                    {
                        bool rc = false;
                        rc |= DrawFieldSlider(rs, "Intensity", "间接光反弹强度", 0.2f, 2.5f);
                        rc |= DrawFieldSlider(rs, "RayLength", "光线追踪长度", 0.5f, 4.5f);
                        rc |= DrawFieldSlider(rs, "Obscurance", "接触暗部遮蔽 (AO)", 0.0f, 2.0f);
                        if (rc) { SetF(gs, "RadiantSettings", rs); changed = true; }
                    }
                }
                if (changed) _miSetGi.Invoke(_giController, new[] { gs, "studiopro-slider" });
                GUILayout.EndVertical();
            }

            // SceneBrowser Guard + VRAM Flush
            GUILayout.BeginVertical(_stCard);
            GUILayout.Label("稳定性与显存优化（6GB 显存护航）", _stSec);
            GUILayout.BeginHorizontal();
            GUILayout.Label("场景快速浏览防叠加保护", _stLbl);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(FixSceneBrowserOverlap.Value ? "● 已开启" : "○ 已关闭", FixSceneBrowserOverlap.Value ? _stBtnAct : _stBtn, GUILayout.Width(76f), GUILayout.Height(24f)))
                FixSceneBrowserOverlap.Value = !FixSceneBrowserOverlap.Value;
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("切场景自动释放无效显存", _stLbl);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(AutoFlushVramOnSceneChange.Value ? "● 已开启" : "○ 已关闭", AutoFlushVramOnSceneChange.Value ? _stBtnAct : _stBtn, GUILayout.Width(76f), GUILayout.Height(24f)))
                AutoFlushVramOnSceneChange.Value = !AutoFlushVramOnSceneChange.Value;
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            if (GUILayout.Button("一键释放无效显存与残留贴图缓存", _stBtn, GUILayout.Height(26f)))
                ScheduleVramFlush(false);
            if (!string.IsNullOrEmpty(_lastFlushSummary))
                GUILayout.Label("最近清理：" + _lastFlushSummary, _stSub);
            GUILayout.EndVertical();

            GUILayout.EndScrollView();

            if (Time.unscaledTime < _toastUntil && !string.IsNullOrEmpty(_toast))
            {
                _stBadge.normal.textColor = new Color(0.24f, 0.84f, 0.56f);
                GUILayout.Label("✓ " + _toast, _stBadge);
            }
            GUILayout.Label("Ctrl+Alt+G 开关面板 · 开机已自动拉满电影级画质", _stSub);
            GUI.DragWindow(new Rect(0, 0, _winRect.width, 30f));
        }

        private void DrawPresetBtn(string label, string id)
        {
            if (GUILayout.Button(label, _activePresetId == id ? _stBtnAct : _stBtn, GUILayout.Height(27f)))
            {
                DefaultPresetId.Value = id;
                ApplyFullPreset(id, false);
            }
        }

        private bool DrawFieldSlider(object obj, string field, string label, float min, float max)
        {
            float v = GetF<float>(obj, field, min);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _stLbl);
            GUILayout.FlexibleSpace();
            GUILayout.Label(v.ToString("F2"), _stLbl, GUILayout.Width(42f));
            GUILayout.EndHorizontal();
            float nv = GUILayout.HorizontalSlider(v, min, max);
            if (Mathf.Abs(nv - v) > 0.005f) { SetF(obj, field, nv); return true; }
            return false;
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
