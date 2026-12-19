// Copyright (c) 2026 Thomas (NEO) Anderson. All rights reserved.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

public class UpdateCheckResult
{
    public bool Success;
    public bool UpdateAvailable;
    public Version CurrentVersion;
    public Version LatestVersion;
    public string LatestTag;
    public string DownloadUrl;
    public string ErrorCode;
}

public static class AppUpdater
{
    public const string RepoOwner = "mr-thomas-neo-anderson";
    public const string RepoName = "MatrixBG";
    static readonly string LatestApiUrl = new UriBuilder("https", "api." + "github.com", -1, "/repos/" + RepoOwner + "/" + RepoName + "/releases/latest").Uri.AbsoluteUri;

    public static Version GetCurrentVersion()
    {
        try
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            object[] attrs = asm.GetCustomAttributes(typeof(AssemblyFileVersionAttribute), false);
            if (attrs.Length > 0)
            {
                Version v;
                if (Version.TryParse(((AssemblyFileVersionAttribute)attrs[0]).Version, out v))
                    return NormalizeVersion(v);
            }
            return NormalizeVersion(asm.GetName().Version);
        }
        catch
        {
            return new Version(1, 0, 0, 0);
        }
    }

    public static string GetAuthor()
    {
        try
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            object[] attrs = asm.GetCustomAttributes(typeof(AssemblyCompanyAttribute), false);
            if (attrs.Length > 0)
            {
                string company = ((AssemblyCompanyAttribute)attrs[0]).Company;
                if (!string.IsNullOrWhiteSpace(company))
                    return company.Trim();
            }
        }
        catch { }
        return RepoOwner;
    }

    public static string GetSignatureInfo(string filePath, bool ru)
    {
        try
        {
            var cert = System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(filePath);
            if (cert != null)
            {
                string subj = cert.Subject ?? "";
                int cnIdx = subj.IndexOf("CN=");
                if (cnIdx >= 0)
                {
                    subj = subj.Substring(cnIdx + 3);
                    int commaIdx = subj.IndexOf(',');
                    if (commaIdx > 0) subj = subj.Substring(0, commaIdx);
                }
                return ru
                    ? string.Format("Цифровая подпись: {0}", subj.Trim())
                    : string.Format("Digital signature: {0}", subj.Trim());
            }
        }
        catch { }
        return ru ? "Цифровая подпись: отсутствует" : "Digital signature: none";
    }

    public static string GetShortSha256(string filePath)
    {
        try
        {
            using (var fs = System.IO.File.OpenRead(filePath))
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                string hex = BitConverter.ToString(hash).Replace("-", "");
                return hex.Substring(0, 16) + "..." + hex.Substring(hex.Length - 8);
            }
        }
        catch
        {
            return "";
        }
    }

    public static string GetFriendlyError(string code, bool ru)
    {
        switch (code)
        {
            case "NO_NET":
                return ru ? "Нет подключения к интернету." : "No internet connection.";
            case "TIMEOUT":
                return ru ? "Сервер обновлений не отвечает." : "Update server timed out.";
            case "NOT_FOUND":
                return ru ? "Обновления пока не опубликованы." : "No updates published yet.";
            case "RATE_LIMIT":
                return ru ? "Слишком много запросов. Попробуйте позже." : "Too many requests. Try again later.";
            case "SERVER_ERR":
                return ru ? "Сервер обновлений временно недоступен." : "Update server temporarily unavailable.";
            case "BAD_FILE":
                return ru ? "Не удалось получить файл обновления." : "Failed to retrieve update file.";
            case "INSTALL_ERR":
                return ru ? "Не удалось установить обновление." : "Failed to install the update.";
            default:
                return ru ? "Не удалось проверить обновления." : "Failed to check for updates.";
        }
    }

    static Version NormalizeVersion(Version v)
    {
        if (v == null) return new Version(1, 0, 0, 0);
        return new Version(
            Math.Max(0, v.Major),
            Math.Max(0, v.Minor),
            Math.Max(0, v.Build),
            Math.Max(0, v.Revision));
    }

    static void EnableTls12()
    {
        try
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)768 | SecurityProtocolType.Tls;
        }
        catch { }
    }

    public static UpdateCheckResult CheckForUpdates()
    {
        UpdateCheckResult res = new UpdateCheckResult
        {
            CurrentVersion = GetCurrentVersion()
        };

        try
        {
            EnableTls12();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LatestApiUrl);
            req.UserAgent = "MatrixWallpaper-Updater";
            req.Accept = "application/vnd.github+json";
            req.Timeout = 10000;
            req.ReadWriteTimeout = 10000;

            string json;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream))
            {
                json = reader.ReadToEnd();
            }

            Match tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
            if (!tagMatch.Success)
            {
                res.ErrorCode = "BAD_FILE";
                return res;
            }

            string rawTag = tagMatch.Groups[1].Value.Trim();
            res.LatestTag = rawTag;

            string verDigits = rawTag.TrimStart('v', 'V');
            int dashIdx = verDigits.IndexOf('-');
            if (dashIdx > 0) verDigits = verDigits.Substring(0, dashIdx);

            Version parsedLatest;
            if (!Version.TryParse(verDigits, out parsedLatest))
            {
                res.ErrorCode = "BAD_FILE";
                return res;
            }

            res.LatestVersion = NormalizeVersion(parsedLatest);

            MatchCollection assetMatches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"");
            for (int i = 0; i < assetMatches.Count; i++)
            {
                string url = assetMatches[i].Groups[1].Value;
                if (url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    res.DownloadUrl = url;
                    break;
                }
            }

            if (res.LatestVersion > res.CurrentVersion && string.IsNullOrEmpty(res.DownloadUrl))
            {
                res.ErrorCode = "BAD_FILE";
                return res;
            }

            res.Success = true;
            res.UpdateAvailable = (res.LatestVersion > res.CurrentVersion);
            return res;
        }
        catch (WebException wex)
        {
            if (wex.Status == WebExceptionStatus.Timeout)
            {
                res.ErrorCode = "TIMEOUT";
                return res;
            }
            if (wex.Status == WebExceptionStatus.NameResolutionFailure ||
                wex.Status == WebExceptionStatus.ConnectFailure ||
                wex.Status == WebExceptionStatus.ProxyNameResolutionFailure)
            {
                res.ErrorCode = "NO_NET";
                return res;
            }

            HttpWebResponse errResp = wex.Response as HttpWebResponse;
            if (errResp != null)
            {
                int code = (int)errResp.StatusCode;
                if (code == 404) res.ErrorCode = "NOT_FOUND";
                else if (code == 403 || code == 429) res.ErrorCode = "RATE_LIMIT";
                else if (code >= 500) res.ErrorCode = "SERVER_ERR";
                else res.ErrorCode = "UNKNOWN";
                return res;
            }

            res.ErrorCode = "NO_NET";
            return res;
        }
        catch
        {
            res.ErrorCode = "UNKNOWN";
            return res;
        }
    }

    public static bool DownloadAndApplyUpdate(string downloadUrl, string targetExePath, bool restartInTray, out string errorCode)
    {
        errorCode = null;
        try
        {
            EnableTls12();
            string tempDir = Path.Combine(Path.GetTempPath(), "MatrixWallpaper_Update");
            if (!Directory.Exists(tempDir))
                Directory.CreateDirectory(tempDir);

            string newExePath = Path.Combine(tempDir, "MatrixWall_new.exe");
            if (File.Exists(newExePath))
                File.Delete(newExePath);

            using (WebClient wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "MatrixWallpaper-Updater");
                wc.DownloadFile(downloadUrl, newExePath);
            }

            FileInfo fi = new FileInfo(newExePath);
            if (!fi.Exists || fi.Length < 16384)
            {
                errorCode = "BAD_FILE";
                return false;
            }

            int pid = Process.GetCurrentProcess().Id;
            string batPath = Path.Combine(tempDir, "apply_update.bat");
            string args = restartInTray ? " -tray" : "";

            string bat =
                "@echo off\r\n" +
                ":wait\r\n" +
                "tasklist /FI \"PID eq " + pid + "\" 2>NUL | find /I \"" + pid + "\" >NUL\r\n" +
                "if not errorlevel 1 (\r\n" +
                "  timeout /t 1 /nobreak >NUL\r\n" +
                "  goto wait\r\n" +
                ")\r\n" +
                "copy /Y \"" + newExePath + "\" \"" + targetExePath + "\" >NUL\r\n" +
                "del /F /Q \"" + newExePath + "\" >NUL 2>&1\r\n" +
                "start \"\" \"" + targetExePath + "\"" + args + "\r\n" +
                "(goto) 2>nul & del \"%~f0\"\r\n";

            File.WriteAllText(batPath, bat, System.Text.Encoding.Default);

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c \"" + batPath + "\"",
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true,
                UseShellExecute = false
            };
            Process.Start(psi);
            return true;
        }
        catch
        {
            errorCode = "INSTALL_ERR";
            return false;
        }
    }
}