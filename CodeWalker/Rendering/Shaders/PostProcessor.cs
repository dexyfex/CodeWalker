using Viewport = Vortice.Mathematics.Viewport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MapFlags = Vortice.Direct3D11.MapFlags;
using Vortice.Direct3D11;
using System.IO;
using CodeWalker.GameFiles;
using CodeWalker.World;
using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.DXGI;

namespace CodeWalker.Rendering
{

    public struct PostProcessorReduceCSVars
    {
        public uint dimx;
        public uint dimy;
        public uint Width;
        public uint Height;
    }
    public struct PostProcessorLumBlendCSVars
    {
        public Vector4 blend;
    }
    public struct PostProcessorFilterSampleWeights
    {
        public Vector4 avSampleWeights00; //[15];
        public Vector4 avSampleWeights01;
        public Vector4 avSampleWeights02;
        public Vector4 avSampleWeights03;
        public Vector4 avSampleWeights04;
        public Vector4 avSampleWeights05;
        public Vector4 avSampleWeights06;
        public Vector4 avSampleWeights07;
        public Vector4 avSampleWeights08;
        public Vector4 avSampleWeights09;
        public Vector4 avSampleWeights10;
        public Vector4 avSampleWeights11;
        public Vector4 avSampleWeights12;
        public Vector4 avSampleWeights13;
        public Vector4 avSampleWeights14;

        public Vector4 Get(int i)
        {
            switch (i)
            {
                default:
                case 0: return avSampleWeights00;
                case 1: return avSampleWeights01;
                case 2: return avSampleWeights02;
                case 3: return avSampleWeights03;
                case 4: return avSampleWeights04;
                case 5: return avSampleWeights05;
                case 6: return avSampleWeights06;
                case 7: return avSampleWeights07;
                case 8: return avSampleWeights08;
                case 9: return avSampleWeights09;
                case 10: return avSampleWeights10;
                case 11: return avSampleWeights11;
                case 12: return avSampleWeights12;
                case 13: return avSampleWeights13;
                case 14: return avSampleWeights14;
            }
        }
        public void Set(int i, Vector4 v)
        {
            switch (i)
            {
                case 0: avSampleWeights00 = v; break;
                case 1: avSampleWeights01 = v; break;
                case 2: avSampleWeights02 = v; break;
                case 3: avSampleWeights03 = v; break;
                case 4: avSampleWeights04 = v; break;
                case 5: avSampleWeights05 = v; break;
                case 6: avSampleWeights06 = v; break;
                case 7: avSampleWeights07 = v; break;
                case 8: avSampleWeights08 = v; break;
                case 9: avSampleWeights09 = v; break;
                case 10: avSampleWeights10 = v; break;
                case 11: avSampleWeights11 = v; break;
                case 12: avSampleWeights12 = v; break;
                case 13: avSampleWeights13 = v; break;
                case 14: avSampleWeights14 = v; break;
            }
        }
    }
    public struct PostProcessorFilterBPHCSVars
    {
        public PostProcessorFilterSampleWeights avSampleWeights;
        public uint outputwidth;
        public float finverse;
        public int inputsize0;
        public int inputsize1;
    }
    public struct PostProcessorFilterVCSVars
    {
        public PostProcessorFilterSampleWeights avSampleWeights;
        public int outputsize0;
        public int outputsize1;
        public int inputsize0;
        public int inputsize1;
    }
    public struct PostProcessorFinalPSVars
    {
        public Vector4 invPixelCount;
    }


    public class PostProcessor
    {
        ID3D11ComputeShader ReduceTo1DCS;
        ID3D11ComputeShader ReduceTo0DCS;
        ID3D11ComputeShader LumBlendCS;
        ID3D11ComputeShader BloomFilterBPHCS;
        ID3D11ComputeShader BloomFilterVCS;
        ID3D11PixelShader CopyPixelsPS;
        ID3D11VertexShader FinalPassVS;
        ID3D11PixelShader FinalPassPS;
        UnitQuad FinalPassQuad;
        ID3D11InputLayout FinalPassLayout;
        GpuVarsBuffer<PostProcessorReduceCSVars> ReduceCSVars;
        GpuVarsBuffer<PostProcessorLumBlendCSVars> LumBlendCSVars;
        GpuVarsBuffer<PostProcessorFilterBPHCSVars> FilterBPHCSVars;
        GpuVarsBuffer<PostProcessorFilterVCSVars> FilterVCSVars;
        GpuVarsBuffer<PostProcessorFinalPSVars> FinalPSVars;

