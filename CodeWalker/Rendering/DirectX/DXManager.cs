using Viewport = Vortice.Mathematics.Viewport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SharpGen.Runtime;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Color = CodeWalker.Mathematics.Color;
using DriverType = Vortice.Direct3D.DriverType;
using System.Threading;
using System.Windows.Forms;
using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.Direct3D;
using System.Diagnostics;
using System.Runtime;
using CodeWalker.GameFiles;

namespace CodeWalker.Rendering
{
    public class DXManager
    {
        private DXForm dxform;

        public ID3D11Device device { get; private set; }
        public ID3D11DeviceContext context { get; private set; }
        public IDXGISwapChain swapchain { get; private set; }
        public ID3D11Texture2D backbuffer { get; private set; }
        public ID3D11Texture2D depthbuffer { get; private set; }
        public ID3D11RenderTargetView targetview { get; private set; }
        public ID3D11DepthStencilView depthview { get; private set; }

        private volatile bool Running = false;
        private volatile bool Rendering = false;
        private volatile bool Resizing = false;
        private object syncroot = new object(); //for thread safety
        public int multisamplecount { get; private set; } = 4; //should be a setting..
        public int multisamplequality { get; private set; } = 0; //should be a setting...
        public Color clearcolour { get; private set; } = new Color(0.2f, 0.4f, 0.6f, 1.0f); //gross
        private System.Drawing.Size beginSize;
        private Viewport Viewport;
        private bool autoStartLoop = false;

        public bool Init(DXForm form, bool autostart = true)
        {
            dxform = form;
            autoStartLoop = autostart;

            try
            {

                SwapChainDescription scd = new SwapChainDescription()
                {
                    BufferCount = 2,
                    Flags = SwapChainFlags.None,
                    Windowed = true,
                    BufferDescription = new ModeDescription(
                        (uint)form.Form.ClientSize.Width,
                        (uint)form.Form.ClientSize.Height,
                        new Rational(0, 0),
                        Format.R8G8B8A8_UNorm),
                    OutputWindow = form.Form.Handle,
                    SampleDescription = new SampleDescription((uint)multisamplecount, (uint)multisamplequality),
                    SwapEffect = SwapEffect.Discard,
                    BufferUsage = Usage.RenderTargetOutput
                };

                FeatureLevel[] levels = new FeatureLevel[] { FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0 };

                DeviceCreationFlags flags = DeviceCreationFlags.None;
                //#if DEBUG
                //    flags = DeviceCreationFlags.Debug;
                //#endif
                ID3D11Device dev = null;
                IDXGISwapChain sc = null;
                Exception exc = null;

                var result = D3D11.D3D11CreateDeviceAndSwapChain(null, DriverType.Hardware, flags, levels, scd, out sc, out dev, out _, out _);
                bool success = result.Success;
                if (!success) exc = new SharpGenException(result);

                if (!success)
                {
                    multisamplecount = 1;
                    multisamplequality = 0;
                    scd.SampleDescription = new SampleDescription(1, 0); //try no AA
                    result = D3D11.D3D11CreateDeviceAndSwapChain(null, DriverType.Hardware, flags, levels, scd, out sc, out dev, out _, out _);
                    success = result.Success;
                    if (!success) exc = new SharpGenException(result);
                }

                if (!success)
                {
                    var msg = "CodeWalker was unable to initialise the graphics device. Please ensure your system meets the minimum requirements and that your graphics drivers and DirectX are up to date.";
                    if (exc != null)
                    {
                        msg += "\n\nException info: " + exc.ToString();
                    }
                    Trace.TraceError(msg);
                    throw new Exception(msg);
                }

                device = dev;
                swapchain = sc;


                using (var factory = swapchain.GetParent<IDXGIFactory>()) //ignore windows events...
                {
                    factory.MakeWindowAssociation(form.Form.Handle, WindowAssociationFlags.IgnoreAll);
                }



                context = device.ImmediateContext;



                CreateRenderBuffers();



                dxform.Form.Load += Dxform_Load;
                dxform.Form.FormClosing += Dxform_FormClosing;
                dxform.Form.ClientSizeChanged += Dxform_ClientSizeChanged;
                dxform.Form.ResizeBegin += DxForm_ResizeBegin;
                dxform.Form.ResizeEnd += DxForm_ResizeEnd;

                if (autostart)
                {
                    dxform.InitScene(device);
                }

                return true;
            }
            catch (Exception ex)
            {
                Trace.TraceError(ex.ToString());
                MessageBox.Show("Unable to initialise DirectX11.\n" + ex.Message, "CodeWalker - Error!");
                return false;
            }
        }


