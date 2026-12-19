// Copyright (c) 2026 Thomas (NEO) Anderson. All rights reserved.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using FormList = System.Collections.Generic.List<MatrixForm>;
using HandleSet = System.Collections.Generic.HashSet<System.IntPtr>;
using ScreenList = System.Collections.Generic.List<System.Windows.Forms.Screen>;
using StringSet = System.Collections.Generic.HashSet<string>;

public static class DesktopIconCache
{
    public static volatile bool IconsVisible = false;
    public static volatile Rectangle[] CachedRects = new Rectangle[0];
    static int scanning = 0;
    static DateTime lastScanUtc = DateTime.MinValue;

    public static void RequestRefreshAsync()
    {
        if ((DateTime.UtcNow - lastScanUtc).TotalMilliseconds < 3500)
            return;
        if (Interlocked.CompareExchange(ref scanning, 1, 0) != 0)
            return;

        lastScanUtc = DateTime.UtcNow;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                IntPtr lv = NativeMethods.GetDesktopListView();
                IntPtr defView = (lv != IntPtr.Zero) ? NativeMethods.GetParent(lv) : IntPtr.Zero;
                bool visible = (lv != IntPtr.Zero && defView != IntPtr.Zero &&
                    NativeMethods.IsWindowVisible(lv) &&
                    NativeMethods.IsWindowVisible(defView));

                if (!visible)
                {
                    IconsVisible = false;
                    CachedRects = new Rectangle[0];
                }
                else
                {
                    var list = NativeMethods.GetDesktopIconRects(lv);
                    CachedRects = list.ToArray();
                    IconsVisible = true;
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref scanning, 0);
            }
        });
    }
}

public class MatrixHost : ApplicationContext
{
    readonly FormList forms = new FormList();
    readonly HandleSet formHandles = new HandleSet();
    readonly Stopwatch sw = new Stopwatch();
    DateTime lastScreenCheck = DateTime.MinValue;
    string lastScreenSignature = "";
    volatile bool closing = false;
    public bool IsDisposed { get { return closing; } }

    public MatrixHost()
    {
        NativeMethods.timeBeginPeriod(1);
        NativeMethods.DisablePowerThrottling();
        SyncScreens(true);
        sw.Start();
        Application.Idle += OnApplicationIdle;
    }

    public void RequestStop()
    {
        closing = true;
        try
        {
            if (forms.Count > 0 && forms[0].IsHandleCreated && !forms[0].IsDisposed)
                forms[0].BeginInvoke((Action)ShutdownAll);
            else
                ShutdownAll();
        }
        catch { }
    }

    void ShutdownAll()
    {
        closing = true;
        Application.Idle -= OnApplicationIdle;
        for (int i = 0; i < forms.Count; i++)
        {
            try
            {
                if (!forms[i].IsDisposed)
                    forms[i].Close();
            }
            catch { }
        }
        forms.Clear();
        formHandles.Clear();
        NativeMethods.timeEndPeriod(1);
        ExitThread();
    }

    void SyncScreens(bool force)
    {
        WallConfig cfg = WallConfig.Load();
        Screen[] allScreens = Screen.AllScreens;
        ScreenList targetScreens = new ScreenList();

        if (cfg.SelectedMonitors == null)
        {
            for (int i = 0; i < allScreens.Length; i++)
                targetScreens.Add(allScreens[i]);
        }
        else
        {
            StringSet selectedSet = new StringSet(cfg.SelectedMonitors, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allScreens.Length; i++)
            {
                if (selectedSet.Contains(allScreens[i].DeviceName))
                    targetScreens.Add(allScreens[i]);
            }
        }

        string sig = "";
        for (int i = 0; i < targetScreens.Count; i++)
        {
            Rectangle wa = targetScreens[i].WorkingArea;
            sig += targetScreens[i].DeviceName + ":" + wa.X + "," + wa.Y + "," + wa.Width + "," + wa.Height + ";";
        }

        if (!force && sig == lastScreenSignature)
            return;

        lastScreenSignature = sig;

        StringSet neededDevices = new StringSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < targetScreens.Count; i++)
            neededDevices.Add(targetScreens[i].DeviceName);

        for (int i = forms.Count - 1; i >= 0; i--)
        {
            MatrixForm existing = forms[i];
            if (existing.IsDisposed || !neededDevices.Contains(existing.DeviceName))
            {
                try
                {
                    formHandles.Remove(existing.Handle);
                    if (!existing.IsDisposed) existing.Close();
                }
                catch { }
                forms.RemoveAt(i);
            }
        }

        for (int i = 0; i < targetScreens.Count; i++)
        {
            Screen sc = targetScreens[i];
            MatrixForm found = null;
            for (int j = 0; j < forms.Count; j++)
            {
                if (string.Equals(forms[j].DeviceName, sc.DeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    found = forms[j];
                    break;
                }
            }

            if (found != null)
            {
                found.UpdateScreen(sc);
            }
            else
            {
                MatrixForm newForm = new MatrixForm(sc, formHandles);
                formHandles.Add(newForm.Handle);
                newForm.Show();
                forms.Add(newForm);
            }
        }
    }

