using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using KKAPI;
using UnityEngine;

namespace UnifiedBreastPhysics
{
    /// <summary>
    /// KKS Unified Breast & Hip Physics Engine v3.0.0
    /// Consolidates BreastPhysicsController + TitiYureEditor into a single zero-conflict,
    /// zero-GC-per-frame Studio/Maker/MainGame engine that stays 100% synchronized with
    /// Studio's native left-panel Softness (柔软度) & Weight (重量) sliders and StudioBustAdjuster.
    /// </summary>
    [BepInPlugin("org.claude.kks.unifiedbreastphysics", "胸部物理统一引擎 (UnifiedBreastPhysics)", "3.0.0")]
    [BepInDependency("marco.kkapi", BepInDependency.DependencyFlags.SoftDependency)]
    public class UnifiedBreastPhysicsPlugin : BaseUnityPlugin
    {
        private const int WindowId = 0x75627030;
        private Rect _winRect = new Rect(160f, 60f, 490f, 740f);
        private Vector2 _scrollPos = Vector2.zero;
        private bool _showWindow = false;
        private bool _dirtyApply = false;
        private float _nextScanTime = 0f;
        private string _statusMsg = "就绪（按 Ctrl+Alt+B 开关面板 · 已与左侧柔软度/重量实时联动）";

        private readonly Dictionary<string, string> _textBuf = new Dictionary<string, string>();
        private Harmony _harmony;

        private struct BoneEntry
        {
            public DynamicBone_Ver02 Bone;
            public ChaControl Chara;
            public bool IsRight;
            public bool IsHip;
            public Vector3 SeedOffset;
        }

        private static readonly Dictionary<DynamicBone_Ver02, BoneEntry> BoneCache = new Dictionary<DynamicBone_Ver02, BoneEntry>(16);
        private static readonly Dictionary<ChaControl, Vector2> LastSoftWeight = new Dictionary<ChaControl, Vector2>(8);
        private static readonly List<DynamicBone_Ver02> DeadKeys = new List<DynamicBone_Ver02>(8);
        private static Vector3 _globalSeed;

        private static readonly FieldInfo FiParticles = AccessTools.Field(typeof(DynamicBone_Ver02), "Particles");

        // Config entries
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<bool> LinkNativeSliders { get; private set; }
        public static ConfigEntry<bool> IncludeHipBones { get; private set; }
        public static ConfigEntry<KeyboardShortcut> ToggleUIKey { get; private set; }

        // Global multiplier / linkage controls
        public static ConfigEntry<float> SoftnessGain { get; private set; }
        public static ConfigEntry<float> WeightGain { get; private set; }
        public static ConfigEntry<float> BounceReflect { get; private set; }
        public static ConfigEntry<float> BlendWeight { get; private set; }
        public static ConfigEntry<int> SolverIterations { get; private set; }

        // Gravity & anatomical local tension (standing lift + lying gravity flow)
        public static ConfigEntry<float> BaseGravityY { get; private set; }
        public static ConfigEntry<float> UpForce { get; private set; }
        public static ConfigEntry<float> SideForce { get; private set; }
        public static ConfigEntry<float> LyingSpreadBoost { get; private set; }

        // Subtle organic micro-sway
        public static ConfigEntry<float> SwayFrequency { get; private set; }
        public static ConfigEntry<float> SwayMaxAngle { get; private set; }

        // 3-segment bone curves (Bust01 root, Bust02 mid, Bust03 tip)
        public static ConfigEntry<float> Damp1, Elas1, Stiff1, Inert1;
        public static ConfigEntry<float> Damp2, Elas2, Stiff2, Inert2;
        public static ConfigEntry<float> Damp3, Elas3, Stiff3, Inert3;
        public static ConfigEntry<bool> RotCalc1, RotCalc2, RotCalc3;

        // Hip bone multiplier (when IncludeHipBones is ON)
        public static ConfigEntry<float> HipDamp, HipElas, HipStiff, HipInert;

