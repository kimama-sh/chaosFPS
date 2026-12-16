using UnityEngine;

internal static class GameUiFont
{
    private static Font gameFont;

    public static Font Default
    {
        get
        {
            if (gameFont == null)
                gameFont = Resources.Load<Font>("BodyHud/BarlowCondensed-Bold") ??
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            return gameFont;
        }
    }

    public static void ApplyToGui()
    {
        GUISkin skin = GUI.skin;
        if (skin.font != Default)
            skin.font = Default;
    }
}
