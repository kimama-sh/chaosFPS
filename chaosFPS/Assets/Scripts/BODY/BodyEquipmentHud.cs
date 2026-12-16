using ChaosFPS.Networking;
using UnityEngine;

namespace ChaosFPS.Body
{
    internal sealed class BodyEquipmentHud
    {
        internal static readonly Color32 TeamBAccentColor = new Color32(255, 156, 81, 255);
        private static readonly Rect ScorePanel = new Rect(19, 51, 741, 181);
        private static readonly Rect TeamAChip = new Rect(778, 91, 267, 104);
        private static readonly Rect TeamBChip = new Rect(1055, 91, 272, 104);
        private static readonly Rect TeamAWin = new Rect(1369, 107, 77, 74);
        private static readonly Rect TeamAEmpty = new Rect(1458, 107, 75, 74);
        private static readonly Rect TeamBWin = new Rect(1571, 107, 75, 74);
        private static readonly Rect TeamBEmpty = new Rect(1657, 107, 77, 74);
        private static readonly Rect HealthPanel = new Rect(13, 270, 396, 128);
        private static readonly Rect HealthTrack = new Rect(430, 313, 242, 44);
        private static readonly Rect HealthFill = new Rect(693, 315, 236, 40);
        private static readonly Rect InventoryTray = new Rect(27, 435, 715, 198);
        private static readonly Rect SelectedSlot = new Rect(1050, 440, 201, 193);
        private static readonly Rect EmptySlot = new Rect(1303, 440, 196, 193);
        private static readonly Rect EmptyMark = new Rect(1560, 456, 162, 163);
        private static readonly Rect GrenadeIcon = new Rect(88, 677, 160, 191);
        private static readonly Rect MudIcon = new Rect(385, 684, 202, 184);
        private static readonly Rect TearGasIcon = new Rect(767, 669, 117, 200);
        private static readonly Rect ScopeIcon = new Rect(1051, 691, 225, 155);
        private static readonly Rect Reticle = new Rect(1442, 672, 191, 193);
        private static readonly Rect AmmoPanel = new Rect(952, 269, 399, 131);
        private static readonly Rect FullShell = new Rect(209, 528, 121, 262);
        private static readonly Rect EmptyShell = new Rect(537, 528, 120, 262);
        private static readonly Rect ReloadIcon = new Rect(802, 534, 260, 257);
        private static readonly Rect ReloadTrack = new Rect(82, 878, 660, 69);
        private static readonly Rect ReloadFill = new Rect(796, 878, 661, 69);

        private readonly Texture2D equipment = Resources.Load<Texture2D>("BodyHud/Equipment");
        private readonly Texture2D ammo = Resources.Load<Texture2D>("BodyHud/Ammo");
        private Material teamBAccent;
        private readonly GUIStyle keyStyle = MakeLabel(15, TextAnchor.UpperLeft);
        private readonly GUIStyle countStyle = MakeLabel(18, TextAnchor.LowerRight);
        private readonly GUIStyle ammoStyle;
        private readonly GUIStyle healthCountStyle = MakeLabel(23, TextAnchor.MiddleRight);
        private readonly GUIStyle statusStyle = MakeLabel(14, TextAnchor.MiddleRight);
        private readonly GUIStyle centerStyle = MakeLabel(18, TextAnchor.MiddleCenter);
        private readonly GUIStyle scoreStyle;
        private readonly GUIStyle healthStyle = MakeLabel(19, TextAnchor.MiddleLeft);

        public BodyEquipmentHud()
        {
            Font barlow = GameUiFont.Default;
            ammoStyle = MakeLabel(23, TextAnchor.MiddleRight, barlow);
            scoreStyle = MakeLabel(32, TextAnchor.MiddleCenter, barlow);
        }

        public void DrawScoreOnly()
        {
            if (Event.current.type != EventType.Repaint)
                return;

            float scale = Mathf.Min(Screen.width / 1366f, Screen.height / 768f);
            if (scale <= 0f)
                return;

            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                DrawScore(Screen.width * 0.5f / scale);
            }
            finally
            {
                GUI.matrix = previous;
            }
        }

