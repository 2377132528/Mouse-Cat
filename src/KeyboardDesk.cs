using System;
using System.Collections.Generic;

namespace CatCursor
{
    public class DeskKeyDef
    {
        public int Index;
        public string Label;       // Short legend drawn on the miniature keycap
        public string BadgeLabel;  // Readable floating badge label (e.g. "Space", "Enter", "A")
        public int Row;            // 0 (top number row) .. 4 (bottom space row)
        public float Col;          // Normalized column start in key units (0..14)
        public float Width;        // Width in key units (1.0 = normal key, 5.4 = space)
        public bool IsRightHand;   // True = cat taps with Right paw, False = Left paw
        public uint[] VkCodes;     // Matching Windows Virtual Key codes

        // Normalized center on keyboard surface: uX in [-1..+1] (left to right), uY in [0..1] (top row to bottom row)
        public float NormX;
        public float NormY;
    }

    // Complete real compact 65% mechanical keyboard layout & live interactive typing state
    public class KeyboardDeskState
    {
        public const float TOTAL_COLS = 14.0f;
        public const int TOTAL_ROWS = 5;

        public static readonly List<DeskKeyDef> Keys = BuildLayout();
        private static readonly Dictionary<uint, int> VkToIndex = BuildLookup();

        // Live per-key held state and highlight glow timer (0..1)
        public readonly bool[] KeyHeld;
        public readonly float[] KeyGlow;

        // Latest pressed key floating badge
        public int LastKeyIndex = -1;
        public string LastBadgeText = "";
        public float LastBadgeTimer = 0f;

        // Monitor code-scroll animation offset & coffee steam clock
        public float MonitorScrollLines = 0f;
        public int TotalKeystrokes = 0;

        // Synchronized paw tap state (left and right hands work independently!)
        public float LeftTargetNormX = -0.35f;
        public float LeftTargetNormY = 0.50f;
        public float LeftTapBounce = 0f;   // 0..1 crisp tap impulse

        public float RightTargetNormX = 0.35f;
        public float RightTargetNormY = 0.50f;
        public float RightTapBounce = 0f;  // 0..1 crisp tap impulse

        public float GazeNormX = 0f;       // Cat eyes follow the key being typed!
        public float GazeNormY = 0.5f;

        private bool _spaceUseRight = false;

        public KeyboardDeskState()
        {
            KeyHeld = new bool[Keys.Count];
            KeyGlow = new float[Keys.Count];
        }

        public bool AnyKeyHeld()
        {
            for (int i = 0; i < KeyHeld.Length; i++)
            {
                if (KeyHeld[i]) return true;
            }
            return false;
        }

        // Returns matched key index (always maps to a valid visible key for visual feedback)
        public int PressVk(uint vkCode)
        {
            int idx = ResolveVk(vkCode);
            if (idx < 0) return -1;

            DeskKeyDef k = Keys[idx];
            KeyHeld[idx] = true;
            KeyGlow[idx] = 1.0f;
            LastKeyIndex = idx;
            LastBadgeText = k.BadgeLabel;
            LastBadgeTimer = 0.72f;
            TotalKeystrokes++;
            MonitorScrollLines += 0.35f;

            bool useRight = k.IsRightHand;
            if (vkCode == 0x20) // Spacebar alternates paws naturally!
            {
                useRight = _spaceUseRight;
                _spaceUseRight = !_spaceUseRight;
            }

            if (useRight)
            {
                RightTargetNormX = (vkCode == 0x20) ? 0.16f : k.NormX;
                RightTargetNormY = k.NormY;
                RightTapBounce = 1.0f;
            }
            else
            {
                LeftTargetNormX = (vkCode == 0x20) ? -0.16f : k.NormX;
                LeftTargetNormY = k.NormY;
                LeftTapBounce = 1.0f;
            }

            GazeNormX = k.NormX;
            GazeNormY = k.NormY;
            return idx;
        }

        public void ReleaseVk(uint vkCode)
        {
            int idx = ResolveVk(vkCode);
            if (idx >= 0 && idx < KeyHeld.Length)
            {
                KeyHeld[idx] = false;
            }
        }

        public void ClearAllHeld()
        {
            for (int i = 0; i < KeyHeld.Length; i++) KeyHeld[i] = false;
        }

