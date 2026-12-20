using System;
using System.Collections.Generic;
using UnityEngine;

namespace BetterPenetrationPro
{
    /// <summary>
    /// Procedural Modern Dark Glass UI toolkit for Unity IMGUI (zero external assets).
    /// </summary>
    internal static class ModernUiStyle
    {
        private static bool _initialized;
        private static readonly List<Texture2D> AllocatedTex = new List<Texture2D>();
        public static Font CrispFont;

        public static readonly Color ColBg = new Color(0.085f, 0.098f, 0.135f, 0.96f);
        public static readonly Color ColHeader = new Color(0.110f, 0.128f, 0.180f, 0.98f);
        public static readonly Color ColCard = new Color(0.125f, 0.145f, 0.200f, 0.95f);
        public static readonly Color ColBorder = new Color(0.220f, 0.260f, 0.360f, 0.90f);
        public static readonly Color ColAccent = new Color(0.920f, 0.350f, 0.560f, 1.00f);
        public static readonly Color ColAccentHover = new Color(0.980f, 0.440f, 0.630f, 1.00f);
        public static readonly Color ColGreen = new Color(0.220f, 0.800f, 0.540f, 1.00f);
        public static readonly Color ColAmber = new Color(0.930f, 0.690f, 0.250f, 1.00f);
        public static readonly Color ColBtn = new Color(0.170f, 0.198f, 0.270f, 1.00f);
        public static readonly Color ColBtnHover = new Color(0.230f, 0.268f, 0.360f, 1.00f);
        public static readonly Color ColTrack = new Color(0.075f, 0.088f, 0.125f, 1.00f);
        public static readonly Color ColTextMain = new Color(0.94f, 0.95f, 0.98f, 1.00f);
        public static readonly Color ColTextSub = new Color(0.62f, 0.67f, 0.78f, 1.00f);

        public static Texture2D TexWhite;
        public static Texture2D TexWindow;
        public static Texture2D TexCard;
        public static Texture2D TexBtn;
        public static Texture2D TexBtnHover;
        public static Texture2D TexAccent;
        public static Texture2D TexAccentHover;
        public static Texture2D TexPill;

        public static GUIStyle WindowStyle;
        public static GUIStyle CardStyle;
        public static GUIStyle HeaderTitle;
        public static GUIStyle SectionTitle;
        public static GUIStyle LabelMain;
        public static GUIStyle LabelSub;
        public static GUIStyle LabelVal;
        public static GUIStyle BtnDefault;
        public static GUIStyle BtnActive;
        public static GUIStyle TabDefault;
        public static GUIStyle TabActive;
        public static GUIStyle PillButton;
        public static GUIStyle StatusBadge;
        public static GUIStyle TextFieldStyle;
        public static GUIStyle PresetBtn;

        public static void EnsureInit()
        {
            if (_initialized && TexWindow != null) return;
            _initialized = true;

            if (CrispFont == null)
            {
                try { CrispFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI" }, 18); }
                catch { CrispFont = null; }
            }

            TexWhite = MakeSolid(Color.white);
            TexWindow = MakeBordered(ColBg, ColBorder);
            TexCard = MakeBordered(ColCard, new Color(0.19f, 0.23f, 0.32f, 0.85f));
            TexBtn = MakeBordered(ColBtn, new Color(0.26f, 0.30f, 0.41f, 0.90f));
            TexBtnHover = MakeBordered(ColBtnHover, new Color(0.38f, 0.44f, 0.58f, 0.95f));
            TexAccent = MakeBordered(ColAccent, new Color(1f, 0.58f, 0.74f, 0.95f));
            TexAccentHover = MakeBordered(ColAccentHover, new Color(1f, 0.72f, 0.84f, 1f));
            TexPill = MakeBordered(new Color(0.10f, 0.12f, 0.17f, 0.94f), ColAccent);

            WindowStyle = new GUIStyle(GUI.skin.window)
            {
                normal = { background = TexWindow, textColor = ColTextMain },
                onNormal = { background = TexWindow, textColor = ColTextMain },
                focused = { background = TexWindow, textColor = ColTextMain },
                onFocused = { background = TexWindow, textColor = ColTextMain },
                border = new RectOffset(3, 3, 3, 3),
                padding = new RectOffset(14, 14, 10, 12),
                contentOffset = Vector2.zero
            };

            CardStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = TexCard, textColor = ColTextMain },
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(12, 12, 10, 10),
                margin = new RectOffset(0, 0, 4, 6)
            };

            HeaderTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ColTextMain },
                alignment = TextAnchor.MiddleLeft
            };

            SectionTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ColAccent },
                margin = new RectOffset(0, 0, 2, 4)
            };

            LabelMain = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                normal = { textColor = ColTextMain },
                alignment = TextAnchor.MiddleLeft
            };

            LabelSub = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                wordWrap = true,
                normal = { textColor = ColTextSub },
                margin = new RectOffset(0, 0, 0, 4)
            };

            LabelVal = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ColTextMain },
                alignment = TextAnchor.MiddleRight
            };

            BtnDefault = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                normal = { background = TexBtn, textColor = ColTextMain },
                hover = { background = TexBtnHover, textColor = Color.white },
                active = { background = TexAccent, textColor = Color.white },
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(10, 10, 5, 5),
                alignment = TextAnchor.MiddleCenter
            };

            BtnActive = new GUIStyle(BtnDefault)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = TexAccent, textColor = Color.white },
                hover = { background = TexAccentHover, textColor = Color.white },
                active = { background = TexAccent, textColor = Color.white }
            };

            TabDefault = new GUIStyle(BtnDefault)
            {
                fontSize = 12,
                fixedHeight = 30f
            };

            TabActive = new GUIStyle(BtnActive)
            {
                fontSize = 12,
                fixedHeight = 30f
            };

            PillButton = new GUIStyle(BtnDefault)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { background = TexPill, textColor = ColTextMain },
                hover = { background = TexAccent, textColor = Color.white }
            };

            StatusBadge = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = ColGreen }
            };

            TextFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 12,
                normal = { background = TexCard, textColor = ColTextMain },
                focused = { background = TexBtn, textColor = Color.white },
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(8, 8, 5, 5),
                alignment = TextAnchor.MiddleLeft
            };

            PresetBtn = new GUIStyle(BtnDefault)
            {
                fontSize = 11,
                wordWrap = true,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 6, 6)
            };

            if (CrispFont != null)
            {
                foreach (var st in new[] { WindowStyle, CardStyle, HeaderTitle, SectionTitle, LabelMain, LabelSub, LabelVal, BtnDefault, BtnActive, TabDefault, TabActive, PillButton, StatusBadge, TextFieldStyle, PresetBtn })
                    if (st != null) st.font = CrispFont;
                LabelSub.fontSize = 11;
            }
        }

        public static void Dispose()
        {
            for (int i = 0; i < AllocatedTex.Count; i++)
            {
                if (AllocatedTex[i] != null) UnityEngine.Object.Destroy(AllocatedTex[i]);
            }
            AllocatedTex.Clear();
            _initialized = false;
        }

        public static float DrawModernSlider(string title, string desc, float val, float min, float max, string valueText, float resetVal)
        {
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label(title, LabelMain);
            GUILayout.FlexibleSpace();
            GUILayout.Label(valueText, LabelVal, GUILayout.Width(76f));
            if (GUILayout.Button("复位", BtnDefault, GUILayout.Width(44f), GUILayout.Height(20f)))
                val = resetVal;
            GUILayout.EndHorizontal();

            Rect r = GUILayoutUtility.GetRect(10f, 18f, GUILayout.ExpandWidth(true));
            float norm = Mathf.Clamp01((val - min) / Mathf.Max(1e-6f, max - min));

            // Track background
            Rect track = new Rect(r.x, r.y + 7f, r.width, 4f);
            DrawRect(track, ColTrack);
            // Filled track
            Rect fill = new Rect(track.x, track.y, track.width * norm, track.height);
            DrawRect(fill, ColAccent);
            // Thumb
            float thumbX = track.x + track.width * norm - 6f;
            DrawRect(new Rect(thumbX, r.y + 3f, 12f, 12f), Color.white);

            // Handle mouse drag cleanly
            int cid = GUIUtility.GetControlID(FocusType.Passive, r);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition) && e.button == 0)
            {
                GUIUtility.hotControl = cid;
                float t = Mathf.Clamp01((e.mousePosition.x - track.x) / Mathf.Max(1f, track.width));
                val = Mathf.Lerp(min, max, t);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == cid)
            {
                float t = Mathf.Clamp01((e.mousePosition.x - track.x) / Mathf.Max(1f, track.width));
                val = Mathf.Lerp(min, max, t);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == cid)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }

            if (!string.IsNullOrEmpty(desc))
                GUILayout.Label(desc, LabelSub);
            GUILayout.EndVertical();
            return val;
        }

        public static bool DrawToggleSwitch(string title, string desc, bool value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(title, LabelMain);
            if (!string.IsNullOrEmpty(desc))
                GUILayout.Label(desc, LabelSub);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(value ? "● 已开启" : "○ 已关闭", value ? BtnActive : BtnDefault, GUILayout.Width(86f), GUILayout.Height(26f)))
                value = !value;
            GUILayout.EndHorizontal();
            return value;
        }

        public static void DrawProgressBar(float ratio, Color barCol, string caption)
        {
            Rect r = GUILayoutUtility.GetRect(10f, 18f, GUILayout.ExpandWidth(true));
            DrawRect(r, ColTrack);
            DrawRect(new Rect(r.x, r.y, r.width * Mathf.Clamp01(ratio), r.height), barCol);
            var prev = GUI.color;
            GUI.color = Color.white;
            GUI.Label(r, "  " + caption, LabelSub);
            GUI.color = prev;
        }

        public static void DrawRect(Rect r, Color col)
        {
            Color prev = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(r, TexWhite);
            GUI.color = prev;
        }

        private static Texture2D MakeSolid(Color c)
        {
            var t = new Texture2D(2, 2, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave };
            Color[] px = { c, c, c, c };
            t.SetPixels(px);
            t.Apply();
            AllocatedTex.Add(t);
            return t;
        }

        private static Texture2D MakeBordered(Color fill, Color border)
        {
            int s = 8;
            var t = new Texture2D(s, s, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool edge = (x == 0 || y == 0 || x == s - 1 || y == s - 1);
                    t.SetPixel(x, y, edge ? border : fill);
                }
            }
            t.Apply();
            AllocatedTex.Add(t);
            return t;
        }
    }
}