        GpuTexture Primary;

        GpuBuffer<float> Reduction0;
        GpuBuffer<float> Reduction1;

        GpuBuffer<float> LumBlendResult;

        GpuBuffer<Vector4> Bloom0;
        GpuBuffer<Vector4> Bloom1;
        GpuTexture Bloom;

        ID3D11SamplerState SampleStatePoint;
        ID3D11SamplerState SampleStateLinear;
        ID3D11BlendState BlendState;
        long WindowSizeVramUsage = 0;
        int Width = 0;
        int Height = 0;
        Viewport Viewport;
        bool Multisampled = false;
        bool EnableBloom = true;
        float ElapsedTime = 0.0f;
        public float LumBlendSpeed = 1.0f;

        bool CS_FULL_PIXEL_REDUCTION = false;

        public long VramUsage
        {
            get
            {
                return WindowSizeVramUsage;
            }
        }

        Viewport[] vpOld = new Viewport[15];

        DeferredScene DefScene;
        bool UsePrimary = true;

        ID3D11ShaderResourceView SceneColourSRV
        {
            get
            {
                var srv = DefScene?.SceneColour?.SRV;
                if (UsePrimary || (srv == null))
                {
                    srv = Primary.SRV;
                }
                return srv;
            }
        }


        public PostProcessor(DXManager dxman)
        {
            var device = dxman.device;

            byte[] bReduceTo1DCS = PathUtil.ReadAllBytes("Shaders\\PPReduceTo1DCS.cso");
            byte[] bReduceTo0DCS = PathUtil.ReadAllBytes("Shaders\\PPReduceTo0DCS.cso");
            byte[] bLumBlendCS = PathUtil.ReadAllBytes("Shaders\\PPLumBlendCS.cso");
            byte[] bBloomFilterBPHCS = PathUtil.ReadAllBytes("Shaders\\PPBloomFilterBPHCS.cso");
            byte[] bBloomFilterVCS = PathUtil.ReadAllBytes("Shaders\\PPBloomFilterVCS.cso");
            byte[] bCopyPixelsPS = PathUtil.ReadAllBytes("Shaders\\PPCopyPixelsPS.cso");
            byte[] bFinalPassVS = PathUtil.ReadAllBytes("Shaders\\PPFinalPassVS.cso");
            byte[] bFinalPassPS = PathUtil.ReadAllBytes("Shaders\\PPFinalPassPS.cso");

            ReduceTo1DCS = device.CreateComputeShader(bReduceTo1DCS);
            ReduceTo0DCS = device.CreateComputeShader(bReduceTo0DCS);
            LumBlendCS = device.CreateComputeShader(bLumBlendCS);
            BloomFilterBPHCS = device.CreateComputeShader(bBloomFilterBPHCS);
            BloomFilterVCS = device.CreateComputeShader(bBloomFilterVCS);
            CopyPixelsPS = device.CreatePixelShader(bCopyPixelsPS);
            FinalPassVS = device.CreateVertexShader(bFinalPassVS);
            FinalPassPS = device.CreatePixelShader(bFinalPassPS);
            FinalPassQuad = new UnitQuad(device, true);
            FinalPassLayout = device.CreateInputLayout(new[]
            {
                new InputElementDescription("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 16, 0),
            }, bFinalPassVS);


            ReduceCSVars = new GpuVarsBuffer<PostProcessorReduceCSVars>(device);
            LumBlendCSVars = new GpuVarsBuffer<PostProcessorLumBlendCSVars>(device);
            FilterBPHCSVars = new GpuVarsBuffer<PostProcessorFilterBPHCSVars>(device);
            FilterVCSVars = new GpuVarsBuffer<PostProcessorFilterVCSVars>(device);
            FinalPSVars = new GpuVarsBuffer<PostProcessorFinalPSVars>(device);

            TextureAddressMode a = TextureAddressMode.Clamp;
            Color4 b = new Color4(0.0f, 0.0f, 0.0f, 0.0f);
            ComparisonFunction c = ComparisonFunction.Always;
            SampleStatePoint = DXUtility.CreateSamplerState(device, a, b, c, Filter.MinMagMipPoint, 0, 1.0f, 1.0f, 0.0f);
            SampleStateLinear = DXUtility.CreateSamplerState(device, a, b, c, Filter.MinMagMipLinear, 0, 1.0f, 1.0f, 0.0f);

            BlendState = DXUtility.CreateBlendState(device, false, BlendOperation.Add, Blend.One, Blend.Zero, BlendOperation.Add, Blend.One, Blend.Zero, ColorWriteEnable.All);

            GetSampleWeights(ref FilterVCSVars.Vars.avSampleWeights, 3.0f, 1.25f); //init sample weights
            FilterBPHCSVars.Vars.avSampleWeights = FilterVCSVars.Vars.avSampleWeights;
        }
        public void Dispose()
        {
            DisposeBuffers();

            if (BlendState != null)
            {
                BlendState.Dispose();
                BlendState = null;
            }
            if (SampleStateLinear != null)
            {
                SampleStateLinear.Dispose();
                SampleStateLinear = null;
            }
            if (SampleStatePoint != null)
            {
                SampleStatePoint.Dispose();
                SampleStatePoint = null;
            }
            if (FinalPSVars != null)
            {
                FinalPSVars.Dispose();
                FinalPSVars = null;
            }
            if (FilterVCSVars != null)
            {
                FilterVCSVars.Dispose();
                FilterVCSVars = null;
            }
            if (FilterBPHCSVars != null)
            {
                FilterBPHCSVars.Dispose();
                FilterBPHCSVars = null;
            }
            if (LumBlendCSVars != null)
            {
                LumBlendCSVars.Dispose();
                LumBlendCSVars = null;
            }
            if (ReduceCSVars != null)
            {
                ReduceCSVars.Dispose();
                ReduceCSVars = null;
            }
            if (FinalPassLayout != null)
            {
                FinalPassLayout.Dispose();
                FinalPassLayout = null;
            }
            if (FinalPassQuad != null)
            {
                FinalPassQuad.Dispose();
                FinalPassQuad = null;
            }
            if (FinalPassPS != null)
            {
                FinalPassPS.Dispose();
                FinalPassPS = null;
            }
            if (FinalPassVS != null)
            {
                FinalPassVS.Dispose();
                FinalPassVS = null;
            }
            if (CopyPixelsPS != null)
            {
                CopyPixelsPS.Dispose();
                CopyPixelsPS = null;
            }
            if (BloomFilterVCS != null)
            {
                BloomFilterVCS.Dispose();
                BloomFilterVCS = null;
            }
            if (BloomFilterBPHCS != null)
            {
                BloomFilterBPHCS.Dispose();
                BloomFilterBPHCS = null;
            }
            if (LumBlendCS != null)
            {
                LumBlendCS.Dispose();
                LumBlendCS = null;
            }
            if (ReduceTo0DCS != null)
            {
                ReduceTo0DCS.Dispose();
                ReduceTo0DCS = null;
            }
            if (ReduceTo1DCS != null)
            {
                ReduceTo1DCS.Dispose();
                ReduceTo1DCS = null;
            }
        }

        public void OnWindowResize(DXManager dxman)
        {
            DisposeBuffers();

            var device = dxman.device;


            int sc = dxman.multisamplecount;
            int sq = dxman.multisamplequality;
            Multisampled = (sc > 1);

            int uw = Width = (int)dxman.backbuffer.Description.Width;
            int uh = Height = (int)dxman.backbuffer.Description.Height;
            Viewport = new Viewport();
            Viewport.Width = (float)uw;
            Viewport.Height = (float)uh;
            Viewport.MinDepth = 0.0f;
            Viewport.MaxDepth = 1.0f;
            Viewport.X = 0.0f;
            Viewport.Y = 0.0f;


            Format f = Format.R32G32B32A32_Float;
            Format df = Format.D32_Float;


            Primary = new GpuTexture(device, uw, uh, f, sc, sq, true, df);
            WindowSizeVramUsage += Primary.VramUsage;


            int rc = (int)(Math.Ceiling(uw / 8.0f) * Math.Ceiling(uh / 8.0f));

            Reduction0 = new GpuBuffer<float>(device, 1, rc);
            Reduction1 = new GpuBuffer<float>(device, 1, rc);
            WindowSizeVramUsage += sizeof(float) * rc * 2;

            LumBlendResult = new GpuBuffer<float>(device, 1, 1);
            WindowSizeVramUsage += sizeof(float); //because 4 bytes matter

            int tw = uw / 8;
            int th = uh / 8;
            rc = tw * th;
            f = Format.R8G8B8A8_UNorm;

            Bloom0 = new GpuBuffer<Vector4>(device, 1, rc);
            Bloom1 = new GpuBuffer<Vector4>(device, 1, rc);
            WindowSizeVramUsage += /*sizeof(V4F)*/ 16 * rc * 2;

            Bloom = new GpuTexture(device, tw, th, f, 1, 0, false, df);
            WindowSizeVramUsage += Bloom.VramUsage;


        }
        public void DisposeBuffers()
        {
            if (Bloom != null)
            {
                Bloom.Dispose();
                Bloom = null;
            }
            if (Bloom0 != null)
            {
                Bloom0.Dispose();
                Bloom0 = null;
            }
            if (Bloom1 != null)
            {
                Bloom1.Dispose();
                Bloom1 = null;
            }
            if (LumBlendResult != null)
            {
                LumBlendResult.Dispose();
                LumBlendResult = null;
            }
            if (Reduction0 != null)
            {
                Reduction0.Dispose();
                Reduction0 = null;
            }
            if (Reduction1 != null)
            {
                Reduction1.Dispose();
                Reduction1 = null;
            }
            if (Primary != null)
            {
                Primary.Dispose();
                Primary = null;
            }
            WindowSizeVramUsage = 0;
        }

        public void Clear(ID3D11DeviceContext context)
        {
            Color4 clearColour = new Color4(0.2f, 0.4f, 0.6f, 0.0f);
            //Color4 clearColour = new Color4(0.0f, 0.0f, 0.0f, 0.0f);

            Primary.Clear(context, clearColour);
        }
        public void ClearDepth(ID3D11DeviceContext context)
        {
            Primary.ClearDepth(context);
        }
        public void SetPrimary(ID3D11DeviceContext context)
        {
            Primary.SetRenderTarget(context);
            context.RSSetViewport(Viewport);
        }

        public void Render(DXManager dxman, float elapsed, DeferredScene defScene)
        {
            ElapsedTime = elapsed;
            DefScene = defScene;
            UsePrimary = ((defScene?.SSAASampleCount ?? 2) > 1) || (defScene?.SceneColour == null);

            var context = dxman.context;

            if (Multisampled && UsePrimary)
            {
                int sr = 0;// D3D11CalcSubresource(0, 0, 1);
                context.ResolveSubresource(Primary.Texture, (uint)sr, Primary.TextureMS, (uint)sr, Format.R32G32B32A32_Float);
            }

            context.OMSetRenderTargets((ID3D11RenderTargetView)null, null);

            ProcessLuminance(context);
            ProcessBloom(context);

            dxman.SetDefaultRenderTarget(context);
            context.OMSetBlendState(BlendState, new Vortice.Mathematics.Color4(0f), 0xFFFFFFFF);
            FinalPass(context);
        }


        private void ProcessLuminance(ID3D11DeviceContext context)
        {
            var srv = SceneColourSRV;

            uint dimx, dimy;
            if (CS_FULL_PIXEL_REDUCTION)
            {
                dimx = (uint)(Math.Ceiling(Width / 8.0f));
                dimx = (uint)(Math.Ceiling(dimx / 2.0f));
                dimy = (uint)(Math.Ceiling(Height / 8.0f));
                dimy = (uint)(Math.Ceiling(dimy / 2.0f));
            }
            else
            {
                dimx = (uint)(Math.Ceiling(81.0f / 8.0f)); //ToneMappingTexSize = (int)pow(3.0f, NUM_TONEMAP_TEXTURES-1);
                dimy = dimx;
            }

            ReduceCSVars.Vars.dimx = dimx;
            ReduceCSVars.Vars.dimy = dimy;
            ReduceCSVars.Vars.Width = (uint)Width;
            ReduceCSVars.Vars.Height = (uint)Height;
            ReduceCSVars.Update(context);


            Compute(context, ReduceTo1DCS, ReduceCSVars.Buffer, Reduction0.UAV, (int)dimx, (int)dimy, 1, srv);

            uint dim = dimx * dimy;
            uint nNumToReduce = dim;
            dim = (uint)(Math.Ceiling(dim / 128.0f));
            if (nNumToReduce > 1)
            {
                for (;;)
                {
                    ReduceCSVars.Vars.dimx = nNumToReduce;
                    ReduceCSVars.Vars.dimy = dim;
                    ReduceCSVars.Vars.Width = 0;
                    ReduceCSVars.Vars.Height = 0;
                    ReduceCSVars.Update(context);

                    Compute(context, ReduceTo0DCS, ReduceCSVars.Buffer, Reduction1.UAV, (int)dim, 1, 1, Reduction0.SRV);

                    nNumToReduce = dim;
                    dim = (uint)(Math.Ceiling(dim / 128.0f));

                    if (nNumToReduce == 1) break;

                    var r0 = Reduction0;
                    Reduction0 = Reduction1;
                    Reduction1 = r0;
                }
            }
            else
            {
                var r0 = Reduction0;
                Reduction0 = Reduction1;
                Reduction1 = r0;
            }

            LumBlendCSVars.Vars.blend = new Vector4(Math.Min(ElapsedTime * LumBlendSpeed, 1.0f));
            LumBlendCSVars.Update(context);

            Compute(context, LumBlendCS, LumBlendCSVars.Buffer, LumBlendResult.UAV, 1, 1, 1, Reduction1.SRV);

        }
        private void ProcessBloom(ID3D11DeviceContext context)
        {
            if (EnableBloom)
            {
                var srv = SceneColourSRV;

                // Bright pass and horizontal blur

                //GetSampleWeights(cbFilter.avSampleWeights, 3.0f, 1.25f);
                FilterBPHCSVars.Vars.outputwidth = (uint)(Width / 8);
                if (CS_FULL_PIXEL_REDUCTION)
                {
                    FilterBPHCSVars.Vars.finverse = 1.0f / (Width * Height);
                }
                else
                {
                    FilterBPHCSVars.Vars.finverse = 1.0f / (81 * 81); //(ToneMappingTexSize*ToneMappingTexSize);
                }
                FilterBPHCSVars.Vars.inputsize0 = (int)Width;
                FilterBPHCSVars.Vars.inputsize1 = (int)Height;
                FilterBPHCSVars.Update(context);

                int x = (int)(Math.Ceiling((float)FilterBPHCSVars.Vars.outputwidth / (128 - 7 * 2)));
                int y = (Height / 8);
                Compute(context, BloomFilterBPHCS, FilterBPHCSVars.Buffer, Bloom1.UAV, x, y, 1, srv, LumBlendResult.SRV);

                // Vertical blur
                FilterVCSVars.Vars.outputsize0 = (int)(Width / 8);
                FilterVCSVars.Vars.outputsize1 = (int)(Height / 8);
                FilterVCSVars.Vars.inputsize0 = (int)(Width / 8);
                FilterVCSVars.Vars.inputsize1 = (int)(Height / 8);
                FilterVCSVars.Update(context);
                x = Width / 8;
                y = (int)(Math.Ceiling((float)FilterVCSVars.Vars.outputsize1 / (128 - 7 * 2)));

                Compute(context, BloomFilterVCS, FilterVCSVars.Buffer, Bloom0.UAV, x, y, 1, Bloom1.SRV, LumBlendResult.SRV);
            }

            CopyPixels(context, Width / 8, Height / 8, Bloom0.SRV, Bloom.RTV);

        }
        private void FinalPass(ID3D11DeviceContext context)
        {
            context.RSSetViewport(Viewport);
            context.VSSetShader(FinalPassVS);
            context.PSSetShader(FinalPassPS);

            var srv = SceneColourSRV;

            context.PSSetShaderResources(0, new ID3D11ShaderResourceView[] { srv, LumBlendResult.SRV, EnableBloom ? Bloom.SRV : null });

            if (CS_FULL_PIXEL_REDUCTION)
            {
                FinalPSVars.Vars.invPixelCount = new Vector4(1.0f / (Width * Height));
            }
            else
            {
                FinalPSVars.Vars.invPixelCount = new Vector4(1.0f / (81 * 81));
            }
            FinalPSVars.Update(context);
            FinalPSVars.SetPSCBuffer(context, 0);

            context.PSSetSamplers(0, new ID3D11SamplerState[] { SampleStatePoint, SampleStateLinear });

            context.IASetInputLayout(FinalPassLayout);
            FinalPassQuad.Draw(context);

            context.VSSetShader(null);
            context.PSSetShader(null);
            context.PSSetShaderResources(0, new ID3D11ShaderResourceView[] { null, null, null });
            context.PSSetSamplers(0, new ID3D11SamplerState[] { null, null });
        }




        private float GaussianDistribution(float x, float y, float rho)
        {
            float g = 1.0f / (float)Math.Sqrt(2.0f * 3.14159265f * rho * rho);
            g *= (float)Math.Exp(-(x * x + y * y) / (2 * rho * rho));
            return g;
        }
        private void GetSampleWeights(ref PostProcessorFilterSampleWeights w, float fDeviation, float fMultiplier)
        {
            // Fill the center texel
            float weight = 1.0f * GaussianDistribution(0, 0, fDeviation);
            w.Set(7, new Vector4(weight, weight, weight, 1.0f));

            // Fill the right side
            for (int i = 1; i < 8; i++)
            {
                weight = fMultiplier * GaussianDistribution((float)i, 0, fDeviation);
                w.Set(7 - i, new Vector4(weight, weight, weight, 1.0f));
            }

            // Copy to the left side
            for (int i = 8; i < 15; i++)
            {
                w.Set(i, w.Get(14 - i));
            }

            // Debug convolution kernel which doesn't transform input data
            /*ZeroMemory( avColorWeight, sizeof(D3DXVECTOR4)*15 );
            w.Set(7, new Vector4( 1, 1, 1, 1 ));*/
        }


        private void Compute(ID3D11DeviceContext context, ID3D11ComputeShader cs, ID3D11Buffer constantBuffer, ID3D11UnorderedAccessView unorderedAccessView, int X, int Y, int Z, params ID3D11ShaderResourceView[] resourceViews)
        {
            context.CSSetShader(cs);
            context.CSSetShaderResources(0, resourceViews);
            context.CSSetUnorderedAccessView(0, unorderedAccessView);

            if (constantBuffer != null)
            {
                //make sure buffer is updated first...
                //D3D11_MAPPED_SUBRESOURCE mappedResource;
                //dc->Map(constantBuffer, 0, D3D11_MAP_WRITE_DISCARD, 0, &mappedResource);
                //memcpy(mappedResource.pData, constantData, constantDataSize);
                //dc->Unmap(constantBuffer, 0);
                context.CSSetConstantBuffer(0, constantBuffer); //dc->CSSetConstantBuffers(0, 1, &constantBuffer);
            }

            context.Dispatch((uint)X, (uint)Y, (uint)Z);

            ID3D11ShaderResourceView[] ppSRVNULL = { null, null, null };
            context.CSSetUnorderedAccessView(0, null);
            context.CSSetShaderResources(0, 3, ppSRVNULL);
            context.CSSetConstantBuffer(0, null);
        }

        private void CopyPixels(ID3D11DeviceContext context, int w, int h, ID3D11ShaderResourceView fromSRV, ID3D11RenderTargetView toRTV)
        {
            context.VSSetShader(FinalPassVS);
            context.PSSetShader(CopyPixelsPS);

            ID3D11ShaderResourceView[] aRViews = { fromSRV };
            context.PSSetShaderResource(0, fromSRV);

            ID3D11RenderTargetView[] aRTViews = { toRTV };
            context.OMSetRenderTargets(toRTV, null);

            //D3D11_MAPPED_SUBRESOURCE mappedResource;
            //dc->Map(ReduceCSVars.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &mappedResource);
            //UINT* p = (UINT*)mappedResource.pData;
            //p[0] = w;
            //p[1] = h;
            //dc->Unmap(ReduceCSVars.Get(), 0);
            //ID3D11Buffer* ppCB[1] = { ReduceCSVars.Get() };
            //dc->PSSetConstantBuffers(0, 1, ppCB);
            ReduceCSVars.Vars.dimx = (uint)w;
            ReduceCSVars.Vars.dimy = (uint)h;
            ReduceCSVars.Update(context);
            ReduceCSVars.SetPSCBuffer(context, 0);

            //DrawFullScreenQuad11( pd3dImmediateContext, g_pDumpBufferPS, dwWidth, dwHeight );
            //Viewport[] vpOld = new Viewport[15];// [D3D11_VIEWPORT_AND_SCISSORRECT_MAX_INDEX];
            //UINT nViewPorts = 1;
            //dc->RSGetViewports(&nViewPorts, vpOld);
            uint vpCount = (uint)vpOld.Length;
            context.RSGetViewports(ref vpCount, vpOld);

            // Setup the viewport to match the backbuffer
            Viewport vp;
            vp.Width = (float)Width;
            vp.Height = (float)Height;
            vp.MinDepth = 0.0f;
            vp.MaxDepth = 1.0f;
            vp.X = 0;
            vp.Y = 0;
            context.RSSetViewport(vp);

            context.IASetInputLayout(FinalPassLayout);
            FinalPassQuad.Draw(context);


            context.RSSetViewports(vpOld); //reverting viewports maybe not necessary...
        }


    }
}