        public void Update(float dt)
        {
            // Decay key highlights & tap bounces smoothly
            for (int i = 0; i < KeyGlow.Length; i++)
            {
                if (KeyHeld[i])
                {
                    KeyGlow[i] = 1.0f;
                }
                else if (KeyGlow[i] > 0f)
                {
                    KeyGlow[i] = Math.Max(0f, KeyGlow[i] - dt * 2.6f);
                }
            }

            if (LeftTapBounce > 0f) LeftTapBounce = Math.Max(0f, LeftTapBounce - dt * 6.5f);
            if (RightTapBounce > 0f) RightTapBounce = Math.Max(0f, RightTapBounce - dt * 6.5f);
            if (LastBadgeTimer > 0f) LastBadgeTimer = Math.Max(0f, LastBadgeTimer - dt);
        }

        public static int ResolveVk(uint vk)
        {
            int idx;
            if (VkToIndex.TryGetValue(vk, out idx)) return idx;
            // Numpad 0..9 -> map cleanly onto top number row 0..9
            if (vk >= 0x60 && vk <= 0x69)
            {
                uint mapped = (vk == 0x60) ? 0x30u : (0x31u + (vk - 0x61u));
                if (VkToIndex.TryGetValue(mapped, out idx)) return idx;
            }
            // Function keys F1..F12 -> map cleanly across number row
            if (vk >= 0x70 && vk <= 0x7B)
            {
                int col = Math.Min(11, (int)(vk - 0x70));
                return col;
            }
            return -1;
        }

