using System.Runtime.InteropServices;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace SwitchCast.Services.Capture.Interop;

/// <summary>
/// Native Direct3D 11, DXGI 1.2, and WinUI 3 SwapChainPanel COM interop declarations.
/// Provides zero-allocation, vtable-exact bindings for GPU-resident presentation and swapchain composition.
/// </summary>
public static class NativeDirect3D11
{
    public static readonly Guid IID_IDirect3DDxgiInterfaceAccess = new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
    public static readonly Guid IID_ISwapChainPanelNative = new("63aad0b8-7c24-40ff-85a8-640d944cc325");
    public static readonly Guid IID_IDXGIFactory2 = new("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
    public static readonly Guid IID_IDXGISwapChain1 = new("790a45f7-0d42-4876-983a-0a55cfe6f4aa");
    public static readonly Guid IID_ID3D11Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    public static readonly Guid IID_ID3D11Device = new("db6f6ddb-ac77-4e88-8253-819df9bbf140");
    public static readonly Guid IID_ID3D11DeviceContext = new("c0bfa96c-e089-44fb-8eaf-26f8796190da");

    public const uint DXGI_FORMAT_B8G8R8A8_UNORM = 87;
    public const uint DXGI_USAGE_RENDER_TARGET_OUTPUT = 0x00000020;
    public const uint DXGI_SCALING_STRETCH = 0;
    public const uint DXGI_SCALING_NONE = 1;
    public const uint DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL = 3;
    public const uint DXGI_SWAP_EFFECT_FLIP_DISCARD = 4;
    public const uint DXGI_ALPHA_MODE_IGNORE = 3;
    public const uint DXGI_ALPHA_MODE_PREMULTIPLIED = 2;

    public const uint D3D11_USAGE_DEFAULT = 0;
    public const uint D3D11_BIND_RENDER_TARGET = 0x00000020;
    public const uint D3D11_BIND_SHADER_RESOURCE = 0x00000008;

    public const int DXGI_ERROR_DEVICE_REMOVED = unchecked((int)0x887A0005);
    public const int DXGI_ERROR_DEVICE_RESET = unchecked((int)0x887A0007);
    public const int DXGI_ERROR_DEVICE_HUNG = unchecked((int)0x887A0006);

    [StructLayout(LayoutKind.Sequential)]
    public struct DXGI_SAMPLE_DESC
    {
        public uint Count;
        public uint Quality;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DXGI_SWAP_CHAIN_DESC1
    {
        public uint Width;
        public uint Height;
        public uint Format;
        [MarshalAs(UnmanagedType.Bool)]
        public bool Stereo;
        public DXGI_SAMPLE_DESC SampleDesc;
        public uint BufferUsage;
        public uint BufferCount;
        public uint Scaling;
        public uint SwapEffect;
        public uint AlphaMode;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_TEXTURE2D_DESC
    {
        public uint Width;
        public uint Height;
        public uint MipLevels;
        public uint ArraySize;
        public uint Format;
        public DXGI_SAMPLE_DESC SampleDesc;
        public uint Usage;
        public uint BindFlags;
        public uint CPUAccessFlags;
        public uint MiscFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_BOX
    {
        public uint left;
        public uint top;
        public uint front;
        public uint right;
        public uint bottom;
        public uint back;
    }

    [ComImport]
    [Guid("63aad0b8-7c24-40ff-85a8-640d944cc325")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ISwapChainPanelNative
    {
        [PreserveSig]
        int SetSwapChain(IntPtr swapChain);
    }

    [ComImport]
    [Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDirect3DDxgiInterfaceAccess
    {
        [PreserveSig]
        int GetInterface([In] ref Guid iid, out IntPtr p);
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    public static extern int CreateDXGIFactory2(uint flags, [In] ref Guid riid, out IntPtr ppFactory);

    #region Fast VTable Unmanaged Delegates

    // IDXGIFactory2 Slot 24: CreateSwapChainForComposition
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateSwapChainForCompositionDelegate(
        IntPtr thisPtr,
        IntPtr pDevice,
        ref DXGI_SWAP_CHAIN_DESC1 pDesc,
        IntPtr pRestrictToOutput,
        out IntPtr ppSwapChain);

    // IDXGISwapChain1 Slot 8: Present
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PresentDelegate(IntPtr thisPtr, uint syncInterval, uint flags);

    // IDXGISwapChain1 Slot 9: GetBuffer
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetBufferDelegate(IntPtr thisPtr, uint buffer, ref Guid riid, out IntPtr ppSurface);

    // IDXGISwapChain1 Slot 13: ResizeBuffers
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int ResizeBuffersDelegate(
        IntPtr thisPtr,
        uint bufferCount,
        uint width,
        uint height,
        uint newFormat,
        uint swapChainFlags);

    // ID3D11Device Slot 5: CreateTexture2D
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateTexture2DDelegate(
        IntPtr thisPtr,
        ref D3D11_TEXTURE2D_DESC pDesc,
        IntPtr pInitialData,
        out IntPtr ppTexture2D);

    // ID3D11Texture2D Slot 10: GetDesc
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void GetDescDelegate(IntPtr thisPtr, out D3D11_TEXTURE2D_DESC pDesc);

    // ID3D11DeviceContext Slot 47: CopyResource
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void CopyResourceDelegate(IntPtr thisPtr, IntPtr pDstResource, IntPtr pSrcResource);

    // ID3D11DeviceContext Slot 46: CopySubresourceRegion
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void CopySubresourceRegionDelegate(
        IntPtr thisPtr,
        IntPtr pDstResource,
        uint dstSubresource,
        uint dstX,
        uint dstY,
        uint dstZ,
        IntPtr pSrcResource,
        uint srcSubresource,
        ref D3D11_BOX pSrcBox);

    // ID3D11DeviceContext Slot 110: ClearState
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void ClearStateDelegate(IntPtr thisPtr);

    // ID3D11DeviceContext Slot 111: Flush
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void FlushDelegate(IntPtr thisPtr);

    #endregion

    private static unsafe T GetVTableDelegate<T>(IntPtr comObject, int slot) where T : Delegate
    {
        IntPtr* vtbl = *(IntPtr**)comObject;
        return Marshal.GetDelegateForFunctionPointer<T>(vtbl[slot]);
    }

    /// <summary>
    /// Creates a composition swapchain from an active DXGI Factory 2 instance.
    /// </summary>
    public static int CreateSwapChainForComposition(
        IntPtr factoryPtr,
        IntPtr devicePtr,
        ref DXGI_SWAP_CHAIN_DESC1 desc,
        out IntPtr swapChainPtr)
    {
        var fn = GetVTableDelegate<CreateSwapChainForCompositionDelegate>(factoryPtr, 24);
        return fn(factoryPtr, devicePtr, ref desc, IntPtr.Zero, out swapChainPtr);
    }

    /// <summary>
    /// Presents a rendered swapchain frame.
    /// </summary>
    public static int Present(IntPtr swapChainPtr, uint syncInterval = 1, uint flags = 0)
    {
        var fn = GetVTableDelegate<PresentDelegate>(swapChainPtr, 8);
        return fn(swapChainPtr, syncInterval, flags);
    }

    /// <summary>
    /// Gets backbuffer surface from a swapchain.
    /// </summary>
    public static int GetSwapchainBuffer(IntPtr swapChainPtr, uint bufferIndex, ref Guid riid, out IntPtr bufferPtr)
    {
        var fn = GetVTableDelegate<GetBufferDelegate>(swapChainPtr, 9);
        return fn(swapChainPtr, bufferIndex, ref riid, out bufferPtr);
    }

    /// <summary>
    /// Resizes swapchain backbuffers.
    /// </summary>
    public static int ResizeBuffers(
        IntPtr swapChainPtr,
        uint bufferCount,
        uint width,
        uint height,
        uint format,
        uint flags = 0)
    {
        var fn = GetVTableDelegate<ResizeBuffersDelegate>(swapChainPtr, 13);
        return fn(swapChainPtr, bufferCount, width, height, format, flags);
    }

    /// <summary>
    /// Creates a 2D texture on the given Direct3D 11 device.
    /// </summary>
    public static int CreateTexture2D(
        IntPtr devicePtr,
        ref D3D11_TEXTURE2D_DESC desc,
        out IntPtr texturePtr)
    {
        var fn = GetVTableDelegate<CreateTexture2DDelegate>(devicePtr, 5);
        return fn(devicePtr, ref desc, IntPtr.Zero, out texturePtr);
    }

    /// <summary>
    /// Retrieves the description of a Direct3D 11 2D texture.
    /// </summary>
    public static void GetTextureDesc(IntPtr texturePtr, out D3D11_TEXTURE2D_DESC desc)
    {
        var fn = GetVTableDelegate<GetDescDelegate>(texturePtr, 10);
        fn(texturePtr, out desc);
    }

    /// <summary>
    /// Copies entire contents of source texture to destination texture on the GPU.
    /// </summary>
    public static void CopyResource(IntPtr contextPtr, IntPtr dstResource, IntPtr srcResource)
    {
        var fn = GetVTableDelegate<CopyResourceDelegate>(contextPtr, 47);
        fn(contextPtr, dstResource, srcResource);
    }

    /// <summary>
    /// Copies a subregion of a source texture to destination texture on the GPU.
    /// </summary>
    public static void CopySubresourceRegion(
        IntPtr contextPtr,
        IntPtr dstResource,
        uint dstSubresource,
        uint dstX,
        uint dstY,
        uint dstZ,
        IntPtr srcResource,
        uint srcSubresource,
        ref D3D11_BOX srcBox)
    {
        var fn = GetVTableDelegate<CopySubresourceRegionDelegate>(contextPtr, 46);
        fn(contextPtr, dstResource, dstSubresource, dstX, dstY, dstZ, srcResource, srcSubresource, ref srcBox);
    }

    /// <summary>
    /// Restores all device context state to default settings.
    /// </summary>
    public static void ClearState(IntPtr contextPtr)
    {
        var fn = GetVTableDelegate<ClearStateDelegate>(contextPtr, 110);
        fn(contextPtr);
    }

    /// <summary>
    /// Flushes queued commands in the immediate context.
    /// </summary>
    public static void Flush(IntPtr contextPtr)
    {
        var fn = GetVTableDelegate<FlushDelegate>(contextPtr, 111);
        fn(contextPtr);
    }

    /// <summary>
    /// Safely queries the native ID3D11Texture2D from a WinRT IDirect3DSurface using IDirect3DDxgiInterfaceAccess.
    /// Caller is responsible for releasing the returned pointer via Marshal.Release.
    /// </summary>
    public static IntPtr GetNativeTextureFromSurface(IDirect3DSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);

        var inspectablePtr = MarshalInterface<IDirect3DSurface>.FromManaged(surface);
        try
        {
            var accessGuid = IID_IDirect3DDxgiInterfaceAccess;
            int hr = Marshal.QueryInterface(inspectablePtr, ref accessGuid, out var accessPtr);
            if (hr != 0)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            try
            {
                var access = (IDirect3DDxgiInterfaceAccess)Marshal.GetObjectForIUnknown(accessPtr);
                var textureGuid = IID_ID3D11Texture2D;
                int getHr = access.GetInterface(ref textureGuid, out var texturePtr);
                if (getHr != 0)
                {
                    Marshal.ThrowExceptionForHR(getHr);
                }

                return texturePtr;
            }
            finally
            {
                Marshal.Release(accessPtr);
            }
        }
        finally
        {
            Marshal.Release(inspectablePtr);
        }
    }

    /// <summary>
    /// Associates a native DXGI swap chain with a WinUI 3 SwapChainPanel using ISwapChainPanelNative.
    /// </summary>
    public static int SetSwapChainOnPanel(object swapChainPanel, IntPtr swapChainPtr)
    {
        ArgumentNullException.ThrowIfNull(swapChainPanel);

        var panelUnknown = Marshal.GetIUnknownForObject(swapChainPanel);
        try
        {
            var panelNativeGuid = IID_ISwapChainPanelNative;
            int qiHr = Marshal.QueryInterface(panelUnknown, ref panelNativeGuid, out var panelNativePtr);
            if (qiHr != 0)
            {
                return qiHr;
            }

            try
            {
                var nativePanel = (ISwapChainPanelNative)Marshal.GetObjectForIUnknown(panelNativePtr);
                return nativePanel.SetSwapChain(swapChainPtr);
            }
            finally
            {
                Marshal.Release(panelNativePtr);
            }
        }
        finally
        {
            Marshal.Release(panelUnknown);
        }
    }
}
