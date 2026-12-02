// AI assistance:
//   This script was generated with Claude Code, an AI coding assistant:
//   Anthropic (2026) Claude Code [Large language model].
//   Available at: https://claude.com/claude-code (Accessed: 28 November 2026).

using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FYP
{
    public class GameHud : MonoBehaviour
    {
        const int stripActions = 4;

        FYPPlayerController player;
        Health bossHealth;
        BossController boss;
        BossBrain brain;
        ActionPredictor predictor;
        AttemptManager attempts;
        TelemetryRecorder telemetry;
        bool showBrain;

        static readonly Color Bone = new Color(0.86f, 0.8f, 0.68f);
        static readonly Color Blood = new Color(0.55f, 0.06f, 0.05f);
        static readonly Color ChipGold = new Color(0.82f, 0.62f, 0.24f);
        static readonly Color StaminaGreen = new Color(0.22f, 0.52f, 0.2f);
        static readonly Color FocusBlue = new Color(0.2f, 0.33f, 0.68f);
        static readonly Color PoiseGrey = new Color(0.62f, 0.66f, 0.74f);

        string bossName;
        float bossChip = 1;
        float playerChip = 1;
        float staminaChip = 1;
        float lastBossHit = -10;
        float lastPlayerHit = -10;
        float lastStaminaDrop = -10;
        float lastStamina;
        float recentDamage;
        float slamReadyFlash = -10;
        bool slamWasCooling;

        void Awake()
        {
            player = FindFirstObjectByType<FYPPlayerController>();
            boss = FindFirstObjectByType<BossController>();
            bossHealth = boss.GetComponent<Health>();
            brain = FindFirstObjectByType<BossBrain>();
            predictor = FindFirstObjectByType<ActionPredictor>();
            attempts = FindFirstObjectByType<AttemptManager>();
            telemetry = FindFirstObjectByType<TelemetryRecorder>();
        }

        void Start()
        {
            bossName = boss.profile.name.Split('_')[0];
            bossHealth.onDamaged += OnBossDamaged;
            player.health.onDamaged += OnPlayerDamaged;
            lastStamina = player.stamina;
        }

        void OnBossDamaged(float amount)
        {
            recentDamage += amount;
            lastBossHit = Time.time;
        }

        void OnPlayerDamaged(float amount)
        {
            lastPlayerHit = Time.time;
        }

        void Update()
        {
            if (Keyboard.current.tabKey.wasPressedThisFrame)
                showBrain = !showBrain;

            float bossValue = bossHealth.currentHealth / bossHealth.maxHealth;
            float playerValue = player.health.currentHealth / player.health.maxHealth;
            float staminaValue = player.stamina / player.maxStamina;
            if (player.stamina < lastStamina - 0.5f)
                lastStaminaDrop = Time.time;
            lastStamina = player.stamina;

            bossChip = RetroGui.Chip(bossChip, bossValue, lastBossHit, 0.7f, 0.4f);
            playerChip = RetroGui.Chip(playerChip, playerValue, lastPlayerHit, 0.7f, 0.4f);
            staminaChip = RetroGui.Chip(staminaChip, staminaValue, lastStaminaDrop, 0.4f, 0.8f);
            if (Time.time - lastBossHit > 2.5f)
                recentDamage = 0;

            bool cooling = player.GetSlamCooldownLeft() > 0;
            if (slamWasCooling && !cooling)
                slamReadyFlash = Time.time;
            slamWasCooling = cooling;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            RetroGui.Begin();
            if (boss.state != BossState.Dormant)
                DrawBoss();
            DrawPlayer();
            DrawSlamIcon(14, RetroGui.Height - 40);
            DrawStrip();
            if (showBrain && predictor.chain != null)
                DrawBrain();
            RetroGui.End();
        }

        void DrawBoss()
        {
            float width = Mathf.Min(RetroGui.Width * 0.6f, 330);
            float x = Mathf.Round((RetroGui.Width - width) / 2);
            float y = 18;
            RetroGui.Text(x, y - 13, bossName, Bone, true);
            if (recentDamage > 0)
                RetroGui.Text(x + width, y - 13, recentDamage.ToString("0"), Bone, true, TextAnchor.UpperRight);
            RetroGui.Bar(x, y, width, 4, bossHealth.currentHealth / bossHealth.maxHealth, bossChip, Blood, ChipGold);

            float poise = boss.poise / boss.profile.poise;
            Color poiseColor = boss.state == BossState.Staggered && Mathf.Repeat(Time.time * 4, 1) < 0.5f ? Bone : PoiseGrey;
            RetroGui.Fill(x, y + 8, width, 2, new Color(0, 0, 0, 0.6f));
            RetroGui.Fill(x, y + 8, width * Mathf.Clamp01(poise), 2, poiseColor);
        }

        void DrawPlayer()
        {
            float x = 46;
            float y = RetroGui.Height - 38;
            RetroGui.Bar(x, y, 128, 4, player.health.currentHealth / player.health.maxHealth, playerChip, Blood, ChipGold);
            RetroGui.Bar(x, y + 9, 108 * player.maxStamina / 100f, 3, player.stamina / player.maxStamina, staminaChip, StaminaGreen, new Color(0.55f, 0.6f, 0.3f));
            RetroGui.Bar(x, y + 17, 78 * player.maxFocus / 100f, 2, player.focus / player.maxFocus, player.focus / player.maxFocus, FocusBlue, FocusBlue);
        }

        void DrawSlamIcon(float x, float y)
        {
            const float size = 22;
            float left = player.GetSlamCooldownLeft();
            bool flash = Time.time - slamReadyFlash < 0.35f;

            RetroGui.Fill(x - 1, y - 1, size + 2, size + 2, new Color(0.02f, 0.02f, 0.02f, 0.9f));
            RetroGui.Fill(x, y, size, size, new Color(0.09f, 0.07f, 0.07f, 0.9f));

            float cx = x + size / 2;
            if (left > 0)
            {
                float covered = Mathf.Ceil((size - 2) * left / player.slamCooldown);
                RetroGui.Fill(x + 1, y + size - 1 - covered, size - 2, covered, new Color(0.25f, 0.05f, 0.04f, 0.8f));
                RetroGui.Text(cx, y + 5, Mathf.Ceil(left).ToString("0"), Bone, true, TextAnchor.UpperCenter, 11);
            }
            else
            {
                Color glyph = flash ? Color.white : Bone;
                RetroGui.Fill(cx - 1, y + 3, 3, 8, glyph);
                RetroGui.Fill(cx - 4, y + 10, 9, 1, glyph);
                RetroGui.Fill(cx - 3, y + 11, 7, 1, glyph);
                RetroGui.Fill(cx - 2, y + 12, 5, 1, glyph);
                RetroGui.Fill(cx - 1, y + 13, 3, 1, glyph);
                RetroGui.Fill(cx, y + 14, 1, 1, glyph);
                RetroGui.Fill(x + 3, y + 16, size - 6, 2, glyph);
                RetroGui.Fill(cx - 8, y + 13, 2, 2, glyph);
                RetroGui.Fill(cx + 7, y + 13, 2, 2, glyph);
                RetroGui.Fill(x + 6, y + 18, 2, 1, glyph);
                RetroGui.Fill(x + 14, y + 18, 2, 1, glyph);
            }

            RetroGui.Frame(x - 2, y - 2, size + 4, size + 4, flash ? Color.white : new Color(0.45f, 0.38f, 0.28f, 0.8f));
            RetroGui.Fill(x - 2, y - 2, 8, 9, new Color(0.02f, 0.02f, 0.02f, 0.95f));
            RetroGui.Text(x, y - 2, "E", flash ? Color.white : Bone, false);
        }

        void DrawStrip()
        {
            float height = 9;
            float y = RetroGui.Height - height;
            RetroGui.Fill(0, y, RetroGui.Width, height, new Color(0, 0, 0, 0.6f));

            StringBuilder text = new StringBuilder();
            text.Append(telemetry.participantId);
            text.Append("  ATT ").Append(attempts.attemptNumber);
            text.Append(attempts.attemptActive ? "  " + attempts.GetTimeInAttempt().ToString("0.0") + "s" : "  RESTARTING");
            text.Append("  ACT ").Append(telemetry.history.Count);
            text.Append("  LAST ");
            int start = Mathf.Max(0, telemetry.history.Count - stripActions);
            for (int i = start; i < telemetry.history.Count; i++)
            {
                if (i > start)
                    text.Append(" > ");
                text.Append(telemetry.history[i].action);
            }
            text.Append("  BOSS ").Append(boss.state);
            if (boss.currentAttack >= 0)
                text.Append(":").Append(brain.profile.attacks[boss.currentAttack].name);
            text.Append("  COND ").Append(brain.mode);
            if (!brain.predictor.predictionEnabled)
                text.Append("/NOPRED");
            text.Append("  LOCK ").Append(player.isLockedOn ? "ON" : "OFF");
            RetroGui.SmoothText(4, y + 1, text.ToString(), new Color(0.7f, 0.68f, 0.62f), 7);
        }

        void DrawBrain()
        {
            float width = 150;
            float x = RetroGui.Width - width - 10;
            float y = 46;
            Color bone = new Color(0.86f, 0.8f, 0.68f);
            Color dim = new Color(0.6f, 0.57f, 0.5f);
            RetroGui.Fill(x, y, width, 102, new Color(0.03f, 0.03f, 0.03f, 0.75f));
            RetroGui.Frame(x - 1, y - 1, width + 2, 104, new Color(0.45f, 0.38f, 0.28f, 0.8f));
            RetroGui.SmoothText(x + 6, y + 3, "What the boss thinks", bone, 9, true, TextAnchor.UpperLeft);

            float row = y + 18;
            RetroGui.SmoothText(x + 6, row, predictor.hasLastAction ? "You will probably:" : "Watching you...", dim, 8, false, TextAnchor.UpperLeft);
            row += 10;
            if (predictor.hasLastAction)
            {
                string[] names = Enum.GetNames(typeof(PlayerAction));
                float[] prediction = predictor.GetPrediction();
                bool[] used = new bool[prediction.Length];
                for (int n = 0; n < 3; n++)
                {
                    int best = -1;
                    for (int i = 0; i < prediction.Length; i++)
                    {
                        if (!used[i] && (best < 0 || prediction[i] > prediction[best]))
                            best = i;
                    }
                    used[best] = true;
                    RetroGui.SmoothText(x + 10, row, names[best], n == 0 ? bone : dim, 8, false, TextAnchor.UpperLeft);
                    RetroGui.Fill(x + 78, row + 2, 50 * prediction[best], 4, n == 0 ? new Color(0.82f, 0.62f, 0.24f) : new Color(0.45f, 0.4f, 0.32f));
                    RetroGui.SmoothText(x + 132, row, (prediction[best] * 100).ToString("0") + "%", dim, 8, false, TextAnchor.UpperLeft);
                    row += 9;
                }
            }

            row += 4;
            string attack = brain.lastChoice >= 0 ? brain.profile.attacks[brain.lastChoice].name : "-";
            RetroGui.SmoothText(x + 6, row, "So it answers with:", dim, 8, false, TextAnchor.UpperLeft);
            row += 10;
            RetroGui.SmoothText(x + 10, row, attack, bone, 9, true, TextAnchor.UpperLeft);
            row += 13;
            RetroGui.SmoothText(x + 6, row, "Learned from " + predictor.observedCount + " moves", dim, 8, false, TextAnchor.UpperLeft);
            RetroGui.SmoothText(x + width - 6, y + 92, "Tab: hide", dim, 8, false, TextAnchor.UpperRight);
        }
    }

    public static class RetroGui
    {
        public const float VirtualHeight = 270f;

        static Texture2D white;
        static Font serif;
        static Font mono;
        static Font smoothMono;
        static Font smoothSerif;
        static GUIStyle smoothStyle;

        public static float Scale { get { return Mathf.Max(1, Mathf.Floor(Screen.height / VirtualHeight)); } }
        public static float Width { get { return Screen.width / Scale; } }
        public static float Height { get { return Screen.height / Scale; } }

        public static void Begin()
        {
            if (white == null)
            {
                white = new Texture2D(1, 1);
                white.SetPixel(0, 0, Color.white);
                white.filterMode = FilterMode.Point;
                white.Apply();
                serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 9);
                mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 7);
            }
            GUI.matrix = Matrix4x4.identity;
        }

        public static void End()
        {
            GUI.color = Color.white;
        }

        public static void Fill(float x, float y, float w, float h, Color color)
        {
            w = Mathf.Round(w);
            h = Mathf.Round(h);
            if (w <= 0 || h <= 0)
                return;
            float s = Scale;
            GUI.color = color;
            GUI.DrawTexture(new Rect(Mathf.Round(x) * s, Mathf.Round(y) * s, w * s, h * s), white);
        }

        public static void Frame(float x, float y, float w, float h, Color color)
        {
            Fill(x, y, w, 1, color);
            Fill(x, y + h - 1, w, 1, color);
            Fill(x, y, 1, h, color);
            Fill(x + w - 1, y, 1, h, color);
        }

        public static void Bar(float x, float y, float w, float h, float value, float chip, Color fill, Color chipColor)
        {
            Fill(x - 1, y - 1, w + 2, h + 2, new Color(0.02f, 0.02f, 0.02f, 0.9f));
            Fill(x, y, w, h, new Color(0.1f, 0.08f, 0.07f, 0.85f));
            Fill(x, y, w * Mathf.Clamp01(chip), h, chipColor);
            Fill(x, y, w * Mathf.Clamp01(value), h, fill);
            Fill(x, y, w * Mathf.Clamp01(value), 1, Color.Lerp(fill, Color.white, 0.25f));
            Frame(x - 2, y - 2, w + 4, h + 4, new Color(0.45f, 0.38f, 0.28f, 0.8f));
        }

        public static float TextWidth(string text, bool useSerif, int size = 0)
        {
            Font font = useSerif ? serif : mono;
            int px = size > 0 ? size : (useSerif ? 9 : 7);
            font.RequestCharactersInTexture(text, px);
            float width = 0;
            CharacterInfo info;
            foreach (char c in text)
            {
                if (font.GetCharacterInfo(c, out info, px))
                    width += info.advance;
            }
            return width;
        }

        public static void Text(float x, float y, string text, Color color, bool useSerif, TextAnchor anchor = TextAnchor.UpperLeft, int size = 0)
        {
            if (string.IsNullOrEmpty(text))
                return;
            Font font = useSerif ? serif : mono;
            int px = size > 0 ? size : (useSerif ? 9 : 7);
            float width = TextWidth(text, useSerif, size);
            if (anchor == TextAnchor.UpperCenter || anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.LowerCenter)
                x -= width / 2;
            else if (anchor == TextAnchor.UpperRight || anchor == TextAnchor.MiddleRight || anchor == TextAnchor.LowerRight)
                x -= width;
            x = Mathf.Round(x);
            y = Mathf.Round(y);
            Texture texture = font.material.mainTexture;
            texture.filterMode = FilterMode.Point;

            DrawGlyphs(font, px, text, x + 1, y + 1, new Color(0, 0, 0, color.a * 0.9f));
            DrawGlyphs(font, px, text, x, y, color);
        }

        static void DrawGlyphs(Font font, int px, string text, float x, float y, Color color)
        {
            float s = Scale;
            float baseline = y + px;
            font.material.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.Begin(GL.QUADS);
            GL.Color(color);
            float pen = x;
            CharacterInfo info;
            foreach (char c in text)
            {
                if (!font.GetCharacterInfo(c, out info, px))
                    continue;
                float left = (pen + info.minX) * s;
                float right = (pen + info.maxX) * s;
                float top = (baseline - info.maxY) * s;
                float bottom = (baseline - info.minY) * s;
                GL.TexCoord(info.uvTopLeft);
                GL.Vertex3(left, top, 0);
                GL.TexCoord(info.uvTopRight);
                GL.Vertex3(right, top, 0);
                GL.TexCoord(info.uvBottomRight);
                GL.Vertex3(right, bottom, 0);
                GL.TexCoord(info.uvBottomLeft);
                GL.Vertex3(left, bottom, 0);
                pen += info.advance;
            }
            GL.End();
            GL.PopMatrix();
        }

        public static void SmoothText(float x, float y, string text, Color color, int size)
        {
            SmoothText(x, y, text, color, size, false, TextAnchor.UpperLeft);
        }

        public static void SmoothText(float x, float y, string text, Color color, int size, bool useSerif, TextAnchor anchor)
        {
            if (smoothMono == null)
            {
                smoothMono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 12);
                smoothSerif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 12);
                smoothStyle = new GUIStyle();
            }
            float s = Scale;
            smoothStyle.font = useSerif ? smoothSerif : smoothMono;
            smoothStyle.fontSize = Mathf.RoundToInt(size * s);
            smoothStyle.alignment = anchor;
            float width = Screen.width;
            float left = x * s;
            if (anchor == TextAnchor.UpperRight)
                left -= width;
            GUI.color = Color.white;
            smoothStyle.normal.textColor = new Color(0, 0, 0, color.a);
            GUI.Label(new Rect(left + 1, y * s + 1, width, size * s * 2), text, smoothStyle);
            smoothStyle.normal.textColor = color;
            GUI.Label(new Rect(left, y * s, width, size * s * 2), text, smoothStyle);
        }

        public static float Chip(float chip, float value, float lastChange, float delay, float speed)
        {
            if (value >= chip)
                return value;
            if (Time.time - lastChange < delay)
                return chip;
            return Mathf.Max(value, chip - speed * Time.deltaTime);
        }
    }
}
