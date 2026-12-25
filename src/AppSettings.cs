using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace CatCursor
{
    public class AppSettings
    {
        public CoatId Coat = CoatId.Black;
        public int CustomFurArgb = Color.FromArgb(78, 62, 116).ToArgb();
        public int CustomEyeArgb = Color.FromArgb(234, 183, 60).ToArgb();
        public float Scale = 1.0f;
        public CursorDisplayMode CursorMode = CursorDisplayMode.SubtleDot;
        public bool SoundEnabled = true;
        public int Volume = 55; // 0..100
        public bool ShowStickerOutline = true;
        public bool ShowShadow = true;
        public bool ShowHotspotIndicator = true;
        public bool ShowClickRipples = true;
        public bool AutoBusyLoading = true;
        public bool EnableTypingDesk = true;
        public bool StartWithWindows = false;
        public bool Paused = false;

        public CatCoat CreateActiveCoat()
        {
            return CatCoat.Create(Coat, Color.FromArgb(CustomFurArgb), Color.FromArgb(CustomEyeArgb));
        }

        private static string GetSettingsPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CatCursor");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.ini");
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            s.StartWithWindows = StartupRegistryHelper.IsAutoStartEnabled();
            try
            {
                string path = GetSettingsPath();
                if (!File.Exists(path)) return s;
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    ApplyKey(s, k, v);
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsPath();
                List<string> lines = new List<string>
                {
                    "# Cat Cursor for Windows Settings",
                    "Coat=" + Coat.ToString(),
                    "CustomFurArgb=" + CustomFurArgb.ToString(CultureInfo.InvariantCulture),
                    "CustomEyeArgb=" + CustomEyeArgb.ToString(CultureInfo.InvariantCulture),
                    "Scale=" + Scale.ToString("0.###", CultureInfo.InvariantCulture),
                    "CursorMode=" + CursorMode.ToString(),
                    "SoundEnabled=" + SoundEnabled.ToString(),
                    "Volume=" + Volume.ToString(CultureInfo.InvariantCulture),
                    "ShowStickerOutline=" + ShowStickerOutline.ToString(),
                    "ShowShadow=" + ShowShadow.ToString(),
                    "ShowHotspotIndicator=" + ShowHotspotIndicator.ToString(),
                    "ShowClickRipples=" + ShowClickRipples.ToString(),
                    "AutoBusyLoading=" + AutoBusyLoading.ToString(),
                    "EnableTypingDesk=" + EnableTypingDesk.ToString()
                };
                File.WriteAllLines(path, lines.ToArray());
            }
            catch { }
        }

        private static void ApplyKey(AppSettings s, string k, string v)
        {
            int iv;
            float fv;
            bool bv;
            if (k == "Coat")
            {
                CoatId cid;
                if (Enum.TryParse<CoatId>(v, true, out cid)) s.Coat = cid;
            }
            else if (k == "CustomFurArgb" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.CustomFurArgb = iv;
            else if (k == "CustomEyeArgb" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.CustomEyeArgb = iv;
            else if (k == "Scale" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Scale = MathUtil.Clamp(fv, 0.5f, 2.0f);
            else if (k == "CursorMode")
            {
                CursorDisplayMode cm;
                if (Enum.TryParse<CursorDisplayMode>(v, true, out cm)) s.CursorMode = cm;
            }
            else if (k == "SoundEnabled" && bool.TryParse(v, out bv)) s.SoundEnabled = bv;
            else if (k == "Volume" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.Volume = Math.Max(0, Math.Min(100, iv));
            else if (k == "ShowStickerOutline" && bool.TryParse(v, out bv)) s.ShowStickerOutline = bv;
            else if (k == "ShowShadow" && bool.TryParse(v, out bv)) s.ShowShadow = bv;
            else if (k == "ShowHotspotIndicator" && bool.TryParse(v, out bv)) s.ShowHotspotIndicator = bv;
            else if (k == "ShowClickRipples" && bool.TryParse(v, out bv)) s.ShowClickRipples = bv;
            else if (k == "AutoBusyLoading" && bool.TryParse(v, out bv)) s.AutoBusyLoading = bv;
            else if (k == "EnableTypingDesk" && bool.TryParse(v, out bv)) s.EnableTypingDesk = bv;
        }
    }
}
