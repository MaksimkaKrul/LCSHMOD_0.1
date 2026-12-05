using UnityEngine;

namespace lcshmod
{
    internal static class TerminalTheme
    {
        public static readonly Color Orange = new(0.969f, 0.659f, 0.365f, 1f);
        public static readonly Color Coral = new(0.957f, 0.420f, 0.306f, 1f);
        public static readonly Color Green = new(0.416f, 0.659f, 0.310f, 1f);
        public static readonly Color Red = new(0.878f, 0.400f, 0.400f, 1f);
        public static readonly Color Yellow = new(0.965f, 0.698f, 0.420f, 1f);
        public static readonly Color Muted = new(0.62f, 0.62f, 0.62f, 1f);
        public static readonly Color BorderOrange = new(0.969f, 0.659f, 0.365f, 0.78f);

        private static Texture2D? _texWindowBg;
        private static Texture2D? _texHudBg;
        private static Texture2D? _texSectionBg;
        private static Texture2D? _texInputBg;
        private static Texture2D? _texOrange;
        private static Texture2D? _texOrangeHover;
        private static Texture2D? _texGreen;
        private static Texture2D? _texGreenHover;
        private static Texture2D? _texRed;
        private static Texture2D? _texRedHover;
        private static Texture2D? _texDarkBtn;
        private static Texture2D? _texDarkBtnHover;
        private static Texture2D? _texWhite;

        public static GUIStyle WindowStyle { get; private set; } = null!;
        public static GUIStyle HudBoxStyle { get; private set; } = null!;
        public static GUIStyle SectionStyle { get; private set; } = null!;
        public static GUIStyle TitleStyle { get; private set; } = null!;
        public static GUIStyle LabelStyle { get; private set; } = null!;
        public static GUIStyle MutedLabelStyle { get; private set; } = null!;
        public static GUIStyle ValueStyle { get; private set; } = null!;
        public static GUIStyle HudTitleStyle { get; private set; } = null!;
        public static GUIStyle HudRowStyle { get; private set; } = null!;
        public static GUIStyle HudSmallStyle { get; private set; } = null!;
        public static GUIStyle InputStyle { get; private set; } = null!;
        public static GUIStyle PrimaryButtonStyle { get; private set; } = null!;
        public static GUIStyle SuccessButtonStyle { get; private set; } = null!;
        public static GUIStyle DangerButtonStyle { get; private set; } = null!;
        public static GUIStyle SecondaryButtonStyle { get; private set; } = null!;

        public static void EnsureInitialized()
        {
            if (_texWindowBg != null && WindowStyle != null)
                return;

            _texWindowBg = MakeTex(new Color(0.055f, 0.055f, 0.055f, 0.94f));
            _texHudBg = MakeTex(new Color(0.04f, 0.04f, 0.04f, 0.82f));
            _texSectionBg = MakeTex(new Color(0.09f, 0.09f, 0.09f, 0.95f));
            _texInputBg = MakeTex(new Color(0.01f, 0.01f, 0.01f, 0.98f));

            _texOrange = MakeTex(Orange);
            _texOrangeHover = MakeTex(new Color(1f, 0.741f, 0.478f, 1f));
            _texGreen = MakeTex(new Color(0.294f, 0.431f, 0.196f, 1f));
            _texGreenHover = MakeTex(Green);
            _texRed = MakeTex(new Color(0.70f, 0.24f, 0.24f, 1f));
            _texRedHover = MakeTex(Red);
            _texDarkBtn = MakeTex(new Color(0.14f, 0.14f, 0.14f, 1f));
            _texDarkBtnHover = MakeTex(new Color(0.22f, 0.22f, 0.22f, 1f));
            _texWhite = MakeTex(Color.white);

            WindowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter,
                padding = new RectOffset(12, 12, 26, 12)
            };
            WindowStyle.normal.background = _texWindowBg;
            WindowStyle.onNormal.background = _texWindowBg;
            WindowStyle.normal.textColor = Coral;
            WindowStyle.onNormal.textColor = Coral;

            HudBoxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 7, 7)
            };
            HudBoxStyle.normal.background = _texHudBg;

            SectionStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(8, 8, 8, 8)
            };
            SectionStyle.normal.background = _texSectionBg;

            TitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            TitleStyle.normal.textColor = Coral;

            LabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            LabelStyle.normal.textColor = Orange;

            MutedLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true
            };
            MutedLabelStyle.normal.textColor = Muted;

            ValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            ValueStyle.normal.textColor = Color.white;

            HudTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 2)
            };
            HudTitleStyle.normal.textColor = Orange;

            HudRowStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 1, 1)
            };
            HudRowStyle.normal.textColor = Color.white;

            HudSmallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 1, 0)
            };
            HudSmallStyle.normal.textColor = Muted;

            InputStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 12,
                padding = new RectOffset(7, 7, 5, 5)
            };
            InputStyle.normal.background = _texInputBg;
            InputStyle.focused.background = _texInputBg;
            InputStyle.hover.background = _texInputBg;
            InputStyle.normal.textColor = Orange;
            InputStyle.focused.textColor = Color.white;
            InputStyle.hover.textColor = Orange;

            PrimaryButtonStyle = CreateButtonStyle(_texOrange, _texOrangeHover, Color.black);
            SuccessButtonStyle = CreateButtonStyle(_texGreen, _texGreenHover, Color.white);
            DangerButtonStyle = CreateButtonStyle(_texRed, _texRedHover, Color.white);
            SecondaryButtonStyle = CreateButtonStyle(_texDarkBtn, _texDarkBtnHover, Orange);
        }

        private static GUIStyle CreateButtonStyle(Texture2D normalBg, Texture2D hoverBg, Color textColor)
        {
            var style = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(8, 8, 6, 6),
                margin = new RectOffset(2, 2, 3, 3)
            };
            style.normal.background = normalBg;
            style.hover.background = hoverBg;
            style.active.background = hoverBg;
            style.normal.textColor = textColor;
            style.hover.textColor = textColor;
            style.active.textColor = textColor;
            return style;
        }

        public static void DrawBorder(Rect rect, Color color, float thickness = 1f)
        {
            if (_texWhite == null) return;

            var prevColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), _texWhite);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), _texWhite);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), _texWhite);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), _texWhite);
            GUI.color = prevColor;
        }

        private static Texture2D MakeTex(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }
    }
}