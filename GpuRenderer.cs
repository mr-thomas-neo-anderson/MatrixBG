// Copyright (c) 2026 Thomas (NEO) Anderson. All rights reserved.
using System;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

public unsafe class GpuRenderer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    public struct GlyphInstance
    {
        public float X;
        public float Y;
        public float U;
        public float V;
    }

    const int MaxInstances = 32768;
    const int InstanceStrideBytes = 16;

    const int D3D_DRIVER_TYPE_HARDWARE = 1;
    const uint D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20;
    const uint D3D11_SDK_VERSION = 7;
    const uint DXGI_FORMAT_R32G32_FLOAT = 16;
    const uint DXGI_FORMAT_B8G8R8A8_UNORM = 87;
    const uint DXGI_USAGE_RENDER_TARGET_OUTPUT = 0x20;
    const uint DXGI_SCALING_STRETCH = 1;
    const uint DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL = 4;
    const uint DXGI_ALPHA_MODE_PREMULTIPLIED = 1;

    const uint D3D11_USAGE_IMMUTABLE = 1;
    const uint D3D11_USAGE_DYNAMIC = 2;
    const uint D3D11_BIND_VERTEX_BUFFER = 1;
    const uint D3D11_BIND_CONSTANT_BUFFER = 4;
    const uint D3D11_BIND_SHADER_RESOURCE = 8;
    const uint D3D11_CPU_ACCESS_WRITE = 0x10000;
    const uint D3D11_MAP_WRITE_DISCARD = 4;
    const uint D3D11_INPUT_PER_INSTANCE_DATA = 1;
    const uint D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP = 5;

    const int VTBL_DXGI_OBJECT_GET_PARENT = 6;
    const int VTBL_DXGI_FACTORY2_CREATE_SC_FOR_COMP = 24;
    const int VTBL_DXGI_SWAPCHAIN_PRESENT = 8;
    const int VTBL_DXGI_SWAPCHAIN_GET_BUFFER = 9;
    const int VTBL_DXGI_SWAPCHAIN_RESIZE_BUFFERS = 13;

    const int VTBL_DCOMP_DEVICE_COMMIT = 3;
    const int VTBL_DCOMP_DEVICE_CREATE_TARGET_FOR_HWND = 6;
    const int VTBL_DCOMP_DEVICE_CREATE_VISUAL = 7;
    const int VTBL_DCOMP_TARGET_SET_ROOT = 3;
    const int VTBL_DCOMP_VISUAL_SET_CONTENT = 15;

    const int VTBL_D3D11_DEVICE_CREATE_BUFFER = 3;
    const int VTBL_D3D11_DEVICE_CREATE_TEXTURE2D = 5;
    const int VTBL_D3D11_DEVICE_CREATE_SRV = 7;
    const int VTBL_D3D11_DEVICE_CREATE_RTV = 9;
    const int VTBL_D3D11_DEVICE_CREATE_INPUT_LAYOUT = 11;
    const int VTBL_D3D11_DEVICE_CREATE_VS = 12;
    const int VTBL_D3D11_DEVICE_CREATE_PS = 15;
    const int VTBL_D3D11_DEVICE_CREATE_RASTERIZER = 22;
    const int VTBL_D3D11_DEVICE_CREATE_SAMPLER = 23;

    const int VTBL_D3D11_CTX_VS_SET_CB = 7;
    const int VTBL_D3D11_CTX_PS_SET_SRV = 8;
    const int VTBL_D3D11_CTX_PS_SET_SHADER = 9;
    const int VTBL_D3D11_CTX_PS_SET_SAMPLERS = 10;
    const int VTBL_D3D11_CTX_VS_SET_SHADER = 11;
    const int VTBL_D3D11_CTX_MAP = 14;
    const int VTBL_D3D11_CTX_UNMAP = 15;
    const int VTBL_D3D11_CTX_IA_SET_INPUT_LAYOUT = 17;
    const int VTBL_D3D11_CTX_IA_SET_VB = 18;
    const int VTBL_D3D11_CTX_DRAW_INSTANCED = 21;
    const int VTBL_D3D11_CTX_IA_SET_TOPOLOGY = 24;
    const int VTBL_D3D11_CTX_OM_SET_RT = 33;
    const int VTBL_D3D11_CTX_RS_SET_STATE = 43;
    const int VTBL_D3D11_CTX_RS_SET_VIEWPORTS = 44;
    const int VTBL_D3D11_CTX_CLEAR_RTV = 50;

    const int VTBL_D3D_BLOB_GET_PTR = 3;
    const int VTBL_D3D_BLOB_GET_SIZE = 4;

    IntPtr d3dDevice = IntPtr.Zero;
    IntPtr d3dContext = IntPtr.Zero;
    IntPtr dxgiDevice = IntPtr.Zero;
    IntPtr swapChain = IntPtr.Zero;
    IntPtr rtv = IntPtr.Zero;

    IntPtr vs = IntPtr.Zero;
    IntPtr ps = IntPtr.Zero;
    IntPtr inputLayout = IntPtr.Zero;
    IntPtr sampler = IntPtr.Zero;
    IntPtr rasterState = IntPtr.Zero;
    IntPtr cbBuffer = IntPtr.Zero;

    IntPtr atlasTex = IntPtr.Zero;
    IntPtr atlasSrv = IntPtr.Zero;
    IntPtr instBuf = IntPtr.Zero;

    IntPtr dcompDevice = IntPtr.Zero;
    IntPtr dcompTarget = IntPtr.Zero;
    IntPtr dcompVisual = IntPtr.Zero;

    int width;
    int height;
    int atlasW;
    int atlasH;
    readonly GlyphInstance[] instances = new GlyphInstance[MaxInstances];

    public bool IsReady { get; private set; }

    public GpuRenderer(IntPtr hwnd, int w, int h)
    {
        width = Math.Max(1, w);
        height = Math.Max(1, h);
        try
        {
            InitD3D(hwnd);
            IsReady = true;
        }
        catch
        {
            Dispose();
            IsReady = false;
        }
    }

    [HandleProcessCorruptedStateExceptions]
    void InitD3D(IntPtr hwnd)
    {
        int[] featureLevels = new int[] { 0xb000, 0xa100, 0xa000 };
        int flOut;
        int hr = D3D11CreateDevice(
            IntPtr.Zero,
            D3D_DRIVER_TYPE_HARDWARE,
            IntPtr.Zero,
            D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            featureLevels,
            featureLevels.Length,
            D3D11_SDK_VERSION,
            out d3dDevice,
            out flOut,
            out d3dContext);

        if (hr < 0 || d3dDevice == IntPtr.Zero)
            throw new Exception("D3D11CreateDevice failed: 0x" + hr.ToString("X8"));

        Guid iidDxgiDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        hr = Marshal.QueryInterface(d3dDevice, ref iidDxgiDevice, out dxgiDevice);
        if (hr < 0 || dxgiDevice == IntPtr.Zero)
            throw new Exception("QueryInterface IDXGIDevice failed");

        IntPtr adapter;
        var getParent1 = (GetParentDelegate)GetVtblDelegate(dxgiDevice, VTBL_DXGI_OBJECT_GET_PARENT, typeof(GetParentDelegate));
        Guid iidAdapter = new Guid("2411e7e1-12ac-4ccf-bd14-9798e8534dc0");
        hr = getParent1(dxgiDevice, ref iidAdapter, out adapter);
        if (hr < 0 || adapter == IntPtr.Zero)
            throw new Exception("GetAdapter failed");

        IntPtr factory2;
        var getParent2 = (GetParentDelegate)GetVtblDelegate(adapter, VTBL_DXGI_OBJECT_GET_PARENT, typeof(GetParentDelegate));
        Guid iidFactory2 = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
        hr = getParent2(adapter, ref iidFactory2, out factory2);
        Marshal.Release(adapter);
        if (hr < 0 || factory2 == IntPtr.Zero)
            throw new Exception("GetFactory2 failed");

        DXGI_SWAP_CHAIN_DESC1 scDesc = new DXGI_SWAP_CHAIN_DESC1
        {
            Width = (uint)width,
            Height = (uint)height,
            Format = DXGI_FORMAT_B8G8R8A8_UNORM,
            Stereo = 0,
            SampleCount = 1,
            SampleQuality = 0,
            BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT,
            BufferCount = 2,
            Scaling = DXGI_SCALING_STRETCH,
            SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL,
            AlphaMode = DXGI_ALPHA_MODE_PREMULTIPLIED,
            Flags = 0
        };

        var createSc = (CreateSwapChainForCompositionDelegate)GetVtblDelegate(factory2, VTBL_DXGI_FACTORY2_CREATE_SC_FOR_COMP, typeof(CreateSwapChainForCompositionDelegate));
        hr = createSc(factory2, d3dDevice, ref scDesc, IntPtr.Zero, out swapChain);
        Marshal.Release(factory2);
        if (hr < 0 || swapChain == IntPtr.Zero)
            throw new Exception("CreateSwapChainForComposition failed");

        Guid iidDcompDevice = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3");
        hr = DCompositionCreateDevice(dxgiDevice, ref iidDcompDevice, out dcompDevice);
        if (hr < 0 || dcompDevice == IntPtr.Zero)
            throw new Exception("DCompositionCreateDevice failed");

        var createTarget = (CreateTargetForHwndDelegate)GetVtblDelegate(dcompDevice, VTBL_DCOMP_DEVICE_CREATE_TARGET_FOR_HWND, typeof(CreateTargetForHwndDelegate));
        hr = createTarget(dcompDevice, hwnd, 1, out dcompTarget);
        if (hr < 0 || dcompTarget == IntPtr.Zero)
            throw new Exception("CreateTargetForHwnd failed");

        var createVisual = (CreateVisualDelegate)GetVtblDelegate(dcompDevice, VTBL_DCOMP_DEVICE_CREATE_VISUAL, typeof(CreateVisualDelegate));
        hr = createVisual(dcompDevice, out dcompVisual);
        if (hr < 0 || dcompVisual == IntPtr.Zero)
            throw new Exception("CreateVisual failed");

        var setContent = (SetContentDelegate)GetVtblDelegate(dcompVisual, VTBL_DCOMP_VISUAL_SET_CONTENT, typeof(SetContentDelegate));
        if (setContent(dcompVisual, swapChain) < 0)
            throw new Exception("SetContent failed");

        var setRoot = (SetRootDelegate)GetVtblDelegate(dcompTarget, VTBL_DCOMP_TARGET_SET_ROOT, typeof(SetRootDelegate));
        if (setRoot(dcompTarget, dcompVisual) < 0)
            throw new Exception("SetRoot failed");

        var commit = (CommitDelegate)GetVtblDelegate(dcompDevice, VTBL_DCOMP_DEVICE_COMMIT, typeof(CommitDelegate));
        if (commit(dcompDevice) < 0)
            throw new Exception("Commit failed");

        CreateRTV();
        CreatePipeline();
    }

    void CreateRTV()
    {
        SafeRelease(ref rtv);
        IntPtr backBuffer;
        Guid iidTex2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        var getBuf = (GetBufferDelegate)GetVtblDelegate(swapChain, VTBL_DXGI_SWAPCHAIN_GET_BUFFER, typeof(GetBufferDelegate));
        int hr = getBuf(swapChain, 0, ref iidTex2D, out backBuffer);
        if (hr < 0 || backBuffer == IntPtr.Zero)
            throw new Exception("GetBuffer failed");

        var createRtv = (CreateRenderTargetViewDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_RTV, typeof(CreateRenderTargetViewDelegate));
        hr = createRtv(d3dDevice, backBuffer, IntPtr.Zero, out rtv);
        Marshal.Release(backBuffer);
        if (hr < 0 || rtv == IntPtr.Zero)
            throw new Exception("CreateRTV failed");
    }

    void CreatePipeline()
    {
        const string hlsl =
            "cbuffer CB : register(b0) { float2 invScreen; float2 uvCell; float2 cellPx; float2 pad; };\n" +
            "Texture2D atlasTex : register(t0);\n" +
            "SamplerState samp : register(s0);\n" +
            "struct VSIn { float2 instPos : INSTPOS; float2 instUv : INSTUV; };\n" +
            "struct VSOut { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };\n" +
            "VSOut VSMain(VSIn inp, uint vid : SV_VertexID) {\n" +
"  float2 corner = float2((float)(vid & 1u), (float)((vid >> 1u) & 1u));\n" +
"  float2 px = inp.instPos + corner * cellPx;\n" +
"  float2 ndc = float2(px.x * invScreen.x * 2.0 - 1.0, 1.0 - px.y * invScreen.y * 2.0);\n" +
"  VSOut o;\n" +
"  o.pos = float4(ndc, 0.0, 1.0);\n" +
"  o.uv = inp.instUv + corner * uvCell;\n" +
"  return o;\n" +
"}\n" +
"float4 PSMain(VSOut inp) : SV_TARGET {\n" +
"  return atlasTex.Sample(samp, inp.uv);\n" +
"}\n";
IntPtr vsBlob = CompileShader(hlsl, "VSMain", "vs_4_0");
IntPtr psBlob = CompileShader(hlsl, "PSMain", "ps_4_0");
var getPtr = (GetBlobPtrDelegate)GetVtblDelegate(vsBlob, VTBL_D3D_BLOB_GET_PTR, typeof(GetBlobPtrDelegate));
var getSize = (GetBlobSizeDelegate)GetVtblDelegate(vsBlob, VTBL_D3D_BLOB_GET_SIZE, typeof(GetBlobSizeDelegate));
IntPtr vsCode = getPtr(vsBlob);
IntPtr vsLen = getSize(vsBlob);
var createVs = (CreateVertexShaderDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_VS, typeof(CreateVertexShaderDelegate));
int hr = createVs(d3dDevice, vsCode, vsLen, IntPtr.Zero, out vs);
if (hr < 0)
{
Marshal.Release(vsBlob);
throw new Exception("CreateVS failed");
}
byte[] semPos = Encoding.ASCII.GetBytes("INSTPOS\0");
byte[] semUv = Encoding.ASCII.GetBytes("INSTUV\0");
fixed (byte* pPos = semPos)
fixed (byte* pUv = semUv)
{
D3D11_INPUT_ELEMENT_DESC* elems = stackalloc D3D11_INPUT_ELEMENT_DESC[2];
elems[0] = new D3D11_INPUT_ELEMENT_DESC { SemanticName = (IntPtr)pPos, Format = DXGI_FORMAT_R32G32_FLOAT, AlignedByteOffset = 0, InputSlotClass = D3D11_INPUT_PER_INSTANCE_DATA, InstanceDataStepRate = 1 };
elems[1] = new D3D11_INPUT_ELEMENT_DESC { SemanticName = (IntPtr)pUv, Format = DXGI_FORMAT_R32G32_FLOAT, AlignedByteOffset = 8, InputSlotClass = D3D11_INPUT_PER_INSTANCE_DATA, InstanceDataStepRate = 1 };
var createIl = (CreateInputLayoutDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_INPUT_LAYOUT, typeof(CreateInputLayoutDelegate));
hr = createIl(d3dDevice, (IntPtr)elems, 2, vsCode, vsLen, out inputLayout);
}
Marshal.Release(vsBlob);
if (hr < 0)
{
Marshal.Release(psBlob);
throw new Exception("CreateInputLayout failed");
}
var getPsPtr = (GetBlobPtrDelegate)GetVtblDelegate(psBlob, VTBL_D3D_BLOB_GET_PTR, typeof(GetBlobPtrDelegate));
var getPsSize = (GetBlobSizeDelegate)GetVtblDelegate(psBlob, VTBL_D3D_BLOB_GET_SIZE, typeof(GetBlobSizeDelegate));
var createPs = (CreatePixelShaderDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_PS, typeof(CreatePixelShaderDelegate));
hr = createPs(d3dDevice, getPsPtr(psBlob), getPsSize(psBlob), IntPtr.Zero, out ps);
Marshal.Release(psBlob);
if (hr < 0)
throw new Exception("CreatePS failed");
var createBuf = (CreateBufferDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_BUFFER, typeof(CreateBufferDelegate));
D3D11_BUFFER_DESC cbDesc = new D3D11_BUFFER_DESC
{
ByteWidth = 32,
Usage = D3D11_USAGE_DYNAMIC,
BindFlags = D3D11_BIND_CONSTANT_BUFFER,
CPUAccessFlags = D3D11_CPU_ACCESS_WRITE
};
if (createBuf(d3dDevice, ref cbDesc, IntPtr.Zero, out cbBuffer) < 0)
throw new Exception("CreateCB failed");
D3D11_BUFFER_DESC ibDesc = new D3D11_BUFFER_DESC
{
ByteWidth = (uint)(MaxInstances * InstanceStrideBytes),
Usage = D3D11_USAGE_DYNAMIC,
BindFlags = D3D11_BIND_VERTEX_BUFFER,
CPUAccessFlags = D3D11_CPU_ACCESS_WRITE
};
if (createBuf(d3dDevice, ref ibDesc, IntPtr.Zero, out instBuf) < 0)
throw new Exception("CreateInstVB failed");
D3D11_SAMPLER_DESC sampDesc = new D3D11_SAMPLER_DESC
{
Filter = 0,
AddressU = 3,
AddressV = 3,
AddressW = 3,
MaxAnisotropy = 1,
ComparisonFunc = 1,
MaxLOD = float.MaxValue
};
var createSamp = (CreateSamplerDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_SAMPLER, typeof(CreateSamplerDelegate));
if (createSamp(d3dDevice, ref sampDesc, out sampler) < 0)
throw new Exception("CreateSampler failed");
D3D11_RASTERIZER_DESC rsDesc = new D3D11_RASTERIZER_DESC
{
FillMode = 3,
CullMode = 1,
DepthClipEnable = 1
};
var createRs = (CreateRasterizerDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_RASTERIZER, typeof(CreateRasterizerDelegate));
if (createRs(d3dDevice, ref rsDesc, out rasterState) < 0)
throw new Exception("CreateRasterizer failed");
}
static IntPtr CompileShader(string src, string entry, string target)
{
byte[] bytes = Encoding.ASCII.GetBytes(src);
IntPtr codeBlob = IntPtr.Zero;
IntPtr errBlob = IntPtr.Zero;
fixed (byte* pSrc = bytes)
{
int hr = D3DCompile((IntPtr)pSrc, (IntPtr)bytes.Length, null, IntPtr.Zero, IntPtr.Zero, entry, target, 0, 0, out codeBlob, out errBlob);
if (hr < 0 || codeBlob == IntPtr.Zero)
{
if (errBlob != IntPtr.Zero) Marshal.Release(errBlob);
throw new Exception("D3DCompile failed: " + entry);
}
if (errBlob != IntPtr.Zero) Marshal.Release(errBlob);
return codeBlob;
}
}
public void UploadAtlas(uint[] pixels, int w, int h)
{
if (!IsReady || pixels == null || w <= 0 || h <= 0) return;
SafeRelease(ref atlasSrv);
SafeRelease(ref atlasTex);
atlasW = w;
atlasH = h;
D3D11_TEXTURE2D_DESC td = new D3D11_TEXTURE2D_DESC
{
Width = (uint)w,
Height = (uint)h,
MipLevels = 1,
ArraySize = 1,
Format = DXGI_FORMAT_B8G8R8A8_UNORM,
SampleCount = 1,
Usage = D3D11_USAGE_IMMUTABLE,
BindFlags = D3D11_BIND_SHADER_RESOURCE
};
fixed (uint* pData = pixels)
{
D3D11_SUBRESOURCE_DATA initData = new D3D11_SUBRESOURCE_DATA
{
pSysMem = (IntPtr)pData,
SysMemPitch = (uint)(w * 4)
};
var createTex = (CreateTexture2DDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_TEXTURE2D, typeof(CreateTexture2DDelegate));
if (createTex(d3dDevice, ref td, ref initData, out atlasTex) < 0 || atlasTex == IntPtr.Zero)
return;
}
var createSrv = (CreateSRVNullDelegate)GetVtblDelegate(d3dDevice, VTBL_D3D11_DEVICE_CREATE_SRV, typeof(CreateSRVNullDelegate));
createSrv(d3dDevice, atlasTex, IntPtr.Zero, out atlasSrv);
}
public void Resize(int w, int h)
{
if (!IsReady) return;
w = Math.Max(1, w);
h = Math.Max(1, h);
if (w == width && h == height) return;
width = w;
height = h;
SafeRelease(ref rtv);
var resize = (ResizeBuffersDelegate)GetVtblDelegate(swapChain, VTBL_DXGI_SWAPCHAIN_RESIZE_BUFFERS, typeof(ResizeBuffersDelegate));
resize(swapChain, 2, (uint)width, (uint)height, DXGI_FORMAT_B8G8R8A8_UNORM, 0);
CreateRTV();
if (dcompDevice != IntPtr.Zero)
{
var commit = (CommitDelegate)GetVtblDelegate(dcompDevice, VTBL_DCOMP_DEVICE_COMMIT, typeof(CommitDelegate));
commit(dcompDevice);
}
}
public GlyphInstance[] GetInstanceArray() { return instances; }
[HandleProcessCorruptedStateExceptions]
public void RenderInstances(int count, int cellPx)
{
if (!IsReady || rtv == IntPtr.Zero || atlasSrv == IntPtr.Zero || instBuf == IntPtr.Zero) return;
if (count > MaxInstances) count = MaxInstances;
var map = (MapDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_MAP, typeof(MapDelegate));
var unmap = (UnmapDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_UNMAP, typeof(UnmapDelegate));
D3D11_MAPPED_SUBRESOURCE mapped;
if (map(d3dContext, cbBuffer, 0, D3D11_MAP_WRITE_DISCARD, 0, out mapped) >= 0)
{
float* cb = (float*)mapped.pData.ToPointer();
cb[0] = 1.0f / width;
cb[1] = 1.0f / height;
cb[2] = (float)cellPx / atlasW;
cb[3] = (float)cellPx / atlasH;
cb[4] = (float)cellPx;
cb[5] = (float)cellPx;
cb[6] = 0f;
cb[7] = 0f;
unmap(d3dContext, cbBuffer, 0);
}
if (count > 0 && map(d3dContext, instBuf, 0, D3D11_MAP_WRITE_DISCARD, 0, out mapped) >= 0)
{
fixed (GlyphInstance* src = instances)
{
Buffer.MemoryCopy(src, mapped.pData.ToPointer(), MaxInstances * InstanceStrideBytes, count * InstanceStrideBytes);
}
unmap(d3dContext, instBuf, 0);
}
IntPtr* pRtv = stackalloc IntPtr[1];
pRtv[0] = rtv;
var omSetRt = (OMSetRenderTargetsDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_OM_SET_RT, typeof(OMSetRenderTargetsDelegate));
omSetRt(d3dContext, 1, pRtv, IntPtr.Zero);
var clearRtv = (ClearRTVDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_CLEAR_RTV, typeof(ClearRTVDelegate));
float* clearCol = stackalloc float[4];
clearCol[0] = 0f; clearCol[1] = 0f; clearCol[2] = 0f; clearCol[3] = 0f;
clearRtv(d3dContext, rtv, clearCol);
D3D11_VIEWPORT vp = new D3D11_VIEWPORT { Width = width, Height = height, MaxDepth = 1f };
var rsSetVp = (RSSetViewportsDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_RS_SET_VIEWPORTS, typeof(RSSetViewportsDelegate));
rsSetVp(d3dContext, 1, ref vp);
var rsSet = (RSSetStateDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_RS_SET_STATE, typeof(RSSetStateDelegate));
rsSet(d3dContext, rasterState);
var iaIl = (IASetInputLayoutDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_IA_SET_INPUT_LAYOUT, typeof(IASetInputLayoutDelegate));
iaIl(d3dContext, inputLayout);
IntPtr* pVb = stackalloc IntPtr[1];
uint* pStride = stackalloc uint[1];
uint* pOffset = stackalloc uint[1];
pVb[0] = instBuf;
pStride[0] = InstanceStrideBytes;
pOffset[0] = 0;
var iaVb = (IASetVertexBuffersDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_IA_SET_VB, typeof(IASetVertexBuffersDelegate));
iaVb(d3dContext, 0, 1, pVb, pStride, pOffset);
var iaTopo = (IASetPrimitiveTopologyDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_IA_SET_TOPOLOGY, typeof(IASetPrimitiveTopologyDelegate));
iaTopo(d3dContext, D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
var vsSet = (VSSetShaderDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_VS_SET_SHADER, typeof(VSSetShaderDelegate));
vsSet(d3dContext, vs, IntPtr.Zero, 0);
IntPtr* pCb = stackalloc IntPtr[1];
pCb[0] = cbBuffer;
var vsSetCb = (VSSetConstantBuffersDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_VS_SET_CB, typeof(VSSetConstantBuffersDelegate));
vsSetCb(d3dContext, 0, 1, pCb);
var psSet = (PSSetShaderDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_PS_SET_SHADER, typeof(PSSetShaderDelegate));
psSet(d3dContext, ps, IntPtr.Zero, 0);
IntPtr* pSrv = stackalloc IntPtr[1];
pSrv[0] = atlasSrv;
var psSetSrv = (PSSetShaderResourcesDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_PS_SET_SRV, typeof(PSSetShaderResourcesDelegate));
psSetSrv(d3dContext, 0, 1, pSrv);
IntPtr* pSamp = stackalloc IntPtr[1];
pSamp[0] = sampler;
var psSetSamp = (PSSetSamplersDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_PS_SET_SAMPLERS, typeof(PSSetSamplersDelegate));
psSetSamp(d3dContext, 0, 1, pSamp);
if (count > 0)
{
var drawInst = (DrawInstancedDelegate)GetVtblDelegate(d3dContext, VTBL_D3D11_CTX_DRAW_INSTANCED, typeof(DrawInstancedDelegate));
drawInst(d3dContext, 4, (uint)count, 0, 0);
}
var present = (PresentDelegate)GetVtblDelegate(swapChain, VTBL_DXGI_SWAPCHAIN_PRESENT, typeof(PresentDelegate));
present(swapChain, 0, 0);
if (dcompDevice != IntPtr.Zero)
{
var commit = (CommitDelegate)GetVtblDelegate(dcompDevice, VTBL_DCOMP_DEVICE_COMMIT, typeof(CommitDelegate));
commit(dcompDevice);
}
}
public void Dispose()
{
IsReady = false;
SafeRelease(ref atlasSrv);
SafeRelease(ref atlasTex);
SafeRelease(ref instBuf);
SafeRelease(ref cbBuffer);
SafeRelease(ref rasterState);
SafeRelease(ref sampler);
SafeRelease(ref inputLayout);
SafeRelease(ref ps);
SafeRelease(ref vs);
SafeRelease(ref rtv);
SafeRelease(ref dcompVisual);
SafeRelease(ref dcompTarget);
SafeRelease(ref dcompDevice);
SafeRelease(ref swapChain);
SafeRelease(ref dxgiDevice);
SafeRelease(ref d3dContext);
SafeRelease(ref d3dDevice);
}
static void SafeRelease(ref IntPtr ptr)
{
if (ptr != IntPtr.Zero)
{
try { Marshal.Release(ptr); } catch { }
ptr = IntPtr.Zero;
}
}
static Delegate GetVtblDelegate(IntPtr comObj, int index, Type delegateType)
{
IntPtr vtbl = Marshal.ReadIntPtr(comObj);
IntPtr fn = Marshal.ReadIntPtr(vtbl, index * IntPtr.Size);
return Marshal.GetDelegateForFunctionPointer(fn, delegateType);
}
[DllImport("d3d11.dll")]
static extern int D3D11CreateDevice(IntPtr pAdapter, int DriverType, IntPtr Software, uint Flags, int[] pFeatureLevels, int FeatureLevels, uint SDKVersion, out IntPtr ppDevice, out int pFeatureLevel, out IntPtr ppImmediateContext);
[DllImport("d3dcompiler_47.dll")]
static extern int D3DCompile(IntPtr pSrcData, IntPtr SrcDataSize, [MarshalAs(UnmanagedType.LPStr)] string pSourceName, IntPtr pDefines, IntPtr pInclude, [MarshalAs(UnmanagedType.LPStr)] string pEntrypoint, [MarshalAs(UnmanagedType.LPStr)] string pTarget, uint Flags1, uint Flags2, out IntPtr ppCode, out IntPtr ppErrorMsgs);
[DllImport("dcomp.dll")]
static extern int DCompositionCreateDevice(IntPtr dxgiDevice, ref Guid iid, out IntPtr dcompositionDevice);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetParentDelegate(IntPtr self, ref Guid riid, out IntPtr ppParent);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateSwapChainForCompositionDelegate(IntPtr self, IntPtr pDevice, ref DXGI_SWAP_CHAIN_DESC1 pDesc, IntPtr pRestrictToOutput, out IntPtr ppSwapChain);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateTargetForHwndDelegate(IntPtr self, IntPtr hwnd, int topmost, out IntPtr ppTarget);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateVisualDelegate(IntPtr self, out IntPtr ppVisual);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetContentDelegate(IntPtr self, IntPtr content);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetRootDelegate(IntPtr self, IntPtr visual);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CommitDelegate(IntPtr self);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetBufferDelegate(IntPtr self, uint Buffer, ref Guid riid, out IntPtr ppSurface);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ResizeBuffersDelegate(IntPtr self, uint BufferCount, uint Width, uint Height, uint NewFormat, uint SwapChainFlags);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PresentDelegate(IntPtr self, uint SyncInterval, uint Flags);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateBufferDelegate(IntPtr self, ref D3D11_BUFFER_DESC pDesc, IntPtr pInitialData, out IntPtr ppBuffer);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateTexture2DDelegate(IntPtr self, ref D3D11_TEXTURE2D_DESC pDesc, ref D3D11_SUBRESOURCE_DATA pInitialData, out IntPtr ppTexture2D);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateSRVNullDelegate(IntPtr self, IntPtr pResource, IntPtr pDesc, out IntPtr ppSRView);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateRenderTargetViewDelegate(IntPtr self, IntPtr pResource, IntPtr pDesc, out IntPtr ppRTView);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateInputLayoutDelegate(IntPtr self, IntPtr pInputElementDescs, uint NumElements, IntPtr pShaderBytecodeWithInputSignature, IntPtr BytecodeLength, out IntPtr ppInputLayout);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateVertexShaderDelegate(IntPtr self, IntPtr pShaderBytecode, IntPtr BytecodeLength, IntPtr pClassLinkage, out IntPtr ppVertexShader);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreatePixelShaderDelegate(IntPtr self, IntPtr pShaderBytecode, IntPtr BytecodeLength, IntPtr pClassLinkage, out IntPtr ppPixelShader);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateSamplerDelegate(IntPtr self, ref D3D11_SAMPLER_DESC pSamplerDesc, out IntPtr ppSamplerState);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateRasterizerDelegate(IntPtr self, ref D3D11_RASTERIZER_DESC pRasterizerDesc, out IntPtr ppRasterizerState);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetBlobPtrDelegate(IntPtr self);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetBlobSizeDelegate(IntPtr self);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void VSSetConstantBuffersDelegate(IntPtr self, uint StartSlot, uint NumBuffers, IntPtr* ppConstantBuffers);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void PSSetShaderResourcesDelegate(IntPtr self, uint StartSlot, uint NumViews, IntPtr* ppShaderResourceViews);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void PSSetShaderDelegate(IntPtr self, IntPtr pPixelShader, IntPtr ppClassInstances, uint NumClassInstances);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void PSSetSamplersDelegate(IntPtr self, uint StartSlot, uint NumSamplers, IntPtr* ppSamplers);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void VSSetShaderDelegate(IntPtr self, IntPtr pVertexShader, IntPtr ppClassInstances, uint NumClassInstances);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void IASetInputLayoutDelegate(IntPtr self, IntPtr pInputLayout);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void IASetVertexBuffersDelegate(IntPtr self, uint StartSlot, uint NumBuffers, IntPtr* ppVertexBuffers, uint* pStrides, uint* pOffsets);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DrawInstancedDelegate(IntPtr self, uint VertexCountPerInstance, uint InstanceCount, uint StartVertexLocation, uint StartInstanceLocation);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MapDelegate(IntPtr self, IntPtr pResource, uint Subresource, uint MapType, uint MapFlags, out D3D11_MAPPED_SUBRESOURCE pMappedResource);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void UnmapDelegate(IntPtr self, IntPtr pResource, uint Subresource);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void IASetPrimitiveTopologyDelegate(IntPtr self, uint Topology);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void OMSetRenderTargetsDelegate(IntPtr self, uint NumViews, IntPtr* ppRenderTargetViews, IntPtr pDepthStencilView);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void RSSetViewportsDelegate(IntPtr self, uint NumViewports, ref D3D11_VIEWPORT pViewports);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void RSSetStateDelegate(IntPtr self, IntPtr pRasterizerState);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void ClearRTVDelegate(IntPtr self, IntPtr pRenderTargetView, float* ColorRGBA);
[StructLayout(LayoutKind.Sequential)] struct DXGI_SWAP_CHAIN_DESC1 { public uint Width, Height, Format; public int Stereo; public uint SampleCount, SampleQuality, BufferUsage, BufferCount, Scaling, SwapEffect, AlphaMode, Flags; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_INPUT_ELEMENT_DESC { public IntPtr SemanticName; public uint SemanticIndex, Format, InputSlot, AlignedByteOffset, InputSlotClass, InstanceDataStepRate; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_BUFFER_DESC { public uint ByteWidth, Usage, BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_TEXTURE2D_DESC { public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CPUAccessFlags, MiscFlags; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_SUBRESOURCE_DATA { public IntPtr pSysMem; public uint SysMemPitch, SysMemSlicePitch; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_SAMPLER_DESC { public uint Filter, AddressU, AddressV, AddressW; public float MipLODBias; public uint MaxAnisotropy, ComparisonFunc; public float Border0, Border1, Border2, Border3, MinLOD, MaxLOD; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_RASTERIZER_DESC { public uint FillMode, CullMode; public int FrontCounterClockwise, DepthBias; public float DepthBiasClamp, SlopeScaledDepthBias; public int DepthClipEnable, ScissorEnable, MultisampleEnable, AntialiasedLineEnable; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_MAPPED_SUBRESOURCE { public IntPtr pData; public uint RowPitch, DepthPitch; }
[StructLayout(LayoutKind.Sequential)] struct D3D11_VIEWPORT { public float TopLeftX, TopLeftY, Width, Height, MinDepth, MaxDepth; }
}