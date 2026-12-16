using UnityEngine;

internal sealed class PartDirectionHud
{
    private static readonly Rect Arrow = new Rect(158, 205, 456, 325);
    private static readonly Rect BodyIcon = new Rect(873, 199, 416, 343);
    private static readonly Rect LegsIcon = new Rect(1635, 177, 351, 380);

    private readonly Texture2D artwork = Resources.Load<Texture2D>("HeadHud/Direction");
    private Material teamBMaterial;

    public void Draw(PartRotationController rotation, bool useTeamBColor)
    {
        if (artwork == null || rotation == null || rotation.legMovement == null)
            return;

        float scale = Mathf.Min(Screen.width / 1366f, Screen.height / 768f);
        if (scale <= 0f)
            return;

        float midpoint = Screen.height * 0.5f;
        DrawArrow(rotation.BodyRelativeToHead, midpoint - 58f * scale, scale, BodyIcon, useTeamBColor);
        DrawArrow(rotation.LegsRelativeToHead, midpoint + 58f * scale, scale, LegsIcon, useTeamBColor);
    }

    private void DrawArrow(float angle, float y, float scale, Rect icon, bool useTeamBColor)
    {
        float degrees = Mathf.Abs(angle);
        if (degrees < 2f)
            return;

        bool left = angle < 0f;
        float angleRatio = Mathf.Clamp01(degrees / 180f);
        float width = Mathf.Lerp(38f, 150f, Mathf.Pow(angleRatio, 0.8f)) * scale;
        float height = width * Arrow.height / Arrow.width;
        float x = left ? 24f * scale : Screen.width - 24f * scale - width;
        DrawRegion(Arrow, new Rect(x, y - height * 0.5f, width, height), left, useTeamBColor);

        float iconHeight = height * 0.34f;
        float iconWidth = iconHeight * icon.width / icon.height;
        float iconCenter = x + width * (left ? 0.67f : 0.33f);
        DrawRegion(icon, new Rect(iconCenter - iconWidth * 0.5f,
            y - iconHeight * 0.5f, iconWidth, iconHeight));
    }

    private void DrawRegion(Rect source, Rect target, bool mirror = false, bool useTeamBColor = false)
    {
        float u = (mirror ? source.xMax : source.x) / artwork.width;
        float v = 1f - source.yMax / artwork.height;
        float width = source.width / artwork.width * (mirror ? -1f : 1f);
        var uv = new Rect(u, v, width, source.height / artwork.height);
        if (useTeamBColor)
        {
            if (teamBMaterial == null)
            {
                Shader shader = Resources.Load<Shader>("HeadHud/TeamBArrow");
                if (shader != null)
                {
                    teamBMaterial = new Material(shader);
                    teamBMaterial.SetVector("_AccentColor", (Color)ChaosFPS.Body.BodyEquipmentHud.TeamBAccentColor);
                }
            }

            if (teamBMaterial != null)
            {
                Graphics.DrawTexture(target, artwork, uv, 0, 0, 0, 0, Color.white, teamBMaterial);
                return;
            }
        }
        GUI.DrawTextureWithTexCoords(target, artwork, uv, true);
    }

    public void Dispose()
    {
        if (teamBMaterial != null)
            Object.Destroy(teamBMaterial);
    }
}
