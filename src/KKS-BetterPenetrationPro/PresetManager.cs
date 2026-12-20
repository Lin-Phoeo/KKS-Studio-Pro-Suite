using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace BetterPenetrationPro
{
    [Serializable]
    internal class BpProPreset
    {
        public string Name;
        public string Desc;
        public bool EnableSuction = true;
        public float TightWrapMm = 10.5f;
        public float PullOutSuction = 1.15f;
        public float PushInTuck = 0.95f;
        public float ElasticReturn = 7.5f;
        public float PetalGrip = 0.90f;
        public float RhythmicClench = 0.35f;
        public float ClenchSpeed = 1.35f;
        public float BellyBulge = 0.75f;
        public float LenSquish = 0.28f;
        public float GirthSquish = 0.22f;
        public float SquishThresh = 0.25f;
        public int AutoTargetMode = -1; // -1 = keep current, 1=Vaginal, 2=Anal, 3=Oral
        public int CondomMode = -1;     // -1 = keep current, 0=off, 1=on
        public int CondomStyle = 0;
    }

    internal class PresetManager
    {
        private readonly string _filePath;
        public readonly List<BpProPreset> BuiltInPresets = new List<BpProPreset>();
        public readonly List<BpProPreset> UserPresets = new List<BpProPreset>();
        public BpProPreset SlotA;
        public BpProPreset SlotB;
        public bool ActiveIsB;

        public PresetManager()
        {
            _filePath = Path.Combine(Paths.ConfigPath, "BetterPenetrationPro_Presets.txt");
            InitBuiltIns();
            LoadUserPresets();
        }

        private void InitBuiltIns()
        {
            BuiltInPresets.Clear();
            BuiltInPresets.Add(new BpProPreset { Name = "自然真实推荐", Desc = "均衡贴合 · 零破面 · 百搭各类动画", TightWrapMm = 10.5f, PullOutSuction = 1.15f, PushInTuck = 0.95f, ElasticReturn = 7.5f, PetalGrip = 0.90f, RhythmicClench = 0.35f, ClenchSpeed = 1.35f, BellyBulge = 0.75f, LenSquish = 0.28f, GirthSquish = 0.22f, SquishThresh = 0.25f, CondomMode = 0 });
            BuiltInPresets.Add(new BpProPreset { Name = "极致紧致吸吮", Desc = "超紧包裹 · 强拔出拉扯 · 吸住不放", TightWrapMm = 8.8f, PullOutSuction = 1.65f, PushInTuck = 1.30f, ElasticReturn = 5.8f, PetalGrip = 1.25f, RhythmicClench = 0.55f, ClenchSpeed = 1.50f, BellyBulge = 0.90f, LenSquish = 0.36f, GirthSquish = 0.30f, SquishThresh = 0.22f });
            BuiltInPresets.Add(new BpProPreset { Name = "初次紧涩慢入", Desc = "8.0mm 极紧 · 强内卷 · 慢速回弹", TightWrapMm = 8.0f, PullOutSuction = 1.35f, PushInTuck = 1.55f, ElasticReturn = 4.2f, PetalGrip = 1.15f, RhythmicClench = 0.45f, ClenchSpeed = 0.85f, BellyBulge = 0.45f, LenSquish = 0.42f, GirthSquish = 0.26f, SquishThresh = 0.18f });
            BuiltInPresets.Add(new BpProPreset { Name = "湿润顺滑深插", Desc = "快节奏大幅抽插 · 明显小腹顶起", TightWrapMm = 11.4f, PullOutSuction = 1.85f, PushInTuck = 1.50f, ElasticReturn = 10.5f, PetalGrip = 1.35f, RhythmicClench = 0.35f, ClenchSpeed = 2.10f, BellyBulge = 1.30f, LenSquish = 0.50f, GirthSquish = 0.42f, SquishThresh = 0.18f });
            BuiltInPresets.Add(new BpProPreset { Name = "高潮痉挛脉冲", Desc = "高频呼吸收紧脉动 · 强烈花瓣收缩", TightWrapMm = 9.0f, PullOutSuction = 1.45f, PushInTuck = 1.20f, ElasticReturn = 8.5f, PetalGrip = 1.40f, RhythmicClench = 0.92f, ClenchSpeed = 3.10f, BellyBulge = 1.00f, LenSquish = 0.38f, GirthSquish = 0.34f, SquishThresh = 0.20f });
            BuiltInPresets.Add(new BpProPreset { Name = "后庭紧密贴合", Desc = "自动切后庭 · 8.2mm 紧缩环抱", TightWrapMm = 8.2f, PullOutSuction = 1.40f, PushInTuck = 1.15f, ElasticReturn = 9.0f, PetalGrip = 0.80f, RhythmicClench = 0.65f, ClenchSpeed = 1.60f, BellyBulge = 0.50f, LenSquish = 0.32f, GirthSquish = 0.25f, SquishThresh = 0.24f, AutoTargetMode = 2 });
            BuiltInPresets.Add(new BpProPreset { Name = "温柔口交吮吸", Desc = "自动切口腔 · 柔和唇部随动拉扯", TightWrapMm = 10.0f, PullOutSuction = 0.95f, PushInTuck = 0.75f, ElasticReturn = 6.5f, PetalGrip = 0.60f, RhythmicClench = 0.30f, ClenchSpeed = 1.20f, BellyBulge = 0f, LenSquish = 0.22f, GirthSquish = 0.16f, SquishThresh = 0.30f, AutoTargetMode = 3 });
            BuiltInPresets.Add(new BpProPreset { Name = "001 超薄戴套实感", Desc = "自动穿戴超薄透明套 · 湿润紧裹", TightWrapMm = 10.2f, PullOutSuction = 1.30f, PushInTuck = 1.05f, ElasticReturn = 7.2f, PetalGrip = 1.00f, RhythmicClench = 0.40f, ClenchSpeed = 1.40f, BellyBulge = 0.80f, LenSquish = 0.30f, GirthSquish = 0.25f, SquishThresh = 0.24f, CondomMode = 1, CondomStyle = 0 });
        }

        public void SaveUserPreset(BpProPreset p)
        {
            if (p == null || string.IsNullOrEmpty(p.Name)) return;
            p.Name = p.Name.Trim().Replace("|", "_").Replace("\n", " ");
            int idx = UserPresets.FindIndex(x => x.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) UserPresets[idx] = p;
            else UserPresets.Add(p);
            PersistUserPresets();
        }

        public void DeleteUserPreset(int idx)
        {
            if (idx < 0 || idx >= UserPresets.Count) return;
            UserPresets.RemoveAt(idx);
            PersistUserPresets();
        }

        private void PersistUserPresets()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var p in UserPresets)
                {
                    sb.AppendLine(string.Join("|", new[]
                    {
                        p.Name, p.Desc ?? "", p.EnableSuction ? "1" : "0",
                        F(p.TightWrapMm), F(p.PullOutSuction), F(p.PushInTuck), F(p.ElasticReturn),
                        F(p.PetalGrip), F(p.RhythmicClench), F(p.ClenchSpeed), F(p.BellyBulge),
                        F(p.LenSquish), F(p.GirthSquish), F(p.SquishThresh),
                        p.AutoTargetMode.ToString(), p.CondomMode.ToString(), p.CondomStyle.ToString()
                    }));
                }
                File.WriteAllText(_filePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private void LoadUserPresets()
        {
            UserPresets.Clear();
            if (!File.Exists(_filePath)) return;
            try
            {
                foreach (var line in File.ReadAllLines(_filePath, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var a = line.Split('|');
                    if (a.Length < 14) continue;
                    var p = new BpProPreset
                    {
                        Name = a[0],
                        Desc = a[1],
                        EnableSuction = a[2] == "1",
                        TightWrapMm = P(a[3], 10.5f),
                        PullOutSuction = P(a[4], 1.15f),
                        PushInTuck = P(a[5], 0.95f),
                        ElasticReturn = P(a[6], 7.5f),
                        PetalGrip = P(a[7], 0.90f),
                        RhythmicClench = P(a[8], 0.35f),
                        ClenchSpeed = P(a[9], 1.35f),
                        BellyBulge = P(a[10], 0.75f),
                        LenSquish = P(a[11], 0.28f),
                        GirthSquish = P(a[12], 0.22f),
                        SquishThresh = P(a[13], 0.25f),
                        AutoTargetMode = a.Length > 14 ? PI(a[14], -1) : -1,
                        CondomMode = a.Length > 15 ? PI(a[15], -1) : -1,
                        CondomStyle = a.Length > 16 ? PI(a[16], 0) : 0
                    };
                    UserPresets.Add(p);
                }
            }
            catch { }
        }

        private static string F(float v) => v.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        private static float P(string s, float def) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : def;
        private static int PI(string s, int def) => int.TryParse(s, out int v) ? v : def;
    }
}