    void OnApplicationIdle(object sender, EventArgs e)
    {
        while (!closing)
        {
            if (NativeMethods.HasPendingMessage()) break;

            DateTime utcNow = DateTime.UtcNow;
            if ((utcNow - lastScreenCheck).TotalMilliseconds >= 500)
            {
                lastScreenCheck = utcNow;
                SyncScreens(false);
            }

            if (forms.Count == 0)
            {
                Thread.Sleep(50);
                continue;
            }

            long nowTicks = sw.ElapsedTicks;
            double minWaitMs = 50.0;

            for (int i = 0; i < forms.Count; i++)
            {
                MatrixForm f = forms[i];
                if (f.IsDisposed || !f.IsHandleCreated) continue;
                double waitMs = f.TickFrame(nowTicks, utcNow);
                if (waitMs < minWaitMs)
                    minWaitMs = waitMs;
            }

            if (minWaitMs > 0.1)
                Thread.Sleep(1);
        }
    }
}

public unsafe class MatrixForm : Form
{
    const string CharsDefault = "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉﾊﾋﾌﾍﾎﾏﾐﾑﾒﾓﾔﾕﾖﾗﾘﾙﾚﾛﾜﾝ0123456789@#$%&*";
    const string CharsMovie = "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉﾊﾋﾌﾍﾎﾏﾐﾑﾒﾓﾔﾕﾖﾗﾘﾙﾚﾛﾜﾝ012345789:・.\"=*+-<>";
    const string CharsBinary = "01";
    const string CharsHex = "0123456789ABCDEF@#$%&*+=<>/?";

    string activeChars = CharsDefault;
    readonly Random rnd;
    readonly HandleSet siblingHandles;

    Screen targetScreen;
    public string DeviceName { get { return targetScreen.DeviceName; } }

    WallConfig cfg;
    DateTime lastConfigRead = DateTime.MinValue;
    DateTime lastIconScan = DateTime.MinValue;
    DateTime lastZOrderCheck = DateTime.MinValue;

    int currentIntensity = -1;
    int currentContrast = -1;
    int currentCharset = -1;
    int currentGlow = -1;
    int currentDensity = -1;
    int currentFontSize = -1;
    string currentWord = null;
    bool? lastOverIcons = null;
    bool? lastIconsVisible = null;
    bool isOccluded = false;
    bool isFullOccluded = false;
    bool forceNextFrame = false;
    bool wasTwinklingMode = false;
    bool atlasHasWordLayer = false;

    IntPtr winEventHook = IntPtr.Zero;
    NativeMethods.WinEventDelegate winEventProc;
    IntPtr lastZInsertAfter = IntPtr.Zero;

    int fontSize = 16;
    int cols, rows;
    float[] dropPos;
    float[] dropSpeedMult;
    int[] lastDropRow;
    byte[,] gridCharIdx;
    ushort[,] gridLife;
    byte[,] gridFadeIn;
    bool[,] gridWord;
    bool[,] gridWordRevealed;
    bool[,] gridBlocked;
    ushort[,] lastCellKey;

    GpuRenderer gpu = null;
    bool gpuFailed = false;
    IntPtr screenDc = IntPtr.Zero;
    IntPtr memDc = IntPtr.Zero;
    IntPtr dibBmp = IntPtr.Zero;
    IntPtr oldDibBmp = IntPtr.Zero;
    uint* dibPixels = null;
    int bufW = 0;
    int bufH = 0;

    static readonly Dictionary<string, uint[]> SharedAtlasCache = new Dictionary<string, uint[]>();
    uint[] atlasPixels;
    int atlasStride = 0;

    long lastTicks = 0;
    double targetFrameSec = 1.0 / 60.0;
    double decayAccum = 0.0;

    public MatrixForm(Screen screen, HandleSet siblingHandles)
    {
        this.targetScreen = screen;
        this.siblingHandles = siblingHandles;
        this.rnd = new Random(Guid.NewGuid().GetHashCode());
        this.FormBorderStyle = FormBorderStyle.None;
        this.SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
        this.ShowInTaskbar = false;
        this.StartPosition = FormStartPosition.Manual;

        cfg = WallConfig.Load();
        UpdateBoundsFromWorkingArea();
        InitScreenBuffer();
        ApplyConfig(true);
        if (gpu != null && gpu.IsReady && atlasPixels != null && atlasStride > 0)
            gpu.UploadAtlas(atlasPixels, atlasStride, atlasPixels.Length / atlasStride);
        UpdateRefreshRate();
    }

