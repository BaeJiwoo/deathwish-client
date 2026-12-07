using UnityEngine;

namespace DeathWish.Client
{
    internal static class MenuLayout
    {
        internal static readonly Color32 Slate = new Color32(20, 36, 58, 255);
        internal static readonly Color32 White = new Color32(245, 249, 255, 255);
        internal static readonly Color32 Amber = new Color32(255, 174, 70, 255);
        internal static readonly Color32 Cyan = new Color32(132, 225, 231, 255);
        internal static readonly Color32 ButtonColor = new Color32(41, 62, 83, 244);

        internal static Font CreateTextFont()
        {
            return Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial Unicode MS", "Arial" }, 28)
                ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