        private void Awake()
        {
            _globalSeed = new Vector3(
                UnityEngine.Random.Range(0f, 100f),
                UnityEngine.Random.Range(0f, 100f),
                UnityEngine.Random.Range(0f, 100f));

            Enabled = Config.Bind("01. 总控", "启用统一胸部物理", true, "关闭时完全恢复游戏原生胸部物理，零拦截。");
            LinkNativeSliders = Config.Bind("01. 总控", "联动左侧柔软度与重量滑块", true, "开启后，拖拽 Studio 左侧原生/BustAdjuster 的「柔软度」「重量」滑块会实时动态驱动阻尼、弹性、惯性与重力！");
            IncludeHipBones = Config.Bind("01. 总控", "同时优化臀部动态骨骼", false, "可选同步调优左右臀部（HipL/HipR）的弹性与回弹。");
            ToggleUIKey = Config.Bind("01. 总控", "面板快捷键", new KeyboardShortcut(KeyCode.B, KeyCode.LeftControl, KeyCode.LeftAlt), "开关统一胸部物理面板。");

            SoftnessGain = Config.Bind("02. 联动与全局手感", "柔软度增强倍率", 1.15f, new ConfigDescription("放大/收紧左侧「柔软度」对弹动与阻尼的影响", new AcceptableValueRange<float>(0.2f, 2.5f)));
            WeightGain = Config.Bind("02. 联动与全局手感", "重量重力倍率", 1.10f, new ConfigDescription("放大/收紧左侧「重量」对自然下垂与重力摆动的影响", new AcceptableValueRange<float>(0.2f, 2.5f)));
            BounceReflect = Config.Bind("02. 联动与全局手感", "回弹保留系数", 0.94f, new ConfigDescription("越高余震弹动越久", new AcceptableValueRange<float>(0.5f, 1f)));
            BlendWeight = Config.Bind("02. 联动与全局手感", "物理混合权重", 1.0f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1f)));
            SolverIterations = Config.Bind("02. 联动与全局手感", "求解迭代次数", 3, new ConfigDescription("", new AcceptableValueRange<int>(1, 8)));

