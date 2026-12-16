using UnityEngine;

internal static class LegsMinimapArt
{
    public static readonly Rect Preview = new Rect(919, 478, 327, 320);
    public static readonly Rect Active = new Rect(1340, 475, 332, 323);

    private static Texture2D atlas;
    private static Sprite footprint;
    private static Sprite portal;
    private static Sprite frame;

    public static Texture2D Atlas => atlas != null
        ? atlas
        : atlas = Resources.Load<Texture2D>("LegsHud/Minimap");
    public static Sprite Footprint => footprint != null
        ? footprint
        : footprint = Create(new Rect(980, 92, 210, 300));
    public static Sprite Portal => portal != null
        ? portal
        : portal = Create(new Rect(1353, 105, 279, 281));
    public static Sprite Frame => frame != null
        ? frame
        : frame = Create(new Rect(65, 64, 754, 757));

    public static Rect Uv(Rect source)
    {
        return new Rect(source.x / Atlas.width, 1f - source.yMax / Atlas.height,
            source.width / Atlas.width, source.height / Atlas.height);
    }

    private static Sprite Create(Rect source)
    {
        if (Atlas == null)
            return null;

        source.y = Atlas.height - source.yMax;
        return Sprite.Create(Atlas, source, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }
}