        /// <summary>
        /// Creates the device with an offscreen render target instead of a window and swap chain, for tests.
        /// Uses the GPU, or WARP (the Windows software rasterizer, available without a GPU) when asked or when there is no GPU.
        /// </summary>
        public void InitHeadless(int width, int height, bool useWarp = false)
        {
            FeatureLevel[] levels = new FeatureLevel[] { FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0 };
            ID3D11Device dev = null;
            if (!useWarp)
            {
                var result = D3D11.D3D11CreateDevice(IntPtr.Zero, DriverType.Hardware, DeviceCreationFlags.None, levels, out dev);
                if (result.Failure) Trace.TraceWarning("No hardware D3D11 device, using WARP: " + result.Description);
            }
            if (dev == null)
            {
                D3D11.D3D11CreateDevice(IntPtr.Zero, DriverType.Warp, DeviceCreationFlags.None, levels, out dev).CheckError();
            }
            device = dev;
            context = device.ImmediateContext;

            if (device.CheckMultisampleQualityLevels(Format.R8G8B8A8_UNorm, (uint)multisamplecount) == 0)
            {
                multisamplecount = 1;
                multisamplequality = 0;
            }
            backbuffer = device.CreateTexture2D(new Texture2DDescription()
            {
                Format = Format.R8G8B8A8_UNorm,
                ArraySize = 1,
                MipLevels = 1,
                Width = (uint)width,
                Height = (uint)height,
                SampleDescription = new SampleDescription((uint)multisamplecount, (uint)multisamplequality),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
                CPUAccessFlags = CpuAccessFlags.None,
                MiscFlags = ResourceOptionFlags.None
            });
            CreateTargetViews();
        }

        /// <summary>Sets the offscreen target and viewport, as the render loop does before each frame.</summary>
        public void BeginHeadlessFrame()
        {
            context.OMSetRenderTargets(targetview, depthview);
            context.RSSetViewport(Viewport);
        }

