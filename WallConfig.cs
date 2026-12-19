// Copyright (c) 2026 Thomas (NEO) Anderson. All rights reserved.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

[DataContract]
public class MatrixProfile
{
    public const string IdClassic = "builtin_classic";
    public const string IdMovie1999 = "builtin_movie_1999";

    [DataMember] public string Id { get; set; }
    [DataMember] public string Name { get; set; }
    [DataMember] public string NameRu { get; set; }
    [DataMember] public string NameEn { get; set; }
    [DataMember] public bool IsBuiltIn { get; set; }

    [DataMember] public int Speed { get; set; }
    [DataMember] public int Density { get; set; }
    [DataMember] public int TrailLength { get; set; }
    [DataMember] public int TrailContrast { get; set; }
    [DataMember] public int Intensity { get; set; }
    [DataMember] public int FontSize { get; set; }
    [DataMember] public int CharsetMode { get; set; }
    [DataMember] public int AnimationMode { get; set; } // 0 = Falling streams, 1 = Twinkling field // 0 = Default, 1 = Movie Mirror, 2 = Binary, 3 = Hex/ASCII
    [DataMember] public int MutationRate { get; set; } // 0..100
    [DataMember] public int Glow { get; set; } // 0..100
    [DataMember] public string BgWord { get; set; }
    [DataMember] public int WordRevealSpeed { get; set; }
    [DataMember] public bool OverIcons { get; set; }

    static List<MatrixProfile> cachedRawBuiltIns;

    static List<MatrixProfile> LoadEmbeddedBuiltIns()
    {
        if (cachedRawBuiltIns != null)
            return cachedRawBuiltIns;

        try
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream("builtin_profiles.json"))
            {
                if (stream != null)
                {
                    var ser = new DataContractJsonSerializer(typeof(List<MatrixProfile>));
                    var list = (List<MatrixProfile>)ser.ReadObject(stream);
                    if (list != null && list.Count > 0)
                    {
                        for (int i = 0; i < list.Count; i++)
                            list[i].IsBuiltIn = true;
                        cachedRawBuiltIns = list;
                        return cachedRawBuiltIns;
                    }
                }
            }
        }
        catch { }

        cachedRawBuiltIns = new List<MatrixProfile>
        {
            new MatrixProfile
            {
                Id = IdClassic,
                NameRu = "Классический (по умолчанию)",
                NameEn = "Classic (Default)",
                IsBuiltIn = true,
                Speed = 75,
                Density = 65,
                TrailLength = 55,
                TrailContrast = 50,
                Intensity = 85,
                FontSize = 16,
                CharsetMode = 0,
                AnimationMode = 0,
                MutationRate = 0,
                Glow = 0,
                BgWord = "",
                WordRevealSpeed = 50,
                OverIcons = false
            }
        };
        return cachedRawBuiltIns;
    }

    public static List<MatrixProfile> GetBuiltInProfiles(bool ru)
    {
        var raw = LoadEmbeddedBuiltIns();
        var result = new List<MatrixProfile>(raw.Count);

        for (int i = 0; i < raw.Count; i++)
        {
            MatrixProfile src = raw[i];
            string localizedName = ru
                ? (!string.IsNullOrEmpty(src.NameRu) ? src.NameRu : src.Name)
                : (!string.IsNullOrEmpty(src.NameEn) ? src.NameEn : src.Name);

            result.Add(new MatrixProfile
            {
                Id = src.Id,
                Name = localizedName,
                NameRu = src.NameRu,
                NameEn = src.NameEn,
                IsBuiltIn = true,
                Speed = src.Speed,
                Density = src.Density,
                TrailLength = src.TrailLength,
                TrailContrast = src.TrailContrast,
                Intensity = src.Intensity,
                FontSize = src.FontSize,
                CharsetMode = src.CharsetMode,
                AnimationMode = (src.AnimationMode == 1) ? 1 : 0,
                MutationRate = src.MutationRate,
                Glow = src.Glow,
                BgWord = src.BgWord ?? "",
                WordRevealSpeed = (src.WordRevealSpeed >= 1 && src.WordRevealSpeed <= 100) ? src.WordRevealSpeed : 50,
                OverIcons = src.OverIcons
            });
        }
        return result;
    }

    public static MatrixProfile FindBuiltInById(string id, bool ru)
    {
        if (string.IsNullOrEmpty(id))
            return null;

        var list = GetBuiltInProfiles(ru);
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Id, id, StringComparison.OrdinalIgnoreCase))
                return list[i];
        }
        return null;
    }
}

[DataContract]
public class WallConfig
{
    public static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MatrixWallpaper");
    public static readonly string ConfigPath = Path.Combine(ConfigDir, "matrix_config.json");

    [DataMember] public string ActiveProfileId { get; set; }
    [DataMember] public string ActiveProfileName { get; set; }
    [DataMember] public bool ActiveProfileIsBuiltIn { get; set; }
    [DataMember] public List<MatrixProfile> UserProfiles { get; set; }

    [DataMember] public int Speed { get; set; }
    [DataMember] public int Density { get; set; }
    [DataMember] public int TrailLength { get; set; }
    [DataMember] public int TrailContrast { get; set; }
    [DataMember] public int Intensity { get; set; }
    [DataMember] public int FontSize { get; set; }
    [DataMember] public int CharsetMode { get; set; }
    [DataMember] public int AnimationMode { get; set; } // 0 = Falling streams, 1 = Twinkling field
    [DataMember] public int MutationRate { get; set; }
    [DataMember] public int Glow { get; set; }
    [DataMember] public string BgWord { get; set; }
    [DataMember] public int WordRevealSpeed { get; set; }
    [DataMember] public bool OverIcons { get; set; }