        private static List<DeskKeyDef> BuildLayout()
        {
            List<DeskKeyDef> list = new List<DeskKeyDef>(66);

            // Row 0: Esc/1..0/-/=/Back (total width = 14.0)
            AddKey(list, "1", "1", 0, 0.0f, 1.0f, false, 0x31, 0x1B, 0xC0); // 1, Esc, `~
            AddKey(list, "2", "2", 0, 1.0f, 1.0f, false, 0x32);
            AddKey(list, "3", "3", 0, 2.0f, 1.0f, false, 0x33);
            AddKey(list, "4", "4", 0, 3.0f, 1.0f, false, 0x34);
            AddKey(list, "5", "5", 0, 4.0f, 1.0f, false, 0x35);
            AddKey(list, "6", "6", 0, 5.0f, 1.0f, true,  0x36);
            AddKey(list, "7", "7", 0, 6.0f, 1.0f, true,  0x37);
            AddKey(list, "8", "8", 0, 7.0f, 1.0f, true,  0x38);
            AddKey(list, "9", "9", 0, 8.0f, 1.0f, true,  0x39);
            AddKey(list, "0", "0", 0, 9.0f, 1.0f, true,  0x30);
            AddKey(list, "-", "-", 0, 10.0f, 1.0f, true, 0xBD, 0x6D);
            AddKey(list, "=", "=", 0, 11.0f, 1.0f, true, 0xBB, 0x6B);
            AddKey(list, "⌫", "Back", 0, 12.0f, 2.0f, true, 0x08, 0x2E); // Backspace, Delete

            // Row 1: Tab + Q W E R T Y U I O P [ ] (total = 14.0)
            AddKey(list, "⇥", "Tab", 1, 0.0f, 1.4f, false, 0x09);
            AddKey(list, "Q", "Q", 1, 1.4f, 1.0f, false, 0x51);
            AddKey(list, "W", "W", 1, 2.4f, 1.0f, false, 0x57);
            AddKey(list, "E", "E", 1, 3.4f, 1.0f, false, 0x45);
            AddKey(list, "R", "R", 1, 4.4f, 1.0f, false, 0x52);
            AddKey(list, "T", "T", 1, 5.4f, 1.0f, false, 0x54);
            AddKey(list, "Y", "Y", 1, 6.4f, 1.0f, true,  0x59);
            AddKey(list, "U", "U", 1, 7.4f, 1.0f, true,  0x55);
            AddKey(list, "I", "I", 1, 8.4f, 1.0f, true,  0x49);
            AddKey(list, "O", "O", 1, 9.4f, 1.0f, true,  0x4F);
            AddKey(list, "P", "P", 1, 10.4f, 1.0f, true, 0x50);
            AddKey(list, "[", "[", 1, 11.4f, 1.0f, true, 0xDB);
            AddKey(list, "]", "]", 1, 12.4f, 1.6f, true, 0xDD, 0xDC);

            // Row 2: Caps + A S D F G H J K L ; Enter (total = 14.0)
            AddKey(list, "⇪", "Caps", 2, 0.0f, 1.7f, false, 0x14);
            AddKey(list, "A", "A", 2, 1.7f, 1.0f, false, 0x41);
            AddKey(list, "S", "S", 2, 2.7f, 1.0f, false, 0x53);
            AddKey(list, "D", "D", 2, 3.7f, 1.0f, false, 0x44);
            AddKey(list, "F", "F", 2, 4.7f, 1.0f, false, 0x46);
            AddKey(list, "G", "G", 2, 5.7f, 1.0f, false, 0x47);
            AddKey(list, "H", "H", 2, 6.7f, 1.0f, true,  0x48);
            AddKey(list, "J", "J", 2, 7.7f, 1.0f, true,  0x4A);
            AddKey(list, "K", "K", 2, 8.7f, 1.0f, true,  0x4B);
            AddKey(list, "L", "L", 2, 9.7f, 1.0f, true,  0x4C);
            AddKey(list, ";", ";", 2, 10.7f, 1.0f, true, 0xBA, 0xDE);
            AddKey(list, "↵", "Enter", 2, 11.7f, 2.3f, true, 0x0D);

            // Row 3: Shift + Z X C V B N M , . / ↑ Shift (total = 14.0)
            AddKey(list, "⇧", "Shift", 3, 0.0f, 2.1f, false, 0xA0, 0x10);
            AddKey(list, "Z", "Z", 3, 2.1f, 1.0f, false, 0x5A);
            AddKey(list, "X", "X", 3, 3.1f, 1.0f, false, 0x58);
            AddKey(list, "C", "C", 3, 4.1f, 1.0f, false, 0x43);
            AddKey(list, "V", "V", 3, 5.1f, 1.0f, false, 0x56);
            AddKey(list, "B", "B", 3, 6.1f, 1.0f, false, 0x42);
            AddKey(list, "N", "N", 3, 7.1f, 1.0f, true,  0x4E);
            AddKey(list, "M", "M", 3, 8.1f, 1.0f, true,  0x4D);
            AddKey(list, ",", ",", 3, 9.1f, 1.0f, true,  0xBC);
            AddKey(list, ".", ".", 3, 10.1f, 1.0f, true, 0xBE, 0x6E);
            AddKey(list, "/", "/", 3, 11.1f, 1.0f, true, 0xBF, 0x6F);
            AddKey(list, "↑", "Up", 3, 12.1f, 0.95f, true, 0x26);
            AddKey(list, "⇧", "Shift", 3, 13.05f, 0.95f, true, 0xA1);

            // Row 4: Ctrl Win Alt [ Space ] Alt ← ↓ → (total = 14.0)
            AddKey(list, "Ctrl", "Ctrl", 4, 0.0f, 1.5f, false, 0xA2, 0x11);
            AddKey(list, "⊞", "Win", 4, 1.5f, 1.2f, false, 0x5B, 0x5C);
            AddKey(list, "Alt", "Alt", 4, 2.7f, 1.3f, false, 0xA4, 0x12);
            AddKey(list, "SPACE", "Space", 4, 4.0f, 5.8f, false, 0x20);
            AddKey(list, "Ctrl", "Ctrl", 4, 9.8f, 1.3f, true, 0xA3, 0xA5);
            AddKey(list, "←", "Left", 4, 11.1f, 0.95f, true, 0x25);
            AddKey(list, "↓", "Down", 4, 12.05f, 0.95f, true, 0x28);
            AddKey(list, "→", "Right", 4, 13.00f, 1.00f, true, 0x27);

            return list;
        }

        private static void AddKey(List<DeskKeyDef> list, string label, string badge, int row, float col, float w, bool rightHand, params uint[] vks)
        {
            float cx = col + w * 0.5f;
            DeskKeyDef def = new DeskKeyDef
            {
                Index = list.Count,
                Label = label,
                BadgeLabel = badge,
                Row = row,
                Col = col,
                Width = w,
                IsRightHand = rightHand,
                VkCodes = vks,
                NormX = (cx / TOTAL_COLS) * 2.0f - 1.0f,
                NormY = (row + 0.5f) / TOTAL_ROWS
            };
            list.Add(def);
        }

        private static Dictionary<uint, int> BuildLookup()
        {
            Dictionary<uint, int> map = new Dictionary<uint, int>();
            for (int i = 0; i < Keys.Count; i++)
            {
                uint[] vks = Keys[i].VkCodes;
                for (int j = 0; j < vks.Length; j++)
                {
                    if (!map.ContainsKey(vks[j])) map[vks[j]] = i;
                }
            }
            return map;
        }
    }
}
