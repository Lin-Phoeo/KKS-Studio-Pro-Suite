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

        // ==================== 3. EXTERNAL ATTACHED PENIS / MAGIC JOHNSON (7-BONE BEND!) ====================
        public OCIItem BoundPropItem { get; private set; }
        public string BoundPropName { get; private set; } = "未绑定";
        public bool AutoAimBoundProp = true;
        public int BoundPropTargetMode = 1; // 0=Off, 1=Vaginal, 2=Anal, 3=Oral
        public float BoundPropDepthCm { get; private set; }
        public float BoundPropVelCmS { get; private set; }
        public string BoundPropPhase { get; private set; } = "待机";
        public bool HasArticulatedShaft { get; private set; }
        public ChaControl PreferredTargetFemale;
        public string BoundPropTargetName => _propTargetFemale?.fileParam?.fullname?.Trim() ?? "待锁定";
        public ChaControl BoundPropOwner => GetPropOwnerChara(BoundPropItem);
        public bool IsSelfTargetBlocked { get; private set; }

        private readonly List<DynamicBone> _pausedPropShaftDbs = new List<DynamicBone>(8);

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

        private readonly List<GameObject> _propColliderHosts = new List<GameObject>(5);
        private readonly List<DynamicBoneCollider> _propColliders = new List<DynamicBoneCollider>(5);
        private readonly List<DynamicBone> _attachedFemaleDbs = new List<DynamicBone>(16);
        private readonly List<Transform> _propShaftBones = new List<Transform>(8);
        private Vector3 _propLocalAxis = Vector3.up;
        private float _propPrevDepth, _propSmoothVel, _propAxialOffset;
        private ChaControl _propTargetFemale;
        private Transform _propVagRoot;
        private Vector3 _propVagRestLocal;
        private bool _propRestCaptured;

        private static readonly string[] PenisPropHints = { "johnson", "penis", "peen", "dick", "dong", "dildo", "strap", "cock", "futa", "chinko", "阳具", "肉棒" };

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

        public string BindSpecificItem(OCIItem chosen, float tightWrapRadiusMm)
        {
            UnbindProp();
            if (chosen == null) return "道具无效";

            BoundPropItem = chosen;
            BoundPropName = chosen.treeNodeObject?.textName ?? "未命名道具";
            chosen.treeNodeObject?.SetVisible(true);

            // Pause shaft DynamicBones (preserving scrotum/balls!) so DB never overwrites our 7-bone curved aiming!
            if (chosen.objectItem != null)
            {
                foreach (var db in chosen.objectItem.GetComponentsInChildren<DynamicBone>(true))
                {
                    if (db == null || !db.enabled) continue;
                    string rn = (db.m_Root != null ? db.m_Root.name : db.gameObject.name).ToLowerInvariant();
                    if (rn.Contains("ball") || rn.Contains("testicle") || rn.Contains("scrotum") || rn.Contains("tama")) continue;
                    db.enabled = false;
                    _pausedPropShaftDbs.Add(db);
                }
            }

            Transform root = chosen.objectItem != null ? chosen.objectItem.transform : chosen.guideObject?.transformTarget;
            if (root == null) return "道具根节点无效";

            // Check if this item has an articulated penis bone chain (e.g. Magic Johnson's shaft1..shaft7!)
            _propShaftBones.Clear();
            var allTr = root.GetComponentsInChildren<Transform>(true);
            for (int b = 1; b <= 7; b++)
            {
                var sb = allTr.FirstOrDefault(t => t.name.Equals($"shaft{b}", StringComparison.OrdinalIgnoreCase));
                if (sb != null) _propShaftBones.Add(sb);
            }
            HasArticulatedShaft = _propShaftBones.Count >= 3;

            float worldR = Mathf.Clamp(tightWrapRadiusMm * 0.001f, 0.005f, 0.018f);

            if (HasArticulatedShaft)
            {
                // Attach DynamicBoneColliders directly onto the real articulated shaft bones!
                int[] pick = { 1, 3, 5, _propShaftBones.Count - 1 };
                foreach (int idx in pick.Distinct())
                {
                    if (idx < 0 || idx >= _propShaftBones.Count) continue;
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
                // Compute principal axis from renderer bounds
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
                ? $"已绑定多节软骨外挂 [{BoundPropName}]（识别 {_propShaftBones.Count} 节可弯曲骨骼 + 防破面碰撞体 + 缩裹吸吮）"
                : $"已绑定外挂道具 [{BoundPropName}]（4 节点防破面碰撞体 + 缩裹吸吮）";
        }

        private static Transform FindVaginaEntryBone(ChaControl ch)
        {
            if (ch == null) return null;
            var all = ch.GetComponentsInChildren<Transform>(true);
            string[] names = { "cf_J_Vagina_root", "cf_d_kokan", "cf_j_kokan", "a_n_kokan" };
            for (int i = 0; i < names.Length; i++)
            {
                var hit = all.FirstOrDefault(t => t != null && t.name == names[i]);
                if (hit != null) return hit;
            }
            return null;
        }

        private void AttachPropCollidersToNearestFemale(Vector3 propPos)
        {
            DetachPropCollidersFromFemale();
            IsSelfTargetBlocked = false;
            ChaControl owner = GetPropOwnerChara(BoundPropItem);
            ChaControl best = null;
            Transform bestVag = null;

            // 1. Honor explicitly selected receiver female first (strictly excluding prop wearer!)
            if (PreferredTargetFemale != null)
            {
                if (PreferredTargetFemale == owner)
                {
                    IsSelfTargetBlocked = true;
                }
                else
                {
                    var pv = FindVaginaEntryBone(PreferredTargetFemale);
                    if (pv != null) { best = PreferredTargetFemale; bestVag = pv; }
                }
            }

            // 2. Otherwise pick nearest OTHER female in scene (never aim a female's own strap-on back into herself!)
            if (best == null && !IsSelfTargetBlocked)
            {
                float bestD = 12.0f;
                foreach (var ch in UnityEngine.Object.FindObjectsOfType<ChaControl>())
                {
                    if (ch == null || ch.sex != 1 || ch == owner) continue;
                    var vag = FindVaginaEntryBone(ch);
                    if (vag == null) continue;
                    float d = Vector3.Distance(propPos, vag.position);
                    if (d < bestD) { bestD = d; best = ch; bestVag = vag; }
                }
            }

            if (best == null || bestVag == null) return;
            _propTargetFemale = best;
            _propVagRoot = bestVag;
            _propVagRestLocal = _propVagRoot.localPosition;
            _propRestCaptured = true;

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

        public void StepBoundProp(bool enableSuction, float pullOutStr, float pushInStr, float retSpeed, float tightWrapMm)
        {
            if (BoundPropItem == null || _propColliders.Count == 0 || BoundPropTargetMode <= 0) return;
            Transform root = BoundPropItem.objectItem != null ? BoundPropItem.objectItem.transform : BoundPropItem.guideObject?.transformTarget;
            if (root == null) { UnbindProp(); return; }

            if (_propTargetFemale == null || _propVagRoot == null || _propTargetFemale == GetPropOwnerChara(BoundPropItem))
                AttachPropCollidersToNearestFemale(root.position);
            if (_propTargetFemale == null || _propVagRoot == null) return;

            float worldR = Mathf.Clamp(tightWrapMm * 0.001f, 0.005f, 0.018f);
            for (int i = 0; i < _propColliders.Count; i++)
            {
                var c = _propColliders[i];
                if (c != null) c.m_Radius = worldR / Mathf.Max(0.001f, Mathf.Abs(c.transform.lossyScale.x));
            }

            Transform targetEntry = _propVagRoot;
            if (BoundPropTargetMode == 2)
                targetEntry = _propTargetFemale.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "cf_j_ana" || t.name == "cf_d_ana") ?? _propVagRoot;
            else if (BoundPropTargetMode == 3)
                targetEntry = _propTargetFemale.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "cf_J_MouthLow" || t.name == "cf_J_MouthBase_s") ?? _propVagRoot;

            Transform targetInner = _propTargetFemale.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == (BoundPropTargetMode == 3 ? "cf_J_FaceBase" : "cf_j_waist01"))
                ?? _propTargetFemale.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "cf_j_hips");

            // Deterministic 2-stage curved penetration solver (root -> entrance -> internal canal!)
            if (AutoAimBoundProp && targetEntry != null && targetInner != null)
            {
                Vector3 entryPos = targetEntry.position;
                Vector3 innerDir = (targetInner.position - entryPos).normalized;
                if (innerDir.sqrMagnitude < 0.01f) innerDir = Vector3.up;

                if (HasArticulatedShaft && _propShaftBones.Count >= 3)
                {
                    for (int i = 0; i < _propShaftBones.Count - 1; i++)
                    {
                        var cur = _propShaftBones[i];
                        var nxt = _propShaftBones[i + 1];
                        if (cur == null || nxt == null) continue;

                        float along = Vector3.Dot(cur.position - entryPos, innerDir);
                        // Outside entrance: pull straight into opening; once past entrance: follow canal straight inward!
                        Vector3 aimPt = (along < -0.004f)
                            ? (entryPos + innerDir * 0.012f)
                            : (entryPos + innerDir * (along + 0.038f));

                        Vector3 wantDir = (aimPt - cur.position).normalized;
                        Vector3 curDir = (nxt.position - cur.position).normalized;
                        if (wantDir.sqrMagnitude > 0.01f && curDir.sqrMagnitude > 0.01f)
                        {
                            Quaternion delta = Quaternion.FromToRotation(curDir, wantDir);
                            cur.rotation = delta * cur.rotation;
                        }
                    }
                }
                else
                {
                    Vector3 aimDir = (entryPos + innerDir * 0.05f - root.position).normalized;
                    if (aimDir.sqrMagnitude > 0.01f)
                    {
                        Quaternion rot = Quaternion.FromToRotation(root.TransformDirection(_propLocalAxis), aimDir) * root.rotation;
                        root.rotation = rot;
                    }
                }
            }

            if (!enableSuction || !_propRestCaptured) return;

            Vector3 tipWorld = _propColliders[_propColliders.Count - 1].transform.position;
            Vector3 baseWorld = _propColliders[0].transform.position;
            Vector3 shaftDir = (tipWorld - baseWorld).normalized;
            if (shaftDir.sqrMagnitude < 0.01f) shaftDir = Vector3.up;

            float depth = Mathf.Max(0f, Vector3.Dot(tipWorld - targetEntry.position, shaftDir));
            if (Vector3.Cross(tipWorld - targetEntry.position, shaftDir).magnitude > 0.08f) depth = 0f;

            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            float rawVel = (depth - _propPrevDepth) / dt;
            _propPrevDepth = depth;
            _propSmoothVel = Mathf.Lerp(_propSmoothVel, Mathf.Clamp(rawVel, -0.8f, 0.8f), dt * 14f);
            BoundPropDepthCm = depth * 100f;
            BoundPropVelCmS = _propSmoothVel * 100f;

            if (depth > 0.008f)
            {
                if (_propSmoothVel > 0.008f) { _propAxialOffset += _propSmoothVel * dt * 0.24f * pushInStr; BoundPropPhase = "外挂顶入"; }
                else if (_propSmoothVel < -0.008f) { _propAxialOffset += _propSmoothVel * dt * 0.34f * pullOutStr; BoundPropPhase = "外挂拔出吸吮"; }
                else BoundPropPhase = "外挂紧裹";
            }
            else BoundPropPhase = "未进入";

            _propAxialOffset = Mathf.Lerp(_propAxialOffset, 0f, dt * (_propSmoothVel < -0.01f ? retSpeed * 0.45f : retSpeed));
            _propAxialOffset = Mathf.Clamp(_propAxialOffset, -0.016f * pullOutStr, 0.011f * pushInStr);

            if (targetEntry == _propVagRoot && _propVagRoot.parent != null)
                _propVagRoot.localPosition = _propVagRestLocal + _propVagRoot.parent.InverseTransformVector(shaftDir * _propAxialOffset);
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
            if (_propRestCaptured && _propVagRoot != null) _propVagRoot.localPosition = _propVagRestLocal;
            _propRestCaptured = false; _propTargetFemale = null; _propVagRoot = null;
        }

        public void UnbindProp()
        {
            DetachPropCollidersFromFemale();
            for (int i = 0; i < _pausedPropShaftDbs.Count; i++)
                if (_pausedPropShaftDbs[i] != null) _pausedPropShaftDbs[i].enabled = true;
            _pausedPropShaftDbs.Clear();
            for (int i = 0; i < _propColliderHosts.Count; i++)
                if (_propColliderHosts[i] != null) UnityEngine.Object.Destroy(_propColliderHosts[i]);
            _propColliderHosts.Clear(); _propColliders.Clear(); _propShaftBones.Clear();
            BoundPropItem = null; BoundPropName = "未绑定"; HasArticulatedShaft = false;
            IsSelfTargetBlocked = false;
            BoundPropDepthCm = 0f; BoundPropPhase = "待机";
        }

        public void DisposeAll()
        {
            UnbindProp();
            RemoveCondom();
            StopOnahole();
        }
    }
}