        /// <summary>The back buffer as tightly packed RGBA8 rows, resolving multisampling first.</summary>
        public byte[] ReadBackbuffer(out int width, out int height)
        {
            var desc = backbuffer.Description;
            width = (int)desc.Width;
            height = (int)desc.Height;
            desc.SampleDescription = new SampleDescription(1, 0);
            desc.BindFlags = BindFlags.None;
            ID3D11Texture2D resolved = null;
            var source = backbuffer;
            if (backbuffer.Description.SampleDescription.Count > 1)
            {
                resolved = device.CreateTexture2D(desc);
                context.ResolveSubresource(resolved, 0, backbuffer, 0, desc.Format);
                source = resolved;
            }
            desc.Usage = ResourceUsage.Staging;
            desc.CPUAccessFlags = CpuAccessFlags.Read;
            using var staging = device.CreateTexture2D(desc);
            context.CopyResource(staging, source);
            resolved?.Dispose();
            var box = context.Map(staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
            try
            {
                var pixels = new byte[width * height * 4];
                for (int y = 0; y < height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(box.DataPointer + (nint)(y * box.RowPitch), pixels, y * width * 4, width * 4);
                }
                return pixels;
            }
            finally
            {
                context.Unmap(staging, 0);
            }
        }

        /// <summary>Releases a device made with <see cref="InitHeadless"/>.</summary>
        public void ShutdownHeadless() => Cleanup();

        private void Cleanup()
        {
            Running = false;
            int count = 0;
            while (Rendering && (count < 1000))
            {
                Thread.Sleep(1); //try to gracefully exit...
                count++;
            }

            if (dxform != null)
            {
                dxform.Form.Load -= Dxform_Load;
                dxform.Form.FormClosing -= Dxform_FormClosing;
                dxform.Form.ClientSizeChanged -= Dxform_ClientSizeChanged;
                dxform.Form.ResizeBegin -= DxForm_ResizeBegin;
                dxform.Form.ResizeEnd -= DxForm_ResizeEnd;

                dxform.CleanupScene();
            }

            context?.ClearState();

            //dipose of all objects
            depthview?.Dispose();
            depthview = null;
            depthbuffer?.Dispose();
            depthbuffer = null;
            targetview?.Dispose();
            targetview = null;
            backbuffer?.Dispose();
            backbuffer = null;
            swapchain?.Dispose();
            swapchain = null;
            context?.Dispose();
            context = null;


            device?.Dispose();
            device = null;
        }
        private void CreateRenderBuffers()
        {
            targetview?.Dispose();
            backbuffer?.Dispose();
            depthview?.Dispose();
            depthbuffer?.Dispose();


            backbuffer = swapchain.GetBuffer<ID3D11Texture2D>(0);
            CreateTargetViews();
        }
        private void CreateTargetViews()
        {
            targetview = device.CreateRenderTargetView(backbuffer);

            depthbuffer = device.CreateTexture2D(new Texture2DDescription()
            {
                Format = Format.D32_Float,
                ArraySize = 1,
                MipLevels = 1,
                Width = backbuffer.Description.Width,
                Height = backbuffer.Description.Height,
                SampleDescription = new SampleDescription((uint)multisamplecount, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.DepthStencil,
                CPUAccessFlags = CpuAccessFlags.None,
                MiscFlags = ResourceOptionFlags.None
            });

            depthview = device.CreateDepthStencilView(depthbuffer);

            Viewport.Width = (float)backbuffer.Description.Width;
            Viewport.Height = (float)backbuffer.Description.Height;
            Viewport.MinDepth = 0.0f;
            Viewport.MaxDepth = 1.0f;
            Viewport.X = 0;
            Viewport.Y = 0;
        }
        private void Resize()
        {
            if (Resizing) return;
            Monitor.Enter(syncroot);

            int width = dxform.Form.ClientSize.Width;
            int height = dxform.Form.ClientSize.Height;

            if (targetview != null) targetview.Dispose();
            if (backbuffer != null) backbuffer.Dispose();

            swapchain.ResizeBuffers(1, (uint)width, (uint)height, Format.Unknown, SwapChainFlags.AllowModeSwitch).CheckError();

            CreateRenderBuffers();

            Monitor.Exit(syncroot);

            dxform.BuffersResized(width, height);
        }

        private void Dxform_Load(object sender, EventArgs e)
        {
            if (autoStartLoop)
            {
                StartRenderLoop();
            }
        }
        private void Dxform_FormClosing(object sender, FormClosingEventArgs e)
        {
            Trace.TraceInformation("Dxform_FormClosing");
            if (!e.Cancel)
            {
                if (!dxform.ConfirmQuit())
                {
                    e.Cancel = true;
                }
            }
            if (!e.Cancel)
            {
                Cleanup();
            }
        }
        private void Dxform_ClientSizeChanged(object sender, EventArgs e)
        {
            Resize();
        }
        private void DxForm_ResizeBegin(object sender, EventArgs e)
        {
            beginSize = dxform.Form.ClientSize;
            Resizing = true;
        }
        private void DxForm_ResizeEnd(object sender, EventArgs e)
        {
            Resizing = false;
            if (dxform.Form.ClientSize != beginSize)
            {
                Resize();
            }
        }


        public void Start()
        {
            dxform.InitScene(device);
            StartRenderLoop();
        }
        private void StartRenderLoop()
        {
            Running = true;
            new Thread(new ThreadStart(RenderLoop)).Start();
        }

        private bool active = false;
        private const double InactiveReleaseSeconds = 12.0; //how long to be inactive before freeing GPU and CPU caches
        private async void RenderLoop()
        {
            Trace.TraceInformation("Starting renderer");
            var inactiveSince = DateTime.UtcNow;
            var memoryReleased = false;
            while (Running)
            {
                while (Resizing)
                {
                    swapchain.Present(1, PresentFlags.None); //just flip buffers when resizing; don't draw
                }
                while (dxform.Form.WindowState == FormWindowState.Minimized || Form.ActiveForm == null)
                {
                    if (active)
                    {
                        dxform.Renderer.ClearRenderCache();
                        active = false;
                        inactiveSince = DateTime.UtcNow;
                        memoryReleased = false;
                    }
                    if (!memoryReleased && (DateTime.UtcNow - inactiveSince).TotalSeconds > InactiveReleaseSeconds)
                    {
                        memoryReleased = ReleaseGraphicsMemory();
                        if (memoryReleased)
                        {
                            _ = Task.Run(() =>
                            {
                                if (active || Rendering)
                                    return;
                                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
                            });
                        }
                    }
                    dxform.Renderer.waitHandles.First().Set();
                    GameFileCache.Instance.BeginFrame();
                    dxform.Renderer.EndRender();
                    await Task.Delay(100); //don't hog CPU when minimised
                    if (dxform.Form.IsDisposed) return; //if closed while minimised
                }
                active = true;

                Rendering = true;
                if(!Monitor.TryEnter(syncroot, 50))
                {
                    await Task.Delay(10); //don't hog CPU when not able to render...
                    continue;
                }

                bool ok = true;
                try
                {
                    context.OMSetRenderTargets(targetview, depthview);
                    context.RSSetViewport(0, 0, dxform.Form.ClientSize.Width, dxform.Form.ClientSize.Height);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error setting main render target!\n" + ex.ToString());
                    ok = false;
                }

                if (dxform.Form.IsDisposed)
                {
                    Monitor.Exit(syncroot);
                    Rendering = false;
                    Trace.TraceInformation("Form Disposed, stopping renderer");
                    return; //the form was closed... stop!!
                }

                if (ok)
                {
                    dxform.RenderScene(context);

                    var presented = swapchain.Present(1, PresentFlags.None);
                    if (presented.Failure)
                    {
                        Trace.TraceError(presented.ToString());
                        if ((presented == Vortice.DXGI.ResultCode.DeviceRemoved) || (presented == Vortice.DXGI.ResultCode.DeviceReset))
                        {
                            Trace.TraceError("Device removed! Cleaning up and reinitialising...");
                            Rendering = false;
                            Cleanup();
                            if (Monitor.IsEntered(syncroot))
                            {
                                Monitor.Exit(syncroot);
                            }
                            dxform.Form.BeginInvoke(() =>
                            {
                                Init(dxform, false);
                                Start();
                            });
                            return;
                        }
                        MessageBox.Show("Error presenting swap chain!\n" + presented.ToString());
                    }
                }

                Monitor.Exit(syncroot);
                Rendering = false;

            }
        }


        private bool ReleaseGraphicsMemory()
        {
            if (!Monitor.TryEnter(syncroot, 50)) return false; //try again next loop
            try
            {
                dxform.Renderer.UnloadGraphicsMemory();
                context.Flush(); //D3D11 defers destruction of released resources until the context is flushed
                Trace.TraceInformation("Released GPU cache while inactive");
                return true;
            }
            finally
            {
                Monitor.Exit(syncroot);
            }
        }

        public void ClearRenderTarget(ID3D11DeviceContext ctx)
        {
            ctx.ClearRenderTargetView(targetview, clearcolour.ToVortice());
            ctx.ClearDepthStencilView(depthview, DepthStencilClearFlags.Depth, 0.0f, 0);
        }
        public void ClearDepth(ID3D11DeviceContext ctx)
        {
            ctx.ClearDepthStencilView(depthview, DepthStencilClearFlags.Depth, 0.0f, 0);
        }
        public void SetDefaultRenderTarget(ID3D11DeviceContext ctx)
        {
            ctx.OMSetRenderTargets(targetview, depthview);
            ctx.RSSetViewport(Viewport);
            //ctx.RSSetState(RasterizerStateSolid);
        }





    }
}