        public void Draw(TeamCharacterNetworkController character, BodyAim aim, bool showEquipment)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var oldMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1366f, Screen.height / 768f);
            if (scale <= 0f)
                return;

            float width = Screen.width / scale;
            float bottom = Screen.height / scale - 18f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                DrawScore(width * 0.5f);
                DrawHealth(new Rect(18, bottom - 83, 274, 83), character);
                if (!showEquipment)
                    return;

                character.TryGetComponent<TeamGrenadeState>(out var grenades);
                character.TryGetComponent<TeamMudState>(out var mud);
                character.TryGetComponent<TeamShotgunState>(out var shotgun);

                DrawReticle(aim, scale, character.Team == ChaosTeam.TeamB);

                float left = width * 0.5f - 216f;
                float top = bottom - 115f;
                DrawRegion(equipment, InventoryTray, new Rect(left, top, 432, 115));
                DrawSlot(left + 17, top + 14, BodyControlModePanel.Equipment.Grenade, GrenadeIcon, "U",
                    grenades?.Remaining ?? -1, TeamGrenadeState.Capacity);
                DrawSlot(left + 120, top + 14, BodyControlModePanel.Equipment.MudBall, MudIcon, "I",
                    mud?.Remaining ?? -1, TeamMudState.Capacity);
                DrawSlot(left + 221, top + 14, BodyControlModePanel.Equipment.TearGas, TearGasIcon, "O",
                    grenades != null && grenades.TearGasPrefab != null ? grenades.TearGasRemaining : -1,
                    TeamGrenadeState.Capacity);
                DrawSlot(left + 321, top + 14, BodyControlModePanel.Equipment.Scope, ScopeIcon, "P",
                    character.ScopeRemaining, TeamCharacterNetworkController.ScopeCapacity);
                DrawAmmo(new Rect(width - 304f, bottom - 83f, 286f, 83f), shotgun, mud, character);

                string notice = BodyControlModePanel.CurrentNotice;
                if (!string.IsNullOrEmpty(notice))
                    GUI.Label(new Rect(left, top - 34, 432, 29), notice, centerStyle);
            }
            finally
            {
                GUI.matrix = oldMatrix;
            }
        }

        private void DrawScore(float center)
        {
            var round = MatchRoundController.Instance;
            if (round == null || round.State == MatchRoundFlowState.WaitingForMatch)
                return;

            var panel = new Rect(center - 188, 12, 376, 92);
            DrawRegion(equipment, ScorePanel, panel);
            var teamA = new Rect(panel.x + 10, panel.y + 9, 120, 42);
            var teamB = new Rect(panel.x + 246, panel.y + 9, 120, 42);
            DrawRegion(equipment, TeamAChip, teamA);
            DrawRegion(equipment, TeamBChip, teamB);
            DrawColoredLabel(teamA, "TEAM A", centerStyle, new Color32(79, 222, 225, 255));
            DrawColoredLabel(teamB, "TEAM B", centerStyle, TeamBAccentColor);
            DrawColoredLabel(new Rect(center - 46, panel.y + 6, 38, 45),
                round.TeamAWins.ToString(), scoreStyle, new Color32(79, 222, 225, 255));
            GUI.Label(new Rect(center - 10, panel.y + 6, 20, 45), ":", scoreStyle);
            DrawColoredLabel(new Rect(center + 8, panel.y + 6, 38, 45),
                round.TeamBWins.ToString(), scoreStyle, TeamBAccentColor);
            GUI.Label(new Rect(center - 65, panel.y + 52, 130, 29),
                $"ROUND {round.RoundNumber}", centerStyle);

            for (int i = 0; i < MatchRoundController.WinsToWinMatch; i++)
            {
                DrawRegion(equipment, i < round.TeamAWins ? TeamAWin : TeamAEmpty,
                    new Rect(teamA.center.x - 30 + i * 34, panel.y + 55, 25, 25));
                DrawRegion(equipment, i < round.TeamBWins ? TeamBWin : TeamBEmpty,
                    new Rect(teamB.center.x - 30 + i * 34, panel.y + 55, 25, 25));
            }
        }

        private void DrawHealth(Rect panel, TeamCharacterNetworkController character)
        {
            DrawRegion(equipment, HealthPanel, panel);
            GUI.Label(new Rect(panel.x + 15, panel.y + 8, 125, 27), "HEALTH", healthStyle);
            var health = character.Health;
            GUI.Label(new Rect(panel.x + 128, panel.y + 6, 130, 28),
                health != null ? $"{health.CurrentHealth} / {health.MaxHealth}" : "--", healthCountStyle);
            var bar = new Rect(panel.x + 14, panel.y + 39, panel.width - 28, 28);
            DrawRegion(equipment, HealthTrack, bar);
            if (health != null && health.MaxHealth > 0)
                DrawRegion(equipment, HealthFill, bar,
                    fill: Mathf.Clamp01((float)health.CurrentHealth / health.MaxHealth),
                    material: GetTeamAccent(character.Team));
        }

        private void DrawReticle(BodyAim aim, float scale, bool useOrange)
        {
            Camera camera = aim != null ? aim.ViewCamera : null;
            if (camera == null || !camera.isActiveAndEnabled)
                return;

            Vector3 pixel = camera.ViewportToScreenPoint(aim.AimViewport);
            Vector2 point = new Vector2(pixel.x, Screen.height - pixel.y) / scale;
            const float size = 68;
            DrawRegion(equipment, Reticle, new Rect(point.x - size * 0.5f, point.y - size * 0.5f, size, size),
                material: useOrange ? GetTeamAccent(ChaosTeam.TeamB) : null);
        }

        private Material GetTeamAccent(ChaosTeam team)
        {
            if (team != ChaosTeam.TeamB)
                return null;

            if (teamBAccent == null)
            {
                Shader shader = Resources.Load<Shader>("HeadHud/TeamBArrow");
                if (shader != null)
                {
                    teamBAccent = new Material(shader);
                    teamBAccent.SetVector("_AccentColor", (Color)TeamBAccentColor);
                }
            }

            return teamBAccent;
        }

        public void Dispose()
        {
            if (teamBAccent != null)
                Object.Destroy(teamBAccent);
        }

        private static void DrawColoredLabel(Rect rect, string text, GUIStyle style, Color color)
        {
            Color previous = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = previous;
        }

        private void DrawSlot(float x, float y, BodyControlModePanel.Equipment item,
            Rect icon, string key, int remaining, int capacity)
        {
            bool empty = remaining <= 0;
            bool selected = BodyControlModePanel.Selected == item;
            Rect bounds = new Rect(x, y, 96, 88);
            if (empty || selected)
                DrawRegion(equipment, selected ? SelectedSlot : EmptySlot, bounds);
            Rect iconBounds = new Rect(x + 22, y + 12, 55, 55);
            DrawRegion(equipment, icon, Fit(icon, iconBounds), opacity: empty ? 0.45f : 1f);
            if (empty)
                DrawRegion(equipment, EmptyMark, new Rect(x + 8, y + 4, 77, 77), opacity: 0.85f);
            if (!BodyControlModePanel.UsesHand)
                GUI.Label(new Rect(x + 8, y + 6, 40, 22), $"[{key}]", keyStyle);
            GUI.Label(new Rect(x + 8, y + 65, 80, 21),
                remaining >= 0 ? $"{remaining}/{capacity}" : "--", countStyle);
        }

        private void DrawAmmo(Rect bounds, TeamShotgunState shotgun, TeamMudState mud,
            TeamCharacterNetworkController character)
        {
            DrawRegion(equipment, AmmoPanel, bounds);
            int remaining = shotgun != null ? shotgun.RoundsInMagazine : 0;
            bool reloading = shotgun != null && shotgun.IsReloading;
            for (int i = 0; i < TeamShotgunState.MagazineCapacity; i++)
            {
                Rect shell = i < remaining ? FullShell : EmptyShell;
                DrawRegion(ammo, shell, new Rect(bounds.x + 15 + i * 23, bounds.y + 17, 18, 37));
            }

            GUI.Label(new Rect(bounds.x + 62, bounds.y + 10, bounds.width - 81, 35),
                shotgun != null ? $"AMMO  {remaining} / {TeamShotgunState.MagazineCapacity}" : "AMMO  --", ammoStyle);
            string status = shotgun == null ? "NOT CONFIGURED" :
                character.Health == null || character.Health.IsDead ? "UNAVAILABLE" :
                !MatchRoundController.LocalRoundActive ? "ROUND PAUSED" :
                reloading ? $"RELOADING  {shotgun.ReloadRemaining:0.0}s" :
                mud != null && mud.IsJammed ? "MUZZLE BLOCKED" :
                remaining == TeamShotgunState.MagazineCapacity ? "FULL" :
                (remaining == 0 ? "EMPTY · " : "") +
                (BodyControlModePanel.UsesHand ? "FIST TO RELOAD" : "R TO RELOAD");
            GUI.Label(new Rect(bounds.x + 56, bounds.y + 41, bounds.width - 75, 23), status, statusStyle);

            if (reloading)
            {
                DrawRegion(ammo, ReloadIcon, new Rect(bounds.x + 16, bounds.y + 58, 20, 20));
                Rect bar = new Rect(bounds.x + 45, bounds.y + 65, bounds.width - 64, 12);
                DrawRegion(ammo, ReloadTrack, bar);
                DrawRegion(ammo, ReloadFill, bar, fill: shotgun.ReloadProgress);
            }
        }

        private static Rect Fit(Rect source, Rect bounds)
        {
            float scale = Mathf.Min(bounds.width / source.width, bounds.height / source.height);
            Vector2 size = source.size * scale;
            return new Rect(bounds.center - size * 0.5f, size);
        }

        private static void DrawRegion(Texture2D texture, Rect source, Rect target,
            float opacity = 1f, float fill = 1f, Material material = null)
        {
            if (texture == null || fill <= 0f)
                return;

            Rect uv = new Rect(source.x / texture.width, 1f - source.yMax / texture.height,
                source.width * fill / texture.width, source.height / texture.height);
            target.width *= fill;
            if (material != null)
            {
                Matrix4x4 matrix = GUI.matrix;
                Vector2 min = matrix.MultiplyPoint3x4(target.min);
                Vector2 max = matrix.MultiplyPoint3x4(target.max);
                GUI.matrix = Matrix4x4.identity;
                Graphics.DrawTexture(Rect.MinMaxRect(min.x, min.y, max.x, max.y), texture,
                    uv, 0, 0, 0, 0, Color.white, material);
                GUI.matrix = matrix;
                return;
            }
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, opacity);
            GUI.DrawTextureWithTexCoords(target, texture, uv, true);
            GUI.color = previous;
        }

        private static GUIStyle MakeLabel(int size, TextAnchor alignment, Font font = null)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                font = font,
                fontStyle = font != null ? FontStyle.Normal : FontStyle.Bold,
                alignment = alignment,
                normal = { textColor = Color.white }
            };
        }
    }
}
