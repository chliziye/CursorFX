using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace CursorFX
{
    public enum FXTheme
    {
        PrismAurora,
        CyberNebula,
        SunsetMirage,
        AuroraIce,
        ObsidianViolet,
        SakuraMist
    }

    public enum FXPreset
    {
        SilkAndStars,
        SilkOnly,
        StarsOnly
    }

    public enum FXScale
    {
        Compact,
        Balanced,
        Bold
    }

    public enum PetMode
    {
        Roam,
        Follow,
        Stay
    }

    public enum PetSize
    {
        Small,
        Standard,
        Large
    }

    public enum PetChatFrequency
    {
        Off,
        Occasional,
        Moderate,
        Active
    }

    public static class FXThemeHelper
    {
        public static string GetDisplayName(FXTheme theme)
        {
            switch (theme)
            {
                case FXTheme.PrismAurora:    return "幻彩极光 · Apple 流动棱镜";
                case FXTheme.CyberNebula:    return "赛博星云 · 动态渐变";
                case FXTheme.SunsetMirage:   return "落日流金 · 动态渐变";
                case FXTheme.AuroraIce:      return "极光冰蓝";
                case FXTheme.ObsidianViolet: return "曜石暮紫";
                case FXTheme.SakuraMist:     return "樱落微粉";
                default:                     return "幻彩极光";
            }
        }

        public static Color[] GetPalette(FXTheme theme)
        {
            switch (theme)
            {
                case FXTheme.PrismAurora:
                    return new Color[]
                    {
                        Color.FromArgb(255, 56, 214, 255),
                        Color.FromArgb(255, 143, 112, 255),
                        Color.FromArgb(255, 255, 92, 184),
                        Color.FromArgb(255, 255, 168, 82),
                        Color.FromArgb(255, 61, 230, 199)
                    };
                case FXTheme.CyberNebula:
                    return new Color[]
                    {
                        Color.FromArgb(255, 13, 245, 199),
                        Color.FromArgb(255, 36, 184, 255),
                        Color.FromArgb(255, 148, 82, 255),
                        Color.FromArgb(255, 250, 61, 173)
                    };
                case FXTheme.SunsetMirage:
                    return new Color[]
                    {
                        Color.FromArgb(255, 255, 194, 77),
                        Color.FromArgb(255, 255, 117, 107),
                        Color.FromArgb(255, 235, 92, 194),
                        Color.FromArgb(255, 143, 112, 255)
                    };
                case FXTheme.AuroraIce:
                    return new Color[]
                    {
                        Color.FromArgb(255, 56, 199, 250),
                        Color.FromArgb(255, 92, 133, 250),
                        Color.FromArgb(255, 138, 224, 255)
                    };
                case FXTheme.ObsidianViolet:
                    return new Color[]
                    {
                        Color.FromArgb(255, 158, 112, 250),
                        Color.FromArgb(255, 71, 199, 240),
                        Color.FromArgb(255, 214, 128, 250)
                    };
                case FXTheme.SakuraMist:
                    return new Color[]
                    {
                        Color.FromArgb(255, 250, 143, 189),
                        Color.FromArgb(255, 194, 148, 245),
                        Color.FromArgb(255, 255, 194, 214)
                    };
                default:
                    return new Color[] { Color.Cyan, Color.Blue };
            }
        }

        public static Color SampleColor(FXTheme theme, double phase)
        {
            Color[] palette = GetPalette(theme);
            if (palette.Length == 0) return Color.White;
            if (palette.Length == 1) return palette[0];

            double wrapped = phase - Math.Floor(phase);
            double scaled = wrapped * palette.Length;
            int idx0 = ((int)scaled) % palette.Length;
            int idx1 = (idx0 + 1) % palette.Length;
            double frac = scaled - Math.Floor(scaled);

            Color c0 = palette[idx0];
            Color c1 = palette[idx1];
            int r = ClampByte((int)Math.Round(c0.R + (c1.R - c0.R) * frac));
            int g = ClampByte((int)Math.Round(c0.G + (c1.G - c0.G) * frac));
            int b = ClampByte((int)Math.Round(c0.B + (c1.B - c0.B) * frac));
            return Color.FromArgb(255, r, g, b);
        }

        public static Color GetRightClickColor(FXTheme theme)
        {
            switch (theme)
            {
                case FXTheme.PrismAurora:    return Color.FromArgb(255, 255, 158, 61);
                case FXTheme.CyberNebula:    return Color.FromArgb(255, 255, 209, 51);
                case FXTheme.SunsetMirage:   return Color.FromArgb(255, 61, 219, 250);
                case FXTheme.AuroraIce:      return Color.FromArgb(255, 245, 112, 173);
                case FXTheme.ObsidianViolet: return Color.FromArgb(255, 245, 133, 148);
                case FXTheme.SakuraMist:     return Color.FromArgb(255, 92, 194, 250);
                default:                     return Color.FromArgb(255, 255, 158, 61);
            }
        }

        public static Color CoreHighlightColor
        {
            get { return Color.FromArgb(255, 247, 250, 255); }
        }

        public static string GetPresetName(FXPreset preset)
        {
            switch (preset)
            {
                case FXPreset.SilkAndStars: return "丝绸拖尾 + 微光星尘 + 点击涟漪";
                case FXPreset.SilkOnly:     return "极简丝绸拖尾 + 点击涟漪";
                case FXPreset.StarsOnly:    return "纯微光星尘 + 点击涟漪";
                default:                    return "丝绸拖尾 + 微光星尘 + 点击涟漪";
            }
        }

        public static string GetScaleName(FXScale scale)
        {
            switch (scale)
            {
                case FXScale.Compact:  return "精致小巧";
                case FXScale.Balanced: return "标准平衡";
                case FXScale.Bold:     return "醒目大屏";
                default:               return "标准平衡";
            }
        }

        public static float GetScaleMultiplier(FXScale scale)
        {
            switch (scale)
            {
                case FXScale.Compact:  return 0.80f;
                case FXScale.Balanced: return 1.00f;
                case FXScale.Bold:     return 1.28f;
                default:               return 1.00f;
            }
        }

        public static string GetPetModeName(PetMode mode)
        {
            switch (mode)
            {
                case PetMode.Roam:   return "自由散步";
                case PetMode.Follow: return "追随鼠标";
                case PetMode.Stay:   return "安静待机";
                default:             return "自由散步";
            }
        }

        public static string GetPetSizeName(PetSize size)
        {
            switch (size)
            {
                case PetSize.Small:    return "小巧";
                case PetSize.Standard: return "标准";
                case PetSize.Large:    return "大只";
                default:               return "标准";
            }
        }

        public static float GetPetSpriteSide(PetSize size)
        {
            switch (size)
            {
                case PetSize.Small:    return 56f;
                case PetSize.Standard: return 74f;
                case PetSize.Large:    return 96f;
                default:               return 74f;
            }
        }

        public static string GetPetChatFreqName(PetChatFrequency freq)
        {
            switch (freq)
            {
                case PetChatFrequency.Off:        return "关闭";
                case PetChatFrequency.Occasional: return "偶尔（约 15 分钟）";
                case PetChatFrequency.Moderate:   return "适中（约 8 分钟）";
                case PetChatFrequency.Active:     return "活跃（约 4 分钟）";
                default:                          return "偶尔（约 15 分钟）";
            }
        }

        public static double GetNextChatIntervalSeconds(PetChatFrequency freq, Random rng)
        {
            switch (freq)
            {
                case PetChatFrequency.Off:        return 0.0;
                case PetChatFrequency.Occasional: return 780.0 + rng.NextDouble() * 300.0;
                case PetChatFrequency.Moderate:   return 420.0 + rng.NextDouble() * 140.0;
                case PetChatFrequency.Active:     return 190.0 + rng.NextDouble() * 90.0;
                default:                          return 840.0;
            }
        }

        public static int ClampByte(int v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return v;
        }
    }

    public sealed class FXSettings
    {
        public static readonly FXSettings Shared = new FXSettings();

        public bool Enabled { get; set; }
        public bool ShowTrail { get; set; }
        public bool ShowParticles { get; set; }
        public bool ShowRipples { get; set; }
        public FXTheme Theme { get; set; }
        public FXScale Scale { get; set; }
        public bool ShowPet { get; set; }
        public PetMode PetMode { get; set; }
        public PetSize PetSize { get; set; }
        public PetChatFrequency PetChatFreq { get; set; }
        public bool HasSavedPetPos { get; set; }
        public float SavedPetX { get; set; }
        public float SavedPetY { get; set; }

        private readonly string _configPath;

        private FXSettings()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "CursorFX");
            _configPath = Path.Combine(dir, "settings.ini");

            Enabled = true;
            ShowTrail = true;
            ShowParticles = true;
            ShowRipples = true;
            Theme = FXTheme.PrismAurora;
            Scale = FXScale.Balanced;
            ShowPet = true;
            PetMode = PetMode.Roam;
            PetSize = PetSize.Standard;
            PetChatFreq = PetChatFrequency.Occasional;
            HasSavedPetPos = false;
            SavedPetX = 0f;
            SavedPetY = 0f;

            Load();
        }

        public void ApplyPreset(FXPreset preset)
        {
            switch (preset)
            {
                case FXPreset.SilkAndStars:
                    ShowTrail = true;
                    ShowParticles = true;
                    ShowRipples = true;
                    break;
                case FXPreset.SilkOnly:
                    ShowTrail = true;
                    ShowParticles = false;
                    ShowRipples = true;
                    break;
                case FXPreset.StarsOnly:
                    ShowTrail = false;
                    ShowParticles = true;
                    ShowRipples = true;
                    break;
            }
            Save();
        }

        public FXPreset? CurrentPreset
        {
            get
            {
                if (ShowTrail && ShowParticles && ShowRipples) return FXPreset.SilkAndStars;
                if (ShowTrail && !ShowParticles && ShowRipples) return FXPreset.SilkOnly;
                if (!ShowTrail && ShowParticles && ShowRipples) return FXPreset.StarsOnly;
                return null;
            }
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(_configPath)) return;
                string[] lines = File.ReadAllLines(_configPath);
                foreach (string raw in lines)
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim();
                    string val = raw.Substring(eq + 1).Trim();

                    bool bVal;
                    if (key == "Enabled" && bool.TryParse(val, out bVal)) Enabled = bVal;
                    else if (key == "ShowTrail" && bool.TryParse(val, out bVal)) ShowTrail = bVal;
                    else if (key == "ShowParticles" && bool.TryParse(val, out bVal)) ShowParticles = bVal;
                    else if (key == "ShowRipples" && bool.TryParse(val, out bVal)) ShowRipples = bVal;
                    else if (key == "Theme")
                    {
                        FXTheme t;
                        if (Enum.TryParse<FXTheme>(val, out t)) Theme = t;
                    }
                    else if (key == "Scale")
                    {
                        FXScale s;
                        if (Enum.TryParse<FXScale>(val, out s)) Scale = s;
                    }
                    else if (key == "ShowPet" && bool.TryParse(val, out bVal)) ShowPet = bVal;
                    else if (key == "PetMode")
                    {
                        PetMode pm;
                        if (Enum.TryParse<PetMode>(val, out pm)) PetMode = pm;
                    }
                    else if (key == "PetSize")
                    {
                        PetSize ps;
                        if (Enum.TryParse<PetSize>(val, out ps)) PetSize = ps;
                    }
                    else if (key == "PetChatFreq")
                    {
                        PetChatFrequency pcf;
                        if (Enum.TryParse<PetChatFrequency>(val, out pcf)) PetChatFreq = pcf;
                    }
                    else if (key == "HasSavedPetPos" && bool.TryParse(val, out bVal)) HasSavedPetPos = bVal;
                    else if (key == "SavedPetX")
                    {
                        float fx;
                        if (float.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fx)) SavedPetX = fx;
                    }
                    else if (key == "SavedPetY")
                    {
                        float fy;
                        if (float.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fy)) SavedPetY = fy;
                    }
                }
            }
            catch
            {
                // Keep defaults on malformed settings file
            }
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(_configPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string[] lines = new string[]
                {
                    "Enabled=" + Enabled,
                    "ShowTrail=" + ShowTrail,
                    "ShowParticles=" + ShowParticles,
                    "ShowRipples=" + ShowRipples,
                    "Theme=" + Theme,
                    "Scale=" + Scale,
                    "ShowPet=" + ShowPet,
                    "PetMode=" + PetMode,
                    "PetSize=" + PetSize,
                    "PetChatFreq=" + PetChatFreq,
                    "HasSavedPetPos=" + HasSavedPetPos,
                    "SavedPetX=" + SavedPetX.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "SavedPetY=" + SavedPetY.ToString(System.Globalization.CultureInfo.InvariantCulture)
                };
                File.WriteAllLines(_configPath, lines);
            }
            catch
            {
                // Ignore IO errors when saving user preferences
            }
        }
    }

    public struct TrailPoint
    {
        public float X;
        public float Y;
        public double CreatedAt;
    }

    public struct SparkParticle
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public double CreatedAt;
        public double Lifetime;
        public float Radius;
        public double ColorPhase;
        public bool IsStar;
    }

    public enum RippleKind
    {
        LeftClick,
        RightClick
    }

    public struct ClickRipple
    {
        public float X;
        public float Y;
        public double CreatedAt;
        public double Duration;
        public RippleKind Kind;
        public double ColorPhase;
    }

    public sealed class FXState
    {
        public readonly List<TrailPoint> Trail = new List<TrailPoint>(64);
        public readonly List<SparkParticle> Particles = new List<SparkParticle>(64);
        public readonly List<ClickRipple> Ripples = new List<ClickRipple>(16);
        public double CurrentTime;
    }
}
