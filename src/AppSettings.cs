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
        public bool EnableCompanionGreetings = true;
        public bool StartWithWindows = false;
        public bool Paused = false;

        // Owner & Virtual Cat Raising / Shop state (persisted)
        public string OwnerName = "铲屎官";
        public float Intimacy = 72.0f;     // 0..100
        public float Hunger = 78.0f;       // 0..100
        public float Cleanliness = 82.0f;  // 0..100
        public float Grooming = 80.0f;     // 0..100
        public int Coins = 60;

        // Inventory counts (starter pack included so user can enjoy right away!)
        public int FoodCount = 3;          // 猫粮
        public int CanCount = 1;           // 高级猫罐头
        public int LitterKitCount = 2;     // 清香铲屎套装
        public int ClipperCount = 2;       // 静音理发器护理
        public int SpaKitCount = 1;        // 奢华保养SPA套装

        // Daily greeting & check-in persistence (YYYY-MM-DD)
        public string LastMorningDate = "";
        public string LastNoonDate = "";
        public string LastAfternoonDate = "";
        public string LastOffWorkDate = "";
        public string LastCheckInDate = "";
        public long LastSavedUtcTicks = 0;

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

            if (string.IsNullOrWhiteSpace(s.OwnerName)) s.OwnerName = "铲屎官";

            // Gentle offline decay since last saved timestamp (capped so it feels warm, never harsh)
            if (s.LastSavedUtcTicks > 0)
            {
                try
                {
                    DateTime prev = new DateTime(s.LastSavedUtcTicks, DateTimeKind.Utc);
                    double hoursAway = (DateTime.UtcNow - prev).TotalHours;
                    if (hoursAway > 0.25 && hoursAway < 24 * 30)
                    {
                        float dropInt = Math.Min(20f, (float)(hoursAway * 1.4));
                        float dropCare = Math.Min(30f, (float)(hoursAway * 2.2));
                        s.Intimacy = MathUtil.Clamp(s.Intimacy - dropInt, 5f, 100f);
                        s.Hunger = MathUtil.Clamp(s.Hunger - dropCare, 10f, 100f);
                        s.Cleanliness = MathUtil.Clamp(s.Cleanliness - dropCare * 0.8f, 10f, 100f);
                        s.Grooming = MathUtil.Clamp(s.Grooming - dropCare * 0.65f, 10f, 100f);
                    }
                }
                catch { }
            }

            return s;
        }

        public void Save()
        {
            try
            {
                LastSavedUtcTicks = DateTime.UtcNow.Ticks;
                string path = GetSettingsPath();
                string safeOwner = (OwnerName ?? "铲屎官").Replace("\r", "").Replace("\n", "").Trim();
                if (safeOwner.Length == 0) safeOwner = "铲屎官";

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
                    "EnableTypingDesk=" + EnableTypingDesk.ToString(),
                    "EnableCompanionGreetings=" + EnableCompanionGreetings.ToString(),
                    "OwnerName=" + safeOwner,
                    "Intimacy=" + Intimacy.ToString("0.##", CultureInfo.InvariantCulture),
                    "Hunger=" + Hunger.ToString("0.##", CultureInfo.InvariantCulture),
                    "Cleanliness=" + Cleanliness.ToString("0.##", CultureInfo.InvariantCulture),
                    "Grooming=" + Grooming.ToString("0.##", CultureInfo.InvariantCulture),
                    "Coins=" + Coins.ToString(CultureInfo.InvariantCulture),
                    "FoodCount=" + FoodCount.ToString(CultureInfo.InvariantCulture),
                    "CanCount=" + CanCount.ToString(CultureInfo.InvariantCulture),
                    "LitterKitCount=" + LitterKitCount.ToString(CultureInfo.InvariantCulture),
                    "ClipperCount=" + ClipperCount.ToString(CultureInfo.InvariantCulture),
                    "SpaKitCount=" + SpaKitCount.ToString(CultureInfo.InvariantCulture),
                    "LastMorningDate=" + (LastMorningDate ?? ""),
                    "LastNoonDate=" + (LastNoonDate ?? ""),
                    "LastAfternoonDate=" + (LastAfternoonDate ?? ""),
                    "LastOffWorkDate=" + (LastOffWorkDate ?? ""),
                    "LastCheckInDate=" + (LastCheckInDate ?? ""),
                    "LastSavedUtcTicks=" + LastSavedUtcTicks.ToString(CultureInfo.InvariantCulture)
                };
                File.WriteAllLines(path, lines.ToArray());
            }
            catch { }
        }

        private static void ApplyKey(AppSettings s, string k, string v)
        {
            int iv;
            long lv;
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
            else if (k == "EnableCompanionGreetings" && bool.TryParse(v, out bv)) s.EnableCompanionGreetings = bv;
            else if (k == "OwnerName") s.OwnerName = v;
            else if (k == "Intimacy" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Intimacy = MathUtil.Clamp(fv, 0f, 100f);
            else if (k == "Hunger" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Hunger = MathUtil.Clamp(fv, 0f, 100f);
            else if (k == "Cleanliness" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Cleanliness = MathUtil.Clamp(fv, 0f, 100f);
            else if (k == "Grooming" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Grooming = MathUtil.Clamp(fv, 0f, 100f);
            else if (k == "Coins" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.Coins = Math.Max(0, iv);
            else if (k == "FoodCount" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.FoodCount = Math.Max(0, iv);
            else if (k == "CanCount" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.CanCount = Math.Max(0, iv);
            else if (k == "LitterKitCount" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.LitterKitCount = Math.Max(0, iv);
            else if (k == "ClipperCount" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.ClipperCount = Math.Max(0, iv);
            else if (k == "SpaKitCount" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) s.SpaKitCount = Math.Max(0, iv);
            else if (k == "LastMorningDate") s.LastMorningDate = v;
            else if (k == "LastNoonDate") s.LastNoonDate = v;
            else if (k == "LastAfternoonDate") s.LastAfternoonDate = v;
            else if (k == "LastOffWorkDate") s.LastOffWorkDate = v;
            else if (k == "LastCheckInDate") s.LastCheckInDate = v;
            else if (k == "LastSavedUtcTicks" && long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out lv)) s.LastSavedUtcTicks = lv;
        }
    }
}
