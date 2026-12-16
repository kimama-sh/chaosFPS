using UnityEngine;

namespace ChaosFPS.Networking
{
    internal static class LobbyArtwork
    {
        public static readonly Rect Header = new Rect(816, 890, 645, 69);
        public static readonly Rect TeamA = new Rect(99, 58, 597, 553);
        public static readonly Rect TeamB = new Rect(841, 58, 598, 553);
        public static readonly Rect SlotA = new Rect(1107, 38, 489, 150);
        public static readonly Rect SelectedA = new Rect(1107, 195, 489, 153);
        public static readonly Rect SlotB = new Rect(1107, 352, 489, 150);
        public static readonly Rect SelectedB = new Rect(1107, 505, 489, 148);
        public static readonly Rect Head = new Rect(1619, 40, 112, 131);
        public static readonly Rect Body = new Rect(1620, 206, 118, 181);
        public static readonly Rect Legs = new Rect(1631, 450, 91, 149);
        public static readonly Rect NeutralButton = new Rect(821, 699, 638, 106);
        public static readonly Rect AccentButton = new Rect(78, 876, 638, 100);
        private static readonly Rect Connection = new Rect(78, 699, 638, 106);

        private static Texture2D atlas;
        private static Texture2D frames;
        private static Sprite neutralButton;
        private static Sprite panel;

        private static Texture2D Atlas => atlas != null
            ? atlas : atlas = Resources.Load<Texture2D>("Lobby/LobbyInterface");
        private static Texture2D Frames => frames != null
            ? frames : frames = Resources.Load<Texture2D>("Lobby/LobbyFrames");
        public static Sprite ConnectionButtonSprite => neutralButton != null
            ? neutralButton : neutralButton = MakeSprite(Header, new Vector4(12, 10, 12, 10));
        public static Sprite PanelSprite => panel != null
            ? panel : panel = MakeSprite(Connection, new Vector4(16, 16, 16, 16));

        public static void Draw(Rect source, Rect target)
        {
            bool frame = source == Header || source == TeamA || source == TeamB ||
                         source == NeutralButton || source == AccentButton;
            Texture2D texture = frame ? Frames : Atlas;
            if (texture == null)
                return;

            var uv = new Rect(source.x / texture.width, 1f - source.yMax / texture.height,
                source.width / texture.width, source.height / texture.height);
            GUI.DrawTextureWithTexCoords(target, texture, uv, true);
        }

        private static Sprite MakeSprite(Rect source, Vector4 border)
        {
            Texture2D texture = Frames;
            if (texture == null)
                return null;

            source.y = texture.height - source.yMax;
            return Sprite.Create(texture, source, new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }
    }
}
