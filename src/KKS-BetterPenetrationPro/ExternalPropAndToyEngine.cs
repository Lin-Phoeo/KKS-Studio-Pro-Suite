using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Studio;
using UnityEngine;

namespace BetterPenetrationPro
{
    /// <summary>
    /// v5.0 Extension Engine:
    /// 1. True KKS-native transparent glossy shader (Koikano/main_clothes_alpha + lilToonLiteTransparent + Legacy Diffuse fallback) — NEVER black!
    /// 2. Live Skinned Condom (6 real styles) + Studio Catalog 3D Condom 1~4 spawner + UncensorSelector BP Penis hot-switcher!
    /// 3. Onahole / Tenga Simulator: 1-click spawn real Studio Tenga 3D models OR 3 built-in translucent silicone sleeves OR bind any scene item, with 4 stroke patterns!
    /// 4. External Penis / Dildo Engine: full scene item picker (switch freely between any item!) + 1-click spawn Magic Johnson / Strapon / Tentacle + 7-bone shaft1..shaft7 curved bending!
    /// </summary>
    internal class ExternalPropAndToyEngine
    {
        private static Texture2D _latexTex;
        private static Texture2D GetLatexTex()
        {
            if (_latexTex != null) return _latexTex;
            // 64x64 procedural wet latex sheen texture (crystal translucent body + crisp wet specular highlight bands + base rolled ring)
            const int w = 64, h = 64;
            _latexTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    // Dual crisp wet specular highlight bands wrapping around cylinder
                    float h1 = Mathf.Pow(Mathf.Max(0f, Mathf.Cos((u - 0.22f) * Mathf.PI * 2f)), 18f);
                    float h2 = Mathf.Pow(Mathf.Max(0f, Mathf.Cos((u - 0.74f) * Mathf.PI * 2f)), 24f) * 0.75f;
                    float sheen = Mathf.Clamp01(h1 + h2);
                    // Rolled latex ring near base (v < 0.09)
                    float ring = v < 0.09f ? Mathf.Sin((v / 0.09f) * Mathf.PI) * 0.45f : 0f;
                    float c = Mathf.Lerp(0.86f, 1.0f, sheen);
                    // Transparent base (0.48) + bright glossy highlight peaks (1.0) so skin shows clearly underneath!
                    float a = Mathf.Clamp01(0.48f + 0.52f * sheen + ring);
                    px[y * w + x] = new Color(c, c, c, a);
                }
            }
            _latexTex.SetPixels(px);
            _latexTex.Apply();
            return _latexTex;
        }

        /// <summary>
        /// Creates a guaranteed NON-BLACK, TRUE-TRANSLUCENT, angle-independent glossy latex material
        /// (Sprites/Default -> Unlit/Transparent) so backlit/under-thigh shots NEVER turn dark or black!
        /// </summary>
        private static Material CreateKksTranslucentMaterial(Color tint, float gloss, int renderQueue)
        {
            var loaded = Resources.FindObjectsOfTypeAll<Shader>();
            string[] preferred =
            {
                "Sprites/Default",
                "Unlit/Transparent",
                "UI/Default",
                "lilToonLiteTransparent",
                "Legacy Shaders/Transparent/Diffuse"
            };
            Shader sh = null;
            foreach (var name in preferred)
            {
                sh = Shader.Find(name) ?? loaded.FirstOrDefault(s => s != null && s.isSupported && s.name == name);
                if (sh != null && sh.isSupported) break;
            }
            if (sh == null) sh = Shader.Find("UI/Default");

            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            mat.renderQueue = renderQueue;
            ApplyKksTranslucentProps(mat, tint, gloss);
            return mat;
        }

        private static void ApplyKksTranslucentProps(Material mat, Color tint, float gloss)
        {
            if (mat == null) return;
            var tex = GetLatexTex();
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            float bright = Mathf.Lerp(0.88f, 1.08f, gloss);
            Color c = new Color(Mathf.Clamp01(tint.r * bright), Mathf.Clamp01(tint.g * bright), Mathf.Clamp01(tint.b * bright), Mathf.Clamp(tint.a, 0.12f, 0.85f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        // ==================== STUDIO CATALOG SPAWNER ====================
        public OCIItem SpawnStudioItem(int group, int category, int itemId, string displayName)
        {
            try
            {
                var item = AddObjectItem.Add(group, category, itemId);
                if (item != null && item.treeNodeObject != null && !string.IsNullOrEmpty(displayName))
                    item.treeNodeObject.textName = displayName;
                return item;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BP Pro] SpawnStudioItem({group},{category},{itemId}) failed: {ex.Message}");
                return null;
            }
        }

        // ==================== UNCENSORSELECTOR PENIS SWITCHER ====================
        public string[] GetAvailableBpPenisGuids()
        {
            return new[]
            {
                "animal42069.BP_SAC_Dong",
                "animal42069.BP_SoS",
                "animal42069.BP_Cartoon",
                "animal42069.BP_Bubblegum"
            };
        }

        public string SwitchMaleBpPenis(ChaControl male, string targetKeyword)
        {
            if (male == null) return "未检测到男角色";
            try
            {
                var usType = AccessTools.TypeByName("KK_Plugins.UncensorSelector");
                var ctrlType = usType?.GetNestedType("UncensorSelectorController", AccessTools.all);
                if (ctrlType == null) return "未找到 UncensorSelector 插件";
                var ctrl = male.GetComponent(ctrlType);
                if (ctrl == null) return "角色未挂载 UncensorSelectorController";

                // Discover exact installed penis GUID matching keyword from UncensorSelector.PenisList
                var listField = AccessTools.Field(usType, "PenisList");
                string matchedGuid = null;
                string matchedName = null;
                if (listField?.GetValue(null) is System.Collections.IEnumerable list)
                {
                    foreach (var entry in list)
                    {
                        if (entry == null) continue;
                        string dn = Convert.ToString(AccessTools.Field(entry.GetType(), "DisplayName")?.GetValue(entry) ?? "");
                        string guid = Convert.ToString(AccessTools.Field(entry.GetType(), "PenisGUID")?.GetValue(entry) ?? "");
                        if (dn.IndexOf(targetKeyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            guid.IndexOf(targetKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matchedGuid = guid;
                            matchedName = dn;
                            break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(matchedGuid))
                    return $"未在已装无码包中找到匹配 '{targetKeyword}' 的 BP 阳具";

                AccessTools.Property(ctrlType, "PenisGUID")?.SetValue(ctrl, matchedGuid, null);
                AccessTools.Method(ctrlType, "ReloadCharacterPenis")?.Invoke(ctrl, null);
                return $"已将角色阳具热切换为：{matchedName}";
            }
            catch (Exception ex) { return "切换阳具失败：" + ex.Message; }
        }

        // ==================== 1. LIVE SKINNED CONDOM (FIXED NON-BLACK!) ====================
        public bool CondomEnabled { get; private set; }
        public int CondomStyleIdx = 0; // 0=001超薄透明, 1=经典乳白, 2=樱花粉嫩, 3=冰蓝润透, 4=黑丝情趣半透, 5=金润油亮
        public float CondomThicknessMm = 0.55f;
        public float CondomOpacity = 0.32f;
        public float CondomGloss = 0.92f;

        private GameObject _condomGo;
        private Mesh _condomMesh;
        private Material _condomMat;
        private ChaControl _condomMale;

        public string SetCondomEnabled(ChaControl male, bool enable)
        {
            RemoveCondom();
            if (!enable) return "已摘除避孕套（恢复裸体原生阳具）";
            if (male == null) return "未检测到男角色";

            var danSmr = male.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(s => s.name == "o_dankon" && s.sharedMesh != null);
            if (danSmr == null) return "当前男角色未找到 o_dankon 网格";

            danSmr.gameObject.SetActive(true);
            danSmr.enabled = true;

            _condomMesh = UnityEngine.Object.Instantiate(danSmr.sharedMesh);
            _condomMesh.name = "BPPro_CondomMesh";
            InflateMeshAlongNormals(_condomMesh, CondomThicknessMm * 0.001f);

            _condomGo = new GameObject("BPPro_CondomOverlay");
            _condomGo.transform.SetParent(danSmr.transform.parent, false);
            _condomGo.transform.localPosition = danSmr.transform.localPosition;
            _condomGo.transform.localRotation = danSmr.transform.localRotation;
            _condomGo.transform.localScale = danSmr.transform.localScale;
            _condomGo.layer = danSmr.gameObject.layer;

            var smr = _condomGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = _condomMesh;
            smr.bones = danSmr.bones;
            smr.rootBone = danSmr.rootBone;
            smr.updateWhenOffscreen = true;

            _condomMat = CreateKksTranslucentMaterial(GetCondomTint(), CondomGloss, 3015);
            smr.sharedMaterial = _condomMat;

            _condomMale = male;
            CondomEnabled = true;
            return $"已穿戴动态乳胶套（Shader: {_condomMat.shader.name} · 真半透明反光）";
        }

        private Color GetCondomTint()
        {
            float a = Mathf.Clamp(CondomOpacity, 0.08f, 0.85f);
            switch (CondomStyleIdx)
            {
                case 1: return new Color(0.97f, 0.95f, 0.92f, Mathf.Clamp(a + 0.14f, 0.15f, 0.88f)); // 经典乳白
                case 2: return new Color(1.00f, 0.72f, 0.84f, Mathf.Clamp(a + 0.06f, 0.12f, 0.82f)); // 樱花粉嫩
                case 3: return new Color(0.70f, 0.90f, 1.00f, Mathf.Clamp(a + 0.05f, 0.12f, 0.82f)); // 冰蓝润透
                case 4: return new Color(0.24f, 0.22f, 0.28f, Mathf.Clamp(a + 0.10f, 0.15f, 0.78f)); // 黑丝情趣半透
                case 5: return new Color(1.00f, 0.88f, 0.58f, Mathf.Clamp(a + 0.05f, 0.12f, 0.80f)); // 金润油亮
                default: return new Color(0.98f, 0.98f, 1.00f, a);                                   // 001 超薄透明
            }
        }

        public void ApplyCondomVisuals()
        {
            if (_condomMat != null) ApplyKksTranslucentProps(_condomMat, GetCondomTint(), CondomGloss);
        }

        public void RebuildCondomThickness()
        {
            if (!CondomEnabled || _condomMale == null) return;
            SetCondomEnabled(_condomMale, true);
        }

        private static void InflateMeshAlongNormals(Mesh m, float meters)
        {
            var verts = m.vertices;
            var norms = m.normals;
            if (norms == null || norms.Length != verts.Length) { m.RecalculateNormals(); norms = m.normals; }
            for (int i = 0; i < verts.Length; i++) verts[i] += norms[i] * meters;
            m.vertices = verts;
            m.RecalculateBounds();
        }

        public void RemoveCondom()
        {
            if (_condomGo != null) UnityEngine.Object.Destroy(_condomGo);
            if (_condomMesh != null) UnityEngine.Object.Destroy(_condomMesh);
            if (_condomMat != null) UnityEngine.Object.Destroy(_condomMat);
            _condomGo = null; _condomMesh = null; _condomMat = null; _condomMale = null;
            CondomEnabled = false;
        }

        // ==================== 2. ONAHOLE / TENGA SIMULATOR ====================
        public bool OnaholeActive { get; private set; }
        public int OnaholeSleeveStyle = 0; // 0=透明水晶杯, 1=粉嫩名器杯, 2=酷黑磨砂杯
        public int OnaholeRhythmMode = 0;  // 0=匀速往复, 1=慢进快出, 2=快进慢出, 3=渐强高潮加速, 4=手动滑条
        public float OnaholeSpeedHz = 1.6f;
        public float OnaholeStrokeRange = 0.72f;
        public float OnaholeManualPos = 0.5f;
        public float OnaholeSqueeze = 0.48f;
        public string OnaholeSourceName { get; private set; } = "未启用";

        private GameObject _sleeveGo;
        private Material _sleeveMat;
        private Transform _externalSleeveTr;
        private Vector3 _externalSleeveOrigScale = Vector3.one;
        private Transform _danBaseTr, _danTipTr, _danMidTr;
        private Vector3 _danMidOrigScale = Vector3.one;
        private float _strokePhase = 0f;
        private float _climaxRamp = 0f;

        public string StartOnaholeWithCatalogTenga(ChaControl male, bool propVariant)
        {
            if (male == null) return "未检测到男角色";
            var item = propVariant
                ? SpawnStudioItem(9005, 9004, 100054999, "Tenga 飞机杯 (Prop)")
                : SpawnStudioItem(5, 22, 100007855, "Tenga 飞机杯");
            if (item == null) return "从目录生成 Tenga 模型失败，请确认 [Augh] Tenga mod 已加载";
            return StartOnaholeOnItem(male, item);
        }

        public string StartOnaholeOnItem(ChaControl male, OCIItem item)
        {
            StopOnahole();
            if (male == null) return "未检测到男角色";
            if (!BindMaleDanChain(male)) return "未找到男角色阳具骨骼链";

            if (item != null)
            {
                item.treeNodeObject?.SetVisible(true);
                _externalSleeveTr = item.objectItem != null ? item.objectItem.transform : item.guideObject?.transformTarget;
                if (_externalSleeveTr != null)
                {
                    _externalSleeveOrigScale = _externalSleeveTr.localScale;
                    OnaholeSourceName = $"3D 道具：{item.treeNodeObject?.textName ?? "杯体"}";
                    OnaholeActive = true;
                    return $"已将 [{item.treeNodeObject?.textName}] 套载到阳具上并启动交互";
                }
            }
            return StartOnaholeBuiltIn(male, OnaholeSleeveStyle);
        }

        public string StartOnaholeBuiltIn(ChaControl male, int styleIdx)
        {
            StopOnahole();
            if (male == null) return "未检测到男角色";
            if (!BindMaleDanChain(male)) return "未找到男角色阳具骨骼链";

            OnaholeSleeveStyle = styleIdx;
            _sleeveGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            _sleeveGo.name = "BPPro_SiliconeOnahole";
            UnityEngine.Object.Destroy(_sleeveGo.GetComponent<Collider>());

            _sleeveMat = CreateKksTranslucentMaterial(GetSleeveTint(styleIdx), 0.88f, 3020);
            _sleeveGo.GetComponent<Renderer>().sharedMaterial = _sleeveMat;

            string[] names = { "透明水晶贯通杯", "粉嫩肉感名器杯", "酷黑磨砂飞机杯" };
            OnaholeSourceName = "内置：" + names[Mathf.Clamp(styleIdx, 0, 2)];
            OnaholeActive = true;
            return $"已挂载 {OnaholeSourceName}（真半透明高光）";
        }

        public void UpdateOnaholeStyle(int styleIdx)
        {
            OnaholeSleeveStyle = styleIdx;
            if (_sleeveMat != null) ApplyKksTranslucentProps(_sleeveMat, GetSleeveTint(styleIdx), 0.88f);
        }

        private static Color GetSleeveTint(int idx)
        {
            switch (idx)
            {
                case 1: return new Color(1.00f, 0.70f, 0.82f, 0.54f); // 粉嫩肉感
                case 2: return new Color(0.24f, 0.25f, 0.30f, 0.72f); // 酷黑磨砂
                default: return new Color(0.92f, 0.97f, 1.00f, 0.42f); // 透明水晶
            }
        }

        private bool BindMaleDanChain(ChaControl male)
        {
            var allTr = male.GetComponentsInChildren<Transform>(true);
            _danBaseTr = allTr.FirstOrDefault(t => t.name == "cm_J_dan101_00") ?? allTr.FirstOrDefault(t => t.name == "cm_J_dan100_00");
            _danTipTr = allTr.FirstOrDefault(t => t.name == "cm_J_dan109_00") ?? allTr.FirstOrDefault(t => t.name == "cm_J_dan108_00");
            _danMidTr = allTr.FirstOrDefault(t => t.name == "cm_J_dan104_00") ?? _danBaseTr;
            if (_danBaseTr == null || _danTipTr == null) return false;
            _danMidOrigScale = _danMidTr.localScale;
            return true;
        }

        public void StepOnahole()
        {
            if (!OnaholeActive || _danBaseTr == null || _danTipTr == null) return;
            Transform activeSleeve = _externalSleeveTr != null ? _externalSleeveTr : (_sleeveGo != null ? _sleeveGo.transform : null);
            if (activeSleeve == null) { StopOnahole(); return; }

            Vector3 p0 = _danBaseTr.position;
            Vector3 p1 = _danTipTr.position;
            Vector3 axis = p1 - p0;
            float len = Mathf.Max(0.08f, axis.magnitude);
            Vector3 dir = axis / len;

            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            float tNorm, strokeVel;

            if (OnaholeRhythmMode == 4) // 手动
            {
                tNorm = OnaholeManualPos;
                strokeVel = 0f;
            }
            else
            {
                float hz = OnaholeSpeedHz;
                if (OnaholeRhythmMode == 3) // 渐强高潮加速
                {
                    _climaxRamp = (_climaxRamp + dt * 0.14f) % 1f;
                    hz = OnaholeSpeedHz * (0.65f + 1.15f * _climaxRamp);
                }
                _strokePhase += dt * hz * Mathf.PI * 2f;
                float u = (_strokePhase / (Mathf.PI * 2f)) % 1f;
                if (u < 0f) u += 1f;

                float wave;
                if (OnaholeRhythmMode == 1) // 慢进快出
                    wave = u < 0.7f ? Mathf.SmoothStep(0f, 1f, u / 0.7f) : Mathf.SmoothStep(1f, 0f, (u - 0.7f) / 0.3f);
                else if (OnaholeRhythmMode == 2) // 快进慢出
                    wave = u < 0.3f ? Mathf.SmoothStep(0f, 1f, u / 0.3f) : Mathf.SmoothStep(1f, 0f, (u - 0.3f) / 0.7f);
                else
                    wave = 0.5f + 0.5f * Mathf.Sin(_strokePhase);

                tNorm = Mathf.Lerp(0.5f - OnaholeStrokeRange * 0.45f, 0.5f + OnaholeStrokeRange * 0.45f, wave);
                strokeVel = Mathf.Cos(_strokePhase) * hz;
            }

            activeSleeve.SetPositionAndRotation(Vector3.Lerp(p0, p1, tNorm), Quaternion.FromToRotation(Vector3.up, dir));

            float stretch = 1f + Mathf.Clamp(strokeVel * 0.055f * OnaholeSqueeze, -0.15f, 0.15f);
            float radial = 1f / Mathf.Sqrt(Mathf.Max(0.7f, stretch));
            if (_externalSleeveTr != null)
            {
                _externalSleeveTr.localScale = new Vector3(_externalSleeveOrigScale.x * radial, _externalSleeveOrigScale.y * stretch, _externalSleeveOrigScale.z * radial);
            }
            else if (_sleeveGo != null)
            {
                float r = 0.044f * (1.12f - 0.18f * OnaholeSqueeze) * radial;
                _sleeveGo.transform.localScale = new Vector3(r, len * 0.44f * stretch, r);
            }

            if (_danMidTr != null)
            {
                float girthPulse = 1f + 0.10f * OnaholeSqueeze * (0.5f + 0.5f * Mathf.Sin(_strokePhase + 1.2f));
                _danMidTr.localScale = new Vector3(_danMidOrigScale.x * girthPulse, _danMidOrigScale.y * girthPulse, _danMidOrigScale.z);
            }
        }

        public void StopOnahole()
        {
            if (_externalSleeveTr != null) _externalSleeveTr.localScale = _externalSleeveOrigScale;
            if (_danMidTr != null) _danMidTr.localScale = _danMidOrigScale;
            if (_sleeveGo != null) UnityEngine.Object.Destroy(_sleeveGo);
            if (_sleeveMat != null) UnityEngine.Object.Destroy(_sleeveMat);
            _sleeveGo = null; _sleeveMat = null; _externalSleeveTr = null;
            _danBaseTr = null; _danTipTr = null; _danMidTr = null;
            OnaholeActive = false;
            OnaholeSourceName = "未启用";
        }

        // ==================== 3. EXTERNAL ATTACHED PENIS / MULTI-BONE SPLINE SOLVER ====================
        public OCIItem BoundPropItem { get; private set; }
        public ItemFKCtrl BoundPropFkCtrl { get; private set; }
        public string BoundPropName { get; private set; } = "未绑定";
        public bool AutoAimBoundProp = true;
        public bool AllowSelfTarget = false;          // Default false (auto-picks partner); enable for smooth U-loop self-penetration!
        public bool EnableInternalSquish = true;      // Prevent extra-long props from poking out of bent backs/flanks/skulls!
        public bool ShowAimGizmo = false;             // Optional HideAndDontSave 3D aim line + base(green)/entry(pink) spheres for instant visual confirmation!
        public float PropMaxDepthRatio = 0.78f;       // 0.40..1.00 of true pelvis-to-mid-waist cavity (E -> waist02 -> mid(waist_f,waist_b))
        public float PropBendSmoothness = 0.65f;      // 0..1 natural C1 curve smoothness
        public float PropEntryOffsetXCm = 0.0f;       // -6..+6 cm fine entry left/right offset
        public float PropEntryOffsetYCm = 0.0f;       // -6..+6 cm fine entry up/down offset
        public float PropEntryOffsetZCm = 0.0f;       // -6..+6 cm fine entry front/back offset
        public float PropSelfLoopRadiusCm = 7.5f;     // 4..16 cm teardrop U-loop radius for self-penetration
        public int BoundPropTargetMode = 1;           // 0=Off, 1=Vaginal, 2=Anal, 3=Oral
        public float BoundPropDepthCm { get; private set; }
        public float BoundPropVelCmS { get; private set; }
        public float BoundPropTotalLenCm { get; private set; }
        public float BoundPropDistCm { get; private set; }
        public float BoundPropSquishPct { get; private set; } = 100f;
        public string BoundPropPhase { get; private set; } = "待机";
        public string BoundPropModeTag { get; private set; } = "未绑定";
        public bool HasArticulatedShaft { get; private set; }
        public int BoundPropBoneCount => _propShaftBones.Count;
        public ChaControl PreferredTargetFemale;
        public string BoundPropTargetName => _propTargetFemale?.fileParam?.fullname?.Trim() ?? "待锁定";
        public ChaControl BoundPropOwner => GetPropOwnerChara(BoundPropItem);
        public bool IsSelfTargetBlocked { get; private set; }
        public bool IsActivelyControllingShaft =>
            BoundPropItem != null && AutoAimBoundProp && BoundPropTargetMode > 0 && HasArticulatedShaft &&
            _propTargetFemale != null && _propRestCaptured && _propActiveSolveLastFrame;

        private bool _propActiveSolveLastFrame;
        private readonly List<DynamicBone> _pausedPropShaftDbs = new List<DynamicBone>(8);
        private readonly List<Behaviour> _pausedPropAnimators = new List<Behaviour>(4);
        private readonly HashSet<Transform> _propShaftBoneSet = new HashSet<Transform>();
        private Transform _propBaseAnchor;
        private Quaternion _propBaseAnchorRestLocalRot = Quaternion.identity;
        private Quaternion _propBaseAnchorInvRestFrame = Quaternion.identity;
        private Quaternion _propBaseAnchorSolvedWorldRot = Quaternion.identity;
        private bool _propBaseAnchorSolved;
        private bool _loggedPreRenderDiag;
        private float _tipLocalOffset;
        private bool _hasMeshTip;

        public bool IsLockedShaftBone(Transform t) => t != null && (_propShaftBoneSet.Contains(t) || t == _propBaseAnchor);
        public bool OwnsDynamicBone(DynamicBone db) => IsActivelyControllingShaft && db != null && _pausedPropShaftDbs.Contains(db);

        public static ChaControl GetPropOwnerChara(OCIItem item)
        {
            if (item == null) return null;
            if (item.objectItem != null)
            {
                var ch = item.objectItem.GetComponentInParent<ChaControl>();
                if (ch != null) return ch;
            }
            try
            {
                var cur = item.treeNodeObject?.parent;
                var dicInfo = Studio.Studio.Instance?.dicInfo;
                while (cur != null && dicInfo != null)
                {
                    if (dicInfo.TryGetValue(cur, out var oci) && oci is OCIChar oc && oc.charInfo != null)
                        return oc.charInfo;
                    cur = cur.parent;
                }
            }
            catch { }
            return null;
        }

        public void SetBoundPropTargetFemale(ChaControl target)
        {
            PreferredTargetFemale = target;
            if (BoundPropItem != null)
            {
                Transform root = BoundPropItem.objectItem != null ? BoundPropItem.objectItem.transform : BoundPropItem.guideObject?.transformTarget;
                if (root != null) AttachPropCollidersToNearestFemale(root.position);
            }
        }

        public void SetAllowSelfTarget(bool allow)
        {
            if (AllowSelfTarget == allow) return;
            AllowSelfTarget = allow;
            if (BoundPropItem != null)
            {
                Transform root = BoundPropItem.objectItem != null ? BoundPropItem.objectItem.transform : BoundPropItem.guideObject?.transformTarget;
                if (root != null) AttachPropCollidersToNearestFemale(root.position);
            }
        }

        private readonly List<GameObject> _propColliderHosts = new List<GameObject>(8);
        private readonly List<DynamicBoneCollider> _propColliders = new List<DynamicBoneCollider>(8);
        private readonly List<DynamicBone> _attachedFemaleDbs = new List<DynamicBone>(16);
        private readonly List<Transform> _propShaftBones = new List<Transform>(16);
        private readonly List<Quaternion> _propShaftRestLocalRot = new List<Quaternion>(16);
        private readonly List<Vector3> _propShaftRestLocalPos = new List<Vector3>(16);
        private readonly List<Vector3> _propShaftRestLocalScale = new List<Vector3>(16);
        private readonly List<PenetrationCurveSolver.Vec3> _propShaftRestLocalDir = new List<PenetrationCurveSolver.Vec3>(16);
        private readonly List<PenetrationCurveSolver.Vec3> _propShaftRestLocalUp = new List<PenetrationCurveSolver.Vec3>(16);
        private PenetrationCurveSolver.Quat[] _propShaftInvRestFrames;
        private float[] _propSegLensScratch;
        private PenetrationCurveSolver.Vec3[] _propJointPosScratch;
        private PenetrationCurveSolver.Quat[] _propWorldRotScratch;
        private float[] _propDesiredScaleScratch;
        private readonly PenetrationCurveSolver.Vec3[] _propCanalWaypointsScratch = new PenetrationCurveSolver.Vec3[4];
        private readonly PenetrationCurveSolver.Vec3[] _propPolylineScratch = new PenetrationCurveSolver.Vec3[PenetrationCurveSolver.PolylineCapacity];

        private Vector3 _propLocalAxis = Vector3.up;
        private Quaternion _propRigidRestLocalRot = Quaternion.identity;
        private bool _propRigidRestCaptured;
        private float _propPrevDepth, _propSmoothVel, _propAxialOffset;
        private ChaControl _propTargetFemale;
        private Transform _propVagRoot, _propAnaRoot, _propOralRoot;
        private Transform _propInnerPelvis, _propWaist02, _propWaistFront, _propWaistBack, _propSpine01, _propInnerHead, _propNeck, _propSpine03;
        private Vector3 _propVagRestLocal, _propAnaRestLocal, _propOralRestLocal;
        private bool _propRestCaptured;

        private static readonly string[] PenisPropHints = { "johnson", "penis", "peen", "dick", "dong", "dildo", "strap", "cock", "futa", "chinko", "阳具", "肉棒" };
        private static readonly string[] ExcludedBoneHints = { "ball", "testicle", "scrotum", "tama", "crease", "hip", "thigh", "belt", "harness", "strap", "collar", "ring", "cum", "liquid", "bppro_" };

        public List<OCIItem> ListScenePropCandidates(bool includeAll)
        {
            var res = new List<OCIItem>();
            if (Studio.Studio.Instance == null) return res;
            string[] skip = { "light", "vignette", "color correction", "bloom", "fog", "map", "sky", "camera", "effect", "shadow", "阴影", "depth of field", "镜子", "球(通常", "球(角色", "room", "sofa", "modmap", "fx" };
            foreach (var kv in Studio.Studio.Instance.dicObjectCtrl)
            {
                if (kv.Value is OCIItem it && it.treeNodeObject != null)
                {
                    string n = (it.treeNodeObject.textName ?? "").ToLowerInvariant();
                    if (!includeAll && skip.Any(s => n.Contains(s))) continue;
                    res.Add(it);
                }
            }
            // Prioritize penis/dildo props & props mounted on a character at the very top!
            res.Sort((a, b) =>
            {
                int Score(OCIItem x)
                {
                    string n = (x.treeNodeObject?.textName ?? "").ToLowerInvariant();
                    int s = PenisPropHints.Any(k => n.Contains(k)) ? 100 : 0;
                    if (GetPropOwnerChara(x) != null) s += 30;
                    return s;
                }
                return Score(b).CompareTo(Score(a));
            });
            return res;
        }

        private static bool IsExcludedShaftBoneName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string low = name.ToLowerInvariant();
            for (int i = 0; i < ExcludedBoneHints.Length; i++)
                if (low.Contains(ExcludedBoneHints[i])) return true;
            return false;
        }

        /// <summary>
        /// Universal multi-bone penis/dildo/tentacle shaft chain discovery:
        /// 1) Exact shaft1..shaftN (Magic Johnson A~E)
        /// 2) Longest non-scrotum kinematic parent->child chain among SkinnedMeshRenderer bones / FK bones / child transforms
        ///    (supports Horse Cock DEF-Shaft_01..07, Bad Dragon joint_01..15, Tentacle bend_001..006, FutaBoy cm_J_dan*, Double Dildo, etc.)
        /// </summary>
        private static List<Transform> DiscoverArticulatedShaftChain(OCIItem item, Transform root)
        {
            var allTr = root.GetComponentsInChildren<Transform>(true);

            // Fast exact match for Magic Johnson / shaft1..shaftN rigs
            var exactShaft = new List<Transform>(10);
            for (int b = 1; b <= 16; b++)
            {
                var sb = allTr.FirstOrDefault(t => t != null && t.name.Equals($"shaft{b}", StringComparison.OrdinalIgnoreCase));
                if (sb != null) exactShaft.Add(sb);
                else if (exactShaft.Count > 0) break;
            }
            if (exactShaft.Count >= 3 && ValidateParentChildChain(exactShaft))
                return exactShaft;

            // Collect candidate bones (prefer real skinned bones + FK bones first!)
            var candidateSet = new HashSet<Transform>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.bones == null) continue;
                for (int i = 0; i < smr.bones.Length; i++)
                {
                    var b = smr.bones[i];
                    if (b != null && b != root && b.IsChildOf(root) && !IsExcludedShaftBoneName(b.name))
                        candidateSet.Add(b);
                }
            }
            if (item?.listBones != null)
            {
                for (int i = 0; i < item.listBones.Count; i++)
                {
                    var t = item.listBones[i]?.guideObject?.transformTarget;
                    if (t != null && t != root && t.IsChildOf(root) && !IsExcludedShaftBoneName(t.name))
                        candidateSet.Add(t);
                }
            }
            if (candidateSet.Count < 3)
            {
                for (int i = 0; i < allTr.Length; i++)
                {
                    var t = allTr[i];
                    if (t != null && t != root && !IsExcludedShaftBoneName(t.name))
                        candidateSet.Add(t);
                }
            }

            // Find the longest strictly-connected parent->child chain with non-zero segment lengths (root-most to tip!)
            List<Transform> bestChain = new List<Transform>();
            float bestLen = 0f;
            foreach (var leaf in candidateSet)
            {
                var chain = new List<Transform>(16);
                var cur = leaf;
                while (cur != null && cur != root)
                {
                    if (IsExcludedShaftBoneName(cur.name)) { chain.Clear(); break; }
                    if (candidateSet.Contains(cur))
                    {
                        if (chain.Count == 0 || Vector3.Distance(cur.position, chain[chain.Count - 1].position) > 0.002f)
                            chain.Add(cur);
                    }
                    cur = cur.parent;
                }
                if (chain.Count < 3) continue;
                chain.Reverse(); // base -> tip

                // Drop non-contiguous root wrapper if its distance to next bone is tiny or it's an obvious root container
                while (chain.Count >= 4 && chain[0].name.ToLowerInvariant().Contains("root"))
                    chain.RemoveAt(0);

                if (!ValidateParentChildChain(chain)) continue;
                float totalL = 0f;
                for (int i = 0; i < chain.Count - 1; i++)
                    totalL += Vector3.Distance(chain[i].position, chain[i + 1].position);

                if (chain.Count > bestChain.Count || (chain.Count == bestChain.Count && totalL > bestLen))
                {
                    bestChain = chain;
                    bestLen = totalL;
                }
            }
            return bestChain;
        }

        private static bool ValidateParentChildChain(List<Transform> chain)
        {
            if (chain == null || chain.Count < 3) return false;
            for (int i = 0; i < chain.Count - 1; i++)
            {
                if (chain[i] == null || chain[i + 1] == null) return false;
                if (!chain[i + 1].IsChildOf(chain[i])) return false;
                if (Vector3.Distance(chain[i].position, chain[i + 1].position) < 0.001f) return false;
            }
            return true;
        }

        public string BindSpecificItem(OCIItem chosen, float tightWrapRadiusMm)
        {
            UnbindProp();
            if (chosen == null) return "道具无效";

            BoundPropItem = chosen;
            BoundPropFkCtrl = chosen.itemFKCtrl;
            BoundPropName = chosen.treeNodeObject?.textName ?? "未命名道具";
            chosen.treeNodeObject?.SetVisible(true);

            Transform root = chosen.objectItem != null ? chosen.objectItem.transform : chosen.guideObject?.transformTarget;
            if (root == null) return "道具根节点无效";

            // 1) Universal articulated bone chain discovery FIRST (before pausing DynamicBones!)
            _propShaftBones.Clear();
            _propShaftBoneSet.Clear();
            _propShaftRestLocalRot.Clear();
            _propShaftRestLocalPos.Clear();
            _propShaftRestLocalScale.Clear();
            _propShaftRestLocalDir.Clear();
            _propShaftRestLocalUp.Clear();

            var discovered = DiscoverArticulatedShaftChain(chosen, root);
            if (discovered.Count >= 3)
            {
                _propShaftBones.AddRange(discovered);
                int n = _propShaftBones.Count;
                _propShaftInvRestFrames = new PenetrationCurveSolver.Quat[n];
                _propSegLensScratch = new float[n - 1];
                _propJointPosScratch = new PenetrationCurveSolver.Vec3[n];
                _propWorldRotScratch = new PenetrationCurveSolver.Quat[n];
                _propDesiredScaleScratch = new float[n];

                for (int i = 0; i < n; i++)
                {
                    var b = _propShaftBones[i];
                    _propShaftBoneSet.Add(b);
                    _propShaftRestLocalRot.Add(b.localRotation);
                    _propShaftRestLocalPos.Add(b.localPosition);
                    _propShaftRestLocalScale.Add(b.localScale);

                    Vector3 lDir;
                    if (i < n - 1)
                    {
                        lDir = b.InverseTransformPoint(_propShaftBones[i + 1].position);
                        lDir = lDir.sqrMagnitude > 1e-8f ? lDir.normalized : Vector3.forward;
                    }
                    else
                    {
                        lDir = _propShaftRestLocalDir[i - 1];
                    }
                    PenetrationCurveSolver.Vec3 vDir = lDir;
                    PenetrationCurveSolver.Vec3 vUp = PenetrationCurveSolver.OrthogonalizeUp(vDir, new PenetrationCurveSolver.Vec3(0f, 1f, 0f));
                    _propShaftRestLocalDir.Add(vDir);
                    _propShaftRestLocalUp.Add(vUp);
                    _propShaftInvRestFrames[i] = PenetrationCurveSolver.Quat.LookRotation(vDir, vUp).Inverse;
                }
            }
            HasArticulatedShaft = _propShaftBones.Count >= 3;
            _tipLocalOffset = 0f;
            _hasMeshTip = false;
            _propBaseAnchor = null;
            _propBaseAnchorSolved = false;
            _loggedPreRenderDiag = false;
            if (HasArticulatedShaft)
            {
                MeasureSkinTip(root);
                Transform pAnc = _propShaftBones[0].parent;
                // Prefer outer rig wrapper (e.g. nice_cock_root_bro) when it is still strictly inside item root
                // so legsCrease + shaftRoot + scrotum rotate seamlessly together with zero crease tearing!
                if (pAnc != null && pAnc.parent != null && pAnc.parent != root && pAnc.parent.IsChildOf(root))
                    pAnc = pAnc.parent;
                if (pAnc != null && pAnc != root && pAnc.IsChildOf(root))
                {
                    _propBaseAnchor = pAnc;
                    _propBaseAnchorRestLocalRot = pAnc.localRotation;
                    Vector3 ancFwd = pAnc.InverseTransformDirection(_propShaftBones[1].position - _propShaftBones[0].position);
                    ancFwd = ancFwd.sqrMagnitude > 1e-8f ? ancFwd.normalized : Vector3.forward;
                    Vector3 ancUp = Vector3.ProjectOnPlane(Vector3.up, ancFwd);
                    if (ancUp.sqrMagnitude < 1e-5f) ancUp = Vector3.ProjectOnPlane(Vector3.right, ancFwd);
                    ancUp = ancUp.normalized;
                    _propBaseAnchorInvRestFrame = Quaternion.Inverse(Quaternion.LookRotation(ancFwd, ancUp));
                }
                // Pause any Animator attached to the prop itself so Unity's animation clip never resets shaft bones every frame!
                if (chosen.objectItem != null)
                {
                    foreach (var beh in chosen.objectItem.GetComponentsInChildren<Behaviour>(true))
                    {
                        if (beh != null && beh.enabled && beh.GetType().Name == "Animator")
                        { beh.enabled = false; _pausedPropAnimators.Add(beh); }
                    }
                }
            }

            // 2) Only pause DynamicBones whose m_Root actually intersects our discovered shaft chain
            //    (strictly preserving scrotum/testicles AND any unrelated attachment DynamicBones!).
            if (HasArticulatedShaft && chosen.objectItem != null)
            {
                foreach (var db in chosen.objectItem.GetComponentsInChildren<DynamicBone>(true))
                {
                    if (db == null || !db.enabled) continue;
                    Transform dbRoot = db.m_Root != null ? db.m_Root : db.transform;
                    string rn = dbRoot.name.ToLowerInvariant();
                    if (rn.Contains("ball") || rn.Contains("testicle") || rn.Contains("scrotum") || rn.Contains("tama")) continue;
                    bool hitsShaft = false;
                    for (int bi = 0; bi < _propShaftBones.Count; bi++)
                    {
                        var sb = _propShaftBones[bi];
                        if (sb == dbRoot || sb.IsChildOf(dbRoot) || dbRoot.IsChildOf(sb))
                        { hitsShaft = true; break; }
                    }
                    if (!hitsShaft) continue;
                    db.enabled = false;
                    _pausedPropShaftDbs.Add(db);
                }
            }

            float worldR = Mathf.Clamp(tightWrapRadiusMm * 0.001f, 0.005f, 0.018f);

            if (HasArticulatedShaft)
            {
                // Attach smooth gapless DynamicBoneColliders along up to 6 articulated shaft bones!
                int n = _propShaftBones.Count;
                int maxCols = Mathf.Min(6, n - 1);
                var picked = new HashSet<int>();
                for (int c = 0; c < maxCols; c++)
                {
                    int idx = maxCols == 1 ? (n - 1) : Mathf.RoundToInt(Mathf.Lerp(1, n - 1, (float)c / (maxCols - 1)));
                    idx = Mathf.Clamp(idx, 1, n - 1);
                    if (!picked.Add(idx)) continue;
                    var bone = _propShaftBones[idx];
                    var go = new GameObject($"BPPro_ShaftCol_{idx}");
                    go.transform.SetParent(bone, false);
                    var col = go.AddComponent<DynamicBoneCollider>();
                    float s = Mathf.Max(0.001f, Mathf.Abs(bone.lossyScale.x));
                    col.m_Radius = worldR / s;
                    _propColliderHosts.Add(go);
                    _propColliders.Add(col);
                }
            }
            else
            {
                _propRigidRestLocalRot = root.localRotation;
                _propRigidRestCaptured = true;
                var rends = root.GetComponentsInChildren<Renderer>(true);
                Bounds localB = new Bounds(Vector3.zero, new Vector3(0.03f, 0.16f, 0.03f));
                bool hasB = false;
                float scaleNorm = Mathf.Max(0.001f, Mathf.Abs(root.lossyScale.x));
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    Vector3 c = root.InverseTransformPoint(r.bounds.center);
                    Vector3 ls = (r.bounds.extents * 2f) / scaleNorm;
                    if (!hasB) { localB = new Bounds(c, ls); hasB = true; }
                    else localB.Encapsulate(new Bounds(c, ls));
                }
                Vector3 sz = localB.size;
                float lenLocal;
                if (sz.y >= sz.x && sz.y >= sz.z) { _propLocalAxis = Vector3.up; lenLocal = sz.y; }
                else if (sz.z >= sz.x && sz.z >= sz.y) { _propLocalAxis = Vector3.forward; lenLocal = sz.z; }
                else { _propLocalAxis = Vector3.right; lenLocal = sz.x; }
                Vector3 baseLocal = localB.center - _propLocalAxis * (lenLocal * 0.45f);

                for (int i = 0; i < 4; i++)
                {
                    var go = new GameObject($"BPPro_PropCol_{i}");
                    go.transform.SetParent(root, false);
                    go.transform.localPosition = baseLocal + _propLocalAxis * (lenLocal * (0.25f + 0.22f * i));
                    var col = go.AddComponent<DynamicBoneCollider>();
                    col.m_Radius = worldR / scaleNorm;
                    _propColliderHosts.Add(go);
                    _propColliders.Add(col);
                }
            }

            AttachPropCollidersToNearestFemale(root.position);
            return HasArticulatedShaft
                ? $"已绑定 [{BoundPropName}]（识别 {_propShaftBones.Count} 节软骨 · C1 贝塞尔曲线 + 防 FK 冲突 + 缩裹吸吮）"
                : $"已绑定刚体道具 [{BoundPropName}]（4 节点防破面碰撞体 + 缩裹吸吮）";
        }

        private static Transform FindBoneByPriority(Transform[] all, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string want = names[i];
                for (int j = 0; j < all.Length; j++)
                    if (all[j] != null && all[j].name == want) return all[j];
            }
            return null;
        }

        private static Transform FindVaginaEntryBone(ChaControl ch)
        {
            if (ch == null) return null;
            return FindBoneByPriority(ch.GetComponentsInChildren<Transform>(true), "cf_J_Vagina_root", "cf_d_kokan", "cf_j_kokan", "a_n_kokan");
        }

        private void AttachPropCollidersToNearestFemale(Vector3 propPos)
        {
            DetachPropCollidersFromFemale();
            IsSelfTargetBlocked = false;
            ChaControl owner = GetPropOwnerChara(BoundPropItem);
            ChaControl best = null;

            // 1. Honor explicitly selected receiver female first
            if (PreferredTargetFemale != null)
            {
                if (PreferredTargetFemale == owner && !AllowSelfTarget)
                {
                    IsSelfTargetBlocked = true;
                }
                else if (FindVaginaEntryBone(PreferredTargetFemale) != null)
                {
                    best = PreferredTargetFemale;
                }
            }

            // 2. Otherwise pick nearest partner female first; only fall back to self if AllowSelfTarget is ON!
            if (best == null && !IsSelfTargetBlocked)
            {
                float bestD = 12.0f;
                foreach (var ch in UnityEngine.Object.FindObjectsOfType<ChaControl>())
                {
                    if (ch == null || ch.sex != 1 || ch == owner) continue;
                    var vag = FindVaginaEntryBone(ch);
                    if (vag == null) continue;
                    float d = Vector3.Distance(propPos, vag.position);
                    if (d < bestD) { bestD = d; best = ch; }
                }
                if (best == null && AllowSelfTarget && owner != null && owner.sex == 1 && FindVaginaEntryBone(owner) != null)
                    best = owner;
            }

            if (best == null) return;
            var allTr = best.GetComponentsInChildren<Transform>(true);
            _propTargetFemale = best;
            _propVagRoot = FindBoneByPriority(allTr, "cf_J_Vagina_root", "cf_d_kokan", "cf_j_kokan", "a_n_kokan");
            _propAnaRoot = FindBoneByPriority(allTr, "cf_J_Ana_Root", "cf_j_ana", "cf_d_ana");
            _propOralRoot = FindBoneByPriority(allTr, "cf_J_MouthMove", "cf_J_MouthBase_s", "cf_J_MouthLow");
            _propInnerPelvis = FindBoneByPriority(allTr, "cf_j_waist01", "cf_j_hips");
            _propWaist02 = FindBoneByPriority(allTr, "cf_j_waist02");
            _propWaistFront = FindBoneByPriority(allTr, "a_n_waist_f");
            _propWaistBack = FindBoneByPriority(allTr, "a_n_waist_b");
            _propSpine01 = FindBoneByPriority(allTr, "cf_j_spine01");
            _propInnerHead = FindBoneByPriority(allTr, "cf_J_FaceBase", "cf_j_head");
            _propNeck = FindBoneByPriority(allTr, "cf_j_neck");
            _propSpine03 = FindBoneByPriority(allTr, "cf_j_spine03");

            if (_propVagRoot != null) _propVagRestLocal = _propVagRoot.localPosition;
            if (_propAnaRoot != null) _propAnaRestLocal = _propAnaRoot.localPosition;
            if (_propOralRoot != null) _propOralRestLocal = _propOralRoot.localPosition;
            _propRestCaptured = _propVagRoot != null || _propAnaRoot != null || _propOralRoot != null;

            foreach (var db in best.GetComponentsInChildren<DynamicBone>(true))
            {
                if (db == null || db.m_Root == null || db.m_Colliders == null) continue;
                if (db.m_Root.name.IndexOf("Vagina", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    db.m_Root.name.IndexOf("ana", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foreach (var c in _propColliders)
                        if (!db.m_Colliders.Contains(c)) db.m_Colliders.Add(c);
                    _attachedFemaleDbs.Add(db);
                }
            }
        }

        private bool _gizmoHasData;
        private Vector3 _gizmoBasePos, _gizmoEntryPos, _gizmoInnerPos;
        private Texture2D _gizmoWhiteTex;
        private GUIStyle _gizmoLabelStyle;

        private void DestroyAimGizmo()
        {
            _gizmoHasData = false;
            if (_gizmoWhiteTex != null) { UnityEngine.Object.Destroy(_gizmoWhiteTex); _gizmoWhiteTex = null; }
        }

        private void UpdateAimGizmo(Vector3 basePos, Vector3 entryPos, Vector3 innerPos)
        {
            if (!ShowAimGizmo) { _gizmoHasData = false; return; }
            _gizmoBasePos = basePos;
            _gizmoEntryPos = entryPos;
            _gizmoInnerPos = innerPos;
            _gizmoHasData = true;
        }

        private void EnsureGizmoUi()
        {
            if (_gizmoWhiteTex == null)
            {
                _gizmoWhiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                _gizmoWhiteTex.SetPixel(0, 0, Color.white);
                _gizmoWhiteTex.Apply();
            }
            if (_gizmoLabelStyle == null)
            {
                _gizmoLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Color.white }
                };
            }
        }

        private bool WorldToGui(Camera cam, Vector3 worldPos, out Vector2 guiPt)
        {
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0.01f) { guiPt = Vector2.zero; return false; }
            guiPt = new Vector2(sp.x, Screen.height - sp.y);
            return true;
        }

        private void DrawGuiLine(Vector2 a, Vector2 b, Color col, float width)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1f) return;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 prevM = GUI.matrix;
            Color prevC = GUI.color;
            GUI.color = col;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), _gizmoWhiteTex);
            GUI.matrix = prevM;
            GUI.color = prevC;
        }

        private void DrawGuiDot(Vector2 pt, float radius, Color col, string label)
        {
            Color prevC = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(pt.x - radius - 1.5f, pt.y - radius - 1.5f, (radius + 1.5f) * 2f, (radius + 1.5f) * 2f), _gizmoWhiteTex);
            GUI.color = col;
            GUI.DrawTexture(new Rect(pt.x - radius, pt.y - radius, radius * 2f, radius * 2f), _gizmoWhiteTex);
            GUI.color = prevC;
            if (!string.IsNullOrEmpty(label))
            {
                GUI.color = new Color(0f, 0f, 0f, 0.72f);
                GUI.DrawTexture(new Rect(pt.x + radius + 3f, pt.y - 9f, label.Length * 9f + 12f, 18f), _gizmoWhiteTex);
                GUI.color = Color.white;
                GUI.Label(new Rect(pt.x + radius + 6f, pt.y - 10f, 260f, 20f), label, _gizmoLabelStyle);
            }
        }

        /// <summary>
        /// Always-on-top screen-space 3D Aim Gizmo rendered in OnGUI via Camera.WorldToScreenPoint.
        /// 100% immune to body mesh occlusion and stripped Unity shaders!
        /// </summary>
        public void DrawAimGizmoOverlay()
        {
            if (!ShowAimGizmo || !_gizmoHasData || BoundPropItem == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            EnsureGizmoUi();

            bool okBase = WorldToGui(cam, _gizmoBasePos, out Vector2 gBase);
            bool okEntry = WorldToGui(cam, _gizmoEntryPos, out Vector2 gEntry);
            bool okInner = WorldToGui(cam, _gizmoInnerPos, out Vector2 gInner);

            if (okBase && okEntry)
                DrawGuiLine(gBase, gEntry, new Color(1.0f, 0.92f, 0.20f, 0.85f), 2.0f);
            if (okEntry && okInner)
                DrawGuiLine(gEntry, gInner, new Color(1.0f, 0.55f, 0.15f, 0.90f), 2.5f);

            // Draw actual live bone chain in bright cyan!
            if (HasArticulatedShaft && _propShaftBones.Count >= 2)
            {
                Vector2 prev = Vector2.zero;
                bool hasPrev = false;
                for (int i = 0; i < _propShaftBones.Count; i++)
                {
                    if (_propShaftBones[i] == null) continue;
                    if (WorldToGui(cam, _propShaftBones[i].position, out Vector2 cur))
                    {
                        if (hasPrev) DrawGuiLine(prev, cur, new Color(0.10f, 0.95f, 1.0f, 0.95f), 3.5f);
                        DrawGuiDot(cur, i == _propShaftBones.Count - 1 ? 4.5f : 2.5f, new Color(0.10f, 0.95f, 1.0f, 1f), i == _propShaftBones.Count - 1 ? "尖" : null);
                        prev = cur;
                        hasPrev = true;
                    }
                    else hasPrev = false;
                }
            }

            if (okBase) DrawGuiDot(gBase, 6f, new Color(0.20f, 0.98f, 0.45f, 1f), "根");
            if (okInner) DrawGuiDot(gInner, 4.5f, new Color(1.0f, 0.55f, 0.15f, 1f), "内");
            if (okEntry) DrawGuiDot(gEntry, 6.5f, new Color(1.0f, 0.25f, 0.68f, 1f), $"入({BoundPropTargetName} 距{BoundPropDistCm:F1}cm 深{BoundPropDepthCm:F1}cm)");
        }

        private void MeasureSkinTip(Transform root)
        {
            if (root == null || _propShaftBones.Count < 2) return;
            int last = _propShaftBones.Count - 1;
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin?.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var bones = skin.bones;
                if (bones == null) continue;
                int index = Array.IndexOf(bones, _propShaftBones[last]);
                if (index < 0 || Array.IndexOf(bones, _propShaftBones[0]) < 0) continue;
                var poses = mesh.bindposes;
                var weights = mesh.boneWeights;
                if (poses == null || weights == null || index >= poses.Length || weights.Length != mesh.vertexCount) continue;
                var verts = mesh.vertices;
                float end = float.NegativeInfinity;
                Vector3 axis = _propShaftRestLocalDir[last];
                for (int i = 0; i < weights.Length; i++)
                {
                    var w = weights[i];
                    if (!(w.boneIndex0 == index && w.weight0 > 0f || w.boneIndex1 == index && w.weight1 > 0f ||
                          w.boneIndex2 == index && w.weight2 > 0f || w.boneIndex3 == index && w.weight3 > 0f)) continue;
                    Vector3 local = poses[index].MultiplyPoint3x4(verts[i]);
                    float axial = Vector3.Dot(local, axis);
                    if (axial > end) end = axial;
                }
                if (!float.IsNegativeInfinity(end))
                {
                    _tipLocalOffset = end;
                    _hasMeshTip = true;
                    return;
                }
            }
        }

        private void RestoreShaftRestPose()
        {
            if (_propBaseAnchor != null) _propBaseAnchor.localRotation = _propBaseAnchorRestLocalRot;
            for (int i = 0; i < _propShaftBones.Count; i++)
            {
                var b = _propShaftBones[i];
                if (b == null) continue;
                if (i < _propShaftRestLocalPos.Count) b.localPosition = _propShaftRestLocalPos[i];
                if (i < _propShaftRestLocalRot.Count) b.localRotation = _propShaftRestLocalRot[i];
                if (i < _propShaftRestLocalScale.Count) b.localScale = _propShaftRestLocalScale[i];
            }
        }

        private void UpdatePropColliderRadii(float tightWrapMm)
        {
            float worldR = Mathf.Clamp(tightWrapMm * 0.001f, 0.005f, 0.018f);
            for (int i = 0; i < _propColliders.Count; i++)
            {
                var c = _propColliders[i];
                if (c == null) continue;
                // KKS DynamicBoneCollider multiplies m_Radius by abs(lossyScale.z).
                float zScale = Mathf.Max(0.001f, Mathf.Abs(c.transform.lossyScale.z));
                c.m_Radius = worldR / zScale;
            }
        }

        public void StepBoundProp(bool enableSuction, float pullOutStr, float pushInStr, float retSpeed, float tightWrapMm)
        {
            if (BoundPropItem == null || _propColliders.Count == 0) { _propActiveSolveLastFrame = false; return; }
            if (BoundPropTargetMode <= 0)
            {
                if (_propActiveSolveLastFrame) { RestoreShaftRestPose(); _propActiveSolveLastFrame = false; BoundPropSquishPct = 100f; }
                BoundPropModeTag = "已关闭瞄准";
                return;
            }
            Transform root = BoundPropItem.objectItem != null ? BoundPropItem.objectItem.transform : BoundPropItem.guideObject?.transformTarget;
            if (root == null) { UnbindProp(); return; }

            ChaControl owner = GetPropOwnerChara(BoundPropItem);
            if (_propTargetFemale == null || !_propRestCaptured || (_propTargetFemale == owner && !AllowSelfTarget))
                AttachPropCollidersToNearestFemale(root.position);
            if (_propTargetFemale == null || !_propRestCaptured)
            {
                if (_propActiveSolveLastFrame) { RestoreShaftRestPose(); _propActiveSolveLastFrame = false; BoundPropSquishPct = 100f; }
                BoundPropModeTag = IsSelfTargetBlocked ? "已拦截自插（可开自交开关）" : "未找到受方角色";
                return;
            }

            // Use cached target entry & true anatomical first-internal-waypoint (KKS verified via oo_base.unity3d:
            // cf_j_waist02 is LOWER pelvis y=1.003m, BELOW cf_j_waist01 y=1.138m!)
            Transform targetEntry = BoundPropTargetMode == 2 ? (_propAnaRoot ?? _propVagRoot)
                                  : BoundPropTargetMode == 3 ? (_propOralRoot ?? _propVagRoot)
                                  : _propVagRoot;
            Transform targetInner = BoundPropTargetMode == 3
                ? (_propInnerHead ?? _propInnerPelvis)
                : (_propWaist02 ?? _propInnerPelvis);
            if (targetEntry == null || targetInner == null)
            {
                if (_propActiveSolveLastFrame) { RestoreShaftRestPose(); _propActiveSolveLastFrame = false; BoundPropSquishPct = 100f; }
                return;
            }

            Vector3 entryPos = targetEntry.position
                + targetEntry.right * (PropEntryOffsetXCm * 0.01f)
                + targetEntry.up * (PropEntryOffsetYCm * 0.01f)
                + targetEntry.forward * (PropEntryOffsetZCm * 0.01f);
            Vector3 canalDir = (targetInner.position - entryPos).normalized;
            if (canalDir.sqrMagnitude < 0.01f) canalDir = Vector3.up;

            bool isSelfTarget = (_propTargetFemale == owner);
            float solvedDepthMeters = 0f;

            // C1-continuous Cubic Bezier + Centripetal Spine-Guided Internal Canal + Hard Anti-Poke-Out Squish + Parallel Transport!
            if (AutoAimBoundProp)
            {
                if (HasArticulatedShaft && _propShaftBones.Count >= 3)
                {
                    int n = _propShaftBones.Count;
                    var b0 = _propShaftBones[0];
                    if (b0 == null) { UnbindProp(); return; }

                    // 1) Restore exact rest pose on anchor & shaft bones BEFORE measuring live segment lengths so nothing drifts across frames!
                    if (_propBaseAnchor != null) _propBaseAnchor.localRotation = _propBaseAnchorRestLocalRot;
                    for (int i = 0; i < n; i++)
                    {
                        var bi = _propShaftBones[i];
                        if (bi == null) { UnbindProp(); return; }
                        if (i < _propShaftRestLocalPos.Count) bi.localPosition = _propShaftRestLocalPos[i];
                        if (i < _propShaftRestLocalRot.Count) bi.localRotation = _propShaftRestLocalRot[i];
                        if (i < _propShaftRestLocalScale.Count) bi.localScale = _propShaftRestLocalScale[i];
                    }

                    // 1b) Automatically orient base rig pivot (e.g. shaftRoot / ROOT) toward the partner with wearer's natural Up,
                    //     so even props mounted at Rot=(0,0,0) on KKS's -90deg a_n_dan immediately swing forward/downward out of the belly
                    //     with zero 180deg base pinching and zero manual "摆正" click required!
                    if (_propBaseAnchor != null && !isSelfTarget)
                    {
                        Vector3 toEntryFromAnchor = entryPos - _propBaseAnchor.position;
                        if (toEntryFromAnchor.sqrMagnitude > 1e-5f)
                        {
                            Vector3 anchorUp = owner != null ? owner.transform.up : Vector3.up;
                            Vector3 aimDir = toEntryFromAnchor.normalized;
                            if (Mathf.Abs(Vector3.Dot(aimDir, anchorUp)) > 0.96f)
                                anchorUp = owner != null ? owner.transform.forward : Vector3.forward;
                            _propBaseAnchorSolvedWorldRot = Quaternion.LookRotation(aimDir, anchorUp) * _propBaseAnchorInvRestFrame;
                            _propBaseAnchor.rotation = _propBaseAnchorSolvedWorldRot;
                            _propBaseAnchorSolved = true;
                        }
                        else _propBaseAnchorSolved = false;
                    }
                    else _propBaseAnchorSolved = false;

                    // Compute true rest world segment lengths in neutral pose (immune to non-uniform parent scale shear!)
                    Quaternion baseRestWorld = (b0.parent != null ? b0.parent.rotation : Quaternion.identity) * _propShaftRestLocalRot[0];
                    for (int i = 0; i < n - 1; i++)
                    {
                        // Measure actual scaled offset along bone's rest axis in world space
                        Vector3 childWorldOff = _propShaftBones[i].TransformVector(_propShaftBones[i + 1].localPosition);
                        _propSegLensScratch[i] = Mathf.Max(0.002f, childWorldOff.magnitude);
                    }

                    // 2) Populate TRUE KKS monotonic anatomical waypoints (verified from oo_base.unity3d!):
                    //    Vaginal/Anal: E (y=0.94) -> cf_j_waist02 (lower pelvis y=1.00, +6.4cm)
                    //                  -> mid(a_n_waist_f, a_n_waist_b) (exact belly/back center y=1.10, +16cm)
                    //                  -> cf_j_spine01 (lower ribs y=1.15, +21cm).
                    //    Safe cavity cap is measured across pelvis + lower abdomen (E -> waist02 -> midWaist ~16cm)
                    //    so thick props never push into the narrow twisted upper waist!
                    int wpCount = 0;
                    float cavityArcLen = 0f;
                    Vector3 prevWp = entryPos;
                    if (BoundPropTargetMode == 3)
                    {
                        if (_propInnerHead != null) { _propCanalWaypointsScratch[wpCount++] = _propInnerHead.position; cavityArcLen += Vector3.Distance(prevWp, _propInnerHead.position); prevWp = _propInnerHead.position; }
                        if (_propNeck != null) { _propCanalWaypointsScratch[wpCount++] = _propNeck.position; cavityArcLen += Vector3.Distance(prevWp, _propNeck.position); prevWp = _propNeck.position; }
                        if (_propSpine03 != null) { _propCanalWaypointsScratch[wpCount++] = _propSpine03.position; }
                    }
                    else
                    {
                        if (_propWaist02 != null)
                        {
                            _propCanalWaypointsScratch[wpCount++] = _propWaist02.position;
                            cavityArcLen += Vector3.Distance(prevWp, _propWaist02.position);
                            prevWp = _propWaist02.position;
                        }
                        if (_propWaistFront != null && _propWaistBack != null)
                        {
                            Vector3 midWaist = (_propWaistFront.position + _propWaistBack.position) * 0.5f;
                            _propCanalWaypointsScratch[wpCount++] = midWaist;
                            cavityArcLen += Vector3.Distance(prevWp, midWaist);
                            prevWp = midWaist;
                        }
                        else if (_propInnerPelvis != null)
                        {
                            _propCanalWaypointsScratch[wpCount++] = _propInnerPelvis.position;
                            cavityArcLen += Vector3.Distance(prevWp, _propInnerPelvis.position) * 0.78f;
                            prevWp = _propInnerPelvis.position;
                        }
                        if (_propSpine01 != null)
                        {
                            _propCanalWaypointsScratch[wpCount++] = _propSpine01.position;
                        }
                    }
                    float maxDepthCap = cavityArcLen > 0.04f ? Mathf.Max(0.055f, cavityArcLen * Mathf.Clamp(PropMaxDepthRatio, 0.40f, 1.0f)) : 0.125f;

                    // Ensure any paused shaft DynamicBones stay paused while we drive the spline!
                    for (int di = 0; di < _pausedPropShaftDbs.Count; di++)
                        if (_pausedPropShaftDbs[di] != null && _pausedPropShaftDbs[di].enabled) _pausedPropShaftDbs[di].enabled = false;

                    // 3) Stateless rest crotch forward & up (depends ONLY on parent transform + initial rest rot, zero drift!)
                    Vector3 baseFwd = (baseRestWorld * (Vector3)_propShaftRestLocalDir[0]).normalized;
                    Vector3 baseUp = (baseRestWorld * (Vector3)_propShaftRestLocalUp[0]).normalized;
                    float tipOffset = _hasMeshTip
                        ? _tipLocalOffset * _propShaftBones[n - 1].TransformVector(_propShaftRestLocalDir[n - 1]).magnitude
                        : _propSegLensScratch[n - 2] * 0.25f;

                    var sp = new PenetrationCurveSolver.SolveParams
                    {
                        BasePos = b0.position,
                        BaseFwd = baseFwd,
                        BaseUp = baseUp,
                        EntryPos = entryPos,
                        CanalDir = canalDir,
                        BendSmoothness = PropBendSmoothness,
                        IsSelfTarget = isSelfTarget,
                        SelfLoopRadius = PropSelfLoopRadiusCm * 0.01f,
                        EnableInternalSquish = EnableInternalSquish,
                        MaxInternalDepth = maxDepthCap,
                        CanalWaypoints = _propCanalWaypointsScratch,
                        CanalWaypointCount = wpCount,
                        TipOffset = tipOffset
                    };

                    var so = PenetrationCurveSolver.SolveChain(
                        in sp, _propSegLensScratch, _propShaftInvRestFrames, n,
                        _propPolylineScratch, _propJointPosScratch, _propWorldRotScratch, _propDesiredScaleScratch);
                    canalDir = so.CanalDirection;

                    // 4) Apply non-compounding uniform localScale + exact SetPositionAndRotation (matching native BP's AimDanPoints:
                    //    eliminates non-uniform KKPE/Wardrobe parent scale rotation drift & negative-scale offset!)
                    for (int i = 0; i < n; i++)
                    {
                        float prevW = (i == 0) ? 1f : _propDesiredScaleScratch[i - 1];
                        float localFactor = _propDesiredScaleScratch[i] / Mathf.Max(0.05f, prevW);
                        if (i < _propShaftRestLocalScale.Count)
                            _propShaftBones[i].localScale = _propShaftRestLocalScale[i] * localFactor;
                        _propShaftBones[i].SetPositionAndRotation(_propJointPosScratch[i], _propWorldRotScratch[i]);
                    }
                    _propActiveSolveLastFrame = true;

                    BoundPropTotalLenCm = (so.TotalLength + tipOffset) * 100f;
                    BoundPropDistCm = so.DistToEntry * 100f;
                    BoundPropSquishPct = so.InternalSquishRatio * 100f;
                    solvedDepthMeters = so.DepthMeters;
                    string sqTag = so.InternalSquishRatio < 0.985f ? $"·防穿背压缩{Mathf.RoundToInt(so.InternalSquishRatio * 100)}%" : "";
                    BoundPropModeTag = so.UsedSelfLoop
                        ? (so.ReachedCanal ? $"自交 U 弯深入{sqTag}" : "自交 U 弯对接中")
                        : (so.ReachedCanal ? $"脊柱包络同轴深入{sqTag}" : "曲线瞄准逼近中");
                }
                else
                {
                    _propActiveSolveLastFrame = false;
                    Vector3 aimDir = (entryPos + canalDir * 0.05f - root.position).normalized;
                    if (aimDir.sqrMagnitude > 0.01f)
                    {
                        Quaternion baseRest = (root.parent != null ? root.parent.rotation : Quaternion.identity) * (_propRigidRestCaptured ? _propRigidRestLocalRot : root.localRotation);
                        Vector3 restAxisWorld = (baseRest * _propLocalAxis).normalized;
                        root.rotation = Quaternion.FromToRotation(restAxisWorld, aimDir) * baseRest;
                    }
                    Vector3 tipWorld = _propColliders[_propColliders.Count - 1].transform.position;
                    BoundPropDistCm = Vector3.Distance(root.position, entryPos) * 100f;
                    float proj = Vector3.Dot(tipWorld - entryPos, canalDir);
                    if (proj > 0f && Vector3.Cross(tipWorld - entryPos, canalDir).magnitude < 0.06f)
                        solvedDepthMeters = proj;
                    BoundPropModeTag = solvedDepthMeters > 0.005f ? "刚体同轴深入" : "刚体瞄准中";
                }
            }
            else
            {
                if (_propActiveSolveLastFrame) { RestoreShaftRestPose(); _propActiveSolveLastFrame = false; BoundPropSquishPct = 100f; }
                Vector3 tipWorld = _propColliders[_propColliders.Count - 1].transform.position;
                float proj = Vector3.Dot(tipWorld - entryPos, canalDir);
                if (proj > 0f && Vector3.Cross(tipWorld - entryPos, canalDir).magnitude < 0.06f)
                    solvedDepthMeters = proj;
                BoundPropModeTag = "手动摆放模式";
            }

            // Update DynamicBoneCollider radii AFTER all bone transforms & scales are finalized (zero 1-frame lag!)
            UpdatePropColliderRadii(tightWrapMm);
            UpdateAimGizmo(
                (HasArticulatedShaft && _propShaftBones.Count > 0 && _propShaftBones[0] != null) ? _propShaftBones[0].position : root.position,
                entryPos,
                targetInner.position);

            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            float rawVel = (solvedDepthMeters - _propPrevDepth) / dt;
            _propPrevDepth = solvedDepthMeters;
            _propSmoothVel = Mathf.Lerp(_propSmoothVel, Mathf.Clamp(rawVel, -0.8f, 0.8f), dt * 14f);
            BoundPropDepthCm = solvedDepthMeters * 100f;
            BoundPropVelCmS = _propSmoothVel * 100f;

            if (!enableSuction) return;

            if (solvedDepthMeters > 0.006f)
            {
                if (_propSmoothVel > 0.008f) { _propAxialOffset += _propSmoothVel * dt * 0.24f * pushInStr; BoundPropPhase = "外挂顶入内卷"; }
                else if (_propSmoothVel < -0.008f) { _propAxialOffset += _propSmoothVel * dt * 0.34f * pullOutStr; BoundPropPhase = "外挂拔出吸吮"; }
                else BoundPropPhase = "外挂紧密包裹";
            }
            else BoundPropPhase = "未进入";

            _propAxialOffset = Mathf.Lerp(_propAxialOffset, 0f, dt * (_propSmoothVel < -0.01f ? retSpeed * 0.45f : retSpeed));
            bool isOral = (BoundPropTargetMode == 3);
            _propAxialOffset = Mathf.Clamp(_propAxialOffset, -(isOral ? 0.008f : 0.016f) * pullOutStr, (isOral ? 0.005f : 0.011f) * pushInStr);

            // Apply realistic coaxial suction along canalDir for Vaginal, Anal, AND Oral!
            Vector3 restLocal = targetEntry == _propVagRoot ? _propVagRestLocal
                              : targetEntry == _propAnaRoot ? _propAnaRestLocal
                              : _propOralRestLocal;
            if (targetEntry.parent != null)
                targetEntry.localPosition = restLocal + targetEntry.parent.InverseTransformVector(canalDir * _propAxialOffset);
        }

        private void DetachPropCollidersFromFemale()
        {
            for (int i = 0; i < _attachedFemaleDbs.Count; i++)
            {
                var db = _attachedFemaleDbs[i];
                if (db == null || db.m_Colliders == null) continue;
                for (int j = 0; j < _propColliders.Count; j++) db.m_Colliders.Remove(_propColliders[j]);
            }
            _attachedFemaleDbs.Clear();
            if (_propRestCaptured)
            {
                if (_propVagRoot != null) _propVagRoot.localPosition = _propVagRestLocal;
                if (_propAnaRoot != null) _propAnaRoot.localPosition = _propAnaRestLocal;
                if (_propOralRoot != null) _propOralRoot.localPosition = _propOralRestLocal;
            }
            _propRestCaptured = false;
            _propTargetFemale = null;
            _propVagRoot = _propAnaRoot = _propOralRoot = null;
            _propInnerPelvis = _propWaist02 = _propWaistFront = _propWaistBack = _propSpine01 = _propInnerHead = _propNeck = _propSpine03 = null;
        }

        public void EnforceBeforeRender(Action<string> warnLog = null)
        {
            if (!IsActivelyControllingShaft || _propShaftBones.Count < 3 || _propJointPosScratch == null) return;
            int n = _propShaftBones.Count;
            if (!_loggedPreRenderDiag)
            {
                _loggedPreRenderDiag = true;
                var b0 = _propShaftBones[0];
                var bLast = _propShaftBones[n - 1];
                Vector3 expected0 = _propJointPosScratch[0];
                Vector3 expectedLast = _propJointPosScratch[n - 1];
                float d0 = Vector3.Distance(b0.position, expected0) * 100f;
                float dL = Vector3.Distance(bLast.position, expectedLast) * 100f;
                var comps = BoundPropItem?.objectItem != null
                    ? string.Join(",", BoundPropItem.objectItem.GetComponentsInChildren<Behaviour>(true).Where(c => c != null && c.enabled).Select(c => $"{c.GetType().Name}@{c.gameObject.name}").Distinct().Take(12).ToArray())
                    : "none";
                string msg = $"[BPPro-PreCullDiag] prop={BoundPropName} b0={b0.name} actual={b0.position:F3} expected={expected0:F3} drift0={d0:F2}cm | bLast={bLast.name} actual={bLast.position:F3} expected={expectedLast:F3} driftL={dL:F2}cm | entry={_gizmoEntryPos:F3} | enabled=[{comps}]";
                if (warnLog != null) warnLog(msg); else Debug.LogWarning(msg);
            }

            if (_propBaseAnchor != null && _propBaseAnchorSolved)
                _propBaseAnchor.rotation = _propBaseAnchorSolvedWorldRot;
            for (int i = 0; i < n; i++)
            {
                var b = _propShaftBones[i];
                if (b == null) continue;
                float prevW = (i == 0) ? 1f : _propDesiredScaleScratch[i - 1];
                float localFactor = _propDesiredScaleScratch[i] / Mathf.Max(0.05f, prevW);
                if (i < _propShaftRestLocalScale.Count)
                    b.localScale = _propShaftRestLocalScale[i] * localFactor;
                b.SetPositionAndRotation(_propJointPosScratch[i], _propWorldRotScratch[i]);
            }
        }

        public void UnbindProp()
        {
            DestroyAimGizmo();
            DetachPropCollidersFromFemale();

            // Losslessly restore base anchor & shaft bone rest poses & scales!
            if (_propBaseAnchor != null) { _propBaseAnchor.localRotation = _propBaseAnchorRestLocalRot; _propBaseAnchor = null; }
            for (int i = 0; i < _propShaftBones.Count; i++)
            {
                var b = _propShaftBones[i];
                if (b == null) continue;
                if (i < _propShaftRestLocalRot.Count) b.localRotation = _propShaftRestLocalRot[i];
                if (i < _propShaftRestLocalPos.Count) b.localPosition = _propShaftRestLocalPos[i];
                if (i < _propShaftRestLocalScale.Count) b.localScale = _propShaftRestLocalScale[i];
            }
            if (_propRigidRestCaptured && BoundPropItem != null)
            {
                Transform root = BoundPropItem.objectItem != null ? BoundPropItem.objectItem.transform : BoundPropItem.guideObject?.transformTarget;
                if (root != null) root.localRotation = _propRigidRestLocalRot;
            }
            _propRigidRestCaptured = false;

            for (int i = 0; i < _pausedPropShaftDbs.Count; i++)
                if (_pausedPropShaftDbs[i] != null) _pausedPropShaftDbs[i].enabled = true;
            _pausedPropShaftDbs.Clear();
            for (int i = 0; i < _pausedPropAnimators.Count; i++)
                if (_pausedPropAnimators[i] != null) _pausedPropAnimators[i].enabled = true;
            _pausedPropAnimators.Clear();
            _propBaseAnchorSolved = false;
            _loggedPreRenderDiag = false;
            for (int i = 0; i < _propColliderHosts.Count; i++)
                if (_propColliderHosts[i] != null) UnityEngine.Object.Destroy(_propColliderHosts[i]);
            _propColliderHosts.Clear(); _propColliders.Clear();
            _propShaftBones.Clear(); _propShaftBoneSet.Clear();
            _propShaftRestLocalRot.Clear(); _propShaftRestLocalPos.Clear(); _propShaftRestLocalScale.Clear();
            _propShaftRestLocalDir.Clear(); _propShaftRestLocalUp.Clear();
            BoundPropItem = null; BoundPropFkCtrl = null; BoundPropName = "未绑定"; HasArticulatedShaft = false;
            IsSelfTargetBlocked = false; _propActiveSolveLastFrame = false;
            BoundPropDepthCm = 0f; BoundPropVelCmS = 0f; BoundPropTotalLenCm = 0f; BoundPropDistCm = 0f; BoundPropSquishPct = 100f;
            BoundPropPhase = "待机"; BoundPropModeTag = "未绑定";
        }

        public void DisposeAll()
        {
            UnbindProp();
            RemoveCondom();
            StopOnahole();
        }
    }
}