    public void UpdateScreen(Screen screen)
    {
        this.targetScreen = screen;
UpdateBoundsFromWorkingArea();
}
protected override CreateParams CreateParams
{
get
{
CreateParams cp = base.CreateParams;
cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW |
NativeMethods.WS_EX_TRANSPARENT |
NativeMethods.WS_EX_LAYERED |
(gpuFailed ? 0 : NativeMethods.WS_EX_NOREDIRECTIONBITMAP) |
NativeMethods.WS_EX_NOACTIVATE;
return cp;
}
}
protected override void OnHandleCreated(EventArgs e)
{
base.OnHandleCreated(e);
if (winEventHook == IntPtr.Zero)
{
winEventProc = delegate (IntPtr hHook, uint evType, IntPtr hWnd, int idObj, int idChild, uint dwThread, uint dwTime)
{
if (idObj == 0 && hWnd != this.Handle)
{
forceNextFrame = true;
lastTicks = 0;
lastZOrderCheck = DateTime.MinValue;
}
};
winEventHook = NativeMethods.SetWinEventHook(
NativeMethods.EVENT_SYSTEM_FOREGROUND,
NativeMethods.EVENT_SYSTEM_MINIMIZEEND,
IntPtr.Zero, winEventProc, 0, 0, 0);
}
NativeMethods.MARGINS m = new NativeMethods.MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
NativeMethods.DwmExtendFrameIntoClientArea(this.Handle, ref m);
if (!gpuFailed)
NativeMethods.SetWindowRgn(this.Handle, IntPtr.Zero, false);
InitScreenBuffer();
if (gpu != null && gpu.IsReady && atlasPixels != null && atlasStride > 0)
gpu.UploadAtlas(atlasPixels, atlasStride, atlasPixels.Length / atlasStride);
}
protected override void OnFormClosing(FormClosingEventArgs e)
{
if (winEventHook != IntPtr.Zero)
{
NativeMethods.UnhookWinEvent(winEventHook);
winEventHook = IntPtr.Zero;
}
if (gpu != null)
{
gpu.Dispose();
gpu = null;
}
FreeScreenBuffer();
base.OnFormClosing(e);
}
protected override void WndProc(ref Message m)
{
if (m.Msg == NativeMethods.WM_ERASEBKGND) { m.Result = new IntPtr(1); return; }
if (m.Msg == NativeMethods.WM_PAINT) { NativeMethods.ValidateRect(this.Handle, IntPtr.Zero); m.Result = IntPtr.Zero; return; }
if (m.Msg == NativeMethods.WM_NCPAINT) { m.Result = IntPtr.Zero; return; }
if (m.Msg == NativeMethods.WM_NCHITTEST) { m.Result = new IntPtr(-1); return; }
if (m.Msg == NativeMethods.WM_WINDOWPOSCHANGING)
{
NativeMethods.WINDOWPOS wp = (NativeMethods.WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(NativeMethods.WINDOWPOS));
IntPtr anchor = NativeMethods.GetDesktopAnchorWindow();
if (anchor != IntPtr.Zero && anchor != this.Handle)
{
wp.flags &= ~NativeMethods.SWP_NOZORDER;
wp.hwndInsertAfter = anchor;
Marshal.StructureToPtr(wp, m.LParam, false);
}
}
base.WndProc(ref m);
}
void UpdateRefreshRate()
{
int hz = NativeMethods.GetMonitorRefreshRate(targetScreen.DeviceName);
if (hz < 30) hz = 60;
int mode = (cfg != null) ? cfg.TargetFps : 0;
int desired;
if (mode == -1)
desired = hz;
else if (mode > 0)
desired = Math.Min(hz, mode);
else
desired = Math.Min(hz, 60);
int effectiveFps = isOccluded ? Math.Min(desired, 20) : desired;
targetFrameSec = 1.0 / Math.Max(10, effectiveFps);
}
public double TickFrame(long nowTicks, DateTime utcNow)
{
double zInterval = isFullOccluded ? 30.0 : 400.0;
if ((utcNow - lastZOrderCheck).TotalMilliseconds >= zInterval)
{
lastZOrderCheck = utcNow;
if (!isFullOccluded)
{
ReloadConfigIfNeeded();
UpdateIconMask(false);
}
ApplyZOrder();
UpdateRefreshRate();
}
if (lastTicks == 0)
{
lastTicks = nowTicks;
return 0;
}
double dt = (double)(nowTicks - lastTicks) / Stopwatch.Frequency;
if (dt < targetFrameSec)
return (targetFrameSec - dt) * 1000.0;
if (isFullOccluded && !forceNextFrame)
{
lastTicks = nowTicks;
return 30.0;
}
lastTicks = nowTicks;
if (dt > 0.1) dt = 0.1;
StepAndPresent(dt);
return 0;
}
void InitScreenBuffer()
{
FreeScreenBuffer();
bufW = Math.Max(1, this.Width);
bufH = Math.Max(1, this.Height);
if (gpu == null && !gpuFailed && this.IsHandleCreated)
{
gpu = new GpuRenderer(this.Handle, bufW, bufH);
if (!gpu.IsReady)
{
gpu.Dispose();
gpu = null;
gpuFailed = true;
int ex = NativeMethods.GetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE);
NativeMethods.SetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE,
(ex & ~NativeMethods.WS_EX_NOREDIRECTIONBITMAP) | NativeMethods.WS_EX_LAYERED);
}
}
if (gpu != null && gpu.IsReady)
{
gpu.Resize(bufW, bufH);
if (atlasPixels != null && atlasStride > 0)
gpu.UploadAtlas(atlasPixels, atlasStride, atlasPixels.Length / atlasStride);
return;
}
screenDc = NativeMethods.GetDC(IntPtr.Zero);
memDc = NativeMethods.CreateCompatibleDC(screenDc);
NativeMethods.BITMAPINFO bmi = new NativeMethods.BITMAPINFO();
bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER));
bmi.bmiHeader.biWidth = bufW;
bmi.bmiHeader.biHeight = -bufH;
bmi.bmiHeader.biPlanes = 1;
bmi.bmiHeader.biBitCount = 32;
IntPtr bits;
dibBmp = NativeMethods.CreateDIBSection(memDc, ref bmi, 0, out bits, IntPtr.Zero, 0);
oldDibBmp = NativeMethods.SelectObject(memDc, dibBmp);
dibPixels = (uint*)bits.ToPointer();
if (dibPixels != null)
NativeMethods.PatBlt(memDc, 0, 0, bufW, bufH, NativeMethods.BLACKNESS);
if (lastCellKey != null)
Array.Clear(lastCellKey, 0, lastCellKey.Length);
}
void FreeScreenBuffer()
{
dibPixels = null;
if (memDc != IntPtr.Zero)
{
if (oldDibBmp != IntPtr.Zero)
{
NativeMethods.SelectObject(memDc, oldDibBmp);
oldDibBmp = IntPtr.Zero;
}
if (dibBmp != IntPtr.Zero)
{
NativeMethods.DeleteObject(dibBmp);
dibBmp = IntPtr.Zero;
}
NativeMethods.DeleteDC(memDc);
memDc = IntPtr.Zero;
}
if (screenDc != IntPtr.Zero)
{
NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
screenDc = IntPtr.Zero;
}
}
static string GetCharsetString(int mode)
{
if (mode == 1) return CharsMovie;
if (mode == 2) return CharsBinary;
if (mode == 3) return CharsHex;
return CharsDefault;
}
void RebuildAtlas(int cellPx, int intensity, int contrast, int charsetMode, int glow, bool withWordLayer)
{
activeChars = GetCharsetString(charsetMode);
string cacheKey = string.Format("{0}{1}{2}{3}{4}_{5}", cellPx, intensity, contrast, charsetMode, glow, withWordLayer ? 1 : 0);
uint[] cached;
if (SharedAtlasCache.TryGetValue(cacheKey, out cached))
{
atlasPixels = cached;
atlasStride = activeChars.Length * cellPx;
if (lastCellKey != null) Array.Clear(lastCellKey, 0, lastCellKey.Length);
if (gpu != null && gpu.IsReady && atlasPixels != null && atlasStride > 0)
gpu.UploadAtlas(atlasPixels, atlasStride, atlasPixels.Length / atlasStride);
return;
}
bool mirrorKatakana = (charsetMode == 1);
int glyphCount = activeChars.Length;
int shadesPerLayer = 32;
int shadeRows = withWordLayer ? (shadesPerLayer * 2) : shadesPerLayer;
int atlasW = glyphCount * cellPx;
int atlasH = shadeRows * cellPx;
atlasStride = atlasW;
double mult = intensity / 100.0;
double cNorm = Math.Max(0.0, Math.Min(1.0, contrast / 100.0));
double gNorm = Math.Max(0.0, Math.Min(1.0, glow / 100.0));
double headWhiteBase = 110.0 + cNorm * 125.0;
double gammaBg = 1.0 + cNorm * 0.85;
double gammaWord = 1.0 + cNorm * 0.65;
double minGreenBg = 48.0 - cNorm * 36.0;
using (Bitmap bmp = new Bitmap(atlasW, atlasH, PixelFormat.Format32bppPArgb))
using (Graphics g = Graphics.FromImage(bmp))
using (Font f = new Font("Consolas", Math.Max(6f, cellPx - 2f), FontStyle.Bold, GraphicsUnit.Pixel))
{
g.Clear(Color.Transparent);
g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
for (int row = 0; row < shadeRows; row++)
{
Color c;
double rowBrightnessNorm;
if (row < shadesPerLayer)
{
if (row >= shadesPerLayer - 3)
{
int wR = Math.Min(255, (int)(headWhiteBase * mult));
int wG = Math.Min(255, Math.Max(80, (int)(255 * mult)));
c = Color.FromArgb(255, wR, wG, wR);
rowBrightnessNorm = 1.0;
}
else
{
double tn = Math.Pow((double)row / (shadesPerLayer - 4), gammaBg);
rowBrightnessNorm = tn;
int gVal = Math.Min(255, Math.Max(12, (int)((minGreenBg + tn * (255.0 - minGreenBg)) * mult)));
int bVal = Math.Min(255, (int)((tn * (18.0 + cNorm * 18.0)) * mult));
double alphaThreshold = 0.22 + cNorm * 0.15;
int alpha = (tn > alphaThreshold) ? 255 : Math.Min(255, Math.Max(10, (int)(10.0 + (tn / alphaThreshold) * 245.0)));
c = Color.FromArgb(alpha, 0, gVal, bVal);
}
}
else
{
int i = row - shadesPerLayer;
if (i >= shadesPerLayer - 3)
{
int wR = Math.Min(255, (int)(Math.Min(250.0, headWhiteBase + 25.0) * mult));
int wG = Math.Min(255, Math.Max(90, (int)(255 * mult)));
c = Color.FromArgb(255, wR, wG, wR);
rowBrightnessNorm = 1.0;
}
else
{
double tn = Math.Pow((double)i / (shadesPerLayer - 4), gammaWord);
rowBrightnessNorm = tn;
int gVal = Math.Min(255, Math.Max(30, (int)((65.0 - cNorm * 25.0 + tn * (190.0 + cNorm * 25.0)) * mult)));
int bVal = Math.Min(255, (int)((8.0 + tn * 28.0) * mult));
double alphaThreshold = 0.18 + cNorm * 0.12;
int alpha = (tn > alphaThreshold) ? 255 : Math.Min(255, Math.Max(38, (int)(38.0 + (tn / alphaThreshold) * 217.0)));
c = Color.FromArgb(alpha, 0, gVal, bVal);
}
}
Brush glowBrush = null;
if (gNorm > 0.02 && rowBrightnessNorm > 0.25)
{
int glowAlpha = Math.Min(130, (int)(gNorm * rowBrightnessNorm * 95.0));
int glowG = Math.Min(255, (int)(220.0 * mult));
glowBrush = new SolidBrush(Color.FromArgb(glowAlpha, 0, glowG, 30));
}
using (Brush b = new SolidBrush(c))
{
int py = row * cellPx;
for (int col = 0; col < glyphCount; col++)
{
char ch = activeChars[col];
string s = ch.ToString();
int px = col * cellPx;
bool flip = mirrorKatakana && (ch >= '\uFF66' && ch <= '\uFF9D');
GraphicsState st = null;
if (flip)
{
st = g.Save();
g.TranslateTransform(px + cellPx, py);
g.ScaleTransform(-1f, 1f);
px = 0;
py = 0;
}
if (glowBrush != null)
{
g.DrawString(s, f, glowBrush, px - 1, py);
g.DrawString(s, f, glowBrush, px + 1, py);
g.DrawString(s, f, glowBrush, px, py - 1);
g.DrawString(s, f, glowBrush, px, py + 1);
}
g.DrawString(s, f, b, px, py);
if (st != null)
{
g.Restore(st);
py = row * cellPx;
}
}
}
if (glowBrush != null)
glowBrush.Dispose();
}
BitmapData bd = bmp.LockBits(new Rectangle(0, 0, atlasW, atlasH), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
try
{
int totalInts = atlasW * atlasH;
atlasPixels = new uint[totalInts];
uint* src = (uint*)bd.Scan0.ToPointer();
for (int i = 0; i < totalInts; i++)
atlasPixels[i] = src[i];
}
finally
{
bmp.UnlockBits(bd);
}
}
if (SharedAtlasCache.Count >= 6) SharedAtlasCache.Clear();
SharedAtlasCache[cacheKey] = atlasPixels;
if (lastCellKey != null)
Array.Clear(lastCellKey, 0, lastCellKey.Length);
if (gpu != null && gpu.IsReady && atlasPixels != null && atlasStride > 0)
gpu.UploadAtlas(atlasPixels, atlasStride, atlasPixels.Length / atlasStride);
}
void RebuildGrid(int newFontSize)
{
fontSize = Math.Max(8, Math.Min(48, newFontSize));
int targetW = Math.Max(fontSize, this.Width);
int targetH = Math.Max(fontSize, this.Height);
cols = Math.Max(1, targetW / fontSize);
rows = Math.Max(1, targetH / fontSize);
dropPos = new float[cols];
dropSpeedMult = new float[cols];
lastDropRow = new int[cols];
gridCharIdx = new byte[cols, rows];
gridLife = new ushort[cols, rows];
gridFadeIn = new byte[cols, rows];
gridWord = new bool[cols, rows];
gridWordRevealed = new bool[cols, rows];
gridBlocked = new bool[cols, rows];
lastCellKey = new ushort[cols, rows];
for (int x = 0; x < cols; x++)
{
dropPos[x] = (rnd.Next(100) < cfg.Density) ? -(float)(rnd.NextDouble() * rows) : -(rows + 2f);
dropSpeedMult[x] = 0.80f + (float)rnd.NextDouble() * 0.45f;
lastDropRow[x] = -1;
}
if (dibPixels != null && memDc != IntPtr.Zero)
NativeMethods.PatBlt(memDc, 0, 0, bufW, bufH, NativeMethods.BLACKNESS);
}
void UpdateBoundsFromWorkingArea()
{
Rectangle target = targetScreen.WorkingArea;
if (this.Bounds != target)
{
this.Bounds = target;
lastIconScan = DateTime.MinValue;
if (bufW != target.Width || bufH != target.Height)
{
InitScreenBuffer();
RebuildGrid(fontSize);
RebuildWordMask(currentWord);
UpdateIconMask(true);
}
}
}
void UpdateIconMask(bool force = false)
{
if (this.IsDisposed || !this.IsHandleCreated || gridBlocked == null) return;
if (!cfg.OverIcons)
DesktopIconCache.RequestRefreshAsync();
bool iconsVisible = DesktopIconCache.IconsVisible;
if (cfg.OverIcons || !iconsVisible)
{
if (force || lastOverIcons != cfg.OverIcons || lastIconsVisible != iconsVisible)
{
lastOverIcons = cfg.OverIcons;
lastIconsVisible = iconsVisible;
Array.Clear(gridBlocked, 0, gridBlocked.Length);
}
return;
}
if (!force && lastOverIcons == false && lastIconsVisible == true &&
(DateTime.UtcNow - lastIconScan).TotalMilliseconds < 500)
return;
lastOverIcons = false;
lastIconsVisible = true;
lastIconScan = DateTime.UtcNow;
try
{
Array.Clear(gridBlocked, 0, gridBlocked.Length);
Rectangle[] rects = DesktopIconCache.CachedRects;
for (int i = 0; i < rects.Length; i++)
{
Rectangle r = rects[i];
if (!r.IntersectsWith(this.Bounds)) continue;
int left = r.X - this.Left;
int top = r.Y - this.Top;
int c0 = Math.Max(0, left / fontSize);
int c1 = Math.Min(cols - 1, (left + r.Width) / fontSize);
int r0 = Math.Max(0, top / fontSize);
int r1 = Math.Min(rows - 1, (top + r.Height) / fontSize);
for (int gx = c0; gx <= c1; gx++)
for (int gy = r0; gy <= r1; gy++)
gridBlocked[gx, gy] = true;
}
}
catch { }
}
void ApplyZOrder()
{
if (this.IsDisposed || !this.IsHandleCreated) return;
UpdateBoundsFromWorkingArea();
IntPtr settingsWnd = NativeMethods.FindSettingsWindow();
IntPtr lowestAppWnd = NativeMethods.GetLowestVisibleNormalWindowOnMonitor(
siblingHandles, settingsWnd, targetScreen.WorkingArea);
bool prevOcc = isOccluded;
isOccluded = (lowestAppWnd != IntPtr.Zero);
isFullOccluded = isOccluded && NativeMethods.IsMonitorFullyCovered(siblingHandles, settingsWnd, targetScreen.WorkingArea);
if (prevOcc && !isOccluded)
{
forceNextFrame = true;
lastTicks = 0;
}
IntPtr anchor = NativeMethods.GetDesktopAnchorWindow();
if (anchor != IntPtr.Zero && anchor != this.Handle && lastZInsertAfter != anchor)
{
lastZInsertAfter = anchor;
NativeMethods.SetWindowPos(this.Handle, anchor, 0, 0, 0, 0,
NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
}
}
void ReloadConfigIfNeeded()
{
try
{
if (File.Exists(WallConfig.ConfigPath))
{
DateTime wt = File.GetLastWriteTimeUtc(WallConfig.ConfigPath);
if (wt != lastConfigRead)
{
bool ok;
WallConfig fresh = WallConfig.Load(out ok);
if (ok)
{
lastConfigRead = wt;
cfg = fresh;
ApplyConfig(false);
UpdateIconMask(true);
}
}
}
}
catch { }
}
void ApplyConfig(bool force)
{
int targetFontSize = (cfg.FontSize >= 8 && cfg.FontSize <= 48) ? cfg.FontSize : 16;
int targetContrast = (cfg.TrailContrast >= 0 && cfg.TrailContrast <= 100) ? cfg.TrailContrast : 50;
int targetCharset = (cfg.CharsetMode >= 0 && cfg.CharsetMode <= 3) ? cfg.CharsetMode : 0;
int targetGlow = (cfg.Glow >= 0 && cfg.Glow <= 100) ? cfg.Glow : 0;
bool gridRebuilt = false;
if (force || currentFontSize != targetFontSize)
{
currentFontSize = targetFontSize;
RebuildGrid(targetFontSize);
gridRebuilt = true;
}
string cleanWord = (cfg.BgWord ?? "").Trim();
bool needWordLayer = !string.IsNullOrEmpty(cleanWord);
if (force || gridRebuilt ||
atlasHasWordLayer != needWordLayer ||
currentIntensity != cfg.Intensity ||
currentContrast != targetContrast ||
currentCharset != targetCharset ||
currentGlow != targetGlow)
{
currentIntensity = cfg.Intensity;
currentContrast = targetContrast;
currentCharset = targetCharset;
currentGlow = targetGlow;
atlasHasWordLayer = needWordLayer;
RebuildAtlas(fontSize, cfg.Intensity, targetContrast, targetCharset, targetGlow, needWordLayer);
}
if (force || gridRebuilt || currentWord != cleanWord || currentDensity != cfg.Density)
{
currentWord = cleanWord;
currentDensity = cfg.Density;
RebuildWordMask(cleanWord);
}
}
void RebuildWordMask(string word)
{
if (gridWord == null) return;
Array.Clear(gridWord, 0, gridWord.Length);
if (gridWordRevealed != null) Array.Clear(gridWordRevealed, 0, gridWordRevealed.Length);
if (string.IsNullOrEmpty(word)) return;
using (Font maskFont = new Font("Segoe UI", 96f, FontStyle.Bold, GraphicsUnit.Pixel))
using (Bitmap tmp = new Bitmap(1, 1))
using (Graphics tg = Graphics.FromImage(tmp))
{
SizeF sz = tg.MeasureString(word, maskFont);
int bw = Math.Max(1, (int)Math.Ceiling(sz.Width) + 20);
int bh = Math.Max(1, (int)Math.Ceiling(sz.Height) + 20);
using (Bitmap wordBmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb))
using (Graphics wg = Graphics.FromImage(wordBmp))
{
wg.Clear(Color.Black);
wg.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
wg.DrawString(word, maskFont, Brushes.White, 10, 10);
BitmapData bd = wordBmp.LockBits(new Rectangle(0, 0, bw, bh), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
try
{
int strideInts = bd.Stride / 4;
uint* ptr = (uint*)bd.Scan0.ToPointer();
int minX = bw, maxX = 0, minY = bh, maxY = 0;
for (int py = 0; py < bh; py++)
{
uint* rowPtr = ptr + py * strideInts;
for (int px = 0; px < bw; px++)
{
byte r = (byte)((rowPtr[px] >> 16) & 0xFF);
if (r > 100)
{
if (px < minX) minX = px;
if (px > maxX) maxX = px;
if (py < minY) minY = py;
if (py > maxY) maxY = py;
}
}
}
if (maxX < minX || maxY < minY) return;
int cropW = maxX - minX + 1;
int cropH = maxY - minY + 1;
double scale = Math.Min((cols * 0.90) / cropW, (rows * 0.80) / cropH);
int targetW = Math.Max(1, (int)Math.Round(cropW * scale));
int targetH = Math.Max(1, (int)Math.Round(cropH * scale));
int offsetX = (cols - targetW) / 2;
int offsetY = (rows - targetH) / 2;
int wordFillChance = Math.Max(75, cfg.Density);
Random maskRnd = new Random(word.GetHashCode());
for (int x = 0; x < targetW; x++)
{
int sx = minX + Math.Min(cropW - 1, (int)((double)x / targetW * cropW));
for (int y = 0; y < targetH; y++)
{
int sy = minY + Math.Min(cropH - 1, (int)((double)y / targetH * cropH));
byte r = (byte)((ptr[sy * strideInts + sx] >> 16) & 0xFF);
if (r > 100)
{
int gx = offsetX + x;
int gy = offsetY + y;
if (gx >= 0 && gx < cols && gy >= 0 && gy < rows && maskRnd.Next(100) < wordFillChance)
{
gridWord[gx, gy] = true;
if (gridCharIdx[gx, gy] == 0)
gridCharIdx[gx, gy] = (byte)(rnd.Next(activeChars.Length) + 1);
}
}
}
}
}
finally
{
wordBmp.UnlockBits(bd);
}
}
}
}
void TryRevealWordCell(int x, int y)
{
if (gridWordRevealed != null && !gridWordRevealed[x, y])
{
int spd = (cfg.WordRevealSpeed >= 1 && cfg.WordRevealSpeed <= 100) ? cfg.WordRevealSpeed : 50;
if (rnd.Next(100) < Math.Max(4, spd))
gridWordRevealed[x, y] = true;
}
}
void StepAndPresent(double dt)
{
if (atlasPixels == null || dropPos == null || lastCellKey == null || gridBlocked == null) return;
bool useGpu = (gpu != null && gpu.IsReady);
if (!useGpu && dibPixels == null) return;
int spawnThreshold = 100 - Math.Max(1, cfg.Density / 8);
int cellChance = cfg.Density;
bool hasWord = !string.IsNullOrEmpty(currentWord);
int trail = (cfg.TrailLength >= 0 && cfg.TrailLength <= 100) ? cfg.TrailLength : 55;
double trailFactor = 126.0 - (trail * 1.11);
bool twinklingMode = (cfg.AnimationMode == 1);
if (wasTwinklingMode && !twinklingMode)
{
for (int x = 0; x < cols; x++)
{
dropPos[x] = (rnd.Next(100) < cfg.Density) ? -(float)(rnd.NextDouble() * rows * 1.4) : -(rows + 2f);
lastDropRow[x] = -1;
}
}
wasTwinklingMode = twinklingMode;
float speedNorm = Math.Max(0f, Math.Min(1f, cfg.Speed / 100.0f));
float baseRowsPerSec = twinklingMode ? 0f : (0.15f + (speedNorm * speedNorm) * 34.0f);
float decayPerSec = twinklingMode ? (3.0f + speedNorm * 14.0f) : (baseRowsPerSec * 0.85f);
int glyphCount = Math.Max(1, activeChars.Length);
if (twinklingMode && cols > 0 && rows > 0)
{
double sparkRate = 0.10 + speedNorm * 0.70;
double expectedSparks = (cols * rows) * Math.Max(0.05, cfg.Density / 100.0) * sparkRate * dt;
int sparks = (int)expectedSparks;
if (rnd.NextDouble() < (expectedSparks - sparks)) sparks++;
for (int s = 0; s < sparks; s++)
{
int rx = rnd.Next(cols);
int ry = rnd.Next(rows);
if (hasWord && gridWord[rx, ry])
TryRevealWordCell(rx, ry);
gridCharIdx[rx, ry] = (byte)(rnd.Next(glyphCount) + 1);
gridLife[rx, ry] = 999;
gridFadeIn[rx, ry] = 15;
}
}
decayAccum += decayPerSec * dt * trailFactor;
ushort decayStep = (ushort)decayAccum;
decayAccum -= decayStep;
int fadeInStep = Math.Max(8, (int)Math.Round((twinklingMode ? 12.0 : baseRowsPerSec) * dt * 260.0));
int mutationChance = (cfg.MutationRate > 0) ? (int)(cfg.MutationRate * 0.25) : 0;
int cell = fontSize;
int dstStride = bufW;
int srcStride = atlasStride;
bool anyChanged = false;
int dirtyMinX = bufW, dirtyMinY = bufH, dirtyMaxX = 0, dirtyMaxY = 0;
fixed (uint* pAtlas = atlasPixels)
{
for (int x = 0; x < cols; x++)
{
if (!twinklingMode)
{
float pos = dropPos[x];
if (pos < -(rows + 1f))
{
if (rnd.Next(1000) < (100 - spawnThreshold) * 6)
{
dropPos[x] = 0f;
lastDropRow[x] = -1;
}
}
else
{
pos += baseRowsPerSec * dropSpeedMult[x] * (float)dt;
if (pos < 0f)
{
dropPos[x] = pos;
}
else
{
int curRow = (int)pos;
if (curRow >= rows)
{
dropPos[x] = (rnd.Next(100) < (cellChance / 2)) ? 0f : -(rows + 2f);
lastDropRow[x] = -1;
}
else
{
int startR = Math.Max(0, lastDropRow[x] + 1);
int endR = Math.Min(rows - 1, curRow);
for (int r = startR; r <= endR; r++)
{
bool isWordCell = hasWord && gridWord[x, r];
if (isWordCell)
TryRevealWordCell(x, r);
int effectiveChance = isWordCell ? Math.Min(100, cellChance + 35) : cellChance;
if (rnd.Next(100) < effectiveChance)
{
gridCharIdx[x, r] = (byte)(rnd.Next(glyphCount) + 1);
gridLife[x, r] = 999;
gridFadeIn[x, r] = 15;
}
}
lastDropRow[x] = curRow;
dropPos[x] = pos;
}
}
}
}
int destX = x * cell;
if (destX + cell > bufW) continue;
for (int y = 0; y < rows; y++)
{
int destY = y * cell;
if (destY + cell > bufH) break;
bool isWordCell = hasWord && gridWord[x, y] && (gridWordRevealed != null && gridWordRevealed[x, y]);
ushort life = gridLife[x, y];
byte fadeIn = gridFadeIn[x, y];
if (isWordCell && life < 450)
{
life = 450;
if (gridCharIdx[x, y] == 0 || rnd.Next(200) < 2)
gridCharIdx[x, y] = (byte)(rnd.Next(glyphCount) + 1);
gridLife[x, y] = life;
}
if (mutationChance > 0 && life > 180 && rnd.Next(1000) < mutationChance)
gridCharIdx[x, y] = (byte)(rnd.Next(glyphCount) + 1);
ushort newKey = 0;
int charIdx = 0;
int atlasRow = 0;
if (!gridBlocked[x, y] && life > 0)
{
charIdx = gridCharIdx[x, y] - 1;
if (charIdx < 0 || charIdx >= glyphCount) charIdx = 0;
int effectiveLife = (fadeIn > 0) ? (life * fadeIn / 100) : life;
int shadeIdx = Math.Min(31, (effectiveLife * 32) / 1000);
atlasRow = (isWordCell && atlasHasWordLayer) ? (32 + shadeIdx) : shadeIdx;
newKey = (ushort)(((atlasRow + 1) << 8) | (charIdx + 1));
}
if (lastCellKey[x, y] != newKey)
{
lastCellKey[x, y] = newKey;
anyChanged = true;
if (!useGpu && dibPixels != null)
{
if (destX < dirtyMinX) dirtyMinX = destX;
if (destY < dirtyMinY) dirtyMinY = destY;
if (destX + cell > dirtyMaxX) dirtyMaxX = destX + cell;
if (destY + cell > dirtyMaxY) dirtyMaxY = destY + cell;
uint* dstRow = dibPixels + (destY * dstStride) + destX;
if (newKey == 0)
{
for (int py = 0; py < cell; py++)
{
for (int px = 0; px < cell; px++)
dstRow[px] = 0;
dstRow += dstStride;
}
}
else
{
uint* srcRow = pAtlas + (atlasRow * cell * srcStride) + (charIdx * cell);
for (int py = 0; py < cell; py++)
{
for (int px = 0; px < cell; px++)
dstRow[px] = srcRow[px];
srcRow += srcStride;
dstRow += dstStride;
}
}
}
}
if (fadeIn > 0)
{
int nextFade = fadeIn + fadeInStep;
gridFadeIn[x, y] = (nextFade >= 100) ? (byte)0 : (byte)nextFade;
}
else if (life > 0 && (!isWordCell || life > 450))
{
gridLife[x, y] = (life > decayStep) ? (ushort)(life - decayStep) : (ushort)0;
}
}
}
}
if (useGpu)
{
if (anyChanged || forceNextFrame)
{
GpuRenderer.GlyphInstance[] inst = gpu.GetInstanceArray();
int instCount = 0;
float invAtlasW = 1.0f / srcStride;
float invAtlasH = 1.0f / (atlasPixels.Length / srcStride);
for (int x = 0; x < cols; x++)
{
int destX = x * cell;
if (destX + cell > bufW) continue;
for (int y = 0; y < rows; y++)
{
ushort key = lastCellKey[x, y];
if (key == 0) continue;
int destY = y * cell;
if (destY + cell > bufH) break;
if (instCount < inst.Length)
{
int atlasRow = (key >> 8) - 1;
int charIdx = (key & 0xFF) - 1;
inst[instCount].X = destX;
inst[instCount].Y = destY;
inst[instCount].U = (charIdx * cell) * invAtlasW;
inst[instCount].V = (atlasRow * cell) * invAtlasH;
instCount++;
}
}
}
forceNextFrame = false;
gpu.RenderInstances(instCount, cell);
}
return;
}
if (anyChanged && dirtyMaxX > dirtyMinX && dirtyMaxY > dirtyMinY)
{
NativeMethods.POINT ptDst = new NativeMethods.POINT(this.Left, this.Top);
NativeMethods.SIZE sz = new NativeMethods.SIZE(bufW, bufH);
NativeMethods.POINT ptSrc = new NativeMethods.POINT(0, 0);
NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION
{
BlendOp = NativeMethods.AC_SRC_OVER,
SourceConstantAlpha = 255,
AlphaFormat = NativeMethods.AC_SRC_ALPHA
};
NativeMethods.RECT dirtyRect = new NativeMethods.RECT
{
Left = dirtyMinX,
Top = dirtyMinY,
Right = dirtyMaxX,
Bottom = dirtyMaxY
};
NativeMethods.UPDATELAYEREDWINDOWINFO ulw = new NativeMethods.UPDATELAYEREDWINDOWINFO
{
cbSize = Marshal.SizeOf(typeof(NativeMethods.UPDATELAYEREDWINDOWINFO)),
hdcDst = screenDc,
pptDst = new IntPtr(&ptDst),
psize = new IntPtr(&sz),
hdcSrc = memDc,
pptSrc = new IntPtr(&ptSrc),
pblend = new IntPtr(&blend),
dwFlags = NativeMethods.ULW_ALPHA,
prcDirty = new IntPtr(&dirtyRect)
};
NativeMethods.UpdateLayeredWindowIndirect(this.Handle, ref ulw);
}
}
[STAThread]
static void Main(string[] args)
{
bool createdNew;
using (Mutex mutex = new Mutex(true, @"Local\MatrixWallpaper_SingleInstance_Mutex", out createdNew))
{
if (!createdNew)
return;
string exePath = Application.ExecutablePath;
try { GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency; } catch { }
Application.EnableVisualStyles();
bool startMinimized = (args.Length > 0 && args[0] == "-tray");
Application.Run(new SettingsForm(exePath, startMinimized));
}
}
}