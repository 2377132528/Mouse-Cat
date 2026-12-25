using System;
using System.Collections.Generic;
using System.Drawing;

namespace CatCursor
{
    public enum CoatId
    {
        Black,
        Orange,
        Tuxedo,
        White,
        GreyTabby,
        Calico,
        Custom
    }

    public class CatCoat
    {
        public CoatId Id;
        public string Name;
        public string DisplayNameCn;
        public Color Fur;
        public Color Rim;
        public Color Eye;
        public Color Lid;
        public Color? Pupil;
        public Color? Stripe;
        public Color? SecondaryPatch;
        public Color? BellyPatch;
        public Color Mouth;
        public Color Tongue;
        public Color Sticker;
        public Color SpinLight;
        public Color SpinDark;
        public bool HasWhitePaws;
        public bool IsRingEye; // True for Black cat iconic golden-ring eyes
        public float PitchRate;

        public static readonly Color DefaultSticker = Color.FromArgb(246, 246, 243); // #F6F6F3
        public static readonly Color DefaultAmber = Color.FromArgb(233, 181, 58);    // #E9B53A
        public static readonly Color DefaultTongue = Color.FromArgb(242, 135, 140);  // #F2878C

        public static CatCoat Create(CoatId id, Color? customFur = null, Color? customEye = null)
        {
            switch (id)
            {
                case CoatId.Black:
                    return new CatCoat
                    {
                        Id = CoatId.Black,
                        Name = "Black cat",
                        DisplayNameCn = "小黑猫",
                        Fur = Color.FromArgb(5, 5, 5),         // #050505
                        Rim = Color.FromArgb(65, 65, 65),      // #414141
                        Eye = Color.FromArgb(234, 183, 60),    // #EAB73C
                        Lid = Color.FromArgb(234, 183, 60),    // #EAB73C
                        Pupil = Color.FromArgb(5, 5, 5),
                        Stripe = null,
                        Mouth = Color.FromArgb(163, 42, 56),   // #A32A38
                        Tongue = DefaultTongue,
                        Sticker = DefaultSticker,
                        SpinLight = Color.White,
                        SpinDark = Color.FromArgb(62, 62, 62),
                        IsRingEye = true,
                        PitchRate = 1.06f
                    };

                case CoatId.Orange:
                    return new CatCoat
                    {
                        Id = CoatId.Orange,
                        Name = "Orange striped cat",
                        DisplayNameCn = "橘纹猫",
                        Fur = Color.FromArgb(238, 142, 53),    // #EE8E35
                        Rim = Color.FromArgb(180, 82, 15),     // #B4520F
                        Eye = Color.FromArgb(255, 243, 214),   // #FFF3D6
                        Lid = Color.FromArgb(74, 31, 6),       // #4A1F06
                        Pupil = Color.FromArgb(29, 13, 4),     // #1D0D04
                        Stripe = Color.FromArgb(197, 95, 20),  // #C55F14
                        Mouth = Color.FromArgb(107, 20, 32),   // #6B1420
                        Tongue = DefaultTongue,
                        Sticker = DefaultSticker,
                        SpinLight = Color.White,
                        SpinDark = Color.FromArgb(190, 92, 20),
                        IsRingEye = false,
                        PitchRate = 0.88f
                    };

                case CoatId.Tuxedo:
                    return new CatCoat
                    {
                        Id = CoatId.Tuxedo,
                        Name = "Tuxedo cat",
                        DisplayNameCn = "奶牛猫",
                        Fur = Color.FromArgb(20, 22, 26),
                        Rim = Color.FromArgb(74, 78, 86),
                        Eye = Color.FromArgb(132, 212, 118),
                        Lid = Color.FromArgb(132, 212, 118),
                        Pupil = Color.FromArgb(12, 14, 16),
                        BellyPatch = Color.FromArgb(248, 248, 245),
                        HasWhitePaws = true,
                        Mouth = Color.FromArgb(163, 42, 56),
                        Tongue = DefaultTongue,
                        Sticker = DefaultSticker,
                        SpinLight = Color.White,
                        SpinDark = Color.FromArgb(74, 78, 86),
                        IsRingEye = true,
                        PitchRate = 1.02f
                    };

                case CoatId.White:
                    return new CatCoat
                    {
                        Id = CoatId.White,
                        Name = "Snow white cat",
                        DisplayNameCn = "小白猫",
                        Fur = Color.FromArgb(247, 245, 240),
                        Rim = Color.FromArgb(208, 202, 194),
                        Eye = Color.FromArgb(95, 175, 232),
                        Lid = Color.FromArgb(84, 76, 70),
                        Pupil = Color.FromArgb(24, 34, 48),
                        Mouth = Color.FromArgb(186, 72, 86),
                        Tongue = DefaultTongue,
                        Sticker = Color.FromArgb(228, 225, 219),
                        SpinLight = Color.FromArgb(95, 175, 232),
                        SpinDark = Color.FromArgb(170, 165, 158),
                        IsRingEye = false,
                        PitchRate = 1.12f
                    };

                case CoatId.GreyTabby:
                    return new CatCoat
                    {
                        Id = CoatId.GreyTabby,
                        Name = "Silver tabby cat",
                        DisplayNameCn = "银渐层",
                        Fur = Color.FromArgb(148, 154, 162),
                        Rim = Color.FromArgb(96, 102, 110),
                        Eye = Color.FromArgb(245, 242, 224),
                        Lid = Color.FromArgb(46, 50, 56),
                        Pupil = Color.FromArgb(26, 30, 34),
                        Stripe = Color.FromArgb(86, 92, 100),
                        Mouth = Color.FromArgb(140, 42, 54),
                        Tongue = DefaultTongue,
                        Sticker = DefaultSticker,
                        SpinLight = Color.White,
                        SpinDark = Color.FromArgb(86, 92, 100),
                        IsRingEye = false,
                        PitchRate = 0.96f
                    };

                case CoatId.Calico:
                    return new CatCoat
                    {
                        Id = CoatId.Calico,
                        Name = "Calico cat",
                        DisplayNameCn = "三花猫",
                        Fur = Color.FromArgb(245, 240, 232),
                        Rim = Color.FromArgb(196, 184, 168),
                        Eye = Color.FromArgb(255, 245, 218),
                        Lid = Color.FromArgb(56, 34, 20),
                        Pupil = Color.FromArgb(28, 18, 12),
                        Stripe = Color.FromArgb(232, 134, 48),
                        SecondaryPatch = Color.FromArgb(42, 36, 34),
                        Mouth = Color.FromArgb(165, 58, 70),
                        Tongue = DefaultTongue,
                        Sticker = Color.FromArgb(226, 222, 214),
                        SpinLight = Color.FromArgb(232, 134, 48),
                        SpinDark = Color.FromArgb(56, 48, 44),
                        IsRingEye = false,
                        PitchRate = 1.04f
                    };

                case CoatId.Custom:
                default:
                    Color fur = customFur.HasValue ? customFur.Value : Color.FromArgb(78, 62, 116);
                    Color eye = customEye.HasValue ? customEye.Value : Color.FromArgb(234, 183, 60);
                    float lum = (0.299f * fur.R + 0.587f * fur.G + 0.114f * fur.B) / 255f;
                    bool dark = lum < 0.35f;
                    Color rim = dark
                        ? Color.FromArgb(Math.Min(255, fur.R + 58), Math.Min(255, fur.G + 58), Math.Min(255, fur.B + 58))
                        : Color.FromArgb((int)(fur.R * 0.72f), (int)(fur.G * 0.72f), (int)(fur.B * 0.72f));
                    return new CatCoat
                    {
                        Id = CoatId.Custom,
                        Name = "Custom cat",
                        DisplayNameCn = "自定义配色",
                        Fur = fur,
                        Rim = rim,
                        Eye = eye,
                        Lid = dark ? eye : rim,
                        Pupil = Color.FromArgb(16, 14, 14),
                        Stripe = null,
                        Mouth = Color.FromArgb(163, 42, 56),
                        Tongue = DefaultTongue,
                        Sticker = lum > 0.85f ? Color.FromArgb(220, 218, 212) : DefaultSticker,
                        SpinLight = Color.White,
                        SpinDark = rim,
                        IsRingEye = dark,
                        PitchRate = 1.00f
                    };
            }
        }

        public static List<CatCoat> AllPresets(Color customFur, Color customEye)
        {
            return new List<CatCoat>
            {
                Create(CoatId.Black),
                Create(CoatId.Orange),
                Create(CoatId.Tuxedo),
                Create(CoatId.White),
                Create(CoatId.GreyTabby),
                Create(CoatId.Calico),
                Create(CoatId.Custom, customFur, customEye)
            };
        }
    }
}