            BaseGravityY = Config.Bind("03. 重力与躺卧自然流动", "基础世界重力 Y", -0.0032f, new ConfigDescription("负值向下垂坠，受左侧重量滑块实时调制", new AcceptableValueRange<float>(-0.02f, 0.01f)));
            UpForce = Config.Bind("03. 重力与躺卧自然流动", "站立局部托举 UpForce", 0.0026f, new ConfigDescription("站立时托住胸型不塌陷，躺下时自然转向两侧流动", new AcceptableValueRange<float>(-0.015f, 0.015f)));
            SideForce = Config.Bind("03. 重力与躺卧自然流动", "聚拢/外扩张力 SideForce", 0.0003f, new ConfigDescription("正值向内聚拢，负值自然外扩", new AcceptableValueRange<float>(-0.015f, 0.015f)));
            LyingSpreadBoost = Config.Bind("03. 重力与躺卧自然流动", "仰卧自然外流强度", 0.0012f, new ConfigDescription("角色仰卧时自动增强重力向胸廓两侧分流", new AcceptableValueRange<float>(0f, 0.008f)));
            SwayFrequency = Config.Bind("03. 重力与躺卧自然流动", "微幅随机晃动频率", 0.15f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 4f)));
            SwayMaxAngle = Config.Bind("03. 重力与躺卧自然流动", "随机偏转最大角度", 0f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 30f)));

            Damp1 = Config.Bind("04. 根部 Bust01", "阻尼 Damping", 0.14f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Elas1 = Config.Bind("04. 根部 Bust01", "弹性 Elasticity", 0.16f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Stiff1 = Config.Bind("04. 根部 Bust01", "刚度 Stiffness", 0.14f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Inert1 = Config.Bind("04. 根部 Bust01", "惯性 Inert", 0.14f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1f)));
            RotCalc1 = Config.Bind("04. 根部 Bust01", "启用旋转计算", true, "");

            Damp2 = Config.Bind("05. 中段 Bust02", "阻尼 Damping", 0.10f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Elas2 = Config.Bind("05. 中段 Bust02", "弹性 Elasticity", 0.14f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Stiff2 = Config.Bind("05. 中段 Bust02", "刚度 Stiffness", 0.10f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Inert2 = Config.Bind("05. 中段 Bust02", "惯性 Inert", 0.20f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1f)));
            RotCalc2 = Config.Bind("05. 中段 Bust02", "启用旋转计算", true, "");

            Damp3 = Config.Bind("06. 末端 Bust03", "阻尼 Damping", 0.08f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Elas3 = Config.Bind("06. 末端 Bust03", "弹性 Elasticity", 0.12f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Stiff3 = Config.Bind("06. 末端 Bust03", "刚度 Stiffness", 0.07f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            Inert3 = Config.Bind("06. 末端 Bust03", "惯性 Inert", 0.26f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1f)));
            RotCalc3 = Config.Bind("06. 末端 Bust03", "启用旋转计算", true, "");

            HipDamp = Config.Bind("07. 臀部联动 Hip", "阻尼 Damping", 0.18f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            HipElas = Config.Bind("07. 臀部联动 Hip", "弹性 Elasticity", 0.20f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            HipStiff = Config.Bind("07. 臀部联动 Hip", "刚度 Stiffness", 0.18f, new ConfigDescription("", new AcceptableValueRange<float>(0.01f, 1f)));
            HipInert = Config.Bind("07. 臀部联动 Hip", "惯性 Inert", 0.14f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 1f)));

            Config.SettingChanged += (_, __) => { _dirtyApply = true; };

            _harmony = Harmony.CreateAndPatchAll(typeof(UnifiedBreastPhysicsPlugin), "org.claude.kks.unifiedbreastphysics");
            Logger.LogInfo("UnifiedBreastPhysics v3.0.0 loaded (Consolidates BreastPhysicsController + TitiYureEditor, 100% linked with Studio Softness/Weight sliders, Hotkey: Ctrl+Alt+B)");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
            BoneCache.Clear();
            LastSoftWeight.Clear();
        }

        private void Update()
        {
            if (ToggleUIKey.Value.IsDown())
            {
                _showWindow = !_showWindow;
                if (_showWindow)
                {
                    ScanSceneCharacters();
                    _textBuf.Clear();
                }
            }

            if (!Enabled.Value) return;

            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + 0.5f;
                ScanSceneCharacters();
            }

            // Detect live drags on Studio's left-panel Softness/Weight sliders (even if changed via StudioBustAdjuster or Timeline!)
            if (LinkNativeSliders.Value)
            {
                foreach (var kv in BoneCache)
                {
                    var ch = kv.Value.Chara;
                    if (ch == null || ch.chaFile?.custom?.body == null) continue;
                    var cur = new Vector2(ch.chaFile.custom.body.bustSoftness, ch.chaFile.custom.body.bustWeight);
                    if (!LastSoftWeight.TryGetValue(ch, out var prev) || (cur - prev).sqrMagnitude > 1e-6f)
                    {
                        LastSoftWeight[ch] = cur;
                        ApplyToCharacter(ch);
                    }
                }
            }

            if (_dirtyApply)
            {
                _dirtyApply = false;
                ApplyToAllCharacters();
            }
        }

        private void ScanSceneCharacters()
        {
            DeadKeys.Clear();
            foreach (var kv in BoneCache)
            {
                if (kv.Key == null || kv.Value.Chara == null || kv.Key.Root == null)
                    DeadKeys.Add(kv.Key);
            }
            for (int i = 0; i < DeadKeys.Count; i++) BoneCache.Remove(DeadKeys[i]);

            var charas = FindObjectsOfType<ChaControl>();
            foreach (var ch in charas)
            {
                if (ch == null) continue;
                RegisterBone(ch, ch.getDynamicBoneBust(ChaInfo.DynamicBoneKind.BreastL), false, false);
                RegisterBone(ch, ch.getDynamicBoneBust(ChaInfo.DynamicBoneKind.BreastR), true, false);
                if (IncludeHipBones.Value)
                {
                    RegisterBone(ch, ch.getDynamicBoneBust(ChaInfo.DynamicBoneKind.HipL), false, true);
                    RegisterBone(ch, ch.getDynamicBoneBust(ChaInfo.DynamicBoneKind.HipR), true, true);
                }
            }
        }

        private static void RegisterBone(ChaControl ch, DynamicBone_Ver02 db, bool isRight, bool isHip)
        {
            if (db == null || db.Root == null) return;
            if (BoneCache.ContainsKey(db)) return;

            Vector3 seedOff = Vector3.zero;
            string rn = db.Root.name;
            for (int i = 0; i < rn.Length; i++) { seedOff.x += rn[i]; seedOff.y += rn[i]; seedOff.z += rn[i]; }

            BoneCache[db] = new BoneEntry
            {
                Bone = db,
                Chara = ch,
                IsRight = isRight,
                IsHip = isHip,
                SeedOffset = seedOff
            };
            ApplyToSingleBone(BoneCache[db]);
        }

        private void ApplyToAllCharacters()
        {
            ScanSceneCharacters();
            int n = 0;
            foreach (var kv in BoneCache)
            {
                if (kv.Key == null || kv.Value.Chara == null) continue;
                ApplyToSingleBone(kv.Value);
                n++;
            }
            _statusMsg = $"已实时同步 {n} 条动态骨骼（左侧柔软度/重量联动：{(LinkNativeSliders.Value ? "开启" : "关闭")}）";
        }

        private static void ApplyToCharacter(ChaControl ch)
        {
            if (ch == null) return;
            foreach (var kv in BoneCache)
            {
                if (kv.Value.Chara == ch)
                    ApplyToSingleBone(kv.Value);
            }
        }

        private static void ApplyToSingleBone(BoneEntry entry)
        {
            var db = entry.Bone;
            var ch = entry.Chara;
            if (db == null || ch == null || db.Patterns == null || db.Patterns.Count == 0) return;

            // Read native Studio left-panel Softness (柔软度) & Weight (重量)
            float nativeSoft = 0.5f;
            float nativeWeight = 0.5f;
            if (ch.chaFile?.custom?.body != null)
            {
                nativeSoft = Mathf.Clamp(ch.chaFile.custom.body.bustSoftness, 0f, 2f);
                nativeWeight = Mathf.Clamp(ch.chaFile.custom.body.bustWeight, 0f, 2f);
            }

            // Compute smooth physical modulation factors when LinkNativeSliders is ON:
            // Higher nativeSoft (0 -> 1.5) => lower damping & stiffness (softer, jiggles longer), higher inert!
            // Higher nativeWeight (0 -> 1.5) => stronger gravity Y & inertia!
            float dampMul = 1f, elasMul = 1f, stiffMul = 1f, inertMul = 1f, gravMul = 1f;
            if (LinkNativeSliders.Value)
            {
                float sEff = Mathf.Clamp(nativeSoft * SoftnessGain.Value, 0.05f, 2.2f);
                float wEff = Mathf.Clamp(nativeWeight * WeightGain.Value, 0.05f, 2.2f);
                // At nativeSoft = 0.5 -> ~1.0; at 0.0 -> firm (high damp/stiff); at 1.0+ -> super soft (low damp/stiff, high inert)
                dampMul = Mathf.Clamp(1.65f - 1.10f * sEff, 0.25f, 2.4f);
                stiffMul = Mathf.Clamp(1.60f - 1.05f * sEff, 0.20f, 2.5f);
                elasMul = Mathf.Clamp(1.30f - 0.50f * sEff, 0.45f, 1.8f);
                inertMul = Mathf.Clamp(0.55f + 0.85f * sEff, 0.35f, 2.2f);
                gravMul = Mathf.Clamp(0.30f + 1.40f * wEff, 0.15f, 2.8f);
            }

            bool isMaker = KoikatuAPI.GetCurrentGameMode() == GameMode.Maker;
            Vector3 grav = new Vector3(0f, BaseGravityY.Value * gravMul, 0f);

            float d1, e1, s1, i1, d2, e2, s2, i2, d3, e3, s3, i3;
            if (entry.IsHip)
            {
                d1 = d2 = d3 = Mathf.Clamp(HipDamp.Value * dampMul, 0.01f, 0.99f);
                e1 = e2 = e3 = Mathf.Clamp(HipElas.Value * elasMul, 0.01f, 0.99f);
                s1 = s2 = s3 = Mathf.Clamp(HipStiff.Value * stiffMul, 0.01f, 0.99f);
                i1 = i2 = i3 = Mathf.Clamp(HipInert.Value * inertMul, 0f, 0.95f);
            }
            else
            {
                d1 = Mathf.Clamp(Damp1.Value * dampMul, 0.01f, 0.99f);
                e1 = Mathf.Clamp(Elas1.Value * elasMul, 0.01f, 0.99f);
                s1 = Mathf.Clamp(Stiff1.Value * stiffMul, 0.01f, 0.99f);
                i1 = Mathf.Clamp(Inert1.Value * inertMul, 0f, 0.95f);

                d2 = Mathf.Clamp(Damp2.Value * dampMul, 0.01f, 0.99f);
                e2 = Mathf.Clamp(Elas2.Value * elasMul, 0.01f, 0.99f);
                s2 = Mathf.Clamp(Stiff2.Value * stiffMul, 0.01f, 0.99f);
                i2 = Mathf.Clamp(Inert2.Value * inertMul, 0f, 0.95f);

                d3 = Mathf.Clamp(Damp3.Value * dampMul, 0.01f, 0.99f);
                e3 = Mathf.Clamp(Elas3.Value * elasMul, 0.01f, 0.99f);
                s3 = Mathf.Clamp(Stiff3.Value * stiffMul, 0.01f, 0.99f);
                i3 = Mathf.Clamp(Inert3.Value * inertMul, 0f, 0.95f);
            }

            for (int ptn = 0; ptn < db.Patterns.Count; ptn++)
            {
                var pattern = db.Patterns[ptn];
                if (pattern?.ParticlePtns == null) continue;
                int pc = pattern.ParticlePtns.Count;
                if (pc >= 1) { pattern.ParticlePtns[0].Inert = i1; db.setSoftParams(ptn, 0, d1, e1, s1); db.SetRotationCalcParams(ptn, 0, !isMaker && RotCalc1.Value); }
                if (pc >= 2) { pattern.ParticlePtns[1].Inert = i2; db.setSoftParams(ptn, 1, d2, e2, s2); db.SetRotationCalcParams(ptn, 1, !isMaker && RotCalc2.Value); }
                if (pc >= 3) { pattern.ParticlePtns[2].Inert = i3; db.setSoftParams(ptn, 2, d3, e3, s3); db.SetRotationCalcParams(ptn, 2, !isMaker && RotCalc3.Value); }
                db.setGravity(ptn, grav);
            }

            db.Gravity = grav;
            db.SetWeight(BlendWeight.Value);
            db.HeavyLoopMaxCount = SolverIterations.Value;
            db.ReflectSpeed = BounceReflect.Value;

            // Live particle update so dragging Studio left-panel sliders or our panel responds IMMEDIATELY
            if (FiParticles?.GetValue(db) is List<DynamicBone_Ver02.Particle> particles && particles.Count >= 2)
            {
                int offset = particles.Count >= 4 ? 1 : 0;
                float[] dA = { d1, d2, d3 };
                float[] eA = { e1, e2, e3 };
                float[] sA = { s1, s2, s3 };
                float[] iA = { i1, i2, i3 };
                for (int k = 0; k < 3; k++)
                {
                    int pi = offset + k;
                    if (pi < particles.Count)
                    {
                        particles[pi].Damping = dA[k];
                        particles[pi].Elasticity = eA[k];
                        particles[pi].Stiffness = sA[k];
                        particles[pi].Inert = iA[k];
                    }
                }
            }
        }

        private void TriggerJiggleTest(float strength = 0.030f)
        {
            ScanSceneCharacters();
            int nudged = 0;
            foreach (var kv in BoneCache)
            {
                var e = kv.Value;
                if (e.Bone == null || e.IsHip) continue;
                if (FiParticles?.GetValue(e.Bone) is List<DynamicBone_Ver02.Particle> particles)
                {
                    Transform rt = e.Bone.Root.transform;
                    Vector3 kick = rt.up * strength + rt.right * (e.IsRight ? -strength * 0.35f : strength * 0.35f);
                    for (int i = 0; i < particles.Count; i++)
                    {
                        if (particles[i].ParentIndex >= 0)
                            particles[i].PrevPosition -= kick * (0.6f + 0.25f * i);
                    }
                    nudged++;
                }
            }
            _statusMsg = nudged > 0
                ? $"已对 {nudged} 条胸部骨骼施加物理冲量（观察与左侧柔软度/重量的联动弹动）"
                : "当前场景未检测到带胸部动态骨骼的角色";
        }

        private void ApplyPreset(string id)
        {
            Enabled.Value = true;
            LinkNativeSliders.Value = true;
            switch (id)
            {
                case "natural":
                    SoftnessGain.Value = 1.15f; WeightGain.Value = 1.10f; BounceReflect.Value = 0.94f;
                    BaseGravityY.Value = -0.0032f; UpForce.Value = 0.0026f; SideForce.Value = 0.0003f; LyingSpreadBoost.Value = 0.0012f;
                    Set3(Damp1, Damp2, Damp3, 0.14f, 0.10f, 0.08f);
                    Set3(Elas1, Elas2, Elas3, 0.16f, 0.14f, 0.12f);
                    Set3(Stiff1, Stiff2, Stiff3, 0.14f, 0.10f, 0.07f);
                    Set3(Inert1, Inert2, Inert3, 0.14f, 0.20f, 0.26f);
                    break;
                case "soft":
                    SoftnessGain.Value = 1.45f; WeightGain.Value = 1.25f; BounceReflect.Value = 0.97f;
                    BaseGravityY.Value = -0.0038f; UpForce.Value = 0.0028f; SideForce.Value = -0.0002f; LyingSpreadBoost.Value = 0.0018f;
                    Set3(Damp1, Damp2, Damp3, 0.08f, 0.06f, 0.04f);
                    Set3(Elas1, Elas2, Elas3, 0.12f, 0.10f, 0.08f);
                    Set3(Stiff1, Stiff2, Stiff3, 0.08f, 0.05f, 0.03f);
                    Set3(Inert1, Inert2, Inert3, 0.22f, 0.30f, 0.38f);
                    break;
                case "heavy":
                    SoftnessGain.Value = 1.30f; WeightGain.Value = 1.55f; BounceReflect.Value = 0.95f;
                    BaseGravityY.Value = -0.0046f; UpForce.Value = 0.0030f; SideForce.Value = -0.0006f; LyingSpreadBoost.Value = 0.0024f;
                    Set3(Damp1, Damp2, Damp3, 0.11f, 0.08f, 0.06f);
                    Set3(Elas1, Elas2, Elas3, 0.13f, 0.10f, 0.08f);
                    Set3(Stiff1, Stiff2, Stiff3, 0.09f, 0.06f, 0.04f);
                    Set3(Inert1, Inert2, Inert3, 0.24f, 0.32f, 0.40f);
                    break;
                case "lying":
                    SoftnessGain.Value = 1.25f; WeightGain.Value = 1.35f; BounceReflect.Value = 0.92f;
                    BaseGravityY.Value = -0.0044f; UpForce.Value = 0.0032f; SideForce.Value = -0.0010f; LyingSpreadBoost.Value = 0.0032f;
                    Set3(Damp1, Damp2, Damp3, 0.12f, 0.09f, 0.07f);
                    Set3(Elas1, Elas2, Elas3, 0.14f, 0.11f, 0.09f);
                    Set3(Stiff1, Stiff2, Stiff3, 0.08f, 0.05f, 0.04f);
                    Set3(Inert1, Inert2, Inert3, 0.16f, 0.24f, 0.30f);
                    break;
                case "firm":
                    SoftnessGain.Value = 0.75f; WeightGain.Value = 0.80f; BounceReflect.Value = 0.86f;
                    BaseGravityY.Value = -0.0022f; UpForce.Value = 0.0022f; SideForce.Value = 0.0008f; LyingSpreadBoost.Value = 0.0005f;
                    Set3(Damp1, Damp2, Damp3, 0.24f, 0.20f, 0.16f);
                    Set3(Elas1, Elas2, Elas3, 0.28f, 0.24f, 0.20f);
                    Set3(Stiff1, Stiff2, Stiff3, 0.28f, 0.22f, 0.16f);
                    Set3(Inert1, Inert2, Inert3, 0.08f, 0.12f, 0.16f);
                    break;
            }
            _textBuf.Clear();
            ApplyToAllCharacters();
        }

        private static void Set3(ConfigEntry<float> a, ConfigEntry<float> b, ConfigEntry<float> c, float va, float vb, float vc)
        {
            a.Value = va; b.Value = vb; c.Value = vc;
        }

        // ==================== UI ====================
        private void OnGUI()
        {
            if (!_showWindow) return;
            _winRect = GUILayout.Window(WindowId, _winRect, DrawWindow, "胸部物理统一引擎 · UnifiedBreastPhysics v3.0");
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginVertical();

            GUILayout.BeginHorizontal();
            bool prev = Enabled.Value;
            Enabled.Value = GUILayout.Toggle(Enabled.Value, Enabled.Value ? " 已启用物理引擎" : " 已停用（恢复原生）", GUILayout.Width(150f));
            if (Enabled.Value != prev && Enabled.Value) ApplyToAllCharacters();
            if (GUILayout.Button("立即同步", GUILayout.Width(76f))) ApplyToAllCharacters();
            if (GUILayout.Button("轻摇测试", GUILayout.Width(76f)))
            {
                if (!Enabled.Value) { Enabled.Value = true; ApplyToAllCharacters(); }
                TriggerJiggleTest(0.030f);
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("关闭", GUILayout.Width(50f))) _showWindow = false;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            LinkNativeSliders.Value = GUILayout.Toggle(LinkNativeSliders.Value, " 联动左侧「柔软度/重量」滑块（推荐）", GUILayout.Width(255f));
            IncludeHipBones.Value = GUILayout.Toggle(IncludeHipBones.Value, " 同步优化臀部", GUILayout.Width(120f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("预设:", GUILayout.Width(38f));
            if (GUILayout.Button("自然推荐")) { ApplyPreset("natural"); TriggerJiggleTest(0.024f); }
            if (GUILayout.Button("柔软弹动")) { ApplyPreset("soft"); TriggerJiggleTest(0.030f); }
            if (GUILayout.Button("饱满沉坠")) { ApplyPreset("heavy"); TriggerJiggleTest(0.028f); }
            if (GUILayout.Button("仰卧外流")) { ApplyPreset("lying"); TriggerJiggleTest(0.024f); }
            if (GUILayout.Button("紧实挺拔")) { ApplyPreset("firm"); TriggerJiggleTest(0.020f); }
            GUILayout.EndHorizontal();

            // Live readout of detected female characters' left-panel Softness & Weight
            foreach (var kv in LastSoftWeight)
            {
                if (kv.Key == null || kv.Key.sex == 0) continue;
                string cn = (kv.Key.fileParam?.fullname ?? kv.Key.name).Trim();
                GUILayout.Label($"当前角色 [{cn}] 左侧实时读数 → 柔软度: {kv.Value.x:F2}  |  重量: {kv.Value.y:F2}");
            }
            GUILayout.Label(_statusMsg);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos);

            GUILayout.Label("═══ 全局手感与左侧滑块联动倍率 ═══");
            DrawSlider("柔软度增强倍率", SoftnessGain, 0.2f, 2.5f, "F2");
            DrawSlider("重量重力倍率", WeightGain, 0.2f, 2.5f, "F2");
            DrawSlider("回弹保留系数", BounceReflect, 0.5f, 1.0f, "F2");
            DrawSlider("物理混合权重", BlendWeight, 0f, 1f, "F2");
            DrawIntSlider("求解迭代次数", SolverIterations, 1, 8);

            GUILayout.Space(6f);
            GUILayout.Label("═══ 重力、托举与仰卧自然外流 ═══");
            DrawFloatField("基础世界重力 Y", BaseGravityY, "gy", -0.015f, 0.005f);
            DrawFloatField("站立局部托举 UpForce", UpForce, "up", -0.012f, 0.012f);
            DrawFloatField("聚拢/外扩 SideForce", SideForce, "sd", -0.012f, 0.012f);
            DrawFloatField("仰卧自然外流强度", LyingSpreadBoost, "ly", 0f, 0.008f);
            DrawSlider("微晃频率", SwayFrequency, 0f, 4f, "F2");
            DrawSlider("微晃最大角度", SwayMaxAngle, 0f, 30f, "F1");

            DrawBoneGroup("根部骨骼 Bust01", Damp1, Elas1, Stiff1, Inert1, RotCalc1);
            DrawBoneGroup("中段骨骼 Bust02", Damp2, Elas2, Stiff2, Inert2, RotCalc2);
            DrawBoneGroup("末端骨骼 Bust03", Damp3, Elas3, Stiff3, Inert3, RotCalc3);

            if (IncludeHipBones.Value)
            {
                GUILayout.Space(6f);
                GUILayout.Label("═══ 臀部动态骨骼 HipL / HipR ═══");
                DrawSlider("臀部阻尼", HipDamp, 0.01f, 1f, "F2");
                DrawSlider("臀部弹性", HipElas, 0.01f, 1f, "F2");
                DrawSlider("臀部刚度", HipStiff, 0.01f, 1f, "F2");
                DrawSlider("臀部惯性", HipInert, 0f, 1f, "F2");
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0, 0, 10000, 26));
        }

        private void DrawBoneGroup(string title, ConfigEntry<float> d, ConfigEntry<float> e, ConfigEntry<float> s, ConfigEntry<float> i, ConfigEntry<bool> rot)
        {
            GUILayout.Space(6f);
            GUILayout.Label($"═══ {title} ═══");
            DrawSlider("阻尼 Damping", d, 0.01f, 1f, "F2");
            DrawSlider("弹性 Elasticity", e, 0.01f, 1f, "F2");
            DrawSlider("刚度 Stiffness", s, 0.01f, 1f, "F2");
            DrawSlider("惯性 Inert", i, 0f, 1f, "F2");
            rot.Value = GUILayout.Toggle(rot.Value, " 启用旋转计算");
        }

        private void DrawSlider(string label, ConfigEntry<float> entry, float min, float max, string fmt)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(135f));
            float nv = GUILayout.HorizontalSlider(entry.Value, min, max, GUILayout.Width(205f));
            if (Mathf.Abs(nv - entry.Value) > 0.0001f) entry.Value = nv;
            GUILayout.Label(entry.Value.ToString(fmt), GUILayout.Width(50f));
            if (GUILayout.Button("重置", GUILayout.Width(48f))) entry.Value = (float)entry.DefaultValue;
            GUILayout.EndHorizontal();
        }

        private void DrawIntSlider(string label, ConfigEntry<int> entry, int min, int max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(135f));
            int nv = Mathf.RoundToInt(GUILayout.HorizontalSlider(entry.Value, min, max, GUILayout.Width(205f)));
            if (nv != entry.Value) entry.Value = nv;
            GUILayout.Label(entry.Value.ToString(), GUILayout.Width(50f));
            if (GUILayout.Button("重置", GUILayout.Width(48f))) entry.Value = (int)entry.DefaultValue;
            GUILayout.EndHorizontal();
        }

        private void DrawFloatField(string label, ConfigEntry<float> entry, string key, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(160f));
            float sl = GUILayout.HorizontalSlider(entry.Value, min, max, GUILayout.Width(150f));
            if (Mathf.Abs(sl - entry.Value) > 0.00005f)
            {
                entry.Value = sl;
                _textBuf[key] = sl.ToString("F4", CultureInfo.InvariantCulture);
            }
            if (!_textBuf.TryGetValue(key, out string buf))
                buf = entry.Value.ToString("F4", CultureInfo.InvariantCulture);
            string next = GUILayout.TextField(buf, GUILayout.Width(72f));
            if (next != buf)
            {
                _textBuf[key] = next;
                if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                    entry.Value = Mathf.Clamp(parsed, min * 4f, max * 4f);
            }
            if (GUILayout.Button("重置", GUILayout.Width(48f)))
            {
                entry.Value = (float)entry.DefaultValue;
                _textBuf[key] = entry.Value.ToString("F4", CultureInfo.InvariantCulture);
            }
            GUILayout.EndHorizontal();
        }

        // ==================== HARMONY PATCHES (NON-DESTRUCTIVE!) ====================

        // IMPORTANT: Postfix (NOT Prefix return false!) so Studio's left-panel Softness slider ALWAYS works!
        [HarmonyPatch(typeof(BustSoft), "ReCalc")]
        [HarmonyPostfix]
        private static void BustSoft_ReCalc_Postfix(ChaControl ___chaCtrl)
        {
            if (!Enabled.Value || ___chaCtrl == null) return;
            RegisterBone(___chaCtrl, ___chaCtrl.getDynamicBoneBust(ChaInfo.DynamicBoneKind.BreastL), false, false);
            RegisterBone(___chaCtrl, ___chaCtrl.getDynamicBoneBust(ChaInfo.DynamicBoneKind.BreastR), true, false);
            ApplyToCharacter(___chaCtrl);
        }

        // IMPORTANT: Postfix (NOT Prefix return false!) so Studio's left-panel Weight slider ALWAYS works!
        [HarmonyPatch(typeof(BustGravity), "ReCalc")]
        [HarmonyPostfix]
        private static void BustGravity_ReCalc_Postfix(ChaControl ___chaCtrl)
        {
            if (!Enabled.Value || ___chaCtrl == null) return;
            RegisterBone(___chaCtrl, ___chaCtrl.getDynamicBoneBust(ChaInfo.DynamicBoneKind.BreastL), false, false);
            RegisterBone(___chaCtrl, ___chaCtrl.getDynamicBoneBust(ChaInfo.DynamicBoneKind.BreastR), true, false);
            ApplyToCharacter(___chaCtrl);
        }

        // Zero-GC-per-frame enhanced solver for tracked breast/hip bones only
        [HarmonyPatch(typeof(DynamicBone_Ver02), "UpdateParticles1")]
        [HarmonyPrefix]
        private static bool DynamicBone_UpdateParticles1_Prefix(
            DynamicBone_Ver02 __instance,
            ref List<DynamicBone_Ver02.Particle> ___Particles,
            ref List<DynamicBone_Ver02.BoneParameter> ___Patterns,
            ref float ___ObjectScale,
            ref Vector3 ___ObjectMove)
        {
            if (!Enabled.Value) return true;
            if (!BoneCache.TryGetValue(__instance, out var entry)) return true; // Hair/skirts/untracked -> 100% vanilla!
            if (___Patterns == null || ___Patterns.Count == 0 || ___Particles == null) return false;

            Vector3 localForce = Vector3.zero;
            if (!entry.IsHip && __instance.Root != null)
            {
                Transform rt = __instance.Root.transform;
                float sideSign = entry.IsRight ? -1f : 1f;

                // Automatic supine (lying-on-back) natural outward spread:
                // When chest forward points upward (Vector3.Dot(rt.forward, Vector3.up) > 0), gently spread outward!
                float supine = Mathf.Clamp01(Vector3.Dot(rt.forward, Vector3.up));
                float extraSpread = supine * LyingSpreadBoost.Value;

                localForce = rt.up * UpForce.Value
                           + __instance.transform.right * (sideSign * (SideForce.Value - extraSpread));
            }

            Vector3 totalForce = (__instance.Gravity + __instance.Force + localForce) * ___ObjectScale;
            float maxAng = SwayMaxAngle.Value;
            float t = maxAng > 0.001f ? Time.time * SwayFrequency.Value : 0f;
            Vector3 sOff = _globalSeed + entry.SeedOffset;

            int count = ___Particles.Count;
            for (int i = 0; i < count; i++)
            {
                var p = ___Particles[i];
                if (p.ParentIndex >= 0)
                {
                    Vector3 vel = (p.Position - p.PrevPosition) * __instance.ReflectSpeed;
                    if (maxAng > 0.001f)
                    {
                        Vector3 axis = new Vector3(
                            Mathf.PerlinNoise(t, sOff.x) - 0.5f,
                            Mathf.PerlinNoise(t, sOff.y) - 0.5f,
                            Mathf.PerlinNoise(t, sOff.z) - 0.5f);
                        if (axis.sqrMagnitude > 1e-6f)
                            vel = Quaternion.AngleAxis(maxAng, axis.normalized) * vel;
                    }
                    Vector3 move = ___ObjectMove * p.Inert;
                    p.PrevPosition = p.Position + move;
                    p.Position += vel * (1f - p.Damping) + totalForce + move;
                }
                else
                {
                    p.PrevPosition = p.Position;
                    p.Position = p.Transform.position;
                }
            }
            return false;
        }
    }
}