    [DataMember] public bool MinimizeToTrayOnClose { get; set; }
    [DataMember] public List<string> SelectedMonitors { get; set; }
    [DataMember] public string Language { get; set; }
    [DataMember] public int TargetFps { get; set; }

    public WallConfig()
    {
        Language = GetSystemDefaultLanguage();
        bool ru = (Language == "ru");
        ApplyProfile(MatrixProfile.GetBuiltInProfiles(ru)[0]);

        UserProfiles = new List<MatrixProfile>();
        MinimizeToTrayOnClose = true;
        SelectedMonitors = null;
        TargetFps = 0;
    }

    public void ApplyProfile(MatrixProfile p)
    {
        if (p == null) return;
        ActiveProfileId = p.Id ?? "";
        ActiveProfileName = p.Name;
        ActiveProfileIsBuiltIn = p.IsBuiltIn;
        Speed = p.Speed;
        Density = p.Density;
        TrailLength = p.TrailLength;
        TrailContrast = p.TrailContrast;
        Intensity = p.Intensity;
        FontSize = p.FontSize;
        CharsetMode = p.CharsetMode;
        AnimationMode = (p.AnimationMode == 1) ? 1 : 0;
        MutationRate = p.MutationRate;
        Glow = p.Glow;
        BgWord = p.BgWord ?? "";
        WordRevealSpeed = (p.WordRevealSpeed >= 1 && p.WordRevealSpeed <= 100) ? p.WordRevealSpeed : 50;
        OverIcons = p.OverIcons;
    }

    public void EnforceBuiltInIntegrity()
    {
        bool ru = (Language == "ru");
        if (ActiveProfileIsBuiltIn)
        {
            MatrixProfile pinned = MatrixProfile.FindBuiltInById(ActiveProfileId, ru);
            if (pinned == null)
                pinned = MatrixProfile.GetBuiltInProfiles(ru)[0];
            ApplyProfile(pinned);
        }
    }

    public void SyncActiveToUserProfileIfEditable()
    {
        if (ActiveProfileIsBuiltIn || UserProfiles == null) return;
        for (int i = 0; i < UserProfiles.Count; i++)
        {
            if (string.Equals(UserProfiles[i].Name, ActiveProfileName, StringComparison.OrdinalIgnoreCase))
            {
                MatrixProfile up = UserProfiles[i];
                up.IsBuiltIn = false;
                up.Speed = Speed;
                up.Density = Density;
                up.TrailLength = TrailLength;
                up.TrailContrast = TrailContrast;
                up.Intensity = Intensity;
                up.FontSize = FontSize;
                up.CharsetMode = CharsetMode;
                up.AnimationMode = AnimationMode;
                up.MutationRate = MutationRate;
                up.Glow = Glow;
                up.BgWord = BgWord ?? "";
                up.WordRevealSpeed = WordRevealSpeed;
                up.OverIcons = OverIcons;
                break;
            }
        }
    }

    public static string GetSystemDefaultLanguage()
    {
        try
        {
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (string.Equals(iso, "ru", StringComparison.OrdinalIgnoreCase))
                return "ru";
        }
        catch { }
        return "en";
    }

    public static WallConfig Load()
    {
        bool ok;
        return Load(out ok);
    }

    public static WallConfig Load(out bool ok)
    {
        ok = false;
        try
        {
            if (File.Exists(ConfigPath))
            {
                using (FileStream fs = new FileStream(ConfigPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var ser = new DataContractJsonSerializer(typeof(WallConfig));
                    WallConfig cfg = (WallConfig)ser.ReadObject(fs);
                    if (cfg != null)
                    {
                        if (cfg.Language != "ru" && cfg.Language != "en")
                            cfg.Language = GetSystemDefaultLanguage();
                        if (cfg.UserProfiles == null)
                            cfg.UserProfiles = new List<MatrixProfile>();

                        cfg.EnforceBuiltInIntegrity();

                        if (cfg.FontSize < 8 || cfg.FontSize > 48) cfg.FontSize = 16;
                        if (cfg.TrailLength < 0 || cfg.TrailLength > 100) cfg.TrailLength = 55;
                        if (cfg.TrailContrast < 0 || cfg.TrailContrast > 100) cfg.TrailContrast = 50;
                        if (cfg.CharsetMode < 0 || cfg.CharsetMode > 3) cfg.CharsetMode = 0;
                        if (cfg.AnimationMode < 0 || cfg.AnimationMode > 1) cfg.AnimationMode = 0;
                        if (cfg.MutationRate < 0 || cfg.MutationRate > 100) cfg.MutationRate = 0;
                        if (cfg.Glow < 0 || cfg.Glow > 100) cfg.Glow = 0;
                        if (cfg.WordRevealSpeed < 1 || cfg.WordRevealSpeed > 100) cfg.WordRevealSpeed = 50;
                        if (cfg.TargetFps < -1 || cfg.TargetFps > 1000) cfg.TargetFps = 0;

                        ok = true;
                        return cfg;
                    }
                }
            }
        }
        catch { }
        return new WallConfig();
    }

    public void Save()
    {
        try
        {
            EnforceBuiltInIntegrity();
            SyncActiveToUserProfileIfEditable();
            if (!Directory.Exists(ConfigDir)) Directory.CreateDirectory(ConfigDir); using (FileStream fs = new FileStream(ConfigPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var ser = new DataContractJsonSerializer(typeof(WallConfig));
                ser.WriteObject(fs, this);
            }
        }
        catch { }
    }
}